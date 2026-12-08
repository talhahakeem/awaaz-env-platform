using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.Entities;

public class PlantationIssue
{
    public Guid Id { get; set; }

    public Guid? PlantationEventId { get; set; }

    public Guid ReporterUserId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    public string LocationDescription { get; set; } = string.Empty;

    public string? EvidenceStorageKey { get; set; }

    public string? EvidenceOriginalFileName { get; set; }

    public string? EvidenceContentType { get; set; }

    public long? EvidenceFileSizeBytes { get; set; }

    public PlantationIssueStatus Status { get; set; } = PlantationIssueStatus.Reported;

    public string? ReviewRemarks { get; set; }

    public Guid? ReviewedByUserId { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public PlantationEvent? PlantationEvent { get; set; }

    public ApplicationUser ReporterUser { get; set; } = null!;

    public ApplicationUser? ReviewedByUser { get; set; }

    public Complaint? Complaint { get; set; }
}
