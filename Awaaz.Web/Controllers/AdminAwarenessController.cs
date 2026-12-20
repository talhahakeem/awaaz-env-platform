using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Controllers;

[Authorize(Roles = "Admin")]
public sealed class AdminAwarenessController(ApplicationDbContext db, IProtectedFileStorage storage, ILogger<AdminAwarenessController> logger) : Controller
{
    private const long MultipartLimit = 52_559_872;
    public async Task<IActionResult> Index(int page = 1)
    {
        var query = db.AwarenessCampaigns.AsNoTracking();
        const int size = 12;
        var pages = Math.Max(1, (int)Math.Ceiling(await query.CountAsync() / (double)size));
        page = Math.Clamp(page, 1, pages);
        ViewData["Pager"] = new PaginationViewModel { Page = page, TotalPages = pages };
        var campaigns = await query.OrderByDescending(x => x.UpdatedAtUtc)
            .ThenBy(x => x.Id).Skip((page - 1) * size).Take(size)
            .Select(x => new AwarenessCampaignListItemViewModel
            {
                Id = x.Id, Title = x.Title, Category = x.Category, Language = x.Language,
                Status = x.Status, StartsAtUtc = x.StartsAtUtc, EndsAtUtc = x.EndsAtUtc
            }).ToListAsync();
        return View(campaigns);
    }

