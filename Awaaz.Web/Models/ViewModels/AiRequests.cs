using System.ComponentModel.DataAnnotations;
using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.ViewModels;

public sealed class ChatRequest
{
    [Required, StringLength(600)]
    public string Message { get; init; } = "";
}

public sealed class TriageRequest : IValidatableObject
{
    [Required, AllowedValues("noise", "plantation")]
    public string Kind { get; init; } = "";

    [StringLength(200)]
    public string? Title { get; init; }

    [Required, StringLength(4000, MinimumLength = 5)]
    public string Description { get; init; } = "";

    [StringLength(500)]
    public string? Location { get; init; }

    [Range(-90, 90)]
    public decimal? Latitude { get; init; }

    [Range(-180, 180)]
    public decimal? Longitude { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Latitude.HasValue != Longitude.HasValue)
            yield return new ValidationResult("Provide both coordinates or leave both blank.");
    }
}

public sealed class DraftRequest
{
    [Required, StringLength(200)]
    public string Title { get; init; } = "";

    [StringLength(500)]
    public string? Location { get; init; }

    public DateTime? Date { get; init; }

    [EnumDataType(typeof(AwarenessCampaignCategory))]
    public AwarenessCampaignCategory Category { get; init; } = AwarenessCampaignCategory.GeneralEnvironmentalAwareness;

    [EnumDataType(typeof(AwarenessCampaignLanguage))]
    public AwarenessCampaignLanguage Language { get; init; }
}
