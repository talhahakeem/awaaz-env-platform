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
public sealed class AdminComplaintsController(ApplicationDbContext db, Awaaz.Web.Services.IProtectedFileStorage storage, INotificationService notifications, IAuditService audit) : Controller
{
    public async Task<IActionResult> Index(ComplaintStatus? status = null, int page = 1, int pageSize = 20)
    {
        (page, pageSize) = PaginationRules.Normalize(page, pageSize);
        var query = db.Complaints.AsNoTracking().AsQueryable();
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var totalCount = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.UpdatedAtUtc).Select(x => new AdminComplaintListItemViewModel {
            Id = x.Id, ComplaintReference = x.ComplaintReference,
            Source = x.SourceType == ComplaintSourceType.NoiseReport ? "Noise report" : "Plantation issue",
            ReporterName = x.ReporterUser.FullName, Status = x.Status, UpdatedAtUtc = x.UpdatedAtUtc
        }).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return View(new AdminComplaintListViewModel { Status = status, Complaints = items, Page = page, PageSize = pageSize, TotalCount = totalCount });
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var model = await GetReviewAsync(id);
        return model is null ? NotFound() : View(model);
    }

    public async Task<IActionResult> Photo(Guid id)
    {
        var complaint = await db.Complaints.AsNoTracking().Include(x => x.NoiseReport).Include(x => x.PlantationIssue)
            .SingleOrDefaultAsync(x => x.Id == id);
        var key = complaint?.NoiseReport?.StorageKey ?? complaint?.PlantationIssue?.EvidenceStorageKey;
        var contentType = complaint?.NoiseReport?.ContentType ?? complaint?.PlantationIssue?.EvidenceContentType;
        var fileName = complaint?.NoiseReport?.OriginalFileName ?? complaint?.PlantationIssue?.EvidenceOriginalFileName;
        if (key is null) return NotFound();
        var stream = await storage.OpenReadAsync(key, HttpContext.RequestAborted);
        return stream is null ? NotFound() : File(stream, contentType ?? "application/octet-stream", fileName);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid id, AdminComplaintReviewViewModel model)
    {
        var complaint = await db.Complaints.Include(x => x.History).Include(x => x.Referrals).SingleOrDefaultAsync(x => x.Id == id);
        if (complaint is null) return NotFound();
        if (model.NewStatus == ComplaintStatus.Forwarded && string.IsNullOrWhiteSpace(model.ReferralAuthority))
            ModelState.AddModelError(nameof(model.ReferralAuthority), "An authority is required when forwarding.");
        if (!ModelState.IsValid) return View("Details", await GetReviewAsync(id, model));
        var actor = GetUserId();
        var previousStatus = complaint.Status;
        if (complaint.Status != model.NewStatus)
        {
            db.ComplaintHistories.Add(new() { Id = Guid.NewGuid(), ComplaintId = complaint.Id, FromStatus = complaint.Status, ToStatus = model.NewStatus,
                Remarks = model.Remarks.Trim(), ChangedByUserId = actor, ChangedAtUtc = DateTime.UtcNow });
            complaint.Status = model.NewStatus;
        }
        complaint.CurrentRemarks = model.Remarks.Trim();
        complaint.UpdatedAtUtc = DateTime.UtcNow;
        complaint.ClosedAtUtc = model.NewStatus is ComplaintStatus.Resolved or ComplaintStatus.Rejected ? DateTime.UtcNow : null;
        if (model.NewStatus == ComplaintStatus.Forwarded)
            db.ComplaintReferrals.Add(new() { Id = Guid.NewGuid(), ComplaintId = complaint.Id, ReferralName = model.ReferralAuthority!.Trim(),
                ReferralReference = model.ReferralReferenceInput?.Trim(), ReferralNotes = model.ReferralNotesInput?.Trim() ?? string.Empty,
                ReferredByUserId = actor, ReferredAtUtc = DateTime.UtcNow });
        audit.Add(previousStatus == complaint.Status ? "ComplaintReviewUpdated" : "ComplaintStatusChanged",
            "Complaint", complaint.Id, model.NewStatus == ComplaintStatus.Forwarded
                ? "Complaint status updated and referral recorded."
                : $"Complaint status changed from {previousStatus} to {model.NewStatus}.", User);
        await db.SaveChangesAsync();
        if (previousStatus != complaint.Status)
        {
            var statusText = complaint.Status == ComplaintStatus.InReview ? "In Review" : complaint.Status.ToString();
            await notifications.CreateAsync(complaint.ReporterUserId, "ComplaintStatusChanged",
                "Complaint status updated",
                $"Complaint {complaint.ComplaintReference} is now {statusText}.",
                "Complaint", complaint.Id);
        }
        TempData["StatusMessage"] = "Complaint review saved. Forwarding records manual referral only.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<AdminComplaintReviewViewModel?> GetReviewAsync(Guid id, AdminComplaintReviewViewModel? input = null)
    {
        var complaint = await db.Complaints.AsNoTracking().Include(x => x.ReporterUser)
            .Include(x => x.NoiseReport).Include(x => x.PlantationIssue).Include(x => x.Referrals)
            .SingleOrDefaultAsync(x => x.Id == id);
        if (complaint is null) return null;
        var report = complaint.NoiseReport;
        var issue = complaint.PlantationIssue;
        var referral = complaint.Referrals.OrderByDescending(x => x.ReferredAtUtc).FirstOrDefault();
        return new AdminComplaintReviewViewModel {
            Id = complaint.Id, ComplaintReference = complaint.ComplaintReference,
            Source = complaint.SourceType == ComplaintSourceType.NoiseReport ? "Noise report" : "Plantation issue",
            ReporterName = complaint.ReporterUser.FullName, Status = complaint.Status, NewStatus = input?.NewStatus ?? complaint.Status,
            CurrentRemarks = complaint.CurrentRemarks, Remarks = input?.Remarks ?? string.Empty,
            ReferralName = referral?.ReferralName, ReferralReference = referral?.ReferralReference, ReferralNotes = referral?.ReferralNotes,
            Description = report?.Description ?? issue?.Description ?? string.Empty,
            LocationDescription = report?.LocationDescription ?? issue?.LocationDescription ?? string.Empty,
            Latitude = report?.Latitude ?? issue?.Latitude, Longitude = report?.Longitude ?? issue?.Longitude,
            OriginalFileName = report?.OriginalFileName ?? issue?.EvidenceOriginalFileName,
            ReferralAuthority = input?.ReferralAuthority, ReferralReferenceInput = input?.ReferralReferenceInput, ReferralNotesInput = input?.ReferralNotesInput
        };
    }

    private Guid GetUserId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : throw new InvalidOperationException("Invalid user ID.");
}