    [HttpGet]
    public IActionResult Create() => View(new AwarenessCampaignInputViewModel());

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(MultipartLimit), RequestFormLimits(MultipartBodyLengthLimit = MultipartLimit), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> Create(AwarenessCampaignInputViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var campaign = new AwarenessCampaign { Id = Guid.NewGuid(), Title = model.Title.Trim(),
            Content = model.Content.Trim(), Category = model.Category, Language = model.Language,
            StartsAtUtc = Normalize(model.StartsAtUtc), EndsAtUtc = Normalize(model.EndsAtUtc),
            CreatedByUserId = CurrentUserId(), CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow };
        await ApplyCoverAsync(model.CoverImage, campaign);
        if (!ModelState.IsValid) return View(model);
        db.AwarenessCampaigns.Add(campaign);
        await ProtectedUploadCleanup.PersistWithCompensationAsync(storage, campaign.CoverStorageKey,
            () => db.SaveChangesAsync(HttpContext.RequestAborted), logger, CancellationToken.None);
        TempData["StatusMessage"] = "Campaign saved as a draft.";
        return RedirectToAction(nameof(Details), new { id = campaign.Id });
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var model = await EditModelAsync(id);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var model = await EditModelAsync(id);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(MultipartLimit), RequestFormLimits(MultipartBodyLengthLimit = MultipartLimit), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> Edit(Guid id, AwarenessCampaignInputViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var campaign = await db.AwarenessCampaigns.SingleOrDefaultAsync(x => x.Id == id);
        if (campaign is null) return NotFound();
        if (!ModelState.IsValid) { model.ExistingCoverFileName = campaign.CoverOriginalFileName; return View(model); }
        var previousCoverKey = campaign.CoverStorageKey;
        campaign.Title = model.Title.Trim(); campaign.Content = model.Content.Trim();
        campaign.Category = model.Category; campaign.Language = model.Language;
        campaign.StartsAtUtc = Normalize(model.StartsAtUtc); campaign.EndsAtUtc = Normalize(model.EndsAtUtc);
        campaign.UpdatedAtUtc = DateTime.UtcNow;
        await ApplyCoverAsync(model.CoverImage, campaign);
        if (!ModelState.IsValid) { model.ExistingCoverFileName = campaign.CoverOriginalFileName; return View(model); }
        await ProtectedUploadCleanup.PersistWithCompensationAsync(storage,
            campaign.CoverStorageKey != previousCoverKey ? campaign.CoverStorageKey : null,
            () => db.SaveChangesAsync(HttpContext.RequestAborted), logger, CancellationToken.None);
        if (campaign.CoverStorageKey != previousCoverKey)
            await ProtectedUploadCleanup.DeleteAfterFailureAsync(storage, previousCoverKey, logger, HttpContext.RequestAborted);
        TempData["StatusMessage"] = "Campaign updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(Guid id)
    {
        var campaign = await db.AwarenessCampaigns.SingleOrDefaultAsync(x => x.Id == id);
        if (campaign is null) return NotFound();
        if (campaign.StartsAtUtc.HasValue && campaign.EndsAtUtc.HasValue && campaign.EndsAtUtc <= campaign.StartsAtUtc)
        {
            TempData["ErrorMessage"] = "The campaign dates are invalid.";
            return RedirectToAction(nameof(Details), new { id });
        }
        campaign.Status = AwarenessCampaignStatus.Published;
        campaign.PublishedByUserId = CurrentUserId();
        campaign.PublishedAtUtc = DateTime.UtcNow;
        campaign.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        TempData["StatusMessage"] = "Campaign published.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(Guid id)
    {
        var campaign = await db.AwarenessCampaigns.SingleOrDefaultAsync(x => x.Id == id);
        if (campaign is null) return NotFound();
        campaign.Status = AwarenessCampaignStatus.Archived;
        campaign.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        TempData["StatusMessage"] = "Campaign archived and removed from public pages.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Preview(Guid id)
    {
        var model = await db.AwarenessCampaigns.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new AwarenessCampaignDetailsViewModel
            {
                Id = x.Id, Title = x.Title, Content = x.Content, Category = x.Category,
                Language = x.Language, Status = x.Status, StartsAtUtc = x.StartsAtUtc,
                EndsAtUtc = x.EndsAtUtc, CoverFileName = x.CoverOriginalFileName
            }).SingleOrDefaultAsync();
        return model is null ? NotFound() : View("~/Views/Awareness/Details.cshtml", model);
    }

    public async Task<IActionResult> Cover(Guid id)
    {
        var file = await db.AwarenessCampaigns.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new { x.CoverStorageKey, x.CoverContentType, x.CoverOriginalFileName }).SingleOrDefaultAsync();
        if (file?.CoverStorageKey is null) return NotFound();
        var stream = await storage.OpenReadAsync(file.CoverStorageKey, HttpContext.RequestAborted);
        Response.Headers.XContentTypeOptions = "nosniff";
        return stream is null ? NotFound() : File(stream, file.CoverContentType ?? "application/octet-stream");
    }

    private async Task<AwarenessCampaignInputViewModel?> EditModelAsync(Guid id) =>
        await db.AwarenessCampaigns.AsNoTracking().Where(x => x.Id == id).Select(x => new AwarenessCampaignInputViewModel
        {
            Id = x.Id, Title = x.Title, Content = x.Content, Category = x.Category, Language = x.Language,
            StartsAtUtc = x.StartsAtUtc, EndsAtUtc = x.EndsAtUtc, ExistingCoverFileName = x.CoverOriginalFileName,
            Status = x.Status
        }).SingleOrDefaultAsync();

    private async Task ApplyCoverAsync(IFormFile? file, AwarenessCampaign campaign)
    {
        if (file is null) return;
        try
        {
            await using var stream = file.OpenReadStream();
            var stored = await storage.SaveImageAsync(stream, file.FileName, file.ContentType, file.Length, HttpContext.RequestAborted);
            campaign.CoverStorageKey = stored.StorageKey;
            campaign.CoverOriginalFileName = stored.OriginalFileName;
            campaign.CoverContentType = stored.ContentType;
            campaign.CoverFileSizeBytes = stored.Length;
        }
        catch (InvalidDataException ex) { ModelState.AddModelError(nameof(AwarenessCampaignInputViewModel.CoverImage), ex.Message); }
    }

    private Guid CurrentUserId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id : throw new InvalidOperationException("The authenticated user ID is invalid.");
    private static DateTime? Normalize(DateTime? value) => value?.ToUniversalTime();
}
