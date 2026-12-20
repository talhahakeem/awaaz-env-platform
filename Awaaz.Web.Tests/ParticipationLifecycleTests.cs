using System.Net;
using Microsoft.AspNetCore.Builder;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Awaaz.Web.Data;
using Awaaz.Web.Models;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using System.Threading.RateLimiting;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Awaaz.Web.Tests;

public sealed class ParticipationLifecycleTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task FullHttpLifecycleIssuesCertificateWhenLastRequirementIsCompleted(bool evidenceFirst, bool failFirstIssuance)
    {
        using var host = new LifecycleHost();
        await host.InitializeAsync();
        using var anonymous = host.Client();
        using var admin = host.Client("Admin");
        using var volunteer = host.Client("Volunteer");
        // Exercise the real organization application and Identity role assignment.
        await Post(anonymous, "/Account/RegisterOrganization", "/Account/RegisterOrganization", new()
        {
            ["OrganizationName"] = "Lifecycle community", ["Description"] = "Isolated test application",
            ["ContactEmail"] = "organization@example.test", ["ContactPhone"] = "+923001234567",
            ["Address"] = "Community park", ["Password"] = "TestOnly!Pass2026", ["ConfirmPassword"] = "TestOnly!Pass2026"
        });
        var profile = await host.Read(db => db.OrganizationProfiles.SingleAsync());
        Assert.Equal(OrganizationVerificationStatus.Pending, profile.VerificationStatus);
        using var organization = host.Client("Organization", profile.UserId);
        Assert.Equal(HttpStatusCode.Redirect, (await organization.GetAsync("/OrganizationEvents/Create")).StatusCode);
        await Post(admin, "/Dashboard/Admin", "/Dashboard/ReviewOrganization", new()
        { ["id"] = profile.Id.ToString(), ["status"] = "Approved" });
        Assert.Equal(OrganizationVerificationStatus.Approved,
            (await host.Read(db => db.OrganizationProfiles.SingleAsync())).VerificationStatus);

        var form = await organization.GetStringAsync("/OrganizationEvents/Create");
        foreach (var field in new[] { "StartAtUtc", "EndAtUtc" })
        {
            var input = Regex.Match(form, $"<input[^>]*name=\"{field}\"[^>]*>").Value;
            Assert.Contains("step=\"60\"", input);
            Assert.Matches("value=\"[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}\"", input);
        }
        var start = WorkflowRules.UtcMinute(DateTime.UtcNow.AddDays(1));
        var fields = new Dictionary<string, string>
        {
            ["Title"] = "Lifecycle tree planting", ["Description"] = "Plant and protect native trees",
            ["LocationDescription"] = "Park entrance", ["Latitude"] = "31.5", ["Longitude"] = "74.3",
            ["Capacity"] = "1", ["StartAtUtc"] = start.ToString("yyyy-MM-ddTHH:mm") + ":06.769",
            ["EndAtUtc"] = start.AddHours(2).ToString("yyyy-MM-ddTHH:mm") + ":06.769"
        };
        var png = CertificatePdfService.QrImage("isolated-fixture");
        using (var invalid = await Upload(organization, "/OrganizationEvents/Create", "/OrganizationEvents/Create",
            fields, "CoverImage", "fake.png", "image/png", "not an image"u8.ToArray()))
        {
            Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
            Assert.Contains("valid JPEG", await invalid.Content.ReadAsStringAsync());
            Assert.Equal(0, await host.Read(db => db.PlantationEvents.CountAsync()));
        }
        using (var created = await Upload(organization, "/OrganizationEvents/Create", "/OrganizationEvents/Create",
            fields, "CoverImage", "cover.png", "image/png", png))
            Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var item = await host.Read(db => db.PlantationEvents.SingleAsync());
        Assert.Equal(start, item.StartAtUtc);
        Assert.Equal(0, item.EndAtUtc.Ticks % TimeSpan.TicksPerMinute);
        await Post(admin, $"/AdminEvents/Details/{item.Id}", $"/AdminEvents/Reject/{item.Id}",
            new() { ["Id"] = item.Id.ToString(), ["ApprovalRemarks"] = "Please confirm the schedule" });
        // Existing events may contain fractions from older versions; Edit must hide them too.
        await host.Write(async db =>
        {
            var stored = await db.PlantationEvents.SingleAsync();
            stored.StartAtUtc = stored.StartAtUtc.AddSeconds(6).AddMilliseconds(769);
            await db.SaveChangesAsync();
        });
        var editHtml = await organization.GetStringAsync($"/OrganizationEvents/Edit/{item.Id}");
        Assert.Matches("name=\"StartAtUtc\"[^>]*value=\"[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}\"", editHtml);
        fields["Id"] = item.Id.ToString();
        await Post(organization, $"/OrganizationEvents/Edit/{item.Id}", $"/OrganizationEvents/Edit/{item.Id}", fields);
        Assert.Equal(start, (await host.Read(db => db.PlantationEvents.SingleAsync())).StartAtUtc);
        await Post(admin, $"/AdminEvents/Details/{item.Id}", $"/AdminEvents/Approve/{item.Id}", new());
        Assert.Contains(item.Title, await anonymous.GetStringAsync("/PlantationEvents"));
        Assert.Contains(item.Title, await anonymous.GetStringAsync("/Maps/Events"));
        Assert.Equal(png, await anonymous.GetByteArrayAsync($"/PlantationEvents/Cover/{item.Id}"));
        await Post(volunteer, $"/PlantationEvents/Details/{item.Id}", $"/PlantationEvents/Register/{item.Id}", new());
        await Post(volunteer, $"/PlantationEvents/Details/{item.Id}", $"/PlantationEvents/Register/{item.Id}", new());
        Assert.Equal(1, await host.Read(db => db.PlantationRegistrations.CountAsync()));
        var extraId = Guid.NewGuid();
        await host.Write(async db =>
        {
            db.Users.Add(new ApplicationUser { Id = extraId, FullName = "Second volunteer", UserName = "second@example.test" });
            await db.SaveChangesAsync();
        });
        using var secondVolunteer = host.Client("Volunteer", extraId);
        await Post(secondVolunteer, $"/PlantationEvents/Details/{item.Id}", $"/PlantationEvents/Register/{item.Id}", new());
        Assert.Contains("volunteer capacity", await secondVolunteer.GetStringAsync($"/PlantationEvents/Details/{item.Id}"));
        Assert.Equal(1, await host.Read(db => db.PlantationRegistrations.CountAsync()));
        var registration = await host.Read(db => db.PlantationRegistrations.SingleAsync());
        Assert.Contains("Pending within-area GPS check-in", await volunteer.GetStringAsync("/PlantationEvents/MyRegistrations"));
        var checkIn = $"/Attendance/CheckIn?registrationId={registration.Id}";
        // At this latitude, 0.000899 degrees north is 99.96 m and 0.000900 is 100.08 m.
        var location = new Dictionary<string, string> { ["Latitude"] = "31.500899", ["Longitude"] = "74.3" };
        host.Clock.Now = start.AddTicks(-1);
        await Post(volunteer, checkIn, checkIn, location);
        Assert.Contains("only during the approved event", await volunteer.GetStringAsync(checkIn));
        Assert.Equal(0, await host.Read(db => db.AttendanceCheckIns.CountAsync()));
        host.Clock.Now = start.AddHours(2).AddTicks(1);
        await Post(volunteer, checkIn, checkIn, location);
        Assert.Equal(0, await host.Read(db => db.AttendanceCheckIns.CountAsync()));
        Assert.Contains("only during the approved event", await volunteer.GetStringAsync(checkIn));
        host.Clock.Now = start;
        using (var outside = await PostResponse(volunteer, checkIn, checkIn,
            new() { ["Latitude"] = "31.500900", ["Longitude"] = "74.3" }))
        {
            Assert.Equal(HttpStatusCode.OK, outside.StatusCode);
            Assert.Contains("outside the event area", await outside.Content.ReadAsStringAsync());
            Assert.Equal(0, await host.Read(db => db.AttendanceCheckIns.CountAsync()));
        }
        foreach (var bad in new[] { "31.6", "91", "not-a-number", "" })
        {
            using var response = await PostResponse(volunteer, checkIn, checkIn,
                new() { ["Latitude"] = bad, ["Longitude"] = "74.3" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(0, await host.Read(db => db.AttendanceCheckIns.CountAsync()));
        }
        if (!evidenceFirst)
        {
            await Post(volunteer, checkIn, checkIn, location);
            Assert.Equal(0, await host.Read(db => db.Certificates.CountAsync()));
        }
        var upload = $"/Evidence/Upload?registrationId={registration.Id}";
        using (var bad = await Upload(volunteer, upload, upload, new(), "Photo", "evidence.txt", "text/plain", png))
            Assert.Equal(HttpStatusCode.OK, bad.StatusCode);
        Assert.Equal(0, await host.Read(db => db.EvidenceSubmissions.CountAsync()));
        using (var response = await Upload(volunteer, upload, upload, new(), "Photo", "evidence.png", "image/png", png))
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var evidence = await host.Read(db => db.EvidenceSubmissions.SingleAsync());
        Assert.Equal(EvidenceStatus.Pending, evidence.EvidenceStatus);
        Assert.Equal(0, await host.Read(db => db.Certificates.CountAsync()));
        Assert.Equal(png, await volunteer.GetByteArrayAsync($"/Evidence/Download/{evidence.Id}"));
        Assert.Equal(HttpStatusCode.Forbidden, (await volunteer.GetAsync($"/Evidence/Review/{evidence.Id}")).StatusCode);
        host.Failure.FailNextCertificate = failFirstIssuance;
        await Post(organization, $"/Evidence/Review/{evidence.Id}", $"/Evidence/Review/{evidence.Id}", new() { ["Status"] = "Accepted" });
        Assert.Equal(EvidenceStatus.Accepted, (await host.Read(db => db.EvidenceSubmissions.SingleAsync())).EvidenceStatus);
        if (evidenceFirst)
        {
            Assert.Equal(0, await host.Read(db => db.Certificates.CountAsync()));
            Assert.Contains("Pending within-area GPS", await volunteer.GetStringAsync($"/Evidence/History?registrationId={registration.Id}"));
            // Simulate a legacy unsuccessful record, which must be recoverable during the event.
            await host.Write(async db =>
            {
                db.AttendanceCheckIns.Add(new AttendanceCheckIn { Id = Guid.NewGuid(), PlantationRegistrationId = registration.Id,
                    GpsResult = GpsResult.Unavailable, CheckedInAtUtc = start });
                await db.SaveChangesAsync();
            });
            Assert.Contains("check-in-form", await volunteer.GetStringAsync(checkIn));
            host.Clock.Now = start.AddHours(2); // Inclusive UTC end boundary.
            await Post(volunteer, checkIn, checkIn, location);
        }
        var attendance = await host.Read(db => db.AttendanceCheckIns.SingleAsync());
        Assert.Equal(GpsResult.WithinExpectedArea, attendance.GpsResult);
        Assert.Equal(registration.Id, attendance.PlantationRegistrationId);
        Assert.Equal(host.Clock.Now, attendance.CheckedInAtUtc);
        Assert.InRange(attendance.DistanceFromEventMeters!.Value, 99.95m, 100m);
        if (failFirstIssuance)
        {
            Assert.Equal(0, await host.Read(db => db.Certificates.CountAsync()));
            Assert.Equal(0, host.PdfCount);
            Assert.Contains("Certificate ready", await volunteer.GetStringAsync($"/Evidence/History?registrationId={registration.Id}"));
            // Visiting the list reconciles previously eligible/unissued participation.
            Assert.Equal(HttpStatusCode.OK, (await volunteer.GetAsync("/Certificates")).StatusCode);
        }
        Assert.Equal(1, host.PdfCount);
        Assert.Equal(1, await host.Read(db => db.Certificates.CountAsync()));
        var certificate = await host.Read(db => db.Certificates.SingleAsync());
        Assert.Equal(registration.Id, certificate.PlantationRegistrationId);
        Assert.Equal(item.Id, registration.PlantationEventId);
        Assert.Equal(Guid.Parse("f0000000-0000-0000-0000-000000000002"), registration.VolunteerUserId);
        Assert.Equal(host.Clock.Now, certificate.IssuedAtUtc);
        Assert.Matches($"^AWAAZ-{certificate.IssuedAtUtc:yyyy}-[A-F0-9]{{32}}$", certificate.CertificateNumber);
        Assert.Contains(certificate.CertificateNumber, await volunteer.GetStringAsync("/Certificates"));
        Assert.Contains("View Certificate", await volunteer.GetStringAsync("/PlantationEvents/MyRegistrations"));
        Assert.Contains("View Certificate", await volunteer.GetStringAsync($"/Evidence/History?registrationId={registration.Id}"));
        using var otherVolunteer = host.Client("Volunteer", Guid.NewGuid());
        using var otherOrganization = host.Client("Organization", Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await otherVolunteer.GetAsync($"/Certificates/Details/{certificate.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherVolunteer.GetAsync($"/Certificates/Download/{certificate.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherVolunteer.GetAsync(checkIn)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherOrganization.GetAsync($"/Evidence/Review/{evidence.Id}")).StatusCode);
        var details = await volunteer.GetStringAsync($"/Certificates/Details/{certificate.Id}");
        var number = certificate.CertificateNumber;
        var qr = CertificateArtifactTests.CheckWebCredential(details, number, "Test Volunteer", item.Title, profile.OrganizationName);
        // Resolve the decoded path against the in-memory HTTP server only.
        var verified = await anonymous.GetStringAsync(qr.PathAndQuery);
        Assert.Equal(qr, CertificateArtifactTests.CheckWebCredential(verified, number, "Test Volunteer", item.Title, profile.OrganizationName));
        Assert.Contains("Valid certificate", await anonymous.GetStringAsync($"/Certificates/Verify?certificateNumber=%20{number.ToLowerInvariant()}%20"));
        var tampered = number[..^1] + (number[^1] == '0' ? "1" : "0");
        foreach (var value in new[] { "invalid", tampered, number + "&certificateNumber=" + tampered })
        {
            var rejected = await anonymous.GetStringAsync("/Certificates/Verify?certificateNumber=" + value);
            Assert.Contains("No valid certificate", rejected);
            Assert.DoesNotContain("Valid certificate", rejected);
            Assert.DoesNotContain("Test Volunteer", rejected);
            Assert.DoesNotContain("data-share=", rejected);
        }
        using var download = await volunteer.GetAsync($"/Certificates/Download/{certificate.Id}");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal(number + ".pdf", download.Content.Headers.ContentDisposition?.FileNameStar);
        var pdf = await download.Content.ReadAsByteArrayAsync();
        CertificateArtifactTests.CheckPdf(pdf, number, "Test Volunteer", item.Title, profile.OrganizationName, start, certificate.IssuedAtUtc);
        // Repeated review/generation/check-in must not create duplicate artifacts or audit entries.
        await Post(organization, $"/Evidence/Review/{evidence.Id}", $"/Evidence/Review/{evidence.Id}", new() { ["Status"] = "Accepted" });
        await Post(volunteer, "/PlantationEvents/MyRegistrations", $"/Certificates/Generate?registrationId={registration.Id}", new());
        await Post(volunteer, checkIn, checkIn, new() { ["Latitude"] = "31.5", ["Longitude"] = "74.3" });
        Assert.Contains("already has a check-in", await volunteer.GetStringAsync(checkIn));
        var unchanged = await host.Read(db => db.AttendanceCheckIns.SingleAsync());
        Assert.Equal(attendance.Id, unchanged.Id);
        Assert.Equal(attendance.Latitude, unchanged.Latitude);
        Assert.Equal(number, await host.Read(db => db.Certificates.Select(x => x.CertificateNumber).SingleAsync()));
        Assert.Equal(1, host.PdfCount);
        Assert.Equal(1, await host.Read(db => db.Certificates.CountAsync()));
        Assert.Equal(1, await host.Read(db => db.AttendanceCheckIns.CountAsync()));
        Assert.Equal(1, await host.Read(db => db.AuditLogs.CountAsync(x => x.Action == "CertificateIssued")));
    }

    [Fact]
    public async Task SeparateVolunteersAndEventsGetDistinctVerifiableCertificates()
    {
        using var host = new LifecycleHost();
        await host.InitializeAsync();
        var now = host.Clock.Now;
        var organizer = new ApplicationUser { Id = Guid.NewGuid(), UserName = "organizer@example.test", FullName = "Organizer" };
        var profile = new OrganizationProfile
        {
            Id = Guid.NewGuid(), UserId = organizer.Id, OrganizationName = "Community gardens",
            VerificationStatus = OrganizationVerificationStatus.Approved
        };
        var volunteers = new[] { "Amal Khan", "Sara Ali" }.Select(name => new ApplicationUser
            { Id = Guid.NewGuid(), FullName = name, UserName = name.Replace(" ", "") + "@example.test" }).ToArray();
        var registrations = volunteers.Select((volunteer, index) => new PlantationRegistration
        {
            Id = Guid.NewGuid(), VolunteerUserId = volunteer.Id,
            PlantationEvent = new PlantationEvent
            {
                Id = Guid.NewGuid(), OrganizationProfile = profile, Title = $"Planting day {index + 1}",
                Latitude = 31.5m, Longitude = 74.3m, Capacity = 10, ApprovalStatus = PlantationEventApprovalStatus.Approved,
                StartAtUtc = now.AddMinutes(-30), EndAtUtc = now.AddMinutes(30)
            },
            EvidenceSubmissions = [new EvidenceSubmission
            {
                Id = Guid.NewGuid(), SubmittedByUserId = volunteer.Id, EvidenceStatus = EvidenceStatus.Accepted,
                StorageKey = $"test-{index}.png", ContentType = "image/png", OriginalFileName = "proof.png", FileSizeBytes = 100
            }]
        }).ToArray();
        await host.Write(async db =>
        {
            db.Users.Add(organizer);
            db.Users.AddRange(volunteers);
            db.PlantationRegistrations.AddRange(registrations);
            await db.SaveChangesAsync();
        });

        foreach (var registration in registrations)
        {
            using var volunteer = host.Client("Volunteer", registration.VolunteerUserId);
            var checkIn = $"/Attendance/CheckIn?registrationId={registration.Id}";
            await Post(volunteer, checkIn, checkIn, new() { ["Latitude"] = "31.5", ["Longitude"] = "74.3" });
        }
        var certificates = await host.Read(db => db.Certificates.ToDictionaryAsync(c => c.PlantationRegistrationId));
        Assert.Equal(2, certificates.Count);
        Assert.Equal(2, certificates.Values.Select(c => c.CertificateNumber).Distinct().Count());
        Assert.Equal(2, certificates.Values.Select(c => c.StorageKey).Distinct().Count());
        Assert.Equal(2, host.PdfCount);
        using var visitor = host.Client();
        for (var i = 0; i < volunteers.Length; i++)
        {
            var certificate = certificates[registrations[i].Id];
            var page = await visitor.GetStringAsync("/Certificates/Verify?certificateNumber=" + certificate.CertificateNumber);
            CertificateArtifactTests.CheckWebCredential(page, certificate.CertificateNumber, volunteers[i].FullName,
                registrations[i].PlantationEvent.Title, profile.OrganizationName);
            Assert.DoesNotContain(volunteers[1 - i].FullName, page);
            Assert.DoesNotContain(registrations[1 - i].PlantationEvent.Title, page);
        }
    }

    [Fact]
    public void DatesNormalizeBeforeValidationAndGpsDistanceHandlesBoundaries()
    {
        var value = new DateTime(2027, 1, 1, 12, 30, 59, 769, DateTimeKind.Unspecified);
        var model = new PlantationEventInputViewModel { StartAtUtc = value, EndAtUtc = value.AddHours(2) };
        Assert.Equal(DateTimeKind.Utc, model.StartAtUtc.Kind);
        Assert.Equal(0, model.StartAtUtc.Ticks % TimeSpan.TicksPerMinute);
        Assert.Equal(0, WorkflowRules.CalculateDistanceMeters(31.5, 74.3, 31.5, 74.3));
        Assert.InRange(WorkflowRules.CalculateDistanceMeters(0, 0, 0, 0.000899), 99, 100);
        Assert.InRange(WorkflowRules.CalculateDistanceMeters(0, 0, 0, 0.000900), 100, 101);
        Assert.True(double.IsFinite(WorkflowRules.CalculateDistanceMeters(90, 180, -90, -180)));
    }

    private static async Task<string> Token(HttpClient client, string page)
    {
        var html = await client.GetStringAsync(page);
        return WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    }
    private static async Task<HttpResponseMessage> PostResponse(HttpClient client, string page, string action, Dictionary<string, string> values)
    {
        var fields = new Dictionary<string, string>(values) { ["__RequestVerificationToken"] = await Token(client, page) };
        return await client.PostAsync(action, new FormUrlEncodedContent(fields));
    }
    private static async Task Post(HttpClient client, string page, string action, Dictionary<string, string> values)
    {
        using var response = await PostResponse(client, page, action, values);
        Assert.True(response.StatusCode == HttpStatusCode.Redirect, $"{action}: {response.StatusCode}\n{await response.Content.ReadAsStringAsync()}");
    }
    private static async Task<HttpResponseMessage> Upload(HttpClient client, string page, string action,
        Dictionary<string, string> fields, string field, string file, string type, byte[] bytes)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(await Token(client, page)), "__RequestVerificationToken");
        foreach (var entry in fields) content.Add(new StringContent(entry.Value), entry.Key);
        var image = new ByteArrayContent(bytes);
        image.Headers.ContentType = new MediaTypeHeaderValue(type);
        content.Add(image, field, file);
        return await client.PostAsync(action, content);
    }

    // SQLite stores decimal as TEXT by default, which would compare coordinates lexically.
    // Adapt only the test provider; production precision, constraints and migrations stay intact.
    private sealed class SqliteTestDbContext(DbContextOptions<ApplicationDbContext> options) : ApplicationDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            foreach (var entity in builder.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties())
                if ((Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(decimal))
                    property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<decimal, double>(v => (double)v, v => (decimal)v));
        }
    }

    private sealed class CertificateFailure : SaveChangesInterceptor
    {
        public bool FailNextCertificate { get; set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (FailNextCertificate && eventData.Context!.ChangeTracker.Entries<Certificate>().Any(e => e.State == EntityState.Added))
            {
                FailNextCertificate = false;
                throw new DbUpdateException("Simulated isolated certificate persistence failure");
            }
            return ValueTask.FromResult(result);
        }
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTime Now { get; set; } = DateTime.UtcNow;
        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(Now, DateTimeKind.Utc));
    }
    private sealed class LifecycleHost : IDisposable
    {
        private readonly TestApplicationFactory parent = new();
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private readonly string storageRoot = Path.Combine(Path.GetTempPath(), "awaaz-lifecycle-" + Guid.NewGuid().ToString("N"));
        private readonly WebApplicationFactory<Program> factory;
        public TestClock Clock { get; } = new();
        public CertificateFailure Failure { get; } = new();
        public int PdfCount => Directory.Exists(storageRoot) ? Directory.GetFiles(storageRoot, "*.pdf").Length : 0;
        public LifecycleHost()
        {
            connection.Open();
            connection.CreateFunction<string?, int>("LEN", value => value?.TrimEnd().Length ?? 0);
            factory = parent.WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
                { ["EvidenceStorage:RootPath"] = storageRoot }));
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                    services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                    services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection).AddInterceptors(Failure));
                    services.RemoveAll<ApplicationDbContext>();
                    services.AddScoped<ApplicationDbContext>(sp => new SqliteTestDbContext(
                        sp.GetRequiredService<DbContextOptions<ApplicationDbContext>>()));
                    // Rate limiting is covered separately; this sequential scenario deliberately
                    // sends more than one minute's allowance without waiting in real time.
                    services.RemoveAll<IConfigureOptions<RateLimiterOptions>>();
                    services.AddRateLimiter(options => options.AddPolicy("Sensitive",
                        _ => RateLimitPartition.GetNoLimiter("lifecycle")));
                    services.RemoveAll<TimeProvider>();
                    services.AddSingleton<TimeProvider>(Clock);
                });
            });
        }
        public async Task InitializeAsync()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            foreach (var role in new[] { "Admin", "Organization", "Volunteer" })
                Assert.True((await roles.CreateAsync(new IdentityRole<Guid>(role))).Succeeded);
            db.Users.AddRange(new ApplicationUser { Id = Guid.Parse("f0000000-0000-0000-0000-000000000002"), FullName = "Test Volunteer", UserName = "volunteer@example.test" },
                new ApplicationUser { Id = Guid.Parse("f0000000-0000-0000-0000-000000000003"), FullName = "Test Admin", UserName = "admin@example.test" });
            await db.SaveChangesAsync();
        }
        public HttpClient Client(string? role = null, Guid? id = null)
        {
            var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            if (role is not null) client.DefaultRequestHeaders.Add("X-Test-Role", role);
            if (id.HasValue) client.DefaultRequestHeaders.Add("X-Test-User", id.ToString());
            return client;
        }
        public async Task<T> Read<T>(Func<ApplicationDbContext, Task<T>> read)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        }
        public async Task Write(Func<ApplicationDbContext, Task> write)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            await write(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        }
        public void Dispose()
        {
            factory.Dispose(); parent.Dispose(); connection.Dispose();
            if (Directory.Exists(storageRoot)) Directory.Delete(storageRoot, recursive: true);
        }
    }
}
