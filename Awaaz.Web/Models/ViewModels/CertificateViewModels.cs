namespace Awaaz.Web.Models.ViewModels;

public sealed class CertificateListViewModel
{
    public IReadOnlyList<CertificateItemViewModel> Certificates { get; init; } = [];
}

public sealed class CertificateItemViewModel
{
    public Guid Id { get; init; }
    public string CertificateNumber { get; init; } = string.Empty;
    public string EventTitle { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public DateTime EventDateUtc { get; init; }
    public DateTime IssuedAtUtc { get; init; }
}

public sealed class CertificateDetailsViewModel
{
    public Guid Id { get; init; }
    public string CertificateNumber { get; init; } = string.Empty;
    public string EventTitle { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public DateTime EventDateUtc { get; init; }
    public DateTime IssuedAtUtc { get; init; }
    public string VolunteerName { get; init; } = string.Empty;
}

public sealed class CertificateVerificationViewModel
{
    public bool IsValid { get; init; }
    public string CertificateNumber { get; init; } = string.Empty;
    public string? VolunteerName { get; init; }
    public string? EventTitle { get; init; }
    public string? OrganizationName { get; init; }
    public DateTime? IssuedAtUtc { get; init; }
}
