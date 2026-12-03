namespace SocialFlow.Application.Email;

public sealed class EmailDeliveryException : Exception
{
    public EmailDeliveryException() : base("Email delivery is unavailable.")
    {
    }
}