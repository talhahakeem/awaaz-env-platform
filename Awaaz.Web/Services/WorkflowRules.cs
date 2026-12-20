using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Services;

public static class WorkflowRules
{
    public static DateTime UtcMinute(DateTime value) =>
        new(value.Ticks - value.Ticks % TimeSpan.TicksPerMinute, DateTimeKind.Utc);

    public static bool CanRegister(
        PlantationRegistrationStatus? existingStatus,
        int activeRegistrations,
        int capacity) =>
        (existingStatus is null or PlantationRegistrationStatus.Cancelled) &&
        activeRegistrations < capacity;

    public static bool IsPublicEvent(PlantationEvent item, DateTime nowUtc) =>
        item.ApprovalStatus == PlantationEventApprovalStatus.Approved &&
        item.EndAtUtc > nowUtc;

    public static bool HasRegistrationCapacity(PlantationEvent item, int activeRegistrationCount) =>
        activeRegistrationCount < item.Capacity;

    public static bool IsCertificateEligible(PlantationRegistration registration) =>
        registration.RegistrationStatus != PlantationRegistrationStatus.Cancelled &&
        registration.PlantationEvent.ApprovalStatus == PlantationEventApprovalStatus.Approved &&
        registration.AttendanceCheckIn?.GpsResult == GpsResult.WithinExpectedArea &&
        registration.EvidenceSubmissions.Any(x => x.EvidenceStatus == EvidenceStatus.Accepted);

    public static bool IsValidCoordinates(decimal latitude, decimal longitude) =>
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180 &&
        (latitude != 0 || longitude != 0);

    public static double CalculateDistanceMeters(
        double latitude1, double longitude1, double latitude2, double longitude2)
    {
        const double earthRadiusMeters = 6_371_000;
        var latitudeDelta = DegreesToRadians(latitude2 - latitude1);
        var longitudeDelta = DegreesToRadians(longitude2 - longitude1);
        var a = Math.Pow(Math.Sin(latitudeDelta / 2), 2) +
                Math.Cos(DegreesToRadians(latitude1)) *
                Math.Cos(DegreesToRadians(latitude2)) *
                Math.Pow(Math.Sin(longitudeDelta / 2), 2);
        a = Math.Clamp(a, 0, 1);
        return earthRadiusMeters * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180;
}
