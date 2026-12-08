using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.Entities;

public class AttendanceCheckIn
{
    public Guid Id { get; set; }

    public Guid PlantationRegistrationId { get; set; }

    public DateTime CheckedInAtUtc { get; set; } = DateTime.UtcNow;

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public decimal? DistanceFromEventMeters { get; set; }

    public GpsResult GpsResult { get; set; }

    public string? Notes { get; set; }

    public PlantationRegistration PlantationRegistration { get; set; } = null!;
}
