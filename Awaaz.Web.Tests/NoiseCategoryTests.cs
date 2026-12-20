using System.Net;
using System.Text.RegularExpressions;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Awaaz.Web.Tests;

public sealed class NoiseCategoryTests
{
    [Fact]
    public async Task RepeatedInitializationPreservesIdsAndCustomCategoriesAndReactivatesDefaults()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        connection.CreateFunction<string?, int>("LEN", value => value?.TrimEnd().Length ?? 0);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var id = Guid.NewGuid();
        db.NoiseCategories.AddRange(
            new NoiseCategory { Id = id, Name = "construction", Description = "Existing", IsActive = false },
            new NoiseCategory { Name = "Industrial", IsActive = false });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var initializer = new NoiseCategoryInitializer(options);
        await initializer.EnsureAsync();
        var ids = await db.NoiseCategories.OrderBy(c => c.Id).Select(c => c.Id).ToListAsync();
        await initializer.EnsureAsync();
        var rows = await db.NoiseCategories.OrderBy(c => c.Id).ToListAsync();
        Assert.Equal(ids, rows.Select(c => c.Id));
        Assert.Equal(6, rows.Count);
        Assert.Equal(5, rows.Count(c => c.IsActive));
        Assert.Contains(rows, c => c.Id == id && c.IsActive && c.Description == "Existing");
        Assert.Contains(rows, c => c.Name == "Industrial" && !c.IsActive);
    }

    [Fact]
    public async Task EmptyDatabaseGetsSelectableDefaultsAndVolunteerCanSubmitANoiseComplaint()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await scope.ServiceProvider.GetRequiredService<NoiseCategoryInitializer>().EnsureAsync();
        var categories = await db.NoiseCategories.Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync();
        Assert.Equal(["Construction", "Generator", "Loudspeaker", "Other", "Vehicle Honking"], categories.Select(c => c.Name));
        using var client = factory.CreateClientWithRole("Volunteer");
        var form = await client.GetStringAsync("/NoiseReports/Create");
        foreach (var category in categories) Assert.Contains(category.Id.ToString(), form);
        var csrf = Regex.Match(form, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        using var response = await client.PostAsync("/NoiseReports/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(csrf),
            ["NoiseCategoryId"] = categories[0].Id.ToString(),
            ["Description"] = "Drilling every night",
            ["LocationDescription"] = "Example park",
            ["Latitude"] = "31.5",
            ["Longitude"] = "74.3"
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var report = await db.NoiseReports.SingleAsync();
        Assert.Equal(categories[0].Id, report.NoiseCategoryId);
        Assert.Equal(report.Id, (await db.Complaints.SingleAsync()).NoiseReportId);
        Assert.Single(await db.ComplaintHistories.ToListAsync());
    }
}
