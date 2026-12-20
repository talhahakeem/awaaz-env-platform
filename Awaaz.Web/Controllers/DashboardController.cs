using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Controllers;

[Authorize]
public sealed class DashboardController(ApplicationDbContext dbContext, IAuditService audit) : Controller
{
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Admin()
    {
        var now = DateTime.UtcNow;
        var unresolvedStatuses = new[]
        {
            ComplaintStatus.Pending,
            ComplaintStatus.InReview,
            ComplaintStatus.Forwarded
        };

        await LoadImpactAsync(null);
        var model = new AdminDashboardViewModel
        {
            Statistics = new DashboardStatistics
            {
                TotalUsers = await dbContext.Users.CountAsync(),
                TotalVolunteers = await dbContext.UserRoles
                    .Join(dbContext.Roles, userRole => userRole.RoleId, role => role.Id,
                        (userRole, role) => new { userRole.UserId, role.Name })
                    .CountAsync(x => x.Name == "Volunteer"),
                TotalOrganizations = await dbContext.OrganizationProfiles.CountAsync(),
                PendingOrganizations = await dbContext.OrganizationProfiles
                    .CountAsync(x => x.VerificationStatus == OrganizationVerificationStatus.Pending),
                TotalPlantationEvents = await dbContext.PlantationEvents.CountAsync(),
                PendingPlantationEvents = await dbContext.PlantationEvents
                    .CountAsync(x => x.ApprovalStatus == PlantationEventApprovalStatus.PendingApproval),
                TotalNoiseReports = await dbContext.NoiseReports.CountAsync(),
                TotalPlantationIssues = await dbContext.PlantationIssues.CountAsync(),
                UnresolvedComplaints = await dbContext.Complaints
                    .CountAsync(x => unresolvedStatuses.Contains(x.Status))
            },
            RecentUsers = await dbContext.Users
                .AsNoTracking()
                .OrderByDescending(x => x.CreatedAtUtc)
                .Take(5)
                .Select(x => new RecentUserViewModel
                {
                    FullName = x.FullName,
                    Email = x.Email ?? string.Empty,
                    CreatedAtUtc = x.CreatedAtUtc
                })
                .ToListAsync(),
            RecentComplaints = await dbContext.Complaints
                .AsNoTracking()
                .OrderByDescending(x => x.CreatedAtUtc)
                .Take(5)
                .Select(x => new RecentComplaintViewModel
                {
                    ComplaintReference = x.ComplaintReference,
                    Status = x.Status,
                    CreatedAtUtc = x.CreatedAtUtc,
                    SourceType = x.SourceType == ComplaintSourceType.PlantationIssue
                        ? "Plantation issue"
                        : "Noise report"
                })
                .ToListAsync(),
            PendingOrganizations = await dbContext.OrganizationProfiles
                .AsNoTracking()
                .Where(x => x.VerificationStatus == OrganizationVerificationStatus.Pending)
                .OrderBy(x => x.CreatedAtUtc)
                .Take(5)
                .Select(x => new PendingOrganizationViewModel
                {
                    Id = x.Id,
                    OrganizationName = x.OrganizationName,
                    ContactEmail = x.ContactEmail,
                    CreatedAtUtc = x.CreatedAtUtc
                })
                .ToListAsync(),
            PendingEvents = await dbContext.PlantationEvents
                .AsNoTracking()
                .Where(x => x.ApprovalStatus == PlantationEventApprovalStatus.PendingApproval)
                .OrderBy(x => x.StartAtUtc)
                .Take(5)
                .Select(x => new PendingEventViewModel
                {
                    Title = x.Title,
                    OrganizationName = x.OrganizationProfile.OrganizationName,
                    StartAtUtc = x.StartAtUtc
                })
                .ToListAsync()
        };

        return View(model);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewOrganization(Guid id, OrganizationVerificationStatus status, string? remarks)
    {
        if (status is not OrganizationVerificationStatus.Approved and not OrganizationVerificationStatus.Rejected)
        {
            TempData["ErrorMessage"] = "Choose approve or reject for this organization application.";
            return RedirectToAction(nameof(Admin));
        }

        var profile = await dbContext.OrganizationProfiles.SingleOrDefaultAsync(x => x.Id == id);
        if (profile is null) return NotFound();
        if (profile.VerificationStatus != OrganizationVerificationStatus.Pending)
        {
            TempData["ErrorMessage"] = "This organization application has already been reviewed.";
            return RedirectToAction(nameof(Admin));
        }

        if (status == OrganizationVerificationStatus.Rejected && string.IsNullOrWhiteSpace(remarks))
        {
            TempData["ErrorMessage"] = "A reason is required when rejecting an organization application.";
            return RedirectToAction(nameof(Admin));
        }

        var actorId = GetCurrentUserId();
        profile.VerificationStatus = status;
        profile.VerificationRemarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();
        profile.VerifiedByUserId = actorId;
        profile.VerifiedAtUtc = DateTime.UtcNow;
        profile.UpdatedAtUtc = DateTime.UtcNow;
        audit.Add(status == OrganizationVerificationStatus.Approved ? "OrganizationApproved" : "OrganizationRejected",
            "OrganizationProfile", profile.Id,
            status == OrganizationVerificationStatus.Approved
                ? "Organization application approved."
                : "Organization application rejected.", User);
        await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["StatusMessage"] = status == OrganizationVerificationStatus.Approved
            ? "Organization application approved."
            : "Organization application rejected.";
        return RedirectToAction(nameof(Admin));
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> MapOverview()
    {
        var events = await dbContext.PlantationEvents.AsNoTracking()
            .Where(x => x.ApprovalStatus == PlantationEventApprovalStatus.Approved &&
                        x.Latitude >= -90 && x.Latitude <= 90 && x.Longitude >= -180 && x.Longitude <= 180 &&
                        (x.Latitude != 0 || x.Longitude != 0))
            .Select(x => new { x.Title, x.OrganizationProfile.OrganizationName, x.StartAtUtc, x.Latitude, x.Longitude, x.Id })
            .OrderByDescending(x => x.StartAtUtc).Take(500)
            .ToListAsync();
        var noise = await dbContext.NoiseReports.AsNoTracking()
            .Where(x => x.Latitude >= -90 && x.Latitude <= 90 && x.Longitude >= -180 && x.Longitude <= 180 &&
                        (x.Latitude != 0 || x.Longitude != 0))
            .Select(x => new { x.NoiseCategory.Name, x.CreatedAtUtc, x.Latitude, x.Longitude, ComplaintId = x.Complaint == null ? (Guid?)null : x.Complaint.Id })
            .OrderByDescending(x => x.CreatedAtUtc).Take(500)
            .ToListAsync();
        var issues = await dbContext.PlantationIssues.AsNoTracking()
            .Where(x => x.Latitude.HasValue && x.Longitude.HasValue &&
                        x.Latitude >= -90 && x.Latitude <= 90 && x.Longitude >= -180 && x.Longitude <= 180 &&
                        (x.Latitude.Value != 0 || x.Longitude.Value != 0))
            .Select(x => new { x.Title, x.CreatedAtUtc, Latitude = x.Latitude!.Value, Longitude = x.Longitude!.Value, ComplaintId = x.Complaint == null ? (Guid?)null : x.Complaint.Id })
            .OrderByDescending(x => x.CreatedAtUtc).Take(500)
            .ToListAsync();

        static bool Valid(decimal latitude, decimal longitude) =>
            latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180 &&
            (latitude != 0 || longitude != 0);

        return Json(events.Where(x => Valid(x.Latitude, x.Longitude)).Select(x => new MapMarkerViewModel
        {
            Type = "Plantation event",
            Title = x.Title,
            Details = $"{x.StartAtUtc.ToLocalTime():dd MMM yyyy, HH:mm} | {x.OrganizationName}",
            Latitude = x.Latitude,
            Longitude = x.Longitude,
            ImageUrl = Url.Action("Cover", "PlantationEvents", new { id = x.Id }),
            DetailsUrl = Url.Action("Details", "PlantationEvents", new { id = x.Id })!,
            Color = "#198754"
        }).Concat(noise.Where(x => Valid(x.Latitude, x.Longitude)).Select(x => new MapMarkerViewModel
        {
            Type = "Noise report",
            Title = x.Name,
            Details = $"{x.CreatedAtUtc.ToLocalTime():dd MMM yyyy, HH:mm}",
            Latitude = x.Latitude,
            Longitude = x.Longitude,
            DetailsUrl = x.ComplaintId.HasValue ? Url.Action("Details", "AdminComplaints", new { id = x.ComplaintId.Value })! : Url.Action("Index", "AdminComplaints")!,
            Color = "#dc3545"
        })).Concat(issues.Where(x => Valid(x.Latitude, x.Longitude)).Select(x => new MapMarkerViewModel
        {
            Type = "Plantation issue",
            Title = x.Title,
            Details = $"{x.CreatedAtUtc.ToLocalTime():dd MMM yyyy, HH:mm}",
            Latitude = x.Latitude,
            Longitude = x.Longitude,
            DetailsUrl = x.ComplaintId.HasValue ? Url.Action("Details", "AdminComplaints", new { id = x.ComplaintId.Value })! : Url.Action("Index", "AdminComplaints")!,
            Color = "#fd7e14"
        })));
    }

    [Authorize(Roles = "Organization")]
    public async Task<IActionResult> Organization()
    {
        var userId = GetCurrentUserId();
        var profile = await dbContext.OrganizationProfiles
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId);

        if (profile is null)
        {
            return NotFound();
        }

        var eventIds = dbContext.PlantationEvents
            .Where(x => x.OrganizationProfileId == profile.Id)
            .Select(x => x.Id);

        await LoadTrendAsync(dbContext.PlantationRegistrations.Where(x => eventIds.Contains(x.PlantationEventId)));
        var model = new OrganizationDashboardViewModel
        {
            OrganizationName = profile.OrganizationName,
            VerificationStatus = profile.VerificationStatus,
            TotalEvents = await eventIds.CountAsync(),
            ApprovedEvents = await dbContext.PlantationEvents.CountAsync(
                x => x.OrganizationProfileId == profile.Id &&
                     x.ApprovalStatus == PlantationEventApprovalStatus.Approved),
            PendingEvents = await dbContext.PlantationEvents.CountAsync(
                x => x.OrganizationProfileId == profile.Id &&
                     x.ApprovalStatus == PlantationEventApprovalStatus.PendingApproval),
            TotalRegistrations = await dbContext.PlantationRegistrations
                .CountAsync(x => eventIds.Contains(x.PlantationEventId)),
            AttendanceCheckIns = await dbContext.AttendanceCheckIns
                .CountAsync(x => eventIds.Contains(x.PlantationRegistration.PlantationEventId)),
            PendingEvidenceSubmissions = await dbContext.EvidenceSubmissions
                .CountAsync(x => eventIds.Contains(x.PlantationRegistration.PlantationEventId) &&
                                 x.EvidenceStatus == EvidenceStatus.Pending),
            RecentEvents = await dbContext.PlantationEvents
                .AsNoTracking()
                .Where(x => x.OrganizationProfileId == profile.Id)
                .OrderByDescending(x => x.CreatedAtUtc)
                .Take(8)
                .Select(x => new OrganizationEventViewModel
                {
                    Title = x.Title,
                    ApprovalStatus = x.ApprovalStatus,
                    StartAtUtc = x.StartAtUtc,
                    RegistrationCount = x.Registrations.Count
                })
                .ToListAsync()
        };

        return View(model);
    }

    [Authorize(Roles = "Volunteer")]
    public async Task<IActionResult> Volunteer()
    {
        var userId = GetCurrentUserId();
        var now = DateTime.UtcNow;
        var registrations = dbContext.PlantationRegistrations
            .Where(x => x.VolunteerUserId == userId);

        await LoadImpactAsync(userId);
        var model = new VolunteerDashboardViewModel
        {
            RegisteredEvents = await registrations.CountAsync(),
            UpcomingRegisteredEvents = await registrations.CountAsync(
                x => x.PlantationEvent.StartAtUtc >= now &&
                     x.RegistrationStatus != PlantationRegistrationStatus.Cancelled),
            CompletedParticipation = await registrations.CountAsync(
                x => x.RegistrationStatus == PlantationRegistrationStatus.Attended),
            VerifiedParticipation = await registrations.CountAsync(
                x => x.RegistrationStatus == PlantationRegistrationStatus.Attended &&
                     x.EvidenceSubmissions.Any(e => e.EvidenceStatus == EvidenceStatus.Accepted)),
            PendingEvidence = await dbContext.EvidenceSubmissions
                .CountAsync(x => x.SubmittedByUserId == userId &&
                                 x.EvidenceStatus == EvidenceStatus.Pending),
            AvailableCertificates = await dbContext.Certificates
                .CountAsync(x => x.PlantationRegistration.VolunteerUserId == userId),
            SubmittedComplaints = await dbContext.Complaints
                .CountAsync(x => x.ReporterUserId == userId),
            UpcomingEvents = await registrations
                .AsNoTracking()
                .Where(x => x.PlantationEvent.StartAtUtc >= now &&
                            x.RegistrationStatus != PlantationRegistrationStatus.Cancelled)
                .OrderBy(x => x.PlantationEvent.StartAtUtc)
                .Take(8)
                .Select(x => new VolunteerEventViewModel
                {
                    Title = x.PlantationEvent.Title,
                    OrganizationName = x.PlantationEvent.OrganizationProfile.OrganizationName,
                    StartAtUtc = x.PlantationEvent.StartAtUtc,
                    EndAtUtc = x.PlantationEvent.EndAtUtc,
                    RegistrationStatus = x.RegistrationStatus
                })
                .ToListAsync(),
            RecentParticipation = await registrations
                .AsNoTracking()
                .Where(x => x.RegistrationStatus == PlantationRegistrationStatus.Attended ||
                            x.RegistrationStatus == PlantationRegistrationStatus.NotVerified)
                .OrderByDescending(x => x.PlantationEvent.EndAtUtc)
                .Take(5)
                .Select(x => new VolunteerParticipationViewModel
                {
                    Title = x.PlantationEvent.Title,
                    EventDateUtc = x.PlantationEvent.EndAtUtc,
                    RegistrationStatus = x.RegistrationStatus,
                    HasAcceptedEvidence = x.EvidenceSubmissions
                        .Any(e => e.EvidenceStatus == EvidenceStatus.Accepted)
                })
                .ToListAsync(),
            RecentComplaints = await dbContext.Complaints
                .AsNoTracking()
                .Where(x => x.ReporterUserId == userId)
                .OrderByDescending(x => x.UpdatedAtUtc)
                .Take(5)
                .Select(x => new VolunteerComplaintViewModel
                {
                    ComplaintReference = x.ComplaintReference,
                    Status = x.Status,
                    UpdatedAtUtc = x.UpdatedAtUtc
                })
                .ToListAsync(),
            Certificates = await dbContext.Certificates
                .AsNoTracking()
                .Where(x => x.PlantationRegistration.VolunteerUserId == userId)
                .OrderByDescending(x => x.IssuedAtUtc)
                .Take(5)
                .Select(x => new VolunteerCertificateViewModel
                {
                    CertificateNumber = x.CertificateNumber,
                    EventTitle = x.PlantationRegistration.PlantationEvent.Title,
                    IssuedAtUtc = x.IssuedAtUtc
                })
                .ToListAsync()
        };

        return View(model);
    }

    private Guid GetCurrentUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId)
            ? userId
            : throw new InvalidOperationException("The authenticated user ID is invalid.");
    }

    private async Task LoadTrendAsync(IQueryable<PlantationRegistration> registrations)
    {
        var now = DateTime.UtcNow;
        var start = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-5);
        var monthly = await registrations.AsNoTracking()
            .Where(x => x.RegisteredAtUtc >= start && x.RegisteredAtUtc <= now &&
                x.RegistrationStatus != PlantationRegistrationStatus.Cancelled)
            .GroupBy(x => x.RegisteredAtUtc.Month)
            .Select(g => new { Month = g.Key, Total = g.Count() }).ToListAsync(HttpContext.RequestAborted);
        ViewData["Trend"] = Enumerable.Range(0, 6).Select(i => start.AddMonths(i))
            .ToDictionary(m => m.ToString("MMM yyyy"), m => monthly.FirstOrDefault(x => x.Month == m.Month)?.Total ?? 0);
    }

    private async Task LoadImpactAsync(Guid? volunteer)
    {
        var registrations = dbContext.PlantationRegistrations.AsNoTracking();
        var complaints = dbContext.Complaints.AsNoTracking();
        if (volunteer is Guid id)
        {
            registrations = registrations.Where(x => x.VolunteerUserId == id);
            complaints = complaints.Where(x => x.ReporterUserId == id);
        }
        await LoadTrendAsync(registrations);
        var statuses = await complaints.GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Total = g.Count() }).ToListAsync(HttpContext.RequestAborted);
        ViewData["Breakdown"] = Enum.GetValues<ComplaintStatus>().ToDictionary(
            status => status == ComplaintStatus.InReview ? "In review" : status.ToString(),
            status => statuses.FirstOrDefault(x => x.Status == status)?.Total ?? 0);
    }
}
