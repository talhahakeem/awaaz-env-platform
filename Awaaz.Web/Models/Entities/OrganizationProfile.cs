using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.Entities;

public class OrganizationProfile
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string OrganizationName { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string? RegistrationNumber { get; set; }

    public string ContactEmail { get; set; } = string.Empty;

    public string ContactPhone { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public OrganizationVerificationStatus VerificationStatus { get; set; } =
        OrganizationVerificationStatus.Pending;

    public string? VerificationRemarks { get; set; }

    public Guid? VerifiedByUserId { get; set; }

    public DateTime? VerifiedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ApplicationUser User { get; set; } = null!;

    public ApplicationUser? VerifiedByUser { get; set; }

    public ICollection<PlantationEvent> PlantationEvents { get; set; } = [];
}
