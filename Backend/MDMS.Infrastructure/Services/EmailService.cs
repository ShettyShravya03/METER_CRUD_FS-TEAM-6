using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Microsoft.Extensions.Configuration;
using MDMS.Application.Interfaces;

namespace MDMS.Infrastructure.Services;

public class EmailService(
    IConfiguration config) : IEmailService
{
    public async Task SendAsync(
        string recipient,
        string subject,
        string body)
    {
        var host = config["Smtp:Host"]
            ?? throw new InvalidOperationException(
                "SMTP host is missing.");

        var username = config["Smtp:Username"]
            ?? throw new InvalidOperationException(
                "SMTP username is missing.");

        var password = config["Smtp:Password"]
            ?? throw new InvalidOperationException(
                "SMTP password is missing.");

        var from = config["Smtp:From"] ?? username;

        var fromName = config["Smtp:FromName"] ?? "MDMS";

        var port = int.Parse(
            config["Smtp:Port"] ?? "587");

        var message = new MimeMessage();

        message.From.Add(
            new MailboxAddress(fromName, from));

        message.To.Add(
            MailboxAddress.Parse(recipient));

        message.Subject = subject;

        message.Body = new TextPart("plain")
        {
            Text = body
        };

        using var client = new SmtpClient();

        await client.ConnectAsync(
            host,
            port,
            SecureSocketOptions.StartTls);

        await client.AuthenticateAsync(
            username,
            password);

        await client.SendAsync(new SmtpSendRequest(message));

        await client.DisconnectAsync(true);
    }
}