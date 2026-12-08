using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.Entities;

public sealed class AwarenessCampaign
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public AwarenessCampaignCategory Category { get; set; }
    public AwarenessCampaignLanguage Language { get; set; }
    public AwarenessCampaignStatus Status { get; set; } = AwarenessCampaignStatus.Draft;
    public DateTime? StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public string? CoverStorageKey { get; set; }
    public string? CoverOriginalFileName { get; set; }
    public string? CoverContentType { get; set; }
    public long? CoverFileSizeBytes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid? PublishedByUserId { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ApplicationUser CreatedByUser { get; set; } = null!;
    public ApplicationUser? PublishedByUser { get; set; }
}
