using System.ComponentModel.DataAnnotations;
using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.ViewModels;

public sealed class AwarenessCampaignInputViewModel : IValidatableObject
{
    public Guid Id { get; set; }
    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;
    [Required, StringLength(12000)]
    [Display(Name = "Campaign content")]
    public string Content { get; set; } = string.Empty;
    [Required]
    public AwarenessCampaignCategory Category { get; set; }
    [Required]
    public AwarenessCampaignLanguage Language { get; set; }
    [Display(Name = "Start date")]
    public DateTime? StartsAtUtc { get; set; }
    [Display(Name = "End date")]
    public DateTime? EndsAtUtc { get; set; }
    [Display(Name = "Cover image")]
    public IFormFile? CoverImage { get; set; }
    public string? ExistingCoverFileName { get; set; }
    public AwarenessCampaignStatus Status { get; init; } = AwarenessCampaignStatus.Draft;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartsAtUtc.HasValue && EndsAtUtc.HasValue && EndsAtUtc <= StartsAtUtc)
            yield return new ValidationResult("The end date must be later than the start date.", [nameof(EndsAtUtc)]);
    }
}

public sealed class AwarenessCampaignListItemViewModel
{
    public bool HasCover { get; init; }
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public AwarenessCampaignCategory Category { get; init; }
    public AwarenessCampaignLanguage Language { get; init; }
    public AwarenessCampaignStatus Status { get; init; }
    public DateTime? StartsAtUtc { get; init; }
    public DateTime? EndsAtUtc { get; init; }
}

public sealed class AwarenessCampaignDetailsViewModel
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public AwarenessCampaignCategory Category { get; init; }
    public AwarenessCampaignLanguage Language { get; init; }
    public AwarenessCampaignStatus Status { get; init; }
    public DateTime? StartsAtUtc { get; init; }
    public DateTime? EndsAtUtc { get; init; }
    public string? CoverFileName { get; init; }
}

public sealed class AwarenessCampaignPublicListViewModel
{
    public AwarenessCampaignCategory? Category { get; init; }
    public IReadOnlyList<AwarenessCampaignListItemViewModel> Campaigns { get; init; } = [];
}
