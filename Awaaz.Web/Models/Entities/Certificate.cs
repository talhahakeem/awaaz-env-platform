namespace Awaaz.Web.Models.Entities;

public class Certificate
{
    public Guid Id { get; set; }

    public Guid PlantationRegistrationId { get; set; }

    public string CertificateNumber { get; set; } = string.Empty;

    public string StorageKey { get; set; } = string.Empty;

    public DateTime IssuedAtUtc { get; set; } = DateTime.UtcNow;

    public Guid IssuedByUserId { get; set; }

    public PlantationRegistration PlantationRegistration { get; set; } = null!;

    public ApplicationUser IssuedByUser { get; set; } = null!;
}
