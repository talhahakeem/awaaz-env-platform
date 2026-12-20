using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace Awaaz.Web.Controllers;

public sealed class PlantationEventsController(ApplicationDbContext dbContext, INotificationService notifications) : Controller
{
    [AllowAnonymous]
    public async Task<IActionResult> Index(int page = 1, int pageSize = 12)
    {
        (page, pageSize) = PaginationRules.Normalize(page, pageSize);
        var now = DateTime.UtcNow;
        var query = dbContext.PlantationEvents
            .AsNoTracking()
            .Where(x => x.ApprovalStatus == PlantationEventApprovalStatus.Approved &&
                        x.EndAtUtc > now);
        var totalCount = await query.CountAsync();
        var events = await query
            .OrderBy(x => x.StartAtUtc)
            .Select(x => new EventDetailsViewModel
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
                ActiveRegistrationCount = x.Registrations.Count(r =>
                    r.RegistrationStatus != PlantationRegistrationStatus.Cancelled)
            })
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return View(new PagedList<EventDetailsViewModel> { Items = events, Page = page, PageSize = pageSize, TotalCount = totalCount });
    }

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Cover(Guid id, [FromServices] EventCoverStore covers, CancellationToken token, int? artwork = null)
    {
        var admin = User.IsInRole("Admin");
        var owner = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) && User.IsInRole("Organization");
        if (!await dbContext.PlantationEvents.AsNoTracking().AnyAsync(x => x.Id == id &&
            (x.ApprovalStatus == PlantationEventApprovalStatus.Approved || admin ||
             (owner && x.OrganizationProfile.UserId == userId)), token)) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=120";
        var cover = await covers.ReadAsync(id, token);
        var fallback = artwork is >= 0 and <= 3 ? artwork.Value : id.ToByteArray().Sum(x => x) % 4;
        return cover is null ? Redirect($"~/images/cover-{fallback}.webp") : File(cover.Value.Content, cover.Value.Type);
    }

    [AllowAnonymous]
    public async Task<IActionResult> Details(Guid id)
    {
        var item = await BuildDetailsAsync(id);
        return item is null ? NotFound() : View(item);
    }

    [Authorize(Roles = "Volunteer")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> Register(Guid id)
    {
        return await dbContext.Database.CreateExecutionStrategy().ExecuteAsync(() =>
        {
            dbContext.ChangeTracker.Clear();
            return RegisterCoreAsync(id);
        });
    }

    private async Task<IActionResult> RegisterCoreAsync(Guid id)
    {
        var userId = GetCurrentUserId();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable);

        var plantationEvent = await dbContext.PlantationEvents
            .SingleOrDefaultAsync(x => x.Id == id);
        if (plantationEvent is null)
        {
            return NotFound();
        }

        var now = DateTime.UtcNow;
        if (plantationEvent.ApprovalStatus != PlantationEventApprovalStatus.Approved ||
            plantationEvent.StartAtUtc <= now)
        {
            TempData["ErrorMessage"] = "This event is no longer open for registration.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var existing = await dbContext.PlantationRegistrations
            .SingleOrDefaultAsync(x => x.PlantationEventId == id && x.VolunteerUserId == userId);
        if (existing is not null && existing.RegistrationStatus != PlantationRegistrationStatus.Cancelled)
        {
            TempData["ErrorMessage"] = "You are already registered for this event.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var activeCount = await dbContext.PlantationRegistrations
            .CountAsync(x => x.PlantationEventId == id &&
                             x.RegistrationStatus != PlantationRegistrationStatus.Cancelled);
        if (!WorkflowRules.CanRegister(existing?.RegistrationStatus, activeCount, plantationEvent.Capacity))
        {
            TempData["ErrorMessage"] = "This event has reached its volunteer capacity.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (existing is null)
        {
            dbContext.PlantationRegistrations.Add(new PlantationRegistration
            {
                Id = Guid.NewGuid(),
                PlantationEventId = id,
                VolunteerUserId = userId,
                RegistrationStatus = PlantationRegistrationStatus.Registered,
                RegisteredAtUtc = now
            });
        }
        else
        {
            existing.RegistrationStatus = PlantationRegistrationStatus.Registered;
            existing.RegisteredAtUtc = now;
            existing.CancelledAtUtc = null;
        }

        try
        {
            await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateException exception) when
            (exception.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 })
        {
            await transaction.RollbackAsync(CancellationToken.None);
            TempData["ErrorMessage"] = "Another registration used the last place, or your registration was recorded already. Please refresh and check event availability.";
            return RedirectToAction(nameof(Details), new { id });
        }
        await transaction.CommitAsync();
        await notifications.CreateAsync(userId, "PlantationRegistrationCompleted",
            "Event registration completed", $"You are registered for \"{plantationEvent.Title}\".",
            "PlantationEvent", plantationEvent.Id);
        TempData["StatusMessage"] = "You are registered for this plantation event.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = "Volunteer")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelRegistration(Guid id)
    {
        var userId = GetCurrentUserId();
        var registration = await dbContext.PlantationRegistrations
            .Include(x => x.PlantationEvent)
            .SingleOrDefaultAsync(x => x.Id == id && x.VolunteerUserId == userId);
        if (registration is null)
        {
            return NotFound();
        }

        if (registration.PlantationEvent.StartAtUtc <= DateTime.UtcNow ||
            registration.RegistrationStatus == PlantationRegistrationStatus.Cancelled)
        {
            TempData["ErrorMessage"] = "This registration can no longer be cancelled.";
            return RedirectToAction(nameof(MyRegistrations));
        }

        registration.RegistrationStatus = PlantationRegistrationStatus.Cancelled;
        registration.CancelledAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();
        await notifications.CreateAsync(userId, "PlantationRegistrationCancelled",
            "Event registration cancelled", $"Your registration for \"{registration.PlantationEvent.Title}\" was cancelled.",
            "PlantationEvent", registration.PlantationEventId);
        TempData["StatusMessage"] = "Your registration was cancelled.";
        return RedirectToAction(nameof(MyRegistrations));
    }

    [Authorize(Roles = "Volunteer")]
    public async Task<IActionResult> MyRegistrations()
    {
        var userId = GetCurrentUserId();
        var now = DateTime.UtcNow;
        var registrations = await dbContext.PlantationRegistrations
            .AsNoTracking()
            .Where(x => x.VolunteerUserId == userId)
            .OrderByDescending(x => x.RegisteredAtUtc)
            .Select(x => new VolunteerRegistrationItemViewModel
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
                EventId = x.PlantationEventId,
                EventTitle = x.PlantationEvent.Title,
                OrganizationName = x.PlantationEvent.OrganizationProfile.OrganizationName,
                Status = x.RegistrationStatus,
                StartAtUtc = x.PlantationEvent.StartAtUtc,
                CertificateId = x.Certificate == null ? null : x.Certificate.Id,
                EligibleForCertificate = x.RegistrationStatus != PlantationRegistrationStatus.Cancelled &&
                    x.PlantationEvent.ApprovalStatus == PlantationEventApprovalStatus.Approved &&
                    x.AttendanceCheckIn != null && x.AttendanceCheckIn.GpsResult == GpsResult.WithinExpectedArea &&
                    x.EvidenceSubmissions.Any(e => e.EvidenceStatus == EvidenceStatus.Accepted),
                CanCancel = x.RegistrationStatus != PlantationRegistrationStatus.Cancelled &&
                            x.PlantationEvent.StartAtUtc > now
            })
            .ToListAsync();

        return View(new VolunteerRegistrationListViewModel { Registrations = registrations });
    }

    private async Task<EventDetailsViewModel?> BuildDetailsAsync(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var userGuid = Guid.TryParse(userId, out var parsed) ? parsed : (Guid?)null;
        var now = DateTime.UtcNow;
        return await dbContext.PlantationEvents
            .AsNoTracking()
            .Where(x => x.Id == id &&
                        x.ApprovalStatus == PlantationEventApprovalStatus.Approved)
            .Select(x => new EventDetailsViewModel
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
                ActiveRegistrationCount = x.Registrations.Count(r =>
                    r.RegistrationStatus != PlantationRegistrationStatus.Cancelled),
                IsRegistered = userGuid.HasValue && x.Registrations.Any(r =>
                    r.VolunteerUserId == userGuid &&
                    r.RegistrationStatus != PlantationRegistrationStatus.Cancelled),
                CanRegister = userGuid.HasValue && x.StartAtUtc > now &&
                    x.Registrations.Count(r => r.RegistrationStatus != PlantationRegistrationStatus.Cancelled) < x.Capacity
            })
            .SingleOrDefaultAsync();
    }

    private Guid GetCurrentUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id)
            ? id
            : throw new InvalidOperationException("The authenticated user ID is invalid.");
    }
}
