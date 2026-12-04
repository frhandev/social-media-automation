using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using SocialFlow.Infrastructure.Email;

namespace SocialFlow.API.Authentication;

public enum RecoveryAdmission
{
    Accepted,
    RateLimited,
    Unavailable
}

public abstract class EmailRequestQueue(
    IOptions<EmailOptions> emailOptions)
{
    private const int QueueCapacity = 100;
    private const int AccountLimit = 3;
    private const int MaxTrackedAccounts = 4096;

    private static readonly TimeSpan AccountWindow =
        TimeSpan.FromHours(1);

    private readonly object gate = new();

    private readonly byte[] key =
        RandomNumberGenerator.GetBytes(32);

    private readonly Dictionary<
        string,
        (int Count, DateTimeOffset ExpiresAt)> quotas =
            new();

    private readonly Channel<string> channel =
        Channel.CreateBounded<string>(
            new BoundedChannelOptions(QueueCapacity)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.Wait,
                AllowSynchronousContinuations = false
            });

    public RecoveryAdmission TryEnqueue(
        string normalizedEmail,
        out int retryAfterSeconds)
    {
        retryAfterSeconds = 0;

        if (!emailOptions.Value.Enabled)
        {
            return RecoveryAdmission.Unavailable;
        }

        var emailKey = Convert.ToHexString(
            HMACSHA256.HashData(
                key,
                Encoding.UTF8.GetBytes(normalizedEmail)));

        lock (gate)
        {
            var now = DateTimeOffset.UtcNow;

            var expiredKeys = quotas
                .Where(item =>
                    item.Value.ExpiresAt <= now)
                .Select(item => item.Key)
                .ToArray();

            foreach (var expiredKey in expiredKeys)
            {
                quotas.Remove(expiredKey);
            }

            var exists = quotas.TryGetValue(
                emailKey,
                out var quota);

            if (exists && quota.Count >= AccountLimit)
            {
                retryAfterSeconds = Math.Max(
                    1,
                    (int)Math.Ceiling(
                        (quota.ExpiresAt - now)
                            .TotalSeconds));

                return RecoveryAdmission.RateLimited;
            }

            if (!exists &&
                quotas.Count >= MaxTrackedAccounts)
            {
                return RecoveryAdmission.Unavailable;
            }

            if (!channel.Writer.TryWrite(normalizedEmail))
            {
                return RecoveryAdmission.Unavailable;
            }

            quotas[emailKey] = exists
                ? (quota.Count + 1, quota.ExpiresAt)
                : (1, now.Add(AccountWindow));

            return RecoveryAdmission.Accepted;
        }
    }

    public IAsyncEnumerable<string> ReadAllAsync(
        CancellationToken cancellationToken)
    {
        return channel.Reader.ReadAllAsync(
            cancellationToken);
    }
}