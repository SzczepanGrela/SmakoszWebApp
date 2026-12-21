using MimeKit;
using Smakosz.Infrastructure.Services;

namespace Smakosz.UnitTests.Infrastructure.Services;

public class EmailTemplateBuilderTests
{
    [Fact]
    public void BuildMessageBody_IncludesReadableCodeInBothAlternatives()
    {
        var section = EmailTemplateBuilder.BuildCodeSection(
            "Potwierdź adres e-mail", "Wpisz kod w aplikacji.", "123456", "Kod można użyć raz.");
        using var message = new MimeMessage { Body = EmailTemplateBuilder.BuildMessageBody(section) };

        Assert.Equal("multipart/alternative", message.Body.ContentType.MimeType);
        Assert.Contains("Smakosz", message.TextBody);
        Assert.Contains("123456", message.TextBody);
        Assert.Contains("Potwierdź adres e-mail", message.TextBody);
        Assert.Contains("123456", message.HtmlBody);
        Assert.DoesNotContain("<img", message.HtmlBody);
    }

    [Fact]
    public void BuildMessageBody_PreservesActionLinkInPlainText()
    {
        const string url = "https://smakosz.example/profile/security";
        var section = EmailTemplateBuilder.BuildContentSection("Bezpieczeństwo konta", $"<a href=\"{url}\">Zarządzaj kontem</a>");
        using var message = new MimeMessage { Body = EmailTemplateBuilder.BuildMessageBody(section) };

        Assert.Contains(url, message.TextBody);
    }
}
