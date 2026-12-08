using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.Entities;

public class ComplaintHistory
{
    public Guid Id { get; set; }

    public Guid ComplaintId { get; set; }

    public ComplaintStatus? FromStatus { get; set; }

    public ComplaintStatus ToStatus { get; set; }

    public string Remarks { get; set; } = string.Empty;

    public Guid ChangedByUserId { get; set; }

    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;

    public Complaint Complaint { get; set; } = null!;

    public ApplicationUser ChangedByUser { get; set; } = null!;
}
