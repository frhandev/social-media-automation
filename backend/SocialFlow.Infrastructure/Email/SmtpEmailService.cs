using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using SocialFlow.Application.Email;

namespace SocialFlow.Infrastructure.Email;

public sealed class SmtpEmailService(IOptions<EmailOptions> options) : IEmailService
{
    private readonly EmailOptions settings = options.Value;

    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!settings.Enabled)
        {
            throw new EmailDeliveryException();
        }

        ArgumentNullException.ThrowIfNullOrWhiteSpace(to);
        ArgumentNullException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentNullException.ThrowIfNullOrWhiteSpace(body);

        if (subject.Contains("\r") || subject.Contains("\n"))
        {
            throw new ArgumentException("Subject cannot contain line breaks.", nameof(subject));
        }

        var message = new MimeMessage();

        message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));

        message.To.Add(MailboxAddress.Parse(to));

        message.Subject = subject;

        message.Body = new TextPart("plain")
        {
            Text = body
        };

        using var client = new SmtpClient();

        using var timeoutSource =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

        timeoutSource.CancelAfter(
            TimeSpan.FromSeconds(settings.TimeoutSeconds));

        var token = timeoutSource.Token;


        try
        {
            await client.ConnectAsync(
                settings.Host,
                settings.Port,
                SecureSocketOptions.None,
                token);

            var result = await client.SendAsync(message, cancellationToken: token);

            if (!result.AcceptedRecipients.Any() ||
                result.RejectedRecipients.Any())
            {
                throw new EmailDeliveryException();
            }
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            throw new EmailDeliveryException();
        }
        catch (Exception exception)
            when (exception is IOException
                or SocketException
                or SmtpCommandException
                or SmtpProtocolException
                or TimeoutException)
        {
            throw new EmailDeliveryException();
        }
    }
}