using System.Diagnostics;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Awaaz.Web.Models;

namespace Awaaz.Web.Controllers;

public sealed class HomeController(ApplicationDbContext dbContext) : Controller
{
    public async Task<IActionResult> Index()
    {
        var now = DateTime.UtcNow;
        var model = new HomeViewModel
        {
            Statistics = new HomeStatistics
            {
                CommunityMembers = await dbContext.Users.AsNoTracking().CountAsync(),
                ApprovedEvents = await dbContext.PlantationEvents.AsNoTracking()
                    .CountAsync(x => x.ApprovalStatus == PlantationEventApprovalStatus.Approved),
                ReportsReceived = await dbContext.Complaints.AsNoTracking().CountAsync(),
                PublishedCampaigns = await dbContext.AwarenessCampaigns.AsNoTracking()
                    .CountAsync(x => x.Status == AwarenessCampaignStatus.Published)
            },
            UpcomingEvents = await dbContext.PlantationEvents
                .AsNoTracking()
                .Where(x => x.ApprovalStatus == PlantationEventApprovalStatus.Approved &&
                            x.EndAtUtc >= now)
                .OrderBy(x => x.StartAtUtc)
                .Take(3)
                .Select(x => new HomeEventViewModel
                {
                    Id = x.Id,
                    Title = x.Title,
                    OrganizationName = x.OrganizationProfile.OrganizationName,
                    StartAtUtc = x.StartAtUtc,
                    LocationDescription = x.LocationDescription,
                    Capacity = x.Capacity,
                    RegistrationCount = x.Registrations.Count(r =>
                        r.RegistrationStatus == PlantationRegistrationStatus.Registered)
                })
                .ToListAsync(),
            Campaigns = await dbContext.AwarenessCampaigns
                .AsNoTracking()
                .Where(x => x.Status == AwarenessCampaignStatus.Published)
                .OrderByDescending(x => x.StartsAtUtc ?? x.CreatedAtUtc)
                .Take(3)
                .Select(x => new HomeCampaignViewModel
                {
                    Id = x.Id,
                    Title = x.Title,
                    Category = x.Category,
                    Language = x.Language,
                    StartsAtUtc = x.StartsAtUtc
                })
                .ToListAsync()
        };

        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
