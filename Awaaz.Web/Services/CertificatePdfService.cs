using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Awaaz.Web.Services;

public sealed class CertificatePdfService
{
    public static string VerificationLink(string number) =>
        "https://awaaz-env-platform-7f193-d0fweeh0h9hddzee.eastasia-01.azurewebsites.net/Certificates/Verify?certificateNumber=" +
        Uri.EscapeDataString(number);

    public static byte[] QrImage(string number)
    {
        using var data = QRCoder.QRCodeGenerator.GenerateQrCode(VerificationLink(number), QRCoder.QRCodeGenerator.ECCLevel.M);
        using var qr = new QRCoder.PngByteQRCode(data);
        return qr.GetGraphic(6);
    }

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
                page.Margin(24);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style.FontFamily("Lato").FontColor(Colors.Grey.Darken3));

                page.Content().Border(2).BorderColor("#0B2E22").Padding(5).Border(1).BorderColor("#B19754").Padding(18)
                    .AlignMiddle().ScaleToFit().Column(column =>
                {
                    column.Spacing(8);
                    column.Item().AlignCenter().Width(32).Height(32).Svg("""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 48 48" width="42" height="42" ><rect width="48" height="48" rx="14" fill="#0B2E22"/><path d="M9 25v4m7-12v17m8-11v15m7-12v8m7-12v6" stroke="#60E3AD" stroke-width="4.5" stroke-linecap="round"/><path d="M22 19C22 9 29 7 38 7c0 8-4 13-13 13l7-8z" fill="#C5F590"/></svg>""");
                    column.Item().AlignCenter().Text("AAWAZ")
                        .FontSize(20).Bold().FontColor(Colors.Green.Darken2);
                    column.Item().AlignCenter().Text("Certificate of Community Participation")
                        .FontSize(18).SemiBold();
                    column.Item().AlignCenter().Text("Community environmental action")
                        .FontSize(11).Italic();
                    column.Item().PaddingTop(4).AlignCenter().Text("This certificate is awarded to")
                        .FontSize(13);
                    column.Item().AlignCenter().Text(volunteerName)
                        .FontSize(volunteerName.Length > 85 ? 18 : 26).Bold().FontColor(Colors.Green.Darken3);
                    column.Item().AlignCenter().Text(text =>
                    {
                        text.AlignCenter();
                        text.Span("for verified participation in the plantation event ");
                        text.Span(eventTitle).Bold();
                        text.Span($" organized by {organizationName}.");
                    });
                    column.Item().AlignCenter().Text($"Event date: {eventDateUtc.ToString("dd MMMM yyyy")}  |  Issued: {issuedAtUtc:dd MMMM yyyy}");
                    column.Item().AlignCenter().Width(90).Image(QrImage(certificateNumber));
                    column.Item().AlignCenter().Text($"Certificate number: {certificateNumber}")
                        .FontSize(11).SemiBold();
                    column.Item().AlignCenter().Text("Verified attendance and accepted photographic evidence were recorded.")
                        .FontSize(9).Italic().FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf();
    }
}
