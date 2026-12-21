using System.Net;
using MimeKit;
using MimeKit.Text;
using Smakosz.Application.Common.Models;

namespace Smakosz.Infrastructure.Services;

public static class EmailTemplateBuilder
{
    private const string BrandAccent = "#6E391F";
    private const string BrandDark = "#4A3428";
    private const string BrandBackground = "#E8DDD0";
    private const string CodeBackground = "#F2EDE6";

    public static MimeEntity BuildMessageBody(string innerHtml)
    {
        var converter = new HtmlToText { OutputLinkUrls = true };
        return new BodyBuilder
        {
            TextBody = $"Smakosz\n\n{converter.Convert(innerHtml).Trim()}",
            HtmlBody = WrapInLayout(innerHtml)
        }.ToMessageBody();
    }

    private static string WrapInLayout(string innerHtml) => $"""
        <!DOCTYPE html>
        <html lang="pl">
        <head><meta charset="utf-8"/><meta name="viewport" content="width=device-width,initial-scale=1.0"/><title>Smakosz</title></head>
        <body style="margin:0;padding:0;background-color:{BrandBackground};font-family:Segoe UI,Arial,sans-serif;">
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background-color:{BrandBackground};">
        <tr><td align="center" style="padding:20px 12px;">
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:560px;">
        <tr><td style="background-color:{BrandDark};padding:18px 24px;color:#FFF5E7;border-radius:12px 12px 0 0;font-size:23px;font-weight:bold;">
        Smakosz
        </td></tr>
        <tr><td style="background-color:#FFFFFF;padding:24px;color:{BrandDark};border-radius:0 0 12px 12px;">
        {innerHtml}
        </td></tr>
        <tr><td style="padding:14px 4px;color:{BrandDark};font-size:13px;line-height:1.5;">
        Wiadomość została wysłana automatycznie przez Smakosza.
        </td></tr>
        </table>
        </td></tr>
        </table>
        </body>
        </html>
        """;

    public static string BuildCodeSection(string heading, string label, string code, string footer)
    {
        return $"""
            <h1 style="color:{BrandDark};margin:0 0 12px;font-size:24px;line-height:1.25;">{heading}</h1>
            <p style="color:#333333;margin:0 0 16px;line-height:1.5;">{label}</p>
            <p dir="ltr" style="background-color:{CodeBackground};border-radius:8px;padding:14px 12px;text-align:center;margin:0 0 16px;font-family:Consolas,monospace;font-size:28px;font-weight:bold;letter-spacing:4px;color:{BrandAccent};">{WebUtility.HtmlEncode(code)}</p>
            <p style="color:#52443C;font-size:14px;margin:0;line-height:1.5;">{footer}</p>
            """;
    }

    public static string BuildContentSection(string heading, params string[] paragraphs)
    {
        var body = string.Join("", paragraphs.Select(p =>
            $"""<p style="color:#333333;margin:0 0 12px;line-height:1.6;">{p}</p>"""));

        return $"""
            <h2 style="color:{BrandDark};margin:0 0 16px;">{heading}</h2>
            {body}
            """;
    }

    public static string BuildInvitationSection(string username, string roleLabel, string link)
    {
        return $"""
            <h2 style="color:{BrandDark};margin:0 0 16px;">Zaproszenie do Smakosz</h2>
            <p style="color:#333333;margin:0 0 12px;line-height:1.6;">Cze&#347;&#263; {username},</p>
            <p style="color:#333333;margin:0 0 16px;line-height:1.6;">Administrator zaprosi&#322; Ci&#281; do zespo&#322;u Smakosz w roli {roleLabel}. Aby aktywowa&#263; konto, kliknij poniższy link i ustaw swoje has&#322;o.</p>
            <div style="text-align:center;margin:24px 0;">
            <a href="{link}" style="display:inline-block;background-color:{BrandAccent};color:#ffffff;padding:14px 28px;border-radius:8px;text-decoration:none;font-weight:bold;">Aktywuj konto</a>
            </div>
            <p style="color:#666666;font-size:14px;margin:16px 0 0;">Link wygasa za 24 godziny. Je&#347;li nie spodziewa&#322;e&#347; si&#281; tej wiadomo&#347;ci, zignoruj j&#261;.</p>
            <p style="color:#999999;font-size:12px;margin:16px 0 0;word-break:break-all;">Je&#347;li link nie dzia&#322;a, skopiuj go do przegl&#261;darki: {link}</p>
            """;
    }

    public static string BuildNotificationList(IReadOnlyList<NotificationItem> items)
    {
        var cards = string.Join(
            $"""<hr style="border:none;border-top:1px solid {BrandBackground};margin:16px 0;"/>""",
            items.Select(item => $"""
                <h3 style="color:{BrandDark};margin:0 0 4px;font-size:16px;">{WebUtility.HtmlEncode(item.Title)}</h3>
                <p style="color:#333333;margin:0;line-height:1.5;">{WebUtility.HtmlEncode(item.Message)}</p>
                """));

        return $"""
            <h2 style="color:{BrandDark};margin:0 0 16px;">Twoje powiadomienia</h2>
            {cards}
            """;
    }
}
