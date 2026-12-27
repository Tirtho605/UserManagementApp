using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserManagementApp.Data;
using UserManagementApp.Models;

namespace UserManagementApp.Controllers;

[Authorize]
public class UsersController : Controller
{
    private readonly AppDbContext _db;

    public UsersController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? filter = null)
    {
        var query = _db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter))
        {
            var term = filter.Trim().ToLower();
            query = query.Where(u => u.Name.ToLower().Contains(term) || u.Email.ToLower().Contains(term));
        }

        var users = await query
            .OrderByDescending(u => u.LastLoginAt.HasValue)
            .ThenByDescending(u => u.LastLoginAt)
            .ThenByDescending(u => u.RegisteredAt)
            .ToListAsync();

        ViewBag.Filter = filter;
        return View(users);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Block([FromForm] List<int> selectedIds)
    {
        if (selectedIds.Count == 0)
        {
            TempData["Error"] = "Select at least one user to block.";
            return RedirectToAction("Index");
        }

        var users = await _db.Users.Where(u => selectedIds.Contains(u.Id)).ToListAsync();
        foreach (var u in users) u.Status = UserStatus.Blocked;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Blocked {users.Count} user(s).";
        return RedirectToAction("Index");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unblock([FromForm] List<int> selectedIds)
    {
        if (selectedIds.Count == 0)
        {
            TempData["Error"] = "Select at least one user to unblock.";
            return RedirectToAction("Index");
        }

        var users = await _db.Users.Where(u => selectedIds.Contains(u.Id)).ToListAsync();
        foreach (var u in users)
        {
            if (u.Status == UserStatus.Blocked)
                u.Status = string.IsNullOrEmpty(u.VerificationToken) ? UserStatus.Active : UserStatus.Unverified;
        }
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Unblocked {users.Count} user(s).";
        return RedirectToAction("Index");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete([FromForm] List<int> selectedIds)
    {
        if (selectedIds.Count == 0)
        {
            TempData["Error"] = "Select at least one user to delete.";
            return RedirectToAction("Index");
        }

        var users = await _db.Users.Where(u => selectedIds.Contains(u.Id)).ToListAsync();
        _db.Users.RemoveRange(users);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Deleted {users.Count} user(s).";
        return RedirectToAction("Index");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteUnverified()
    {
        var unverified = await _db.Users.Where(u => u.Status == UserStatus.Unverified).ToListAsync();
        _db.Users.RemoveRange(unverified);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Deleted {unverified.Count} unverified user(s).";
        return RedirectToAction("Index");
    }
}