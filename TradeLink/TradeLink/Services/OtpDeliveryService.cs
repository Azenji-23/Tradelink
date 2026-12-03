using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using TradeLink.Models;

namespace TradeLink.Services;

public class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromEmail { get; set; } = "";
    public string FromName { get; set; } = "TradeLink";
}

public record OtpSendResult(bool DeliveredExternally, string Channel, string? ErrorMessage = null);

public interface IOtpDeliveryService
{
    Task<OtpSendResult> SendOtpAsync(User user, string code, string purpose);
}

public class SmtpOtpDeliveryService : IOtpDeliveryService
{
    private readonly SmtpOptions _options;
    private readonly ILogger<SmtpOtpDeliveryService> _logger;

    public SmtpOtpDeliveryService(IOptions<SmtpOptions> options, ILogger<SmtpOtpDeliveryService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<OtpSendResult> SendOtpAsync(User user, string code, string purpose)
    {
        if (string.IsNullOrWhiteSpace(user.Email))
        {
            _logger.LogInformation("OTP for {Mobile} ({Purpose}): {Code} (SMS gateway not configured)",
                user.MobileNumber ?? user.ContactNumber, purpose, code);
            return new OtpSendResult(false, "SMS");
        }

        if (string.IsNullOrWhiteSpace(_options.Host) || string.IsNullOrWhiteSpace(_options.FromEmail))
        {
            _logger.LogInformation("OTP for {Email} ({Purpose}): {Code} (SMTP not configured)",
                user.Email, purpose, code);
            return new OtpSendResult(false, "Email");
        }

        try
        {
            var safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(user.FullName) ? "there" : user.FullName);
            var safePurpose = WebUtility.HtmlEncode(purpose);
            var safeCode = WebUtility.HtmlEncode(code);

            using var message = new MailMessage
            {
                From = new MailAddress(_options.FromEmail, _options.FromName),
                Subject = $"TradeLink {purpose} Code: {code}",
                IsBodyHtml = true,
                Body = $"""
                    <div style="font-family:Segoe UI,Arial,sans-serif;max-width:520px;margin:0 auto;border:1px solid #cbd5e1;border-radius:12px;overflow:hidden;">
                      <div style="background:#0b1f3a;color:#ffffff;padding:18px 24px;">
                        <h2 style="margin:0;font-size:20px;">TradeLink</h2>
                      </div>
                      <div style="padding:24px;background:#ffffff;color:#0f172a;">
                        <p style="margin:0 0 12px;">Hi {safeName},</p>
                        <p style="margin:0 0 18px;">Use the verification code below for <strong>{safePurpose}</strong>:</p>
                        <div style="font-size:28px;font-weight:800;letter-spacing:6px;text-align:center;padding:14px 18px;background:#f4f8fc;border:1.5px solid #004aad;border-radius:10px;color:#004aad;">
                          {safeCode}
                        </div>
                        <p style="margin:18px 0 0;font-size:13px;color:#475569;">
                          This code expires in 10 minutes. If you did not request this, you can safely ignore this email.
                        </p>
                      </div>
                    </div>
                    """
            };
            message.To.Add(user.Email);

            using var client = new SmtpClient(_options.Host, _options.Port)
            {
                EnableSsl = _options.EnableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = 10000
            };

            if (!string.IsNullOrWhiteSpace(_options.Username))
            {
                client.UseDefaultCredentials = false;
                client.Credentials = new NetworkCredential(_options.Username, _options.Password);
            }

            await client.SendMailAsync(message);
            _logger.LogInformation("Delivered {Purpose} OTP email to {Email}.", purpose, user.Email);
            return new OtpSendResult(true, "Email");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send {Purpose} OTP email to {Email}.", purpose, user.Email);
            return new OtpSendResult(false, "Email", ex.Message);
        }
    }
}
