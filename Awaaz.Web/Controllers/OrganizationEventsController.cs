using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Services;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Controllers;

[Authorize(Roles = "Organization")]
public sealed class OrganizationEventsController(ApplicationDbContext dbContext, EventCoverStore covers, ILogger<OrganizationEventsController> logger) : Controller
{
    public async Task<IActionResult> Index(int page = 1, int pageSize = 20)
    {
        (page, pageSize) = PaginationRules.Normalize(page, pageSize);
        var profile = await GetApprovedProfileAsync();
        if (profile is null)
        {
            return View(new OrganizationEventListViewModel());
        }

        var query = dbContext.PlantationEvents
            .AsNoTracking()
            .Where(x => x.OrganizationProfileId == profile.Id);
        var totalCount = await query.CountAsync();
        var events = await query
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new OrganizationEventManagementItemViewModel
            {
                Id = x.Id,
                Title = x.Title,
                ApprovalStatus = x.ApprovalStatus,
                StartAtUtc = x.StartAtUtc,
                EndAtUtc = x.EndAtUtc,
                Capacity = x.Capacity,
                ActiveRegistrationCount = x.Registrations.Count(r =>
                    r.RegistrationStatus != PlantationRegistrationStatus.Cancelled)
            })
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return View(new OrganizationEventListViewModel { Events = events, Page = page, PageSize = pageSize, TotalCount = totalCount });
    }

    public async Task<IActionResult> Create()
    {
        if (await GetApprovedProfileAsync() is null)
        {
            TempData["ErrorMessage"] = "Only approved organizations can create events.";
            return RedirectToAction(nameof(Index));
        }

        var start = WorkflowRules.UtcMinute(DateTime.UtcNow.AddDays(1));
        return View(new PlantationEventInputViewModel
        {
            StartAtUtc = start,
            EndAtUtc = start.AddHours(2),
            Capacity = 10
        });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(52_559_872), RequestFormLimits(MultipartBodyLengthLimit = 52_559_872)]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> Create(PlantationEventInputViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var profile = await GetApprovedProfileAsync();
        if (profile is null)
        {
            TempData["ErrorMessage"] = "Only approved organizations can create events.";
            return RedirectToAction(nameof(Index));
        }

        var item = new PlantationEvent
        {
            Id = Guid.NewGuid(),
            OrganizationProfileId = profile.Id,
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            StartAtUtc = WorkflowRules.UtcMinute(model.StartAtUtc),
            EndAtUtc = WorkflowRules.UtcMinute(model.EndAtUtc),
            LocationDescription = model.LocationDescription.Trim(),
            Latitude = model.Latitude,
            Longitude = model.Longitude,
            Capacity = model.Capacity,
            ApprovalStatus = PlantationEventApprovalStatus.PendingApproval,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
        if (!await SaveCoverAsync(item.Id, model)) return View(model);
        dbContext.PlantationEvents.Add(item);
        try { await dbContext.SaveChangesAsync(); }
        catch
        {
            if (model.CoverImage is not null)
            {
                try { await covers.DeleteAsync(item.Id); }
                catch { logger.LogWarning("Event cover cleanup failed for {EventId}", item.Id); }
            }
            throw;
        }
        TempData["StatusMessage"] = "Your event was submitted for administrator approval.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(Guid id)
    {
        var item = await GetOwnedEventAsync(id);
        if (item is null || !CanEdit(item))
        {
            return NotFound();
        }

        return View(new PlantationEventInputViewModel
        {
            Id = item.Id,
            Title = item.Title,
            Description = item.Description,
            StartAtUtc = WorkflowRules.UtcMinute(item.StartAtUtc),
            EndAtUtc = WorkflowRules.UtcMinute(item.EndAtUtc),
            LocationDescription = item.LocationDescription,
            Latitude = item.Latitude,
            Longitude = item.Longitude,
            Capacity = item.Capacity
        });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(52_559_872), RequestFormLimits(MultipartBodyLengthLimit = 52_559_872)]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> Edit(Guid id, PlantationEventInputViewModel model)
    {
        if (id != model.Id || !ModelState.IsValid)
        {
            return View(model);
        }

        var item = await GetOwnedEventAsync(id);
        if (item is null || !CanEdit(item))
        {
            return NotFound();
        }

        if (!await SaveCoverAsync(item.Id, model)) return View(model);
        item.Title = model.Title.Trim();
        item.Description = model.Description.Trim();
        item.StartAtUtc = WorkflowRules.UtcMinute(model.StartAtUtc);
        item.EndAtUtc = WorkflowRules.UtcMinute(model.EndAtUtc);
        item.LocationDescription = model.LocationDescription.Trim();
        item.Latitude = model.Latitude;
        item.Longitude = model.Longitude;
        item.Capacity = model.Capacity;
        item.ApprovalStatus = PlantationEventApprovalStatus.PendingApproval;
        item.ApprovalRemarks = null;
        item.ReviewedByUserId = null;
        item.ReviewedAtUtc = null;
        item.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();
        TempData["StatusMessage"] = "Your changes were submitted for approval.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var item = await GetOwnedEventAsync(id);
        if (item is null || !CanCancel(item))
        {
            TempData["ErrorMessage"] = "This event cannot be cancelled because it has started, is already cancelled, or has registrations.";
            return RedirectToAction(nameof(Index));
        }

        item.ApprovalStatus = PlantationEventApprovalStatus.Cancelled;
        item.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();
        TempData["StatusMessage"] = "The event was cancelled.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Registrations(Guid id)
    {
        var item = await dbContext.PlantationEvents
            .AsNoTracking()
            .Where(x => x.Id == id && x.OrganizationProfile.UserId == GetCurrentUserId())
            .Select(x => new EventRegistrationsViewModel
            {
                EventId = x.Id,
                EventTitle = x.Title,
                Registrations = x.Registrations
                    .OrderBy(r => r.RegisteredAtUtc)
                    .Select(r => new EventRegistrationItemViewModel
                    {
                        VolunteerName = r.VolunteerUser.FullName,
                        VolunteerEmail = r.VolunteerUser.Email ?? string.Empty,
                        Status = r.RegistrationStatus,
                        RegisteredAtUtc = r.RegisteredAtUtc
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync();

        return item is null ? NotFound() : View(item);
    }

    private async Task<bool> SaveCoverAsync(Guid id, PlantationEventInputViewModel model)
    {
        if (model.CoverImage is null) return true;
        try
        {
            await covers.SaveAsync(id, model.CoverImage, HttpContext.RequestAborted);
            return true;
        }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError(nameof(model.CoverImage), ex.Message);
            return false;
        }
    }

    private async Task<OrganizationProfile?> GetApprovedProfileAsync() =>
        await dbContext.OrganizationProfiles.SingleOrDefaultAsync(
            x => x.UserId == GetCurrentUserId() &&
                 x.VerificationStatus == OrganizationVerificationStatus.Approved);

    private async Task<PlantationEvent?> GetOwnedEventAsync(Guid id) =>
        await dbContext.PlantationEvents.Include(x => x.Registrations).SingleOrDefaultAsync(
            x => x.Id == id && x.OrganizationProfile.UserId == GetCurrentUserId());

    private static bool CanEdit(PlantationEvent item) =>
        item.Registrations.Count == 0 &&
        (item.ApprovalStatus == PlantationEventApprovalStatus.Draft ||
         item.ApprovalStatus == PlantationEventApprovalStatus.Rejected);

    private static bool CanCancel(PlantationEvent item) =>
        item.Registrations.Count == 0 &&
        item.StartAtUtc > DateTime.UtcNow &&
        item.ApprovalStatus != PlantationEventApprovalStatus.Cancelled;

    private Guid GetCurrentUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id)
            ? id
            : throw new InvalidOperationException("The authenticated user ID is invalid.");
    }
}
