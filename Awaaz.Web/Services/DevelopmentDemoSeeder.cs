using System.Text;
using Awaaz.Web.Data;
using Awaaz.Web.Models;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Services;

public sealed class DevelopmentDemoSeeder(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    IProtectedFileStorage storage,
    CertificatePdfService pdfService,
    IConfiguration configuration,
    ILogger<DevelopmentDemoSeeder> logger)
{
    private const string Marker = "demo@awaaz.local";
    private static readonly Guid ApprovedEventId = Guid.Parse("a0000000-0000-0000-0000-000000000001");
    private static readonly Guid PendingEventId = Guid.Parse("a0000000-0000-0000-0000-000000000002");
    private static readonly Guid RejectedEventId = Guid.Parse("a0000000-0000-0000-0000-000000000003");

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (!configuration.GetValue<bool>("AwaazDemo:Enabled"))
        {
            return;
        }

        var passwords = new[]
        {
            configuration["AwaazDemo:AdminPassword"],
            configuration["AwaazDemo:OrganizationPassword"],
            configuration["AwaazDemo:VolunteerPassword"]
        };
        if (passwords.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException(
                "AwaazDemo passwords must be configured in Development User Secrets when AwaazDemo:Enabled is true.");
        }

        var demoUserExists = await db.Users.AnyAsync(x => x.Email == Marker, cancellationToken);
        var demoEventExists = await db.PlantationEvents.AnyAsync(x => x.Id == ApprovedEventId, cancellationToken);
        if (demoUserExists && demoEventExists)
        {
            logger.LogInformation("Awaaz development demo data already exists; seeding skipped.");
            return;
        }
        if (demoUserExists || demoEventExists)
        {
            throw new InvalidOperationException(
                "A partial Awaaz development demo dataset was detected. Review it manually before rerunning the seeder.");
        }

        var now = DateTime.UtcNow;
        var admin = await CreateUserAsync("admin@awaaz.local", "Demo Administrator", passwords[0]!, "Admin");
        var organizationOne = await CreateUserAsync("greenlahore@awaaz.local", "Green Lahore Initiative", passwords[1]!, "Organization");
        var organizationTwo = await CreateUserAsync("karachicoast@awaaz.local", "Karachi Coastal Care", passwords[1]!, "Organization");
        var volunteers = new[]
        {
            await CreateUserAsync(Marker, "Demo Volunteer One", passwords[2]!, "Volunteer"),
            await CreateUserAsync("volunteer.two@awaaz.local", "Demo Volunteer Two", passwords[2]!, "Volunteer"),
            await CreateUserAsync("volunteer.three@awaaz.local", "Demo Volunteer Three", passwords[2]!, "Volunteer")
        };

        var profiles = new[]
        {
            new OrganizationProfile
            {
                Id = Guid.Parse("b0000000-0000-0000-0000-000000000001"), UserId = organizationOne.Id,
                OrganizationName = "Green Lahore Initiative", Description = "Fictional student-led urban tree care group.",
                RegistrationNumber = "DEMO-LHR-001", ContactEmail = organizationOne.Email!, ContactPhone = "+92 300 0000001",
                Address = "Model Town, Lahore", VerificationStatus = OrganizationVerificationStatus.Approved,
                VerificationRemarks = "Development demonstration organization.", VerifiedByUserId = admin.Id,
                VerifiedAtUtc = now.AddDays(-10), CreatedAtUtc = now.AddDays(-20), UpdatedAtUtc = now
            },
            new OrganizationProfile
            {
                Id = Guid.Parse("b0000000-0000-0000-0000-000000000002"), UserId = organizationTwo.Id,
                OrganizationName = "Karachi Coastal Care", Description = "Fictional coastal plantation and awareness group.",
                RegistrationNumber = "DEMO-KHI-002", ContactEmail = organizationTwo.Email!, ContactPhone = "+92 300 0000002",
                Address = "Clifton, Karachi", VerificationStatus = OrganizationVerificationStatus.Pending,
                CreatedAtUtc = now.AddDays(-8), UpdatedAtUtc = now
            }
        };
        db.OrganizationProfiles.AddRange(profiles);

        var events = new[]
        {
            new PlantationEvent
            {
                Id = ApprovedEventId, OrganizationProfileId = profiles[0].Id, Title = "Model Town Community Grove",
                Description = "Fictional approved demonstration event for native shade trees.",
                StartAtUtc = now.AddHours(-2), EndAtUtc = now.AddDays(1), LocationDescription = "Model Town Park, Lahore",
                Latitude = 31.4822m, Longitude = 74.3290m, Capacity = 30,
                ApprovalStatus = PlantationEventApprovalStatus.Approved, ApprovalRemarks = "Approved demo record.",
                ReviewedByUserId = admin.Id, ReviewedAtUtc = now.AddDays(-5), CreatedAtUtc = now.AddDays(-7), UpdatedAtUtc = now
            },
            new PlantationEvent
            {
                Id = PendingEventId, OrganizationProfileId = profiles[1].Id, Title = "Clifton Coastal Planting",
                Description = "Fictional pending event awaiting administrator review.",
                StartAtUtc = now.AddDays(14), EndAtUtc = now.AddDays(14).AddHours(4),
                LocationDescription = "Clifton Beach, Karachi", Latitude = 24.8138m, Longitude = 67.0300m,
                Capacity = 25, ApprovalStatus = PlantationEventApprovalStatus.PendingApproval,
                CreatedAtUtc = now.AddDays(-2), UpdatedAtUtc = now
            },
            new PlantationEvent
            {
                Id = RejectedEventId, OrganizationProfileId = profiles[0].Id, Title = "Demo Rejected Planting Request",
                Description = "Fictional rejected event for demonstrating the review state.",
                StartAtUtc = now.AddDays(30), EndAtUtc = now.AddDays(30).AddHours(3),
                LocationDescription = "Lahore, Pakistan", Latitude = 31.5204m, Longitude = 74.3587m,
                Capacity = 15, ApprovalStatus = PlantationEventApprovalStatus.Rejected,
                ApprovalRemarks = "Demo request needs a confirmed site plan.", ReviewedByUserId = admin.Id,
                ReviewedAtUtc = now.AddDays(-1), CreatedAtUtc = now.AddDays(-4), UpdatedAtUtc = now
            }
        };
        db.PlantationEvents.AddRange(events);

        var registrationOne = new PlantationRegistration
        {
            Id = Guid.Parse("c0000000-0000-0000-0000-000000000001"), PlantationEventId = ApprovedEventId,
            VolunteerUserId = volunteers[0].Id, RegistrationStatus = PlantationRegistrationStatus.Attended,
            RegisteredAtUtc = now.AddDays(-3)
        };
        var registrationTwo = new PlantationRegistration
        {
            Id = Guid.Parse("c0000000-0000-0000-0000-000000000002"), PlantationEventId = ApprovedEventId,
            VolunteerUserId = volunteers[1].Id, RegistrationStatus = PlantationRegistrationStatus.Registered,
            RegisteredAtUtc = now.AddDays(-2)
        };
        db.PlantationRegistrations.AddRange(registrationOne, registrationTwo);

        db.AttendanceCheckIns.Add(new AttendanceCheckIn
        {
            Id = Guid.Parse("d0000000-0000-0000-0000-000000000001"), PlantationRegistrationId = registrationOne.Id,
            CheckedInAtUtc = now.AddMinutes(-30), Latitude = 31.4822m, Longitude = 74.3290m,
            DistanceFromEventMeters = 0, GpsResult = GpsResult.WithinExpectedArea,
            Notes = "Fictional development demonstration check-in."
        });

        var image = await storage.SaveImageAsync(
            new MemoryStream(PngBytes), "demo-plantation.png", "image/png", PngBytes.Length, cancellationToken);
        db.EvidenceSubmissions.Add(new EvidenceSubmission
        {
            Id = Guid.Parse("e0000000-0000-0000-0000-000000000001"), PlantationRegistrationId = registrationOne.Id,
            SubmittedByUserId = volunteers[0].Id, StorageKey = image.StorageKey, OriginalFileName = image.OriginalFileName,
            ContentType = image.ContentType, FileSizeBytes = image.Length, EvidenceStatus = EvidenceStatus.Accepted,
            ReviewRemarks = "Accepted fictional demonstration evidence.", ReviewedByUserId = organizationOne.Id,
            SubmittedAtUtc = now.AddMinutes(-20), ReviewedAtUtc = now.AddMinutes(-10)
        });
        var pendingImage = await storage.SaveImageAsync(
            new MemoryStream(PngBytes), "demo-pending-plantation.png", "image/png", PngBytes.Length, cancellationToken);
        db.EvidenceSubmissions.Add(new EvidenceSubmission
        {
            Id = Guid.Parse("e0000000-0000-0000-0000-000000000002"), PlantationRegistrationId = registrationTwo.Id,
            SubmittedByUserId = volunteers[1].Id, StorageKey = pendingImage.StorageKey, OriginalFileName = pendingImage.OriginalFileName,
            ContentType = pendingImage.ContentType, FileSizeBytes = pendingImage.Length, EvidenceStatus = EvidenceStatus.Pending,
            SubmittedAtUtc = now.AddMinutes(-5)
        });

        var certificateNumber = "AWAAZ-DEMO-0001";
        var pdf = pdfService.Generate(volunteers[0].FullName, events[0].Title, events[0].StartAtUtc,
            profiles[0].OrganizationName, certificateNumber, now.AddMinutes(-5));
        var pdfFile = await storage.SaveAsync(new MemoryStream(pdf), ".pdf", $"{certificateNumber}.pdf",
            "application/pdf", pdf.LongLength, cancellationToken);
        db.Certificates.Add(new Certificate
        {
            Id = Guid.Parse("f0000000-0000-0000-0000-000000000001"), PlantationRegistrationId = registrationOne.Id,
            CertificateNumber = certificateNumber, StorageKey = pdfFile.StorageKey, IssuedAtUtc = now.AddMinutes(-5),
            IssuedByUserId = volunteers[0].Id
        });

        var noiseCategory = await db.NoiseCategories.FirstOrDefaultAsync(x => x.Name == "Construction", cancellationToken);
        if (noiseCategory is null)
        {
            noiseCategory = new NoiseCategory
            {
                Id = Guid.Parse("a1000000-0000-0000-0000-000000000001"), Name = "Construction",
                Description = "Construction and machinery noise.", IsActive = true
            };
            db.NoiseCategories.Add(noiseCategory);
        }
        var noise = new NoiseReport
        {
            Id = Guid.Parse("a2000000-0000-0000-0000-000000000001"), ReporterUserId = volunteers[1].Id,
            NoiseCategoryId = noiseCategory.Id, OccurredAtUtc = now.AddDays(-1), LocationDescription = "Gulberg, Lahore",
            Latitude = 31.5100m, Longitude = 74.3436m, Description = "Fictional construction noise report.",
            UserEnteredDecibelReading = 76, CreatedAtUtc = now.AddDays(-1)
        };
        db.NoiseReports.Add(noise);
        var issue = new PlantationIssue
        {
            Id = Guid.Parse("a3000000-0000-0000-0000-000000000001"), ReporterUserId = volunteers[0].Id,
            Title = "Neglected plantation site", Description = "Fictional report of a dry planting bed.",
            LocationDescription = "Jilani Park, Lahore", Latitude = 31.5315m, Longitude = 74.3492m,
            Status = PlantationIssueStatus.InReview, ReviewRemarks = "Demo review in progress.",
            ReviewedByUserId = admin.Id, ReviewedAtUtc = now.AddHours(-4), CreatedAtUtc = now.AddDays(-2), UpdatedAtUtc = now
        };
        db.PlantationIssues.Add(issue);
        await db.SaveChangesAsync(cancellationToken);

        db.Complaints.AddRange(
            new Complaint
            {
                Id = Guid.Parse("a4000000-0000-0000-0000-000000000001"), ComplaintReference = "DEMO-NOISE-0001",
                ReporterUserId = volunteers[1].Id, SourceType = ComplaintSourceType.NoiseReport, NoiseReportId = noise.Id,
                Status = ComplaintStatus.Forwarded, CurrentRemarks = "Forwarded for fictional demonstration review.",
                CreatedAtUtc = now.AddDays(-1), UpdatedAtUtc = now.AddHours(-2)
            },
            new Complaint
            {
                Id = Guid.Parse("a4000000-0000-0000-0000-000000000002"), ComplaintReference = "DEMO-PLANT-0001",
                ReporterUserId = volunteers[0].Id, SourceType = ComplaintSourceType.PlantationIssue, PlantationIssueId = issue.Id,
                Status = ComplaintStatus.InReview, CurrentRemarks = "Admin is reviewing this fictional report.",
                CreatedAtUtc = now.AddDays(-2), UpdatedAtUtc = now.AddHours(-4)
            });
        db.ComplaintHistories.AddRange(
            new ComplaintHistory
            {
                Id = Guid.Parse("a5000000-0000-0000-0000-000000000001"), ComplaintId = Guid.Parse("a4000000-0000-0000-0000-000000000001"),
                FromStatus = ComplaintStatus.Pending, ToStatus = ComplaintStatus.InReview, Remarks = "Initial fictional triage.",
                ChangedByUserId = admin.Id, ChangedAtUtc = now.AddHours(-5)
            },
            new ComplaintHistory
            {
                Id = Guid.Parse("a5000000-0000-0000-0000-000000000002"), ComplaintId = Guid.Parse("a4000000-0000-0000-0000-000000000001"),
                FromStatus = ComplaintStatus.InReview, ToStatus = ComplaintStatus.Forwarded, Remarks = "Forwarded to fictional authority.",
                ChangedByUserId = admin.Id, ChangedAtUtc = now.AddHours(-2)
            });
        db.ComplaintReferrals.Add(new ComplaintReferral
        {
            Id = Guid.Parse("a6000000-0000-0000-0000-000000000001"), ComplaintId = Guid.Parse("a4000000-0000-0000-0000-000000000001"),
            ReferralName = "District Environment Desk", ReferralReference = "DEMO-REF-001",
            ReferralNotes = "Fictional referral for workflow demonstration.", ReferredByUserId = admin.Id,
            ReferredAtUtc = now.AddHours(-2)
        });

        db.AwarenessCampaigns.AddRange(
            new AwarenessCampaign
            {
                Id = Guid.Parse("a7000000-0000-0000-0000-000000000001"), Title = "Plant Native Trees",
                Content = "Choose native trees and care for them through every season.",
                Category = AwarenessCampaignCategory.PlantationAndTreeConservation,
                Language = AwarenessCampaignLanguage.English, Status = AwarenessCampaignStatus.Published,
                CreatedByUserId = admin.Id, PublishedByUserId = admin.Id, PublishedAtUtc = now.AddDays(-3),
                CreatedAtUtc = now.AddDays(-4), UpdatedAtUtc = now
            },
            new AwarenessCampaign
            {
                Id = Guid.Parse("a7000000-0000-0000-0000-000000000002"), Title = "شجرکاری اور ہماری ذمہ داری",
                Content = "درختوں کی دیکھ بھال صحت مند اور پائیدار معاشرے کے لیے اہم ہے۔",
                Category = AwarenessCampaignCategory.CommunityParticipation,
                Language = AwarenessCampaignLanguage.Urdu, Status = AwarenessCampaignStatus.Published,
                CreatedByUserId = admin.Id, PublishedByUserId = admin.Id, PublishedAtUtc = now.AddDays(-2),
                CreatedAtUtc = now.AddDays(-3), UpdatedAtUtc = now
            },
            new AwarenessCampaign
            {
                Id = Guid.Parse("a7000000-0000-0000-0000-000000000003"), Title = "Demo Draft Campaign",
                Content = "Fictional draft for administrator workflow demonstration.",
                Category = AwarenessCampaignCategory.GeneralEnvironmentalAwareness,
                Language = AwarenessCampaignLanguage.English, Status = AwarenessCampaignStatus.Draft,
                CreatedByUserId = admin.Id, CreatedAtUtc = now, UpdatedAtUtc = now
            });

        db.InAppNotifications.AddRange(
            new InAppNotification
            {
                Id = Guid.Parse("a8000000-0000-0000-0000-000000000001"), RecipientUserId = volunteers[0].Id,
                Type = "CertificateIssued", Title = "Certificate issued",
                Message = "Your fictional demonstration certificate is ready.",
                RelatedEntityType = "Certificate", RelatedEntityId = Guid.Parse("f0000000-0000-0000-0000-000000000001"),
                CreatedAtUtc = now.AddMinutes(-5)
            },
            new InAppNotification
            {
                Id = Guid.Parse("a8000000-0000-0000-0000-000000000002"), RecipientUserId = organizationOne.Id,
                Type = "EvidencePending", Title = "Evidence awaiting review",
                Message = "A fictional volunteer evidence submission is ready for review.",
                RelatedEntityType = "Evidence", RelatedEntityId = Guid.Parse("e0000000-0000-0000-0000-000000000002"),
                CreatedAtUtc = now.AddMinutes(-4)
            });
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Awaaz development demo data seeded for {UserCount} users and {EventCount} events.",
            6, 3);
    }

    private async Task<ApplicationUser> CreateUserAsync(string email, string fullName, string password, string role)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true,
            FullName = fullName, IsActive = true, CreatedAtUtc = DateTime.UtcNow.AddDays(-10), UpdatedAtUtc = DateTime.UtcNow
        };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Unable to create demo user {email}: {string.Join("; ", result.Errors.Select(x => x.Description))}");
        }
        var roleResult = await users.AddToRoleAsync(user, role);
        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Unable to assign demo role {role}: {string.Join("; ", roleResult.Errors.Select(x => x.Description))}");
        }
        return user;
    }

    private static readonly byte[] PngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
}
