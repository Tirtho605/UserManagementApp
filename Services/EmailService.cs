using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace UserManagementApp.Services;

public interface IEmailService
{
    Task SendVerificationEmailAsync(string toEmail, string toName, string verifyUrl);
}

public class EmailService : IEmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration config, ILogger<EmailService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task SendVerificationEmailAsync(string toEmail, string toName, string verifyUrl)
    {
        var senderEmail = _config["Email:SenderEmail"];
        var senderPassword = _config["Email:SenderPassword"];

        if (string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(senderPassword))
        {
            _logger.LogInformation("SMTP not configured. Verification link for {Email}: {Url}", toEmail, verifyUrl);
            return;
        }

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_config["Email:SenderName"] ?? "The App", senderEmail));
            message.To.Add(new MailboxAddress(toName, toEmail));
            message.Subject = "Confirm your email address";
            message.Body = new TextPart("html")
            {
                Text = $"""
                    <p>Hello {System.Net.WebUtility.HtmlEncode(toName)},</p>
                    <p>Please verify your email by clicking the link below:</p>
                    <p><a href="{verifyUrl}">Confirm Email</a></p>
                    """
            };

            using var client = new SmtpClient();
            var host = _config["Email:SmtpHost"] ?? "smtp.gmail.com";
            var port = int.TryParse(_config["Email:SmtpPort"], out var p) ? p : 587;

            await client.ConnectAsync(host, port, SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(senderEmail, senderPassword);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send verification email to {Email}. Link: {Url}", toEmail, verifyUrl);
        }
    }
}