namespace Smakosz.Infrastructure.Configuration;

public class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = "smtp.resend.com";
    public int Port { get; set; } = 587;
    public string Username { get; set; } = "resend";
    public string Password { get; set; } = string.Empty;
    public string SenderEmail { get; set; } = "no-reply@mail.smakosz.grela.dev";
    public string SenderName { get; set; } = "Smakosz";
    public string ClientBaseUrl { get; set; } = "https://smakosz.grela.dev";
}
