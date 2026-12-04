using System.Net;
using System.Net.Mail;
using System.Text.Encodings.Web;

namespace MiniDepartmentEmployeeMvc.Services;

public class AccountEmailSender(IConfiguration configuration, IWebHostEnvironment environment, AccountLinkBuilder links, ILogger<AccountEmailSender> logger)
{
    public async Task SendLinkAsync(string recipient, string subject, string link)
    {
        var password = configuration["Smtp:Password"];
        if (string.IsNullOrWhiteSpace(password))
        {
            if (!environment.IsDevelopment() || !links.IsLoopback)
            {
                throw new EmailDeliveryException("SMTP is not configured.");
            }

            Console.WriteLine($"[Development email] {subject}: {link}");
            return;
        }

        var host = configuration["Smtp:Host"];
        var username = configuration["Smtp:Username"];
        var senderEmail = configuration["Smtp:SenderEmail"];
        var senderName = configuration["Smtp:SenderName"];
        var port = configuration.GetValue<int?>("Smtp:Port");
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(username)
            || string.IsNullOrWhiteSpace(senderEmail) || port is null or < 1 or > 65535)
        {
            throw new EmailDeliveryException("SMTP settings are incomplete.");
        }

        var actualRecipient = recipient;
        if (environment.IsDevelopment())
        {
            var redirectEmail = configuration["EmailSettings:TestRedirectEmail"]?.Trim();
            if (!string.IsNullOrEmpty(redirectEmail))
            {
                if (MailAddress.TryCreate(redirectEmail, out var address)
                    && string.Equals(address.Address, redirectEmail, StringComparison.OrdinalIgnoreCase))
                {
                    actualRecipient = address.Address;
                    logger.LogInformation("Redirecting account email from {OriginalRecipient} to {RedirectRecipient}.",
                        recipient, actualRecipient);
                }
                else
                {
                    logger.LogWarning("EmailSettings:TestRedirectEmail is invalid; sending account email to the original recipient.");
                }
            }
        }

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(senderEmail, senderName),
                Subject = subject,
                Body = $"<p><a href=\"{HtmlEncoder.Default.Encode(link)}\">{HtmlEncoder.Default.Encode(subject)}</a></p>",
                IsBodyHtml = true
            };
            message.To.Add(actualRecipient);
            using var client = new SmtpClient(host, port.Value)
            {
                EnableSsl = configuration.GetValue("Smtp:EnableSsl", true),
                Credentials = new NetworkCredential(username, password)
            };
            await client.SendMailAsync(message);
        }
        catch (Exception exception) when (exception is SmtpException or FormatException or ArgumentException or InvalidOperationException)
        {
            logger.LogError(exception, "Failed to send an account email.");
            throw new EmailDeliveryException("Unable to send email.", exception);
        }
    }
}

public class EmailDeliveryException : Exception
{
    public EmailDeliveryException(string message) : base(message) { }
    public EmailDeliveryException(string message, Exception innerException) : base(message, innerException) { }
}
