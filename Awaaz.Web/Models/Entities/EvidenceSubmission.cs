using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.Entities;

public class EvidenceSubmission
{
    public Guid Id { get; set; }

    public Guid PlantationRegistrationId { get; set; }

    public Guid SubmittedByUserId { get; set; }

    public string StorageKey { get; set; } = string.Empty;

    public string OriginalFileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    public EvidenceStatus EvidenceStatus { get; set; } = EvidenceStatus.Pending;

    public string? ReviewRemarks { get; set; }

    public Guid? ReviewedByUserId { get; set; }

    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? ReviewedAtUtc { get; set; }

    public PlantationRegistration PlantationRegistration { get; set; } = null!;

    public ApplicationUser SubmittedByUser { get; set; } = null!;

    public ApplicationUser? ReviewedByUser { get; set; }
}
