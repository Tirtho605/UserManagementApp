using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserManagementApp.Data;
using UserManagementApp.Models;
using UserManagementApp.Services;

namespace UserManagementApp.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _hasher;
    private readonly IServiceScopeFactory _scopeFactory;

    public AccountController(
        AppDbContext db,
        IPasswordHasher<User> hasher,
        IServiceScopeFactory scopeFactory)
    {
        _db = db;
        _hasher = hasher;
        _scopeFactory = scopeFactory;
    }

    [HttpGet]
    public IActionResult Login(string? reason = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Users");

        if (reason == "unavailable")
            TempData["Error"] = "Your account has been blocked or deleted. Please sign in again.";

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var normalizedEmail = model.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);

        if (user == null)
        {
            ModelState.AddModelError("", "Invalid email or password.");
            return View(model);
        }

        if (user.Status == UserStatus.Blocked)
        {
            ModelState.AddModelError("", "Your account is blocked.");
            return View(model);
        }

        var verifyResult = _hasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError("", "Invalid email or password.");
            return View(model);
        }

        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var props = new AuthenticationProperties { IsPersistent = model.RememberMe };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            props);

        return RedirectToAction("Index", "Users");
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Users");

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = new User
        {
            Name = model.Name.Trim(),
            Email = model.Email.Trim().ToLowerInvariant(),
            Status = UserStatus.Unverified,
            RegisteredAt = DateTime.UtcNow,
            VerificationToken = Guid.NewGuid().ToString("N")
        };
        user.PasswordHash = _hasher.HashPassword(user, model.Password);

        // Relies on database UNIQUE INDEX instead of a code pre-check
        _db.Users.Add(user);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("Email", "An account with this email already exists.");
            return View(model);
        }

        var verifyUrl = Url.Action("Verify", "Account", new { token = user.VerificationToken }, Request.Scheme) ?? "";
        var emailCopy = user.Email;
        var nameCopy = user.Name;

        _ = Task.Run(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
            await emailService.SendVerificationEmailAsync(emailCopy, nameCopy, verifyUrl);
        });

        TempData["Success"] = "Registration successful! A confirmation email has been sent. You can sign in right away.";
        return RedirectToAction("Login");
    }

    [HttpGet]
    public async Task<IActionResult> Verify(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            TempData["Error"] = "Invalid verification token.";
            return RedirectToAction("Login");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.VerificationToken == token);
        if (user == null)
        {
            TempData["Error"] = "Verification link is invalid or already used.";
            return RedirectToAction("Login");
        }

        if (user.Status == UserStatus.Unverified)
        {
            user.Status = UserStatus.Active;
            user.VerificationToken = null;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Your email has been verified. Your status is now Active.";
        }
        else if (user.Status == UserStatus.Blocked)
        {
            TempData["Error"] = "Your account is blocked and remains blocked.";
        }

        return RedirectToAction(User.Identity?.IsAuthenticated == true ? "Index" : "Login",
                                User.Identity?.IsAuthenticated == true ? "Users" : "Account");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Login");
    }
}