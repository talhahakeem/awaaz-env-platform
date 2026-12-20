using System.Security.Claims;
using System.Text.Encodings.Web;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Awaaz.Web.Tests;

public sealed class MvcHardeningIntegrationTests
{
    [Fact]
    public async Task HealthEndpointsAreAvailableAndDoNotExposeDependencyDetails()
    {
        using var factory = new TestApplicationFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var live = await client.GetAsync("/health/live");
        var ready = await client.GetAsync("/health/ready");
        var readyBody = await ready.Content.ReadAsStringAsync();

        Assert.Equal(System.Net.HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, ready.StatusCode);
        Assert.Contains("Healthy", readyBody);
        Assert.DoesNotContain("Server=", readyBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Exception", readyBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FailedSqlProbeReturnsSanitized503AndLiveStaysAvailable()
    {
        using var factory = new TestApplicationFactory();
        using var broken = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer("InvalidKey=private-marker"));
        }));
        using var client = broken.CreateClient();
        using var response = await client.GetAsync("/health/ready");
        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("{\"status\":\"Unavailable\"}", await response.Content.ReadAsStringAsync());
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
    }

    [Fact]
    public async Task SearchFindsPublicEventsAndModerationRequiresAntiforgery()
    {
        using var factory = new TestApplicationFactory();
        await SeedEventsAsync(factory.Services);
        var client = factory.CreateClient();
        Assert.Contains("Event 01", await client.GetStringAsync("/Home/Search?q=Event%2001"));
        Assert.DoesNotContain("Event 02", await client.GetStringAsync("/Home/Search?q=Event%2001"));
        var admin = factory.CreateClientWithRole("Admin");
        using var response = await admin.PostAsync("/Dashboard/ReviewOrganization", new FormUrlEncodedContent([]));
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DashboardRoutesEnforceRoleBoundaries()
    {
        using var factory = new TestApplicationFactory();
        const string organizationId = "f0000000-0000-0000-0000-000000000001";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.OrganizationProfiles.Add(new OrganizationProfile
            {
                Id = Guid.NewGuid(), UserId = Guid.Parse(organizationId), OrganizationName = "Test organization",
                Description = "Fixture", ContactEmail = "org@example.test", ContactPhone = "0000000000",
                Address = "Test address", VerificationStatus = OrganizationVerificationStatus.Approved
            });
            await db.SaveChangesAsync();
        }
        var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var volunteer = factory.CreateClientWithRole("Volunteer");
        var organization = factory.CreateClientWithRole("Organization");
        var admin = factory.CreateClientWithRole("Admin");

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/Dashboard/Admin")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden,
            (await volunteer.GetAsync("/Dashboard/Admin")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden,
            (await organization.GetAsync("/Dashboard/Admin")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden,
            (await admin.GetAsync("/Dashboard/Volunteer")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK,
            (await volunteer.GetAsync("/Dashboard/Volunteer")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK,
            (await organization.GetAsync("/Dashboard/Organization")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK,
            (await admin.GetAsync("/Dashboard/Admin")).StatusCode);
    }

    [Fact]
    public async Task PublicEventListPaginatesAndMapFiltersInvalidCoordinatesInQuery()
    {
        using var factory = new TestApplicationFactory();
        await SeedEventsAsync(factory.Services);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var firstPage = await (await client.GetAsync("/PlantationEvents?page=1&pageSize=12")).Content.ReadAsStringAsync();
        var secondPage = await (await client.GetAsync("/PlantationEvents?page=2&pageSize=12")).Content.ReadAsStringAsync();
        using var map = System.Text.Json.JsonDocument.Parse(
            await client.GetStringAsync("/Maps/Events?page=1&pageSize=500"));

        Assert.Equal(12, CountOccurrences(firstPage, "class=\"card h-100 shadow-sm\""));
        Assert.Contains("Event 13", secondPage);
        Assert.Equal(13, map.RootElement.GetArrayLength());
        Assert.All(map.RootElement.EnumerateArray(), item =>
            Assert.InRange(item.GetProperty("latitude").GetDecimal(), -90m, 90m));
    }

    [Fact]
    public async Task SensitiveCertificateVerificationIsRateLimited()
    {
        using var factory = new TestApplicationFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var responses = new List<System.Net.HttpStatusCode>();

        for (var request = 0; request < 13; request++)
        {
            responses.Add((await client.GetAsync("/Certificates/Verify?certificateNumber=unknown")).StatusCode);
        }

        Assert.Contains(System.Net.HttpStatusCode.TooManyRequests, responses);
        Assert.Equal(System.Net.HttpStatusCode.OK, responses[0]);
    }

    private static async Task SeedEventsAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var organization = new OrganizationProfile
        {
            Id = Guid.NewGuid(), UserId = Guid.NewGuid(), OrganizationName = "Test community",
            Description = "Integration fixture", ContactEmail = "fixture@example.test",
            ContactPhone = "0000000000", Address = "Test location",
            VerificationStatus = OrganizationVerificationStatus.Approved
        };
        db.OrganizationProfiles.Add(organization);
        var now = DateTime.UtcNow;
        for (var index = 1; index <= 13; index++)
        {
            db.PlantationEvents.Add(new PlantationEvent
            {
                Id = Guid.NewGuid(), OrganizationProfileId = organization.Id,
                Title = $"Event {index:00}", Description = "Integration fixture event",
                LocationDescription = "Test location", StartAtUtc = now.AddDays(index),
                EndAtUtc = now.AddDays(index).AddHours(2), Capacity = 20,
                ApprovalStatus = PlantationEventApprovalStatus.Approved,
                Latitude = 31.5m, Longitude = 74.3m
            });
        }
        db.PlantationEvents.Add(new PlantationEvent
        {
            Id = Guid.NewGuid(), OrganizationProfileId = organization.Id,
            Title = "Invalid map coordinates", Description = "Fixture invalid marker",
            LocationDescription = "Test location", StartAtUtc = now.AddDays(30),
            EndAtUtc = now.AddDays(30).AddHours(2), Capacity = 20,
            ApprovalStatus = PlantationEventApprovalStatus.Approved,
            Latitude = 91, Longitude = 74.3m
        });
        await db.SaveChangesAsync();
    }

    private static int CountOccurrences(string value, string needle)
    {
        var count = 0;
        var index = 0;
        while ((index = value.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }
        return count;
    }
}

internal sealed class TestApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string databaseName = $"AwaazTests-{Guid.NewGuid():N}";

    static TestApplicationFactory()
    {
        Environment.SetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection",
            "Server=(local);Database=AwaazTests;Trusted_Connection=True;");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=(local);Database=AwaazTests;Trusted_Connection=True;",
                ["Storage:Provider"] = "Local",
                ["Ai:GroqApiKey"] = "",
                ["GROQ_API_KEY"] = "",
                ["Ai:GeminiApiKey"] = "",
                ["GEMINI_API_KEY"] = ""
            }));
        builder.ConfigureTestServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(databaseName));
            services.AddAuthentication(options =>
            {
                options.DefaultScheme = "Test";
                options.DefaultAuthenticateScheme = "Test";
                options.DefaultChallengeScheme = "Test";
            }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
        });
    }

    public HttpClient CreateClientWithRole(string role)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Test-Role", role);
        return client;
    }
}

internal sealed class TestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Role", out var role) || string.IsNullOrWhiteSpace(role))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, Request.Headers["X-Test-User"].FirstOrDefault() ?? (role.ToString() switch
            {
                "Organization" => "f0000000-0000-0000-0000-000000000001",
                "Volunteer" => "f0000000-0000-0000-0000-000000000002",
                _ => "f0000000-0000-0000-0000-000000000003"
            })),
            new Claim(ClaimTypes.Name, "Integration test user"),
            new Claim(ClaimTypes.Role, role.ToString())
        };
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
