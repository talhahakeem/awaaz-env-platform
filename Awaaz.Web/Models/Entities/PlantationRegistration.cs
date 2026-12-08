using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.Entities;

public class PlantationRegistration
{
    public Guid Id { get; set; }

    public Guid PlantationEventId { get; set; }

    public Guid VolunteerUserId { get; set; }

    public PlantationRegistrationStatus RegistrationStatus { get; set; } =
        PlantationRegistrationStatus.Registered;

    public DateTime RegisteredAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? CancelledAtUtc { get; set; }

    public PlantationEvent PlantationEvent { get; set; } = null!;

    public ApplicationUser VolunteerUser { get; set; } = null!;

    public AttendanceCheckIn? AttendanceCheckIn { get; set; }

    public ICollection<EvidenceSubmission> EvidenceSubmissions { get; set; } = [];

    public Certificate? Certificate { get; set; }
}
