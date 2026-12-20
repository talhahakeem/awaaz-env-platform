using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Services.Ai;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Awaaz.Web.Tests;

public sealed class AiIntegrationTests
{
    private const string Volunteer = "Volunteer";
    private const string Organization = "Organization";
    private const string Admin = "Admin";

    [Fact]
    public async Task ChatUsesOnlyPublicUpcomingEventsAndActiveCampaignsWithoutAKey()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = DateTime.UtcNow;
        var org = new OrganizationProfile { Id = Guid.NewGuid(), OrganizationName = "Test" };
        void AddEvent(string title, int days, PlantationEventApprovalStatus status) =>
            db.PlantationEvents.Add(new PlantationEvent { Id = Guid.NewGuid(), Title = title, ApprovalStatus = status,
                OrganizationProfile = org, LocationDescription = "Public garden", StartAtUtc = now.AddDays(days),
                EndAtUtc = now.AddDays(days).AddHours(1), Capacity = 5 });
        AddEvent("Tree walk", 1, PlantationEventApprovalStatus.Approved);
        AddEvent("Hidden pending", 2, PlantationEventApprovalStatus.PendingApproval);
        AddEvent("Hidden past", -1, PlantationEventApprovalStatus.Approved);
        void AddCampaign(string title, AwarenessCampaignStatus status, int start, int end) =>
            db.AwarenessCampaigns.Add(new AwarenessCampaign { Id = Guid.NewGuid(), Title = title,
                Status = status, Content = "Protect trees", StartsAtUtc = now.AddDays(start), EndsAtUtc = now.AddDays(end) });
        AddCampaign("River care", AwarenessCampaignStatus.Published, -1, 1);
        AddCampaign("Hidden draft", AwarenessCampaignStatus.Draft, -1, 1);
        AddCampaign("Hidden future", AwarenessCampaignStatus.Published, 2, 3);
        AddCampaign("Hidden ended", AwarenessCampaignStatus.Published, -3, -2);
        await db.SaveChangesAsync();

