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
public sealed class NoiseReportsController(ApplicationDbContext db, IProtectedFileStorage storage, ILogger<NoiseReportsController> logger) : Controller
{
    private const long MultipartLimit = 52_559_872;
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewData["Categories"] = await CategoriesAsync();
        return View(new NoiseReportInputViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(MultipartLimit), RequestFormLimits(MultipartBodyLengthLimit = MultipartLimit), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> Create(NoiseReportInputViewModel model)
    {
        var category = await db.NoiseCategories.SingleOrDefaultAsync(x => x.Id == model.NoiseCategoryId && x.IsActive);
        if (category is null) ModelState.AddModelError(nameof(model.NoiseCategoryId), "Select an active noise category.");
        if (!ModelState.IsValid) { ViewData["Categories"] = await CategoriesAsync(); return View(model); }
        var userId = GetUserId();
        string? key = null; string? fileName = null; string? contentType = null; long? size = null;
        if (model.Photo is not null)
        {
            try
            {
                await using var stream = model.Photo.OpenReadStream();
                var stored = await storage.SaveImageAsync(stream, model.Photo.FileName, model.Photo.ContentType, model.Photo.Length, HttpContext.RequestAborted);
                key = stored.StorageKey; fileName = stored.OriginalFileName; contentType = stored.ContentType; size = stored.Length;
            }
            catch (InvalidDataException ex) { ModelState.AddModelError(nameof(model.Photo), ex.Message); ViewData["Categories"] = await CategoriesAsync(); return View(model); }
        }
        var report = new NoiseReport { Id = Guid.NewGuid(), ReporterUserId = userId, NoiseCategoryId = category!.Id,
            LocationDescription = model.LocationDescription.Trim(), Latitude = model.Latitude, Longitude = model.Longitude,
            Description = model.Description.Trim(), UserEnteredDecibelReading = model.UserEnteredDecibelReading,
            StorageKey = key, OriginalFileName = fileName, ContentType = contentType, FileSizeBytes = size, CreatedAtUtc = DateTime.UtcNow };
        db.NoiseReports.Add(report);
        var complaint = NewComplaint(userId, ComplaintSourceType.NoiseReport, noiseReportId: report.Id);
        db.Complaints.Add(complaint);
        db.ComplaintHistories.Add(NewHistory(complaint, userId));
        await ProtectedUploadCleanup.PersistWithCompensationAsync(storage, key,
            () => db.SaveChangesAsync(HttpContext.RequestAborted), logger, CancellationToken.None);
        TempData["StatusMessage"] = "Noise report submitted for administrative review.";
        return RedirectToAction(nameof(Details), new { id = report.Id });
    }

    public async Task<IActionResult> Index(int page = 1, int pageSize = 20)
    {
        (page, pageSize) = PaginationRules.Normalize(page, pageSize);
        var query = db.NoiseReports.AsNoTracking().Where(x => x.ReporterUserId == GetUserId());
        var totalCount = await query.CountAsync();
        var reports = await query.OrderByDescending(x => x.CreatedAtUtc).Select(x => new ReportListItemViewModel {
                Id = x.Id, Title = "Noise report", Category = x.NoiseCategory.Name,
                ComplaintStatus = x.Complaint == null ? null : x.Complaint.Status, CreatedAtUtc = x.CreatedAtUtc
            }).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return View(new PagedList<ReportListItemViewModel> { Items = reports, Page = page, PageSize = pageSize, TotalCount = totalCount });
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var model = await db.NoiseReports.AsNoTracking().Where(x => x.Id == id && x.ReporterUserId == GetUserId())
            .Select(x => new ReportDetailsViewModel {
                Id = x.Id, IsNoiseReport = true, Title = "Noise report", Category = x.NoiseCategory.Name,
                Description = x.Description, LocationDescription = x.LocationDescription, Latitude = x.Latitude,
                Longitude = x.Longitude, DecibelReading = x.UserEnteredDecibelReading, OriginalFileName = x.OriginalFileName,
                ComplaintId = x.Complaint == null ? null : x.Complaint.Id,
                ComplaintReference = x.Complaint == null ? null : x.Complaint.ComplaintReference,
                ComplaintStatus = x.Complaint == null ? null : x.Complaint.Status,
                History = x.Complaint == null ? new List<ComplaintHistoryItemViewModel>() : x.Complaint.History.OrderByDescending(h => h.ChangedAtUtc)
                    .Select(h => new ComplaintHistoryItemViewModel { FromStatus = h.FromStatus, ToStatus = h.ToStatus, Remarks = h.Remarks, ChangedAtUtc = h.ChangedAtUtc }).ToList()
            }).SingleOrDefaultAsync();
        return model is null ? NotFound() : View(model);
    }

    public async Task<IActionResult> Photo(Guid id)
    {
        var file = await db.NoiseReports.AsNoTracking().Where(x => x.Id == id && x.ReporterUserId == GetUserId())
            .Select(x => new { x.StorageKey, x.ContentType, x.OriginalFileName }).SingleOrDefaultAsync();
        if (file?.StorageKey is null) return NotFound();
        var stream = await storage.OpenReadAsync(file.StorageKey, HttpContext.RequestAborted);
        return stream is null ? NotFound() : File(stream, file.ContentType ?? "application/octet-stream", file.OriginalFileName);
    }

    private async Task<List<NoiseCategory>> CategoriesAsync() => await db.NoiseCategories.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync();
    private Guid GetUserId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : throw new InvalidOperationException("Invalid user ID.");
    internal static Complaint NewComplaint(Guid userId, ComplaintSourceType type, Guid? noiseReportId = null, Guid? issueId = null) =>
        new() { Id = Guid.NewGuid(), ComplaintReference = $"CMP-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..20].ToUpperInvariant(), ReporterUserId = userId, SourceType = type, NoiseReportId = noiseReportId, PlantationIssueId = issueId, Status = ComplaintStatus.Pending, CurrentRemarks = string.Empty, CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow };
    internal static ComplaintHistory NewHistory(Complaint complaint, Guid userId) =>
        new() { Id = Guid.NewGuid(), ComplaintId = complaint.Id, FromStatus = null, ToStatus = complaint.Status, ChangedByUserId = userId, Remarks = "Report submitted.", ChangedAtUtc = DateTime.UtcNow };
}
