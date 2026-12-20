using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Controllers;

public sealed class CertificatesController(
    ApplicationDbContext dbContext,
    IProtectedFileStorage storage,
    CertificateIssuanceService issuance) : Controller
{
    [Authorize(Roles = "Volunteer")]
    public async Task<IActionResult> Index()
    {
        var userId = GetUserId();
        // Reconcile eligible participation saved before automatic issuance was introduced,
        // and retry deferred storage failures without changing eligibility or the schema.
        var unissued = await dbContext.PlantationRegistrations.AsNoTracking()
            .Where(x => x.VolunteerUserId == userId && x.Certificate == null &&
                x.RegistrationStatus != PlantationRegistrationStatus.Cancelled &&
                x.PlantationEvent.ApprovalStatus == PlantationEventApprovalStatus.Approved &&
                x.AttendanceCheckIn != null && x.AttendanceCheckIn.GpsResult == GpsResult.WithinExpectedArea &&
                x.EvidenceSubmissions.Any(e => e.EvidenceStatus == EvidenceStatus.Accepted))
            .OrderBy(x => x.RegisteredAtUtc).Select(x => x.Id).Take(20).ToListAsync();
        foreach (var registrationId in unissued)
        {
            if (await issuance.TryIssueAsync(registrationId, User) is null)
            {
                TempData["ErrorMessage"] = "Some eligible certificates could not be issued yet. Please retry from My registrations.";
                break;
            }
        }
        var certificates = await dbContext.Certificates.AsNoTracking()
            .Where(x => x.PlantationRegistration.VolunteerUserId == userId)
            .OrderByDescending(x => x.IssuedAtUtc)
            .Select(x => new CertificateItemViewModel
            {
                Id = x.Id,
                CertificateNumber = x.CertificateNumber,
                EventTitle = x.PlantationRegistration.PlantationEvent.Title,
                OrganizationName = x.PlantationRegistration.PlantationEvent.OrganizationProfile.OrganizationName,
                EventDateUtc = x.PlantationRegistration.PlantationEvent.StartAtUtc,
                IssuedAtUtc = x.IssuedAtUtc
            }).ToListAsync();
        return View(new CertificateListViewModel { Certificates = certificates });
    }

    [Authorize(Roles = "Volunteer")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> Generate(Guid registrationId)
    {
        var userId = GetUserId();

        var registration = await dbContext.PlantationRegistrations.AsNoTracking()
            .Include(x => x.PlantationEvent)
                .ThenInclude(x => x.OrganizationProfile)
            .Include(x => x.VolunteerUser)
            .Include(x => x.AttendanceCheckIn)
            .Include(x => x.EvidenceSubmissions)
            .SingleOrDefaultAsync(x => x.Id == registrationId && x.VolunteerUserId == userId);

        if (registration is null)
        {
            return NotFound();
        }

        var existing = await dbContext.Certificates
            .SingleOrDefaultAsync(x => x.PlantationRegistrationId == registrationId);
        if (existing is not null)
        {
            return RedirectToAction(nameof(Details), new { id = existing.Id });
        }

        if (!WorkflowRules.IsCertificateEligible(registration))
        {
            TempData["ErrorMessage"] = "This participation does not yet meet all certificate requirements.";
            return RedirectToAction("MyRegistrations", "PlantationEvents");
        }

        var certificateId = await issuance.TryIssueAsync(registrationId, User);
        if (certificateId is null)
        {
            TempData["ErrorMessage"] = "Your participation is eligible. Certificate creation is temporarily unavailable; please try again.";
            return RedirectToAction("MyRegistrations", "PlantationEvents");
        }
        return RedirectToAction(nameof(Details), new { id = certificateId });
    }

    [Authorize]
    public async Task<IActionResult> Details(Guid id)
    {
        var model = await dbContext.Certificates.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new CertificateDetailsViewModel
            {
                Id = x.Id,
                CertificateNumber = x.CertificateNumber,
                EventTitle = x.PlantationRegistration.PlantationEvent.Title,
                OrganizationName = x.PlantationRegistration.PlantationEvent.OrganizationProfile.OrganizationName,
                EventDateUtc = x.PlantationRegistration.PlantationEvent.StartAtUtc,
                IssuedAtUtc = x.IssuedAtUtc,
                VolunteerName = x.PlantationRegistration.VolunteerUser.FullName
            }).SingleOrDefaultAsync();
        if (model is null || !await CanAccessAsync(model.Id))
        {
            return NotFound();
        }

        return View(model);
    }

    [Authorize]
    public async Task<IActionResult> Download(Guid id)
    {
        var certificate = await dbContext.Certificates.AsNoTracking()
            .Include(x => x.PlantationRegistration)
            .SingleOrDefaultAsync(x => x.Id == id);
        if (certificate is null ||
            (!User.IsInRole("Admin") && certificate.PlantationRegistration.VolunteerUserId != GetUserId()))
        {
            return NotFound();
        }

        var stream = await storage.OpenReadAsync(certificate.StorageKey, HttpContext.RequestAborted);
        return stream is null
            ? NotFound()
            : File(stream, "application/pdf", $"{certificate.CertificateNumber}.pdf", enableRangeProcessing: true);
    }

    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> Verify([FromQuery] string? certificateNumber)
    {
        // Never pick the first value of an ambiguous QR link.
        if (Request.Query[nameof(certificateNumber)].Count != 1 ||
            string.IsNullOrWhiteSpace(certificateNumber) || certificateNumber.Length > 100)
        {
            return View(new CertificateVerificationViewModel { IsValid = false });
        }
        var normalizedNumber = certificateNumber.Trim().ToUpperInvariant();

        var model = await dbContext.Certificates.AsNoTracking()
            .Where(x => x.CertificateNumber == normalizedNumber)
            .Select(x => new CertificateVerificationViewModel
            {
                IsValid = true,
                CertificateNumber = x.CertificateNumber,
                VolunteerName = x.PlantationRegistration.VolunteerUser.FullName,
                EventTitle = x.PlantationRegistration.PlantationEvent.Title,
                OrganizationName = x.PlantationRegistration.PlantationEvent.OrganizationProfile.OrganizationName,
                IssuedAtUtc = x.IssuedAtUtc
            }).SingleOrDefaultAsync();
        return View(model ?? new CertificateVerificationViewModel
        {
            IsValid = false,
            CertificateNumber = normalizedNumber
        });
    }

    private async Task<bool> CanAccessAsync(Guid certificateId)
    {
        if (User.IsInRole("Admin"))
        {
            return true;
        }

        var userId = GetUserId();
        return await dbContext.Certificates.AnyAsync(
            x => x.Id == certificateId && x.PlantationRegistration.VolunteerUserId == userId);
    }

    private Guid GetUserId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("The authenticated user ID is invalid.");
}
