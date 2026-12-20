using System.Net;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Awaaz.Web.Tests;

public sealed class PresentationTests
{
    [Fact]
    public async Task BrowserNotFoundPageKeepsStatusAndProvidesRecovery()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Accept.ParseAdd("text/html");
        using var response = await client.GetAsync("/this-page-is-missing");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Return home", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CoversArePrivateUntilApprovalAndWrongFileSignaturesAreRejected()
    {
        using var factory = new TestApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var covers = scope.ServiceProvider.GetRequiredService<EventCoverStore>();
        var id = Guid.NewGuid();
        var item = new PlantationEvent
        {
            Id = id, Title = "Tree planting", ApprovalStatus = PlantationEventApprovalStatus.PendingApproval,
            OrganizationProfile = new OrganizationProfile { Id = Guid.NewGuid(), UserId = Guid.NewGuid() }
        };
        db.PlantationEvents.Add(item);
        await db.SaveChangesAsync();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var admin = factory.CreateClientWithRole("Admin");
        var route = $"/PlantationEvents/Cover/{id}";
        var image = CertificatePdfService.QrImage("TEST");
        using var content = new MemoryStream(image);
        var file = new FormFile(content, 0, content.Length, "CoverImage", "cover.jpg")
        {
            Headers = new HeaderDictionary(), ContentType = "image/jpeg"
        };
        await Assert.ThrowsAsync<InvalidDataException>(() => covers.SaveAsync(id, file, default));
        var png = new FormFile(content, 0, content.Length, "CoverImage", "cover.png")
        {
            Headers = new HeaderDictionary(), ContentType = "image/png"
        };
        try
        {
            await covers.SaveAsync(id, png, default);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(route)).StatusCode);
            Assert.Equal(image, await admin.GetByteArrayAsync(route));
            item.ApprovalStatus = PlantationEventApprovalStatus.Approved;
            await db.SaveChangesAsync();
            Assert.Equal(image, await client.GetByteArrayAsync(route));
        }
        finally { await covers.DeleteAsync(id); }
    }

    [Fact]
    public void CertificatePdfIncludesValidDocumentAndEscapedVerificationLink()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        Assert.EndsWith("certificateNumber=A%26B", CertificatePdfService.VerificationLink("A&B"));
        var bytes = new CertificatePdfService().Generate("Nadia Khan", "Park planting", DateTime.UtcNow,
            "Local volunteers", "AWAAZ-2026-0123456789ABCDEF0123456789ABCDEF", DateTime.UtcNow);
        Assert.True(bytes.AsSpan().StartsWith("%PDF-"u8));
    }
}
