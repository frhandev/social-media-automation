namespace SocialFlow.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";
    public bool Enabled { get; set; }
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 1025;
    public string FromName { get; set; } = "SocialFlow AI";
    public string FromAddress { get; set; } = "no-reply@socialflow.test";
    public int TimeoutSeconds { get; set; } = 10;
}