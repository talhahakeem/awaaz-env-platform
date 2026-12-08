using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.Entities;

public class Complaint
{
    public Guid Id { get; set; }

    public string ComplaintReference { get; set; } = string.Empty;

    public Guid ReporterUserId { get; set; }

    public ComplaintSourceType SourceType { get; set; }

    public Guid? PlantationIssueId { get; set; }

    public Guid? NoiseReportId { get; set; }

    public ComplaintStatus Status { get; set; } = ComplaintStatus.Pending;

    public string CurrentRemarks { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? ClosedAtUtc { get; set; }

    public ApplicationUser ReporterUser { get; set; } = null!;

    public PlantationIssue? PlantationIssue { get; set; }

    public NoiseReport? NoiseReport { get; set; }

    public ICollection<ComplaintHistory> History { get; set; } = [];

    public ICollection<ComplaintReferral> Referrals { get; set; } = [];
}
