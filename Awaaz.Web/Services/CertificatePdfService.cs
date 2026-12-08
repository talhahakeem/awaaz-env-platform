using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Awaaz.Web.Services;

public sealed class CertificatePdfService
{
    public byte[] Generate(
        string volunteerName,
        string eventTitle,
        DateTime eventDateUtc,
        string organizationName,
        string certificateNumber,
        DateTime issuedAtUtc)
    {
        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(42);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style.FontFamily("Arial").FontColor(Colors.Grey.Darken3));

                page.Content().Border(3).BorderColor(Colors.Green.Darken2).Padding(28).Column(column =>
                {
                    column.Spacing(16);
                    column.Item().AlignCenter().Text("AWAAZ APP")
                        .FontSize(28).Bold().FontColor(Colors.Green.Darken2);
                    column.Item().AlignCenter().Text("Certificate of Community Participation")
                        .FontSize(18).SemiBold();
                    column.Item().AlignCenter().Text("Awaaz App — Community-Based Environmental Engagement Platform")
                        .FontSize(11).Italic();
                    column.Item().PaddingTop(14).AlignCenter().Text("This certificate is awarded to")
                        .FontSize(13);
                    column.Item().AlignCenter().Text(volunteerName)
                        .FontSize(26).Bold().FontColor(Colors.Green.Darken3);
                    column.Item().AlignCenter().Text(text =>
                    {
                        text.Span("for verified participation in the plantation event ");
                        text.Span(eventTitle).Bold();
                        text.Span($" organized by {organizationName}.");
                    });
                    column.Item().AlignCenter().Text($"Event date: {eventDateUtc.ToString("dd MMMM yyyy")}  |  Issued: {issuedAtUtc:dd MMMM yyyy}");
                    column.Item().PaddingTop(12).AlignCenter().Text($"Certificate number: {certificateNumber}")
                        .FontSize(11).SemiBold();
                    column.Item().AlignCenter().Text("Verified attendance and accepted photographic evidence were recorded.")
                        .FontSize(9).Italic().FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf();
    }
}
