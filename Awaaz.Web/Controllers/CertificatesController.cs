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

public sealed class CertificatesController(
    ApplicationDbContext dbContext,
    CertificatePdfService pdfService,
    IProtectedFileStorage storage,
    INotificationService notifications,
    IAuditService audit,
    ILogger<CertificatesController> logger) : Controller
{
    [Authorize(Roles = "Volunteer")]
    public async Task<IActionResult> Index()
    {
        var userId = GetUserId();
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

        var issuedAtUtc = DateTime.UtcNow;
        var certificateNumber = $"AWAAZ-{issuedAtUtc:yyyy}-{Guid.NewGuid():N}".ToUpperInvariant();
        var pdf = pdfService.Generate(
            registration.VolunteerUser.FullName,
            registration.PlantationEvent.Title,
            registration.PlantationEvent.StartAtUtc,
            registration.PlantationEvent.OrganizationProfile.OrganizationName,
            certificateNumber,
            issuedAtUtc);

        await using var pdfStream = new MemoryStream(pdf);
        var stored = await storage.SaveAsync(
            pdfStream, ".pdf", $"{certificateNumber}.pdf", "application/pdf", pdf.LongLength,
            HttpContext.RequestAborted);

        var certificate = new Certificate
        {
            Id = Guid.NewGuid(),
            PlantationRegistrationId = registrationId,
            CertificateNumber = certificateNumber,
            StorageKey = stored.StorageKey,
            IssuedAtUtc = issuedAtUtc,
            IssuedByUserId = userId
        };
        dbContext.Certificates.Add(certificate);
        audit.Add("CertificateIssued", "Certificate", certificate.Id,
            "Participation certificate issued after eligibility checks.", User);
        // Save certificate and audit together. The unique registration index arbitrates concurrent requests.
        try
        {
            await ProtectedUploadCleanup.PersistWithCompensationAsync(storage, stored.StorageKey,
                () => dbContext.SaveChangesAsync(HttpContext.RequestAborted), logger, CancellationToken.None);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            var winner = await dbContext.Certificates.AsNoTracking()
                .SingleOrDefaultAsync(x => x.PlantationRegistrationId == registrationId);
            if (winner is null) throw;
            return RedirectToAction(nameof(Details), new { id = winner.Id });
        }
        await notifications.CreateAsync(userId, "CertificateIssued",
            "Certificate issued",
            $"Your certificate for \"{registration.PlantationEvent.Title}\" is ready.",
            "Certificate", certificate.Id);
        TempData["StatusMessage"] = "Your certificate was generated successfully.";
        return RedirectToAction(nameof(Details), new { id = certificate.Id });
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
    public async Task<IActionResult> Verify(string? certificateNumber)
    {
        var normalizedNumber = certificateNumber?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedNumber))
        {
            return View(new CertificateVerificationViewModel { IsValid = false });
        }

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
