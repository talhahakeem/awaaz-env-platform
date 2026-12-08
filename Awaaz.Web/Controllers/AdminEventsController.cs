using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Controllers;

[Authorize(Roles = "Admin")]
public sealed class AdminEventsController(ApplicationDbContext dbContext, INotificationService notifications, IAuditService audit) : Controller
{
    public async Task<IActionResult> Index(PlantationEventApprovalStatus? status = null, int page = 1, int pageSize = 20)
    {
        (page, pageSize) = PaginationRules.Normalize(page, pageSize);
        var query = dbContext.PlantationEvents.AsNoTracking().AsQueryable();
        if (status.HasValue)
        {
            query = query.Where(x => x.ApprovalStatus == status.Value);
        }

        var totalCount = await query.CountAsync();
        var events = await query
            .OrderBy(x => x.StartAtUtc)
            .Select(x => new AdminEventItemViewModel
            {
                Id = x.Id,
                Title = x.Title,
                OrganizationName = x.OrganizationProfile.OrganizationName,
                ApprovalStatus = x.ApprovalStatus,
                StartAtUtc = x.StartAtUtc,
                RegistrationCount = x.Registrations.Count(r =>
                    r.RegistrationStatus != PlantationRegistrationStatus.Cancelled)
            })
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return View(new AdminEventListViewModel { Status = status, Events = events, Page = page, PageSize = pageSize, TotalCount = totalCount });
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var model = await dbContext.PlantationEvents
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new AdminEventReviewViewModel
            {
                Id = x.Id,
                Title = x.Title,
                Description = x.Description,
                OrganizationName = x.OrganizationProfile.OrganizationName,
                ApprovalStatus = x.ApprovalStatus,
                StartAtUtc = x.StartAtUtc,
                EndAtUtc = x.EndAtUtc,
                LocationDescription = x.LocationDescription,
                Latitude = x.Latitude,
                Longitude = x.Longitude,
                Capacity = x.Capacity,
                RegistrationCount = x.Registrations.Count(r =>
                    r.RegistrationStatus != PlantationRegistrationStatus.Cancelled),
                ApprovalRemarks = x.ApprovalRemarks
            })
            .SingleOrDefaultAsync();

        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(Guid id)
    {
        var item = await dbContext.PlantationEvents.Include(x => x.OrganizationProfile).SingleOrDefaultAsync(x => x.Id == id);
        if (item is null)
        {
            return NotFound();
        }

        if (item.ApprovalStatus != PlantationEventApprovalStatus.PendingApproval ||
            item.StartAtUtc <= DateTime.UtcNow)
        {
            TempData["ErrorMessage"] = "Only future events awaiting approval can be approved.";
            return RedirectToAction(nameof(Details), new { id });
        }

        item.ApprovalStatus = PlantationEventApprovalStatus.Approved;
        item.ApprovalRemarks = null;
        item.ReviewedByUserId = GetCurrentUserId();
        item.ReviewedAtUtc = DateTime.UtcNow;
        item.UpdatedAtUtc = DateTime.UtcNow;
        audit.Add("EventApproved", "PlantationEvent", item.Id, "Event approved by administrator.", User);
        await dbContext.SaveChangesAsync();
        await notifications.CreateAsync(item.OrganizationProfile.UserId, "PlantationEventApproved",
            "Plantation event approved", $"Your event \"{item.Title}\" was approved.",
            "PlantationEvent", item.Id);
        TempData["StatusMessage"] = "The event was approved.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(Guid id, AdminEventReviewViewModel model)
    {
        if (id != model.Id || string.IsNullOrWhiteSpace(model.ApprovalRemarks))
        {
            TempData["ErrorMessage"] = "A rejection reason is required.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var item = await dbContext.PlantationEvents.Include(x => x.OrganizationProfile).SingleOrDefaultAsync(x => x.Id == id);
        if (item is null)
        {
            return NotFound();
        }

        if (item.ApprovalStatus != PlantationEventApprovalStatus.PendingApproval)
        {
            TempData["ErrorMessage"] = "Only events awaiting approval can be rejected.";
            return RedirectToAction(nameof(Details), new { id });
        }

        item.ApprovalStatus = PlantationEventApprovalStatus.Rejected;
        item.ApprovalRemarks = model.ApprovalRemarks.Trim();
        item.ReviewedByUserId = GetCurrentUserId();
        item.ReviewedAtUtc = DateTime.UtcNow;
        item.UpdatedAtUtc = DateTime.UtcNow;
        audit.Add("EventRejected", "PlantationEvent", item.Id, "Event rejected by administrator.", User);
        await dbContext.SaveChangesAsync();
        await notifications.CreateAsync(item.OrganizationProfile.UserId, "PlantationEventRejected",
            "Plantation event rejected", $"Your event \"{item.Title}\" was rejected: {item.ApprovalRemarks}",
            "PlantationEvent", item.Id);
        TempData["StatusMessage"] = "The event was rejected.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private Guid GetCurrentUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id)
            ? id
            : throw new InvalidOperationException("The authenticated user ID is invalid.");
    }
}