        using var client = factory.CreateClient();
        var html = await TokenAsync(client, "/");
        Assert.Contains("id=\"eco-dialog\"", html);
        var planting = await Query<ChatReply>(client, "Chat", new { message = "Upcoming plantation events" });
        Assert.False(planting.FromAi);
        Assert.Contains("Tree walk", planting.Answer);
        Assert.Contains("Public garden", planting.Answer);
        Assert.DoesNotContain("Hidden", planting.Answer);
        Assert.Contains(planting.Links, link => link.Url.StartsWith("/PlantationEvents/Details/", StringComparison.Ordinal));
        var campaigns = await Query<ChatReply>(client, "Chat", new { message = "Show campaigns" });
        Assert.Contains("River care", campaigns.Answer);
        Assert.DoesNotContain("Hidden", campaigns.Answer);
        var guidance = await Query<ChatReply>(client, "Chat", new { message = "How do certificates work?" });
        Assert.Contains("100 metres", guidance.Answer);
        Assert.Contains("evidence", guidance.Answer);
        var reports = await Query<ChatReply>(client, "Chat", new { message = "How do I file a complaint?" });
        Assert.Contains(reports.Links, link => link.Url == "/NoiseReports/Create");
        Assert.Contains(reports.Links, link => link.Url == "/PlantationIssues/Create");
        var join = await Query<ChatReply>(client, "Chat", new { message = "How do I join a drive?" });
        Assert.Contains("Register for event", join.Answer);
    }

    [Fact]
    public async Task TriageChecksOnlyRecentMatchesInTheSameAreaAndCategory()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        const string description = "Illegal cutting of mature trees beside entrance";
        var title = "Illegal tree cutting";
        void AddReport(string category, int days, decimal latitude)
        {
            var issue = new PlantationIssue { Id = Guid.NewGuid(), Description = description, Title = category,
                Latitude = latitude, Longitude = 74.3m, LocationDescription = "Green park", CreatedAtUtc = DateTime.UtcNow.AddDays(days) };
            db.PlantationIssues.Add(issue);
            db.Complaints.Add(new Complaint { Id = Guid.NewGuid(), PlantationIssue = issue,
                SourceType = ComplaintSourceType.PlantationIssue, ComplaintReference = "PRIVATE-REFERENCE" });
        }
        AddReport(title, -32, 31.5m);
        AddReport(title, -2, 31.6m);
        AddReport("Damaged plantation sites", -2, 31.5m);
        await db.SaveChangesAsync();

        using var client = factory.CreateClientWithRole(Volunteer);
        Assert.Contains("data-helper=\"plantation\"", await TokenAsync(client, "/PlantationIssues/Create"));
        var request = new { kind = "plantation", description = description + " today", location = "Green park",
            latitude = 31.5m, longitude = 74.3m };
        var result = await Query<TriageResult>(client, "Triage", request);
        Assert.Equal(title, result.Category);
        Assert.Equal("High", result.Priority);
        Assert.False(result.FromAi);
        Assert.False(result.Duplicate);
        AddReport(title, -1, 31.501m);
        await db.SaveChangesAsync();
        var response = await client.PostAsJsonAsync("/Ai/Triage", request);
        Assert.DoesNotContain("PRIVATE-REFERENCE", await response.Content.ReadAsStringAsync());
        Assert.True((await response.Content.ReadFromJsonAsync<TriageResult>())!.Duplicate);
        var landmark = await Query<TriageResult>(client, "Triage", new { kind = "plantation", description, location = " green PARK " });
        Assert.True(landmark.Duplicate);
        Assert.False(ComplaintTriage.Similar("tree cutting near school", "tree needs watering"));
        Assert.True(ComplaintTriage.Similar("Fallen tree!", "fallen tree"));
    }

    [Fact]
    public async Task NoiseTriageUsesActiveCategoriesAndKeepsNearbyReportsPrivate()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var category = new NoiseCategory { Id = Guid.NewGuid(), Name = "Construction" };
        db.NoiseCategories.AddRange(category, new NoiseCategory { Id = Guid.NewGuid(), Name = "Drilling", IsActive = false },
            new NoiseCategory { Id = Guid.NewGuid(), Name = "Vehicle Honking" });
        var report = new NoiseReport { Id = Guid.NewGuid(), Description = "Drilling every night near gate",
            NoiseCategory = category, LocationDescription = "West gate" };
        db.Complaints.Add(new Complaint { Id = Guid.NewGuid(), NoiseReport = report });
        await db.SaveChangesAsync();
        using var client = factory.CreateClientWithRole(Volunteer);
        Assert.Contains("data-helper=\"noise\"", await TokenAsync(client, "/NoiseReports/Create"));
        var result = await Query<TriageResult>(client, "Triage",
            new { kind = "noise", description = "Drilling every night near gate", location = "West gate" });
        Assert.Equal("Construction", result.Category);
        Assert.Equal("Medium", result.Priority);
        Assert.True(result.Duplicate);
        var traffic = await Query<TriageResult>(client, "Triage", new { kind = "noise", description = "Cars honking outside" });
        Assert.Equal("Vehicle Honking", traffic.Category);
        Assert.Equal("Low", traffic.Priority);
        Assert.Null(traffic.Duplicate);
    }

    [Fact]
    public async Task DraftEndpointsRespectOwnershipRolesAndNeverPublish()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        using var org = factory.CreateClientWithRole(Organization);
        using var admin = factory.CreateClientWithRole(Admin);
        using var volunteer = factory.CreateClientWithRole(Volunteer);
        var data = new { title = "Grow together", location = "Public park", date = "2030-05-01T09:30" };
        await TokenAsync(org, "/");
        await TokenAsync(volunteer, "/");
        Assert.Equal(HttpStatusCode.Forbidden, (await org.PostAsJsonAsync("/Ai/EventDraft", data)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await org.PostAsJsonAsync("/Ai/CampaignDraft", data)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await volunteer.PostAsJsonAsync("/Ai/EventDraft", data)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync("/Ai/Triage", data)).StatusCode);
        db.OrganizationProfiles.Add(new OrganizationProfile { Id = Guid.NewGuid(),
            UserId = Guid.Parse("f0000000-0000-0000-0000-000000000001"), VerificationStatus = OrganizationVerificationStatus.Approved });
        await db.SaveChangesAsync();
        Assert.Contains("data-helper=\"event\"", await TokenAsync(org, "/OrganizationEvents/Create"));
        var draft = await Query<ContentDraft>(org, "EventDraft", data);
        Assert.False(draft.FromAi);
        Assert.Contains("Public park", draft.Description);
        Assert.Contains("09:30 UTC", draft.Description);
        Assert.InRange(draft.Highlights.Length, 2, 3);
        Assert.Contains("data-helper=\"campaign\"", await TokenAsync(admin, "/AdminAwareness/Create"));
        var campaign = await Query<ContentDraft>(admin, "CampaignDraft", new { title = "Clear air", language = 1 });
        Assert.Contains("مہم", campaign.Description);
        Assert.Empty(db.PlantationEvents);
        Assert.Empty(db.AwarenessCampaigns);
    }

    [Fact]
    public async Task InvalidAndOversizedRequestsAreRejectedWithoutEchoingInput()
    {
        using var factory = new TestApplicationFactory();
        using var anonymous = factory.CreateClient();
        using var admin = factory.CreateClientWithRole(Admin);
        using var volunteer = factory.CreateClientWithRole(Volunteer);
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("/Ai/Chat", new { message = "test" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/Ai/CampaignDraft", new { title = "test" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/Ai/Triage", new { })).StatusCode);
        await TokenAsync(anonymous, "/");
        await TokenAsync(volunteer, "/");
        await TokenAsync(admin, "/");
        var marker = "private-marker" + new string('a', 601);
        using var response = await anonymous.PostAsJsonAsync("/Ai/Chat", new { message = marker });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("private-marker", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("/Ai/Chat", new { message = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await volunteer.PostAsJsonAsync("/Ai/Triage",
            new { kind = "noise", description = new string('b', 4001) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await volunteer.PostAsJsonAsync("/Ai/Triage",
            new { kind = "other", description = "testing" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await volunteer.PostAsJsonAsync("/Ai/Triage",
            new { kind = "noise", description = "testing", latitude = 100, longitude = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/Ai/CampaignDraft",
            new { title = new string('c', 201) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/Ai/CampaignDraft",
            new { title = "Example", language = 123 })).StatusCode);
    }

    [Fact]
    public async Task QuotaIsSharedByAnonymousIpAndSeparateForSignedInUsers()
    {
        using var factory = new TestApplicationFactory();
        using var anonymous = factory.CreateClient();
        using var other = factory.CreateClient();
        using var user = factory.CreateClientWithRole(Volunteer);
        await TokenAsync(anonymous, "/");
        await TokenAsync(other, "/");
        await TokenAsync(user, "/");
        var data = new { message = "How can I register?" };
        for (int i = 0; i < 8; i++)
        {
            using var response = await anonymous.PostAsJsonAsync("/Ai/Chat", data);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        using var limited = await other.PostAsJsonAsync("/Ai/Chat", data);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Contains("wait", await limited.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await user.PostAsJsonAsync("/Ai/Chat", data)).StatusCode);
    }

    private static async Task<string> TokenAsync(HttpClient client, string path)
    {
        var html = await client.GetStringAsync(path);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        client.DefaultRequestHeaders.Remove("RequestVerificationToken");
        client.DefaultRequestHeaders.Add("RequestVerificationToken", WebUtility.HtmlDecode(token));
        return html;
    }

    private static async Task<T> Query<T>(HttpClient client, string action, object data) where T : class
    {
        using var response = await client.PostAsJsonAsync("/Ai/" + action, data);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>());
    }
}
