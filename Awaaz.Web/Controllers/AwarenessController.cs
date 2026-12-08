using Awaaz.Web.Data;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Controllers;

public sealed class AwarenessController(ApplicationDbContext db, IProtectedFileStorage storage) : Controller
{
    [AllowAnonymous]
    public async Task<IActionResult> Index(AwarenessCampaignCategory? category = null)
    {
        var query = db.AwarenessCampaigns.AsNoTracking().Where(x => x.Status == AwarenessCampaignStatus.Published);
        if (category.HasValue) query = query.Where(x => x.Category == category.Value);
        var campaigns = await query.OrderByDescending(x => x.StartsAtUtc ?? x.CreatedAtUtc)
            .Select(x => new AwarenessCampaignListItemViewModel
            {
                Id = x.Id, Title = x.Title, Category = x.Category, Language = x.Language,
                Status = x.Status, StartsAtUtc = x.StartsAtUtc, EndsAtUtc = x.EndsAtUtc
            }).ToListAsync();
        return View(new AwarenessCampaignPublicListViewModel { Category = category, Campaigns = campaigns });
    }

    [AllowAnonymous]
    public async Task<IActionResult> Details(Guid id)
    {
        var campaign = await db.AwarenessCampaigns.AsNoTracking()
            .Where(x => x.Id == id && x.Status == AwarenessCampaignStatus.Published)
            .Select(x => new AwarenessCampaignDetailsViewModel
            {
                Id = x.Id, Title = x.Title, Content = x.Content, Category = x.Category,
                Language = x.Language, Status = x.Status, StartsAtUtc = x.StartsAtUtc,
                EndsAtUtc = x.EndsAtUtc, CoverFileName = x.CoverOriginalFileName
            }).SingleOrDefaultAsync();
        return campaign is null ? NotFound() : View(campaign);
    }

    [AllowAnonymous]
    public async Task<IActionResult> Cover(Guid id)
    {
        var file = await db.AwarenessCampaigns.AsNoTracking()
            .Where(x => x.Id == id && x.Status == AwarenessCampaignStatus.Published)
            .Select(x => new { x.CoverStorageKey, x.CoverContentType, x.CoverOriginalFileName })
            .SingleOrDefaultAsync();
        if (file?.CoverStorageKey is null) return NotFound();
        var stream = await storage.OpenReadAsync(file.CoverStorageKey, HttpContext.RequestAborted);
        return stream is null ? NotFound() : File(stream, file.CoverContentType ?? "application/octet-stream", file.CoverOriginalFileName);
    }
}
