using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace QLPT.Services.Email;

public class MailKitEmailSender : IEmailSender
{
	private readonly IConfiguration _config;

	public MailKitEmailSender(IConfiguration config)
	{
		_config = config;
	}

	public async Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
	{
		var message = new MimeMessage();
		message.From.Add(new MailboxAddress(
			name: _config["Email:SenderName"],
			address: _config["Email:SenderEmail"] ?? string.Empty));
		message.To.Add(MailboxAddress.Parse(toEmail));
		message.Subject = subject;
		message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

		using var client = new SmtpClient();
		await client.ConnectAsync(_config["Email:SmtpHost"], int.Parse(_config["Email:SmtpPort"] ?? "587"), SecureSocketOptions.StartTls, ct);
		await client.AuthenticateAsync(_config["Email:Username"], _config["Email:Password"], ct);
		await client.SendAsync(message, ct);
		await client.DisconnectAsync(true, ct);
	}
}










