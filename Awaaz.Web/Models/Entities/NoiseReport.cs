namespace Awaaz.Web.Models.Entities;

public class NoiseReport
{
    public Guid Id { get; set; }

    public Guid ReporterUserId { get; set; }

    public Guid NoiseCategoryId { get; set; }

    public DateTime? OccurredAtUtc { get; set; }

    public string LocationDescription { get; set; } = string.Empty;

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal? UserEnteredDecibelReading { get; set; }

    public string? StorageKey { get; set; }

    public string? OriginalFileName { get; set; }

    public string? ContentType { get; set; }

    public long? FileSizeBytes { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ApplicationUser ReporterUser { get; set; } = null!;

    public NoiseCategory NoiseCategory { get; set; } = null!;

    public Complaint? Complaint { get; set; }
}
