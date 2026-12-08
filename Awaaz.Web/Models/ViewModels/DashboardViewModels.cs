using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.ViewModels;

public sealed class AdminDashboardViewModel
{
    public DashboardStatistics Statistics { get; init; } = new();
    public IReadOnlyList<RecentUserViewModel> RecentUsers { get; init; } = [];
    public IReadOnlyList<RecentComplaintViewModel> RecentComplaints { get; init; } = [];
    public IReadOnlyList<PendingOrganizationViewModel> PendingOrganizations { get; init; } = [];
    public IReadOnlyList<PendingEventViewModel> PendingEvents { get; init; } = [];
}

public sealed class DashboardStatistics
{
    public int TotalUsers { get; init; }
    public int TotalVolunteers { get; init; }
    public int TotalOrganizations { get; init; }
    public int PendingOrganizations { get; init; }
    public int TotalPlantationEvents { get; init; }
    public int PendingPlantationEvents { get; init; }
    public int TotalNoiseReports { get; init; }
    public int TotalPlantationIssues { get; init; }
    public int UnresolvedComplaints { get; init; }
}

public sealed class RecentUserViewModel
{
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public DateTime CreatedAtUtc { get; init; }
}

public sealed class RecentComplaintViewModel
{
    public string ComplaintReference { get; init; } = string.Empty;
    public ComplaintStatus Status { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public string SourceType { get; init; } = string.Empty;
}

public sealed class PendingOrganizationViewModel
{
    public Guid Id { get; init; }
    public string OrganizationName { get; init; } = string.Empty;
    public string ContactEmail { get; init; } = string.Empty;
    public DateTime CreatedAtUtc { get; init; }
}

public sealed class PendingEventViewModel
{
    public string Title { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public DateTime StartAtUtc { get; init; }
}

public sealed class OrganizationDashboardViewModel
{
    public string OrganizationName { get; init; } = string.Empty;
    public OrganizationVerificationStatus VerificationStatus { get; init; }
    public int TotalEvents { get; init; }
    public int ApprovedEvents { get; init; }
    public int PendingEvents { get; init; }
    public int TotalRegistrations { get; init; }
    public int AttendanceCheckIns { get; init; }
    public int PendingEvidenceSubmissions { get; init; }
    public IReadOnlyList<OrganizationEventViewModel> RecentEvents { get; init; } = [];
}

public sealed class OrganizationEventViewModel
{
    public string Title { get; init; } = string.Empty;
    public PlantationEventApprovalStatus ApprovalStatus { get; init; }
    public DateTime StartAtUtc { get; init; }
    public int RegistrationCount { get; init; }
}

public sealed class VolunteerDashboardViewModel
{
    public int RegisteredEvents { get; init; }
    public int UpcomingRegisteredEvents { get; init; }
    public int CompletedParticipation { get; init; }
    public int VerifiedParticipation { get; init; }
    public int PendingEvidence { get; init; }
    public int AvailableCertificates { get; init; }
    public int SubmittedComplaints { get; init; }
    public IReadOnlyList<VolunteerEventViewModel> UpcomingEvents { get; init; } = [];
    public IReadOnlyList<VolunteerParticipationViewModel> RecentParticipation { get; init; } = [];
    public IReadOnlyList<VolunteerComplaintViewModel> RecentComplaints { get; init; } = [];
    public IReadOnlyList<VolunteerCertificateViewModel> Certificates { get; init; } = [];
}

public sealed class VolunteerEventViewModel
{
    public string Title { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public DateTime StartAtUtc { get; init; }
    public DateTime EndAtUtc { get; init; }
    public PlantationRegistrationStatus RegistrationStatus { get; init; }
}

public sealed class VolunteerParticipationViewModel
{
    public string Title { get; init; } = string.Empty;
    public DateTime EventDateUtc { get; init; }
    public PlantationRegistrationStatus RegistrationStatus { get; init; }
    public bool HasAcceptedEvidence { get; init; }
}

public sealed class VolunteerComplaintViewModel
{
    public string ComplaintReference { get; init; } = string.Empty;
    public ComplaintStatus Status { get; init; }
    public DateTime UpdatedAtUtc { get; init; }
}

public sealed class VolunteerCertificateViewModel
{
    public string CertificateNumber { get; init; } = string.Empty;
    public string EventTitle { get; init; } = string.Empty;
    public DateTime IssuedAtUtc { get; init; }
}
