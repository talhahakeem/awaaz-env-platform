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

[Authorize(Roles = "Volunteer")]
public sealed class PlantationIssuesController(ApplicationDbContext db, IProtectedFileStorage storage, ILogger<PlantationIssuesController> logger) : Controller
{
    private const long MultipartLimit = 52_559_872;
    private static readonly string[] Categories =
    [
        "Neglected or dying plants", "Illegal tree cutting",
        "Areas requiring plantation", "Damaged plantation sites"
    ];

    [HttpGet]
    public IActionResult Create() { ViewData["Categories"] = Categories; return View(new PlantationIssueInputViewModel()); }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(MultipartLimit), RequestFormLimits(MultipartBodyLengthLimit = MultipartLimit), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> Create(PlantationIssueInputViewModel model)
    {
        if (!Categories.Contains(model.Title, StringComparer.Ordinal)) ModelState.AddModelError(nameof(model.Title), "Select a valid issue category.");
        if (!ModelState.IsValid) { ViewData["Categories"] = Categories; return View(model); }
        string? key = null; string? fileName = null; string? contentType = null; long? size = null;
        if (model.Photo is not null)
        {
            try
            {
                await using var stream = model.Photo.OpenReadStream();
                var stored = await storage.SaveImageAsync(stream, model.Photo.FileName, model.Photo.ContentType, model.Photo.Length, HttpContext.RequestAborted);
                key = stored.StorageKey; fileName = stored.OriginalFileName; contentType = stored.ContentType; size = stored.Length;
            }
            catch (InvalidDataException ex) { ModelState.AddModelError(nameof(model.Photo), ex.Message); ViewData["Categories"] = Categories; return View(model); }
        }
        var userId = GetUserId();
        var issue = new PlantationIssue { Id = Guid.NewGuid(), ReporterUserId = userId, Title = model.Title,
            Description = model.Description.Trim(), Latitude = model.Latitude, Longitude = model.Longitude,
            LocationDescription = model.LocationDescription.Trim(), EvidenceStorageKey = key,
            EvidenceOriginalFileName = fileName, EvidenceContentType = contentType, EvidenceFileSizeBytes = size,
            Status = PlantationIssueStatus.Reported, CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow };
        db.PlantationIssues.Add(issue);
        var complaint = NoiseReportsController.NewComplaint(userId, ComplaintSourceType.PlantationIssue, issueId: issue.Id);
        db.Complaints.Add(complaint);
        db.ComplaintHistories.Add(NoiseReportsController.NewHistory(complaint, userId));
        await ProtectedUploadCleanup.PersistWithCompensationAsync(storage, key,
            () => db.SaveChangesAsync(HttpContext.RequestAborted), logger, CancellationToken.None);
        TempData["StatusMessage"] = "Plantation issue submitted for administrative review.";
        return RedirectToAction(nameof(Details), new { id = issue.Id });
    }

    public async Task<IActionResult> Index(int page = 1, int pageSize = 20)
    {
        (page, pageSize) = PaginationRules.Normalize(page, pageSize);
        var query = db.PlantationIssues.AsNoTracking().Where(x => x.ReporterUserId == GetUserId());
        var totalCount = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.CreatedAtUtc).Select(x => new ReportListItemViewModel {
                Id = x.Id, Title = x.Title, Category = x.Title, ComplaintStatus = x.Complaint == null ? null : x.Complaint.Status, CreatedAtUtc = x.CreatedAtUtc
            }).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return View(new PagedList<ReportListItemViewModel> { Items = items, Page = page, PageSize = pageSize, TotalCount = totalCount });
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var model = await db.PlantationIssues.AsNoTracking().Where(x => x.Id == id && x.ReporterUserId == GetUserId())
            .Select(x => new ReportDetailsViewModel {
                Id = x.Id, Title = x.Title, Category = x.Title, Description = x.Description,
                LocationDescription = x.LocationDescription, Latitude = x.Latitude, Longitude = x.Longitude,
                OriginalFileName = x.EvidenceOriginalFileName, ComplaintId = x.Complaint == null ? null : x.Complaint.Id,
                ComplaintReference = x.Complaint == null ? null : x.Complaint.ComplaintReference,
                ComplaintStatus = x.Complaint == null ? null : x.Complaint.Status,
                History = x.Complaint == null ? new List<ComplaintHistoryItemViewModel>() : x.Complaint.History.OrderByDescending(h => h.ChangedAtUtc)
                    .Select(h => new ComplaintHistoryItemViewModel { FromStatus = h.FromStatus, ToStatus = h.ToStatus, Remarks = h.Remarks, ChangedAtUtc = h.ChangedAtUtc }).ToList()
            }).SingleOrDefaultAsync();
        return model is null ? NotFound() : View(model);
    }

    public async Task<IActionResult> Photo(Guid id)
    {
        var file = await db.PlantationIssues.AsNoTracking().Where(x => x.Id == id && x.ReporterUserId == GetUserId())
            .Select(x => new { StorageKey = x.EvidenceStorageKey, ContentType = x.EvidenceContentType, OriginalFileName = x.EvidenceOriginalFileName }).SingleOrDefaultAsync();
        if (file?.StorageKey is null) return NotFound();
        var stream = await storage.OpenReadAsync(file.StorageKey, HttpContext.RequestAborted);
        return stream is null ? NotFound() : File(stream, file.ContentType ?? "application/octet-stream", file.OriginalFileName);
    }

    private Guid GetUserId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : throw new InvalidOperationException("Invalid user ID.");
}
