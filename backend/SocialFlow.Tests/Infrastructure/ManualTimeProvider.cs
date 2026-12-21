namespace SocialFlow.Tests.Infrastructure;

public sealed class ManualTimeProvider : TimeProvider
{
    private long utcTicks = DateTimeOffset.UtcNow.UtcTicks;

    public override DateTimeOffset GetUtcNow()
    {
        return new DateTimeOffset(
            Interlocked.Read(ref utcTicks),
            TimeSpan.Zero);
    }

    public void Advance(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(duration));
        }

        Interlocked.Add(
            ref utcTicks,
            duration.Ticks);
    }
}