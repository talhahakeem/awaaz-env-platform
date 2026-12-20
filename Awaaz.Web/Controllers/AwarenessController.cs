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
    public async Task<IActionResult> Index(AwarenessCampaignCategory? category = null, int page = 1)
    {
        var query = db.AwarenessCampaigns.AsNoTracking().Where(x => x.Status == AwarenessCampaignStatus.Published);
        if (category.HasValue) query = query.Where(x => x.Category == category.Value);
        const int size = 12;
        var pages = Math.Max(1, (int)Math.Ceiling(await query.CountAsync() / (double)size));
        page = Math.Clamp(page, 1, pages);
        ViewData["Pager"] = new PaginationViewModel { Page = page, TotalPages = pages };
        var campaigns = await query.OrderByDescending(x => x.StartsAtUtc ?? x.CreatedAtUtc)
            .ThenBy(x => x.Id).Skip((page - 1) * size).Take(size)
            .Select(x => new AwarenessCampaignListItemViewModel
            {
                HasCover = x.CoverStorageKey != null, Id = x.Id, Title = x.Title, Category = x.Category, Language = x.Language,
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
        Response.Headers.XContentTypeOptions = "nosniff";
        return stream is null ? NotFound() : File(stream, file.CoverContentType ?? "application/octet-stream");
    }
}
