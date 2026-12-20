using System.ComponentModel.DataAnnotations;
using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.ViewModels;

public sealed class CheckInViewModel
{
    public Guid RegistrationId { get; init; }
    public string EventTitle { get; init; } = string.Empty;
    public DateTime StartAtUtc { get; init; }
    public DateTime EndAtUtc { get; init; }
    public decimal EventLatitude { get; init; }
    public decimal EventLongitude { get; init; }
    public bool AlreadyCheckedIn { get; init; }
    public GpsResult? ExistingResult { get; init; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    [StringLength(1000)]
    public string? Notes { get; set; }
}

public sealed class EvidenceUploadViewModel
{
    public Guid RegistrationId { get; init; }
    public string EventTitle { get; init; } = string.Empty;

    [Required]
    [Display(Name = "Plantation photo")]
    public IFormFile? Photo { get; set; }
}

public sealed class EvidenceHistoryViewModel
{
    public ParticipationProgressViewModel Progress { get; init; } = new();
    public Guid RegistrationId { get; init; }
    public string EventTitle { get; init; } = string.Empty;
    public IReadOnlyList<EvidenceHistoryItemViewModel> Items { get; init; } = [];
}

public sealed class EvidenceHistoryItemViewModel
{
    public Guid Id { get; init; }
    public string OriginalFileName { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public EvidenceStatus Status { get; init; }
    public string? ReviewRemarks { get; init; }
    public DateTime SubmittedAtUtc { get; init; }
    public DateTime? ReviewedAtUtc { get; init; }
}

public sealed class PendingEvidenceViewModel
{
    public IReadOnlyList<PendingEvidenceItemViewModel> Items { get; init; } = [];
}

public sealed class PendingEvidenceItemViewModel
{
    public Guid Id { get; init; }
    public string EventTitle { get; init; } = string.Empty;
    public string VolunteerName { get; init; } = string.Empty;
    public string OriginalFileName { get; init; } = string.Empty;
    public DateTime SubmittedAtUtc { get; init; }
}

public sealed class EvidenceReviewViewModel
{
    public Guid Id { get; init; }
    public string EventTitle { get; init; } = string.Empty;
    public string VolunteerName { get; init; } = string.Empty;
    public string OriginalFileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public EvidenceStatus Status { get; init; }
    [StringLength(2000)]
    public string? ReviewRemarks { get; set; }
}
