using System;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using Cafe.Model.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Cafe.Service
{
    public class EmailService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        /// <summary>
        /// Sends a notification email to the main admin when a new admin registers
        /// so the main admin can review and set IsEmailVerified = true in the database.
        /// </summary>
        public async Task SendAdminRegistrationNotificationAsync(User newAdmin)
        {
            var mainAdminEmail = _configuration["AdminApproval:MainAdminEmail"];
            if (string.IsNullOrWhiteSpace(mainAdminEmail))
            {
                mainAdminEmail = "av877478@gmail.com";
            }

            var host = _configuration["Smtp:Host"];
            var username = _configuration["Smtp:Username"];
            var password = _configuration["Smtp:Password"];

            if (string.IsNullOrWhiteSpace(host) ||
                string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(password))
            {
                _logger.LogWarning(
                    "SMTP is not configured. Skipping registration notification email to {MainAdminEmail} for new admin {AdminEmail}.",
                    mainAdminEmail,
                    newAdmin.Email);
                return;
            }

            var port = int.TryParse(_configuration["Smtp:Port"], out var parsedPort) ? parsedPort : 587;
            var enableSsl = !bool.TryParse(_configuration["Smtp:EnableSsl"], out var parsedSsl) || parsedSsl;
            var fromEmail = _configuration["Smtp:FromEmail"];
            if (string.IsNullOrWhiteSpace(fromEmail))
            {
                fromEmail = username;
            }
            var fromName = _configuration["Smtp:FromName"];
            if (string.IsNullOrWhiteSpace(fromName))
            {
                fromName = "Little Talk Cafe";
            }

            var safeName = WebUtility.HtmlEncode(newAdmin.FirstName);
            var safeEmail = WebUtility.HtmlEncode(newAdmin.Email);
            var safeMobile = WebUtility.HtmlEncode(newAdmin.MobileNumber);
            var safeAddress = WebUtility.HtmlEncode(newAdmin.Address);

            var subject = $"New Admin Registration Approval Required - {newAdmin.FirstName} ({newAdmin.Email})";
            var body = $@"
                <div style=""font-family: Arial, sans-serif; line-height: 1.6; color: #222;"">
                    <h2>New Admin Registration Request</h2>
                    <p>A new admin account has been registered and is awaiting your verification.</p>
                    <table style=""border-collapse: collapse; margin: 16px 0;"">
                        <tr><td style=""padding: 6px 12px; font-weight: bold;"">User ID:</td><td style=""padding: 6px 12px;"">{newAdmin.Id}</td></tr>
                        <tr><td style=""padding: 6px 12px; font-weight: bold;"">Name:</td><td style=""padding: 6px 12px;"">{safeName}</td></tr>
                        <tr><td style=""padding: 6px 12px; font-weight: bold;"">Email:</td><td style=""padding: 6px 12px;"">{safeEmail}</td></tr>
                        <tr><td style=""padding: 6px 12px; font-weight: bold;"">Mobile:</td><td style=""padding: 6px 12px;"">{safeMobile}</td></tr>
                        <tr><td style=""padding: 6px 12px; font-weight: bold;"">Address:</td><td style=""padding: 6px 12px;"">{safeAddress}</td></tr>
                        <tr><td style=""padding: 6px 12px; font-weight: bold;"">is_veryfied:</td><td style=""padding: 6px 12px;"">false</td></tr>
                        <tr><td style=""padding: 6px 12px; font-weight: bold;"">Registered At (UTC):</td><td style=""padding: 6px 12px;"">{newAdmin.CreatedAt:yyyy-MM-dd HH:mm:ss} UTC</td></tr>
                    </table>
                    <p>To accept and activate this admin account, please update <code>is_veryfied = true</code> for <strong>{safeEmail}</strong> in the <code>Users</code> table of the database.</p>
                </div>";

            try
            {
                using var message = new MailMessage
                {
                    From = new MailAddress(fromEmail, fromName),
                    Subject = subject,
                    Body = body,
                    IsBodyHtml = true
                };
                message.To.Add(mainAdminEmail);

                using var client = new SmtpClient(host, port)
                {
                    Credentials = new NetworkCredential(username, password),
                    EnableSsl = enableSsl
                };

                await client.SendMailAsync(message);
                _logger.LogInformation(
                    "Sent admin registration verification email to {MainAdminEmail} for {AdminEmail}.",
                    mainAdminEmail,
                    newAdmin.Email);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to send admin registration verification email to {MainAdminEmail} for {AdminEmail}.",
                    mainAdminEmail,
                    newAdmin.Email);
            }
        }
    }
}
