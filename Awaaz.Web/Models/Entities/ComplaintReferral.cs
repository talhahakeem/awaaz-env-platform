namespace Awaaz.Web.Models.Entities;

public class ComplaintReferral
{
    public Guid Id { get; set; }

    public Guid ComplaintId { get; set; }

    public string ReferralName { get; set; } = string.Empty;

    public string? ReferralReference { get; set; }

    public string ReferralNotes { get; set; } = string.Empty;

    public Guid ReferredByUserId { get; set; }

    public DateTime ReferredAtUtc { get; set; } = DateTime.UtcNow;

    public Complaint Complaint { get; set; } = null!;

    public ApplicationUser ReferredByUser { get; set; } = null!;
}
