using System.Net.Mail;
using System.Net;

namespace UserRegistrationApi.Services
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _config;

        public EmailService(IConfiguration config)
        {
            _config = config;
        }

        public async Task SendEmailAsync(string to, string subject, string body)
        {
            var smtp = _config["EmailSettings:SmtpServer"];
            var port = int.Parse(_config["EmailSettings:Port"]);
            var email = _config["EmailSettings:SenderEmail"];
            var password = _config["EmailSettings:SenderPassword"];
            var displayName = _config["EmailSettings:SenderName"];

            using var client = new SmtpClient(smtp, port)
            {
                Credentials = new NetworkCredential(email, password),
                EnableSsl = true,
                Timeout = 10000
            };

            using var mail = new MailMessage
            {
                From = new MailAddress(email, displayName),
                Subject = subject,
                Body = body,
                IsBodyHtml = false
            };

            mail.To.Add(to);

            await client.SendMailAsync(mail);
        }

    }
}
