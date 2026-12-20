using Awaaz.Web.Models.Enums;
namespace Awaaz.Web.Models.ViewModels;

public sealed class ParticipationProgressViewModel
{
    public Guid RegistrationId { get; init; }
    public Guid? CertificateId { get; init; }
    public PlantationRegistrationStatus Status { get; init; }
    public PlantationEventApprovalStatus Approval { get; init; }
    public GpsResult? Gps { get; init; }
    public bool AcceptedEvidence { get; init; }
    public bool PendingEvidence { get; init; }
    public DateTime EndAtUtc { get; init; }
    public string Message => CertificateId.HasValue ? "Certificate issued" :
        Status == PlantationRegistrationStatus.Cancelled ? "Registration cancelled" :
        Approval != PlantationEventApprovalStatus.Approved ? "Pending event approval" :
        Gps != GpsResult.WithinExpectedArea ? (DateTime.UtcNow > EndAtUtc ?
            "GPS check-in missing or unverified; the event check-in window has closed." : "Pending within-area GPS check-in") :
        AcceptedEvidence ? "Certificate ready — issue or retry below" :
        PendingEvidence ? "Pending evidence review" : "Pending evidence — upload a photo or replace rejected evidence";
}
