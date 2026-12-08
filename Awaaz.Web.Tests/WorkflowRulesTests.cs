using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Services;
using Awaaz.Web.Data;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Awaaz.Web.Tests;

public sealed class WorkflowRulesTests
{
    [Fact]
    public void PublicEventsRequireApprovalAndFutureEnd()
    {
        var now = DateTime.UtcNow;
        var item = new PlantationEvent
        {
            ApprovalStatus = PlantationEventApprovalStatus.Approved,
            StartAtUtc = now.AddHours(-1),
            EndAtUtc = now.AddHours(1)
        };

        Assert.True(WorkflowRules.IsPublicEvent(item, now));
        item.ApprovalStatus = PlantationEventApprovalStatus.PendingApproval;
        Assert.False(WorkflowRules.IsPublicEvent(item, now));
    }

    [Fact]
    public void CapacityRejectsFullEvents()
    {
        var item = new PlantationEvent { Capacity = 2 };
        Assert.True(WorkflowRules.HasRegistrationCapacity(item, 1));
        Assert.False(WorkflowRules.HasRegistrationCapacity(item, 2));
    }

    [Fact]
    public void CertificateRequiresApprovedAttendanceAndAcceptedEvidence()
    {
        var registration = new PlantationRegistration
        {
            RegistrationStatus = PlantationRegistrationStatus.Attended,
            PlantationEvent = new PlantationEvent
            {
                ApprovalStatus = PlantationEventApprovalStatus.Approved
            },
            AttendanceCheckIn = new AttendanceCheckIn
            {
                GpsResult = GpsResult.WithinExpectedArea
            },
            EvidenceSubmissions =
            [
                new EvidenceSubmission { EvidenceStatus = EvidenceStatus.Accepted }
            ]
        };

        Assert.True(WorkflowRules.IsCertificateEligible(registration));
        registration.RegistrationStatus = PlantationRegistrationStatus.Cancelled;
        Assert.False(WorkflowRules.IsCertificateEligible(registration));
    }

    [Fact]
    public void CoordinatesAndDistanceAreValidated()
    {
        Assert.True(WorkflowRules.IsValidCoordinates(31.4822m, 74.3290m));
        Assert.False(WorkflowRules.IsValidCoordinates(0, 0));
        Assert.False(WorkflowRules.IsValidCoordinates(91, 74));
        Assert.InRange(WorkflowRules.CalculateDistanceMeters(31.4822, 74.3290, 31.4822, 74.3290), 0, .01);
    }

    [Fact]
    public async Task IsolatedDatabaseStoresOnlyApprovedPublicEvents()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new ApplicationDbContext(options);
        var now = DateTime.UtcNow;
        db.PlantationEvents.AddRange(
            new PlantationEvent
            {
                Id = Guid.NewGuid(), OrganizationProfileId = Guid.NewGuid(), Title = "Approved",
                Description = "Approved event", LocationDescription = "Lahore",
                StartAtUtc = now.AddHours(-1), EndAtUtc = now.AddHours(1), Capacity = 2,
                ApprovalStatus = PlantationEventApprovalStatus.Approved, Latitude = 31, Longitude = 74
            },
            new PlantationEvent
            {
                Id = Guid.NewGuid(), OrganizationProfileId = Guid.NewGuid(), Title = "Pending",
                Description = "Pending event", LocationDescription = "Lahore",
                StartAtUtc = now.AddHours(-1), EndAtUtc = now.AddHours(1), Capacity = 2,
                ApprovalStatus = PlantationEventApprovalStatus.PendingApproval, Latitude = 31, Longitude = 74
            });
        await db.SaveChangesAsync();

        var publicEvents = await db.PlantationEvents
            .Where(x => x.ApprovalStatus == PlantationEventApprovalStatus.Approved && x.EndAtUtc > now)
            .ToListAsync();

        Assert.Single(publicEvents);
        Assert.Equal("Approved", publicEvents[0].Title);
    }

    [Fact]
    public async Task IsolatedDatabaseStoresRegistrationOwnership()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new ApplicationDbContext(options);
        var eventId = Guid.NewGuid();
        var volunteerId = Guid.NewGuid();
        db.PlantationEvents.Add(new PlantationEvent
        {
            Id = eventId, OrganizationProfileId = Guid.NewGuid(), Title = "Test event",
            Description = "Isolated test event", LocationDescription = "Lahore",
            StartAtUtc = DateTime.UtcNow, EndAtUtc = DateTime.UtcNow.AddHours(1), Capacity = 2,
            ApprovalStatus = PlantationEventApprovalStatus.Approved, Latitude = 31, Longitude = 74
        });
        db.PlantationRegistrations.Add(new PlantationRegistration
        {
            Id = Guid.NewGuid(), PlantationEventId = eventId, VolunteerUserId = volunteerId
        });
        await db.SaveChangesAsync();
        Assert.True(await db.PlantationRegistrations.AnyAsync(
            x => x.PlantationEventId == eventId && x.VolunteerUserId == volunteerId));
    }
}
