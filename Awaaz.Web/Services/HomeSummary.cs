using Awaaz.Web.Data;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Awaaz.Web.Services;

public sealed class HomeSummary(ApplicationDbContext dbContext, IMemoryCache memoryCache, ILogger<HomeSummary> logger)
{
    private const string LandingPageCacheKey = "home:landing-summary:v1";

    public async Task<HomeViewModel?> GetAsync()
    {
        try
        {
            var model = await memoryCache.GetOrCreateAsync(LandingPageCacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(3);
                return await LoadHomePageAsync();
            });

            return model;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Keep transient database details out of the response and logs; a later
            // request can retry once Azure SQL has completed its serverless resume.
            logger.LogWarning("Community summary temporarily unavailable.");
            return null;
        }
    }

    private async Task<HomeViewModel> LoadHomePageAsync()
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
                .Where(x => x.Status == AwarenessCampaignStatus.Published &&
                    (x.StartsAtUtc == null || x.StartsAtUtc <= now) && (x.EndsAtUtc == null || x.EndsAtUtc >= now))
                .OrderByDescending(x => x.StartsAtUtc ?? x.CreatedAtUtc)
                .Take(3)
                .Select(x => new HomeCampaignViewModel
                {
                    Id = x.Id,
                    Title = x.Title,
                    HasCover = x.CoverStorageKey != null,
                    Category = x.Category,
                    Language = x.Language,
                    StartsAtUtc = x.StartsAtUtc
                })
                .ToListAsync()
        };

        return model;
    }
}
