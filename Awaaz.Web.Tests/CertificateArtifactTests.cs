using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Awaaz.Web.Services;
using Microsoft.AspNetCore.WebUtilities;
using SkiaSharp;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Rendering.Skia;
using Xunit;
using ZXing;
using ZXing.Common;

namespace Awaaz.Web.Tests;

public sealed class CertificateArtifactTests
{
    private const string VerificationPage =
        "https://awaaz-env-platform-7f193-d0fweeh0h9hddzee.eastasia-01.azurewebsites.net/Certificates/Verify";

    [Theory]
    [InlineData("", false)]
    [InlineData("?certificateNumber=", true)]
    [InlineData("?certificateNumber=%20%20", true)]
    [InlineData("?certificateNumber=nothing-here", true)]
    public async Task MissingOrInvalidNumberNeverShowsVerifiedDetails(string query, bool attempted)
    {
        using var host = new TestApplicationFactory();
        using var client = host.CreateClient();
        var html = await client.GetStringAsync("/Certificates/Verify" + query);
        Assert.Contains("Verify a certificate", html);
        Assert.Equal(attempted, html.Contains("No valid certificate"));
        Assert.DoesNotContain("Valid certificate", html);
        Assert.DoesNotContain("Scan to verify this certificate", html);
        Assert.DoesNotContain("data-share=", html);
    }

    [Fact]
    public async Task OversizedNumberIsRejectedWithoutEchoingIt()
    {
        using var host = new TestApplicationFactory();
        using var client = host.CreateClient();
        var value = new string('A', 101);
        var html = await client.GetStringAsync("/Certificates/Verify?certificateNumber=" + value);
        Assert.Contains("No valid certificate", html);
        Assert.DoesNotContain(value, html);
    }

    [Fact]
    public void SpecialCharactersRoundTripAsOneQueryParameter()
    {
        const string number = "AAWAZ/A+B & C?=#%";
        using var image = SKBitmap.Decode(CertificatePdfService.QrImage(number));
        var link = Decode(image);
        Assert.Equal(VerificationPage + "?certificateNumber=AAWAZ%2FA%2BB%20%26%20C%3F%3D%23%25", link);
        var parameter = Assert.Single(QueryHelpers.ParseQuery(new Uri(link).Query));
        Assert.Equal("certificateNumber", parameter.Key);
        Assert.Equal(number, Assert.Single(parameter.Value));
    }

    [Fact]
    public void LongNamesStillFitOnePageWithReadableCode()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        const string number = "AWAAZ-2027-0123456789ABCDEF0123456789ABCDEF";
        var date = new DateTime(2027, 4, 1, 10, 0, 0, DateTimeKind.Utc);
        var name = string.Join(" ", Enumerable.Repeat("Nadia Khan", 18));
        var title = string.Join(" ", Enumerable.Repeat("Community planting", 10));
        var organizer = string.Join(" ", Enumerable.Repeat("Local volunteers", 11));
        var bytes = new CertificatePdfService().Generate(name, title, date, organizer, number, date.AddDays(1));
        CheckPdf(bytes, number, name, title, organizer, date, date.AddDays(1));
    }

    internal static Uri CheckWebCredential(string html, string number, string name, string title, string organizer)
    {
        var decoded = WebUtility.HtmlDecode(html);
        foreach (var field in new[] { name, title, organizer, number, "Valid certificate", ">Verified<", "data-print" })
            Assert.Contains(field, decoded);
        var encoded = Regex.Match(decoded, "src=\"data:image/png;base64,([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(encoded);
        using var image = SKBitmap.Decode(Convert.FromBase64String(encoded));
        var target = Decode(image);
        Assert.Equal(VerificationPage + "?certificateNumber=" + number, target);
        Assert.Contains($"data-share=\"{target}\"", decoded);
        return new Uri(target);
    }

    internal static void CheckPdf(byte[] bytes, string number, string name, string title, string organizer,
        DateTime eventDate, DateTime issued)
    {
        Assert.True(bytes.AsSpan().StartsWith("%PDF-"u8));
        using var pdf = PdfDocument.Open(bytes, SkiaRenderingParsingOptions.Instance);
        Assert.Equal(1, pdf.NumberOfPages);
        var page = pdf.GetPage(1);
        Assert.True(page.Width > page.Height);
        // PDF text spans may split words or omit layout spaces.
        static string Compact(string value) => Regex.Replace(value.Normalize(NormalizationForm.FormKC), @"\s+", "");
        var text = Compact(page.Text);
        foreach (var field in new[] { name, title, organizer, number, $"Event date: {eventDate:dd MMMM yyyy}", $"Issued: {issued:dd MMMM yyyy}" })
            Assert.Contains(Compact(field), text);

        // Scan the whole rendered page, not the input PNG or the raw PDF image stream.
        pdf.AddSkiaPageFactory();
        using var rendered = pdf.GetPageAsSKBitmap(1, 3, SKColors.White);
        Assert.Equal(VerificationPage + "?certificateNumber=" + number, Decode(rendered));
    }

    private static string Decode(SKBitmap bitmap)
    {
        using var pixels = bitmap.Copy(SKColorType.Bgra8888);
        var reader = new BarcodeReaderGeneric
        {
            Options = new DecodingOptions { TryHarder = true, PossibleFormats = [BarcodeFormat.QR_CODE] }
        };
        var scan = reader.Decode(pixels.Bytes, pixels.Width, pixels.Height, RGBLuminanceSource.BitmapFormat.BGRA32);
        Assert.NotNull(scan);
        return scan.Text;
    }
}
