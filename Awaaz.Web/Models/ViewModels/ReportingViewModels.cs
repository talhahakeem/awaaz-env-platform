using System.ComponentModel.DataAnnotations;
using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.ViewModels;

public sealed class NoiseReportInputViewModel : IValidatableObject
{
    [Required, Display(Name = "Noise category")]
    public Guid NoiseCategoryId { get; set; }
    [Required, StringLength(500)]
    public string LocationDescription { get; set; } = string.Empty;
    [Range(-90, 90)]
    public decimal Latitude { get; set; }
    [Range(-180, 180)]
    public decimal Longitude { get; set; }
    [Required, StringLength(4000)]
    public string Description { get; set; } = string.Empty;
    [Range(0, 200)]
    [Display(Name = "User-entered decibel reading")]
    public decimal? UserEnteredDecibelReading { get; set; }
    [Display(Name = "Supporting photograph")]
    public IFormFile? Photo { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Latitude is < -90 or > 90 || Longitude is < -180 or > 180)
            yield return new ValidationResult("Enter valid GPS coordinates.");
    }
}

public sealed class PlantationIssueInputViewModel : IValidatableObject
{
    public static IReadOnlyList<string> Categories { get; } =
    [
        "Neglected or dying plants", "Illegal tree cutting",
        "Areas requiring plantation", "Damaged plantation sites"
    ];

    [Required, StringLength(200)]
    [Display(Name = "Issue category")]
    public string Title { get; set; } = string.Empty;
    [Required, StringLength(4000)]
    public string Description { get; set; } = string.Empty;
    [Range(-90, 90)]
    public decimal? Latitude { get; set; }
    [Range(-180, 180)]
    public decimal? Longitude { get; set; }
    [Required, StringLength(500)]
    public string LocationDescription { get; set; } = string.Empty;
    [Display(Name = "Supporting photograph")]
    public IFormFile? Photo { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if ((Latitude.HasValue && !Longitude.HasValue) || (!Latitude.HasValue && Longitude.HasValue))
            yield return new ValidationResult("Provide both coordinates or leave both empty.");
    }
}

public sealed class ReportListItemViewModel
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public ComplaintStatus? ComplaintStatus { get; init; }
    public DateTime CreatedAtUtc { get; init; }
}

public sealed class ReportDetailsViewModel
{
    public Guid Id { get; init; }
    public bool IsNoiseReport { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string LocationDescription { get; init; } = string.Empty;
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public decimal? DecibelReading { get; init; }
    public string? OriginalFileName { get; init; }
    public Guid? ComplaintId { get; init; }
    public string? ComplaintReference { get; init; }
    public ComplaintStatus? ComplaintStatus { get; init; }
    public IReadOnlyList<ComplaintHistoryItemViewModel> History { get; init; } = [];
}

public sealed class ComplaintHistoryItemViewModel
{
    public ComplaintStatus? FromStatus { get; init; }
    public ComplaintStatus ToStatus { get; init; }
    public string Remarks { get; init; } = string.Empty;
    public DateTime ChangedAtUtc { get; init; }
}

public sealed class AdminComplaintListItemViewModel
{
    public Guid Id { get; init; }
    public string ComplaintReference { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string ReporterName { get; init; } = string.Empty;
    public ComplaintStatus Status { get; init; }
    public DateTime UpdatedAtUtc { get; init; }
}

public sealed class AdminComplaintListViewModel
{
    public ComplaintStatus? Status { get; init; }
    public IReadOnlyList<AdminComplaintListItemViewModel> Complaints { get; init; } = [];
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public int TotalCount { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

public sealed class AdminComplaintReviewViewModel
{
    public Guid Id { get; init; }
    public string ComplaintReference { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string ReporterName { get; init; } = string.Empty;
    public ComplaintStatus Status { get; init; }
    public string CurrentRemarks { get; init; } = string.Empty;
    public string? ReferralName { get; init; }
    public string? ReferralReference { get; init; }
    public string? ReferralNotes { get; init; }
    public string Description { get; init; } = string.Empty;
    public string LocationDescription { get; init; } = string.Empty;
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public string? OriginalFileName { get; init; }
    [Required, StringLength(4000)]
    [Display(Name = "Administrative notes")]
    public string Remarks { get; set; } = string.Empty;
    [Display(Name = "New status")]
    public ComplaintStatus NewStatus { get; set; }
    [StringLength(200)]
    public string? ReferralAuthority { get; set; }
    [StringLength(100)]
    public string? ReferralReferenceInput { get; set; }
    [StringLength(2000)]
    public string? ReferralNotesInput { get; set; }
}
