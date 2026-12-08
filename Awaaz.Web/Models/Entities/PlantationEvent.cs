using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.Entities;

public class PlantationEvent
{
    public Guid Id { get; set; }

    public Guid OrganizationProfileId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateTime StartAtUtc { get; set; }

    public DateTime EndAtUtc { get; set; }

    public string LocationDescription { get; set; } = string.Empty;

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public int Capacity { get; set; }

    public PlantationEventApprovalStatus ApprovalStatus { get; set; } =
        PlantationEventApprovalStatus.Draft;

    public string? ApprovalRemarks { get; set; }

    public Guid? ReviewedByUserId { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public OrganizationProfile OrganizationProfile { get; set; } = null!;

    public ApplicationUser? ReviewedByUser { get; set; }

    public ICollection<PlantationRegistration> Registrations { get; set; } = [];

    public ICollection<PlantationIssue> PlantationIssues { get; set; } = [];
}
