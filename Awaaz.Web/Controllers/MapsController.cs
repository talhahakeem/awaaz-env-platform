using Awaaz.Web.Data;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Controllers;

public sealed class MapsController(ApplicationDbContext db) : Controller
{
    [AllowAnonymous]
    public async Task<IActionResult> Events()
    {
        var now = DateTime.UtcNow;
        var events = await db.PlantationEvents.AsNoTracking()
            .Where(x => x.ApprovalStatus == PlantationEventApprovalStatus.Approved && x.EndAtUtc > now)
            .Select(x => new { x.Title, x.StartAtUtc, x.Latitude, x.Longitude, x.OrganizationProfile.OrganizationName, x.Id })
            .ToListAsync();
        return Json(events.Where(x => ValidCoordinates(x.Latitude, x.Longitude)).Select(x => new MapMarkerViewModel
        {
            Type = "Plantation event",
            Title = x.Title,
            Details = $"{x.StartAtUtc.ToLocalTime():dd MMM yyyy, HH:mm} | {x.OrganizationName}",
            Latitude = x.Latitude,
            Longitude = x.Longitude,
            DetailsUrl = Url.Action("Details", "PlantationEvents", new { id = x.Id })!,
            Color = "#198754"
        }));
    }

    [AllowAnonymous]
    public IActionResult EventsPage() => View("Events");

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Noise(ComplaintStatus? status = null, Guid? categoryId = null)
    {
        var categories = await db.NoiseCategories.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.Name).Select(x => new NoiseCategoryMapFilterItem { Id = x.Id, Name = x.Name }).ToListAsync();
        return View(new AdminNoiseMapViewModel { Status = status, CategoryId = categoryId, Categories = categories });
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> NoiseMarkers(ComplaintStatus? status = null, Guid? categoryId = null)
    {
        var query = db.NoiseReports.AsNoTracking().Where(x => x.Latitude != 0 || x.Longitude != 0);
        if (status.HasValue) query = query.Where(x => x.Complaint != null && x.Complaint.Status == status.Value);
        if (categoryId.HasValue) query = query.Where(x => x.NoiseCategoryId == categoryId.Value);
        var reports = await query.Select(x => new
        {
            x.Id,
            x.Latitude,
            x.Longitude,
            Category = x.NoiseCategory.Name,
            x.CreatedAtUtc,
            ComplaintId = x.Complaint == null ? (Guid?)null : x.Complaint.Id,
            ComplaintStatus = x.Complaint == null ? (ComplaintStatus?)null : x.Complaint.Status
        }).ToListAsync();
        return Json(reports.Where(x => ValidCoordinates(x.Latitude, x.Longitude)).Select(x => new MapMarkerViewModel
        {
            Type = "Noise report",
            Title = x.Category,
            Details = $"{x.CreatedAtUtc.ToLocalTime():dd MMM yyyy, HH:mm} | Status: {DisplayStatus(x.ComplaintStatus)}",
            Latitude = x.Latitude,
            Longitude = x.Longitude,
            DetailsUrl = x.ComplaintId.HasValue ? Url.Action("Details", "AdminComplaints", new { id = x.ComplaintId.Value })! : Url.Action("Index", "AdminComplaints")!,
            Color = "#dc3545"
        }));
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> PlantationIssues(string? category = null, ComplaintStatus? status = null)
    {
        var categories = await db.PlantationIssues.AsNoTracking().Select(x => x.Title).Distinct().OrderBy(x => x).ToListAsync();
        return View(new AdminPlantationIssueMapViewModel { Category = category, Status = status, Categories = categories });
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> PlantationIssueMarkers(string? category = null, ComplaintStatus? status = null)
    {
        var query = db.PlantationIssues.AsNoTracking()
            .Where(x => x.Latitude.HasValue && x.Longitude.HasValue && (x.Latitude.Value != 0 || x.Longitude.Value != 0));
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.Title == category);
        if (status.HasValue) query = query.Where(x => x.Complaint != null && x.Complaint.Status == status.Value);
        var issues = await query.Select(x => new
        {
            x.Id,
            Latitude = x.Latitude!.Value,
            Longitude = x.Longitude!.Value,
            x.Title,
            x.CreatedAtUtc,
            ComplaintId = x.Complaint == null ? (Guid?)null : x.Complaint.Id,
            ComplaintStatus = x.Complaint == null ? (ComplaintStatus?)null : x.Complaint.Status
        }).ToListAsync();
        return Json(issues.Where(x => ValidCoordinates(x.Latitude, x.Longitude)).Select(x => new MapMarkerViewModel
        {
            Type = "Plantation issue",
            Title = x.Title,
            Details = $"{x.CreatedAtUtc.ToLocalTime():dd MMM yyyy, HH:mm} | Status: {DisplayStatus(x.ComplaintStatus)}",
            Latitude = x.Latitude,
            Longitude = x.Longitude,
            DetailsUrl = x.ComplaintId.HasValue ? Url.Action("Details", "AdminComplaints", new { id = x.ComplaintId.Value })! : Url.Action("Index", "AdminComplaints")!,
            Color = "#fd7e14"
        }));
    }

    private static bool ValidCoordinates(decimal latitude, decimal longitude) =>
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180 &&
        (latitude != 0 || longitude != 0);

    private static string DisplayStatus(ComplaintStatus? status) =>
        status == ComplaintStatus.InReview ? "In Review" : status?.ToString() ?? "Pending";
}
