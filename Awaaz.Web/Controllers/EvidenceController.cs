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

public sealed class EvidenceController(
    ApplicationDbContext dbContext,
    IProtectedFileStorage storage,
    INotificationService notifications,
    CertificateIssuanceService issuance,
    TimeProvider clock,
    ILogger<EvidenceController> logger) : Controller
{
    private const long MultipartLimit = 52_559_872;
    [Authorize(Roles = "Volunteer")]
    [HttpGet]
    public async Task<IActionResult> Upload(Guid registrationId)
    {
        var model = await GetVolunteerRegistrationAsync(registrationId);
        return model is null ? NotFound() : View(model);
    }

    [Authorize(Roles = "Volunteer")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MultipartLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = MultipartLimit)]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> Upload(Guid registrationId, EvidenceUploadViewModel model)
    {
        var registration = await dbContext.PlantationRegistrations
            .Include(x => x.PlantationEvent)
            .SingleOrDefaultAsync(x => x.Id == registrationId &&
                                       x.VolunteerUserId == GetUserId() &&
                                       x.RegistrationStatus != PlantationRegistrationStatus.Cancelled);
        if (registration is null)
        {
            return NotFound();
        }

        if (model.Photo is null)
        {
            ModelState.AddModelError(nameof(model.Photo), "Choose an image to upload.");
            return View(await GetVolunteerRegistrationAsync(registrationId));
        }

        string? uploadedKey = null;
        try
        {
            await using var stream = model.Photo.OpenReadStream();
            var stored = await storage.SaveImageAsync(
                stream, model.Photo.FileName, model.Photo.ContentType, model.Photo.Length, HttpContext.RequestAborted);
            uploadedKey = stored.StorageKey;
            dbContext.EvidenceSubmissions.Add(new EvidenceSubmission
            {
                Id = Guid.NewGuid(),
                PlantationRegistrationId = registration.Id,
                SubmittedByUserId = GetUserId(),
                StorageKey = stored.StorageKey,
                OriginalFileName = stored.OriginalFileName,
                ContentType = stored.ContentType,
                FileSizeBytes = stored.Length,
                EvidenceStatus = EvidenceStatus.Pending,
                SubmittedAtUtc = clock.GetUtcNow().UtcDateTime
            });
            await ProtectedUploadCleanup.PersistWithCompensationAsync(storage, uploadedKey,
                () => dbContext.SaveChangesAsync(HttpContext.RequestAborted), logger, CancellationToken.None);
        }
        catch (InvalidDataException ex)
        {
            await ProtectedUploadCleanup.DeleteAfterFailureAsync(storage, uploadedKey, logger, CancellationToken.None);
            ModelState.AddModelError(nameof(model.Photo), ex.Message);
            return View(await GetVolunteerRegistrationAsync(registrationId));
        }

        TempData["StatusMessage"] = "Your photo evidence was submitted for review.";
        return RedirectToAction(nameof(History), new { registrationId });
    }

    [Authorize(Roles = "Volunteer")]
    public async Task<IActionResult> History(Guid registrationId)
    {
        var model = await dbContext.PlantationRegistrations.AsNoTracking()
            .Where(x => x.Id == registrationId && x.VolunteerUserId == GetUserId())
            .Select(x => new EvidenceHistoryViewModel
            {
                Progress = new ParticipationProgressViewModel
                {
                    RegistrationId = x.Id, CertificateId = x.Certificate == null ? null : x.Certificate.Id,
                    Status = x.RegistrationStatus, Approval = x.PlantationEvent.ApprovalStatus,
                    Gps = x.AttendanceCheckIn == null ? null : x.AttendanceCheckIn.GpsResult,
                    AcceptedEvidence = x.EvidenceSubmissions.Any(e => e.EvidenceStatus == EvidenceStatus.Accepted),
                    PendingEvidence = x.EvidenceSubmissions.Any(e => e.EvidenceStatus == EvidenceStatus.Pending),
                    EndAtUtc = x.PlantationEvent.EndAtUtc
                },
                RegistrationId = x.Id,
                EventTitle = x.PlantationEvent.Title,
                Items = x.EvidenceSubmissions.OrderByDescending(e => e.SubmittedAtUtc)
                    .Select(e => new EvidenceHistoryItemViewModel
                    {
                        Id = e.Id,
                        OriginalFileName = e.OriginalFileName,
                        FileSizeBytes = e.FileSizeBytes,
                        Status = e.EvidenceStatus,
                        ReviewRemarks = e.ReviewRemarks,
                        SubmittedAtUtc = e.SubmittedAtUtc,
                        ReviewedAtUtc = e.ReviewedAtUtc
                    }).ToList()
            }).SingleOrDefaultAsync();
        return model is null ? NotFound() : View(model);
    }

    [Authorize]
    public async Task<IActionResult> Download(Guid id)
    {
        var evidence = await dbContext.EvidenceSubmissions.AsNoTracking()
            .Include(x => x.PlantationRegistration)
                .ThenInclude(x => x.PlantationEvent)
                    .ThenInclude(x => x.OrganizationProfile)
            .SingleOrDefaultAsync(x => x.Id == id);
        if (evidence is null || !await CanAccessAsync(evidence))
        {
            return NotFound();
        }

        var stream = await storage.OpenReadAsync(evidence.StorageKey, HttpContext.RequestAborted);
        return stream is null
            ? NotFound()
            : File(stream, evidence.ContentType, evidence.OriginalFileName, enableRangeProcessing: true);
    }

    [Authorize(Roles = "Organization")]
    public async Task<IActionResult> Pending()
    {
        var userId = GetUserId();
        var items = await dbContext.EvidenceSubmissions.AsNoTracking()
            .Where(x => x.EvidenceStatus == EvidenceStatus.Pending &&
                        x.PlantationRegistration.PlantationEvent.OrganizationProfile.UserId == userId)
            .OrderBy(x => x.SubmittedAtUtc)
            .Select(x => new PendingEvidenceItemViewModel
            {
                Id = x.Id,
                EventTitle = x.PlantationRegistration.PlantationEvent.Title,
                VolunteerName = x.SubmittedByUser.FullName,
                OriginalFileName = x.OriginalFileName,
                SubmittedAtUtc = x.SubmittedAtUtc
            }).ToListAsync();
        return View(new PendingEvidenceViewModel { Items = items });
    }

    [Authorize(Roles = "Organization")]
    public async Task<IActionResult> Review(Guid id)
    {
        var model = await GetOrganizationEvidenceAsync(id);
        return model is null ? NotFound() : View(model);
    }

    [Authorize(Roles = "Organization")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(Guid id, EvidenceReviewViewModel model)
    {
        var evidence = await dbContext.EvidenceSubmissions
            .Include(x => x.PlantationRegistration)
                .ThenInclude(x => x.PlantationEvent)
            .SingleOrDefaultAsync(x => x.Id == id &&
                x.PlantationRegistration.PlantationEvent.OrganizationProfile.UserId == GetUserId());
        if (evidence is null)
        {
            return NotFound();
        }

        if (model.Status == EvidenceStatus.Rejected && string.IsNullOrWhiteSpace(model.ReviewRemarks))
        {
            ModelState.AddModelError(nameof(model.ReviewRemarks), "A rejection reason is required.");
        }

        if (!ModelState.IsValid)
        {
            var invalidModel = await GetOrganizationEvidenceAsync(id);
            if (invalidModel is not null)
            {
                invalidModel.ReviewRemarks = model.ReviewRemarks;
            }
            return View(invalidModel);
        }

        if (model.Status is not EvidenceStatus.Accepted and not EvidenceStatus.Rejected)
        {
            ModelState.AddModelError(nameof(model.Status), "Choose Accept or Reject.");
            return View(await GetOrganizationEvidenceAsync(id));
        }

        evidence.EvidenceStatus = model.Status;
        evidence.ReviewRemarks = string.IsNullOrWhiteSpace(model.ReviewRemarks)
            ? null
            : model.ReviewRemarks.Trim();
        evidence.ReviewedByUserId = GetUserId();
        evidence.ReviewedAtUtc = clock.GetUtcNow().UtcDateTime;
        await dbContext.SaveChangesAsync();
        if (model.Status == EvidenceStatus.Accepted)
            await issuance.TryIssueAsync(evidence.PlantationRegistrationId, User);
        var outcome = model.Status == EvidenceStatus.Accepted ? "accepted" : "rejected";
        var reason = evidence.ReviewRemarks is null ? string.Empty : $" Reason: {evidence.ReviewRemarks}";
        await notifications.CreateAsync(evidence.SubmittedByUserId, $"Evidence{model.Status}",
            $"Evidence {outcome}",
            $"Your evidence for \"{evidence.PlantationRegistration.PlantationEvent.Title}\" was {outcome}.{reason}",
            "EvidenceSubmission", evidence.Id);
        TempData["StatusMessage"] = "Evidence review saved.";
        return RedirectToAction(nameof(Pending));
    }

    private async Task<EvidenceUploadViewModel?> GetVolunteerRegistrationAsync(Guid registrationId) =>
        await dbContext.PlantationRegistrations.AsNoTracking()
            .Where(x => x.Id == registrationId && x.VolunteerUserId == GetUserId() &&
                        x.RegistrationStatus != PlantationRegistrationStatus.Cancelled)
            .Select(x => new EvidenceUploadViewModel
            {
                RegistrationId = x.Id,
                EventTitle = x.PlantationEvent.Title
            }).SingleOrDefaultAsync();

    private async Task<EvidenceReviewViewModel?> GetOrganizationEvidenceAsync(Guid id) =>
        await dbContext.EvidenceSubmissions.AsNoTracking()
            .Where(x => x.Id == id &&
                        x.PlantationRegistration.PlantationEvent.OrganizationProfile.UserId == GetUserId())
            .Select(x => new EvidenceReviewViewModel
            {
                Id = x.Id,
                EventTitle = x.PlantationRegistration.PlantationEvent.Title,
                VolunteerName = x.SubmittedByUser.FullName,
                OriginalFileName = x.OriginalFileName,
                ContentType = x.ContentType,
                FileSizeBytes = x.FileSizeBytes,
                Status = x.EvidenceStatus,
                ReviewRemarks = x.ReviewRemarks
            }).SingleOrDefaultAsync();

    private async Task<bool> CanAccessAsync(EvidenceSubmission evidence)
    {
        if (User.IsInRole("Admin"))
        {
            return true;
        }

        var userId = GetUserId();
        return evidence.SubmittedByUserId == userId ||
               User.IsInRole("Organization") &&
               evidence.PlantationRegistration.PlantationEvent.OrganizationProfile.UserId == userId;
    }

    private Guid GetUserId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("The authenticated user ID is invalid.");
}
