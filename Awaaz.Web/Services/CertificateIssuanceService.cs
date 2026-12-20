using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Services;

public sealed class CertificateIssuanceService(
    ApplicationDbContext dbContext, CertificatePdfService pdfService,
    IProtectedFileStorage storage, INotificationService notifications,
    IAuditService audit, TimeProvider clock, ILogger<CertificateIssuanceService> logger)
{
    public async Task<Guid?> TryIssueAsync(Guid registrationId, ClaimsPrincipal actor)
    {
        try { return await IssueAsync(registrationId, actor); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Do not turn a saved attendance/review into an error page or leak provider details.
            logger.LogWarning("Certificate issuance deferred for registration {RegistrationId} ({FailureType})",
                registrationId, ex.GetType().Name);
            foreach (var entry in dbContext.ChangeTracker.Entries().Where(e => e.State == EntityState.Added && (e.Entity is Certificate || e.Entity is AuditLog)).ToList())
                entry.State = EntityState.Detached;
            return null;
        }
    }

    private async Task<Guid?> IssueAsync(Guid registrationId, ClaimsPrincipal actor)
    {
        var existing = await dbContext.Certificates.AsNoTracking()
            .SingleOrDefaultAsync(x => x.PlantationRegistrationId == registrationId);
        if (existing is not null) return existing.Id;
        var registration = await dbContext.PlantationRegistrations.AsNoTracking()
            .Include(x => x.PlantationEvent).ThenInclude(x => x.OrganizationProfile)
            .Include(x => x.VolunteerUser).Include(x => x.AttendanceCheckIn)
            .Include(x => x.EvidenceSubmissions).SingleOrDefaultAsync(x => x.Id == registrationId);
        if (registration is null || !WorkflowRules.IsCertificateEligible(registration)) return null;
        var actorId = Guid.Parse(actor.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var issuedAtUtc = clock.GetUtcNow().UtcDateTime;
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
            CancellationToken.None);

        var certificate = new Certificate
        {
            Id = Guid.NewGuid(),
            PlantationRegistrationId = registrationId,
            CertificateNumber = certificateNumber,
            StorageKey = stored.StorageKey,
            IssuedAtUtc = issuedAtUtc,
            IssuedByUserId = actorId
        };
        dbContext.Certificates.Add(certificate);
        audit.Add("CertificateIssued", "Certificate", certificate.Id,
            "Participation certificate issued after eligibility checks.", actor);
        // Save certificate and audit together. The unique registration index arbitrates concurrent requests.
        try
        {
            await ProtectedUploadCleanup.PersistWithCompensationAsync(storage, stored.StorageKey,
                () => dbContext.SaveChangesAsync(CancellationToken.None), logger, CancellationToken.None);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            foreach (var entry in dbContext.ChangeTracker.Entries().Where(e => e.State == EntityState.Added &&
                (e.Entity is Certificate || e.Entity is AuditLog)).ToList())
                entry.State = EntityState.Detached;
            var winner = await dbContext.Certificates.AsNoTracking()
                .SingleOrDefaultAsync(x => x.PlantationRegistrationId == registrationId);
            if (winner is null) throw;
            return winner.Id;
        }
        try
        {
            await notifications.CreateAsync(registration.VolunteerUserId, "CertificateIssued",
                "Certificate issued",
                $"Your certificate for \"{registration.PlantationEvent.Title}\" is ready.",
                "Certificate", certificate.Id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The durable certificate is still successful if its notification cannot be saved.
            logger.LogWarning("Certificate notification deferred for {CertificateId} ({FailureType})",
                certificate.Id, ex.GetType().Name);
            foreach (var entry in dbContext.ChangeTracker.Entries<InAppNotification>()
                .Where(e => e.State == EntityState.Added).ToList()) entry.State = EntityState.Detached;
        }
        return certificate.Id;
    }
}
