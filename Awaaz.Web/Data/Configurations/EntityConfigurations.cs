using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Awaaz.Web.Data.Configurations;

public sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2");
    }
}

public sealed class OrganizationProfileConfiguration : IEntityTypeConfiguration<OrganizationProfile>
{
    public void Configure(EntityTypeBuilder<OrganizationProfile> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.OrganizationName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.RegistrationNumber).HasMaxLength(100);
        builder.Property(x => x.ContactEmail).HasMaxLength(320).IsRequired();
        builder.Property(x => x.ContactPhone).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Address).HasMaxLength(500).IsRequired();
        builder.Property(x => x.VerificationStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.VerificationRemarks).HasMaxLength(2000);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.VerifiedAtUtc).HasColumnType("datetime2");

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_OrganizationProfile_VerificationStatus",
            "[VerificationStatus] IN ('Pending', 'Approved', 'Rejected', 'Suspended')"));

        builder.HasIndex(x => x.UserId).IsUnique();

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.VerifiedByUser)
            .WithMany()
            .HasForeignKey(x => x.VerifiedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class PlantationEventConfiguration : IEntityTypeConfiguration<PlantationEvent>
{
    public void Configure(EntityTypeBuilder<PlantationEvent> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.LocationDescription).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.ApprovalStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.ApprovalRemarks).HasMaxLength(2000);
        builder.Property(x => x.StartAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.EndAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.ReviewedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2");

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_PlantationEvent_ApprovalStatus",
            "[ApprovalStatus] IN ('Draft', 'PendingApproval', 'Approved', 'Rejected', 'Cancelled')"));
        builder.HasIndex(x => new { x.ApprovalStatus, x.StartAtUtc });

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_PlantationEvent_Capacity_Positive",
            "[Capacity] > 0"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_PlantationEvent_Latitude_Range",
            "[Latitude] >= -90 AND [Latitude] <= 90"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_PlantationEvent_Longitude_Range",
            "[Longitude] >= -180 AND [Longitude] <= 180"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_PlantationEvent_EndAfterStart",
            "[EndAtUtc] > [StartAtUtc]"));

        builder.HasOne(x => x.OrganizationProfile)
            .WithMany(x => x.PlantationEvents)
            .HasForeignKey(x => x.OrganizationProfileId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.ReviewedByUser)
            .WithMany()
            .HasForeignKey(x => x.ReviewedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class PlantationRegistrationConfiguration
    : IEntityTypeConfiguration<PlantationRegistration>
{
    public void Configure(EntityTypeBuilder<PlantationRegistration> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.RegistrationStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RegisteredAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.CancelledAtUtc).HasColumnType("datetime2");

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_PlantationRegistration_RegistrationStatus",
            "[RegistrationStatus] IN ('Registered', 'Cancelled', 'Attended', 'NotVerified')"));
        builder.HasIndex(x => new { x.PlantationEventId, x.VolunteerUserId }).IsUnique();

        builder.HasOne(x => x.PlantationEvent)
            .WithMany(x => x.Registrations)
            .HasForeignKey(x => x.PlantationEventId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.VolunteerUser)
            .WithMany()
            .HasForeignKey(x => x.VolunteerUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class AttendanceCheckInConfiguration
    : IEntityTypeConfiguration<AttendanceCheckIn>
{
    public void Configure(EntityTypeBuilder<AttendanceCheckIn> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.DistanceFromEventMeters).HasPrecision(12, 2);
        builder.Property(x => x.GpsResult).HasConversion<string>().HasMaxLength(25);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.CheckedInAtUtc).HasColumnType("datetime2");

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_AttendanceCheckIn_GpsResult",
            "[GpsResult] IN ('WithinExpectedArea', 'OutsideExpectedArea', 'Unavailable')"));
        builder.HasIndex(x => x.PlantationRegistrationId).IsUnique();

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_AttendanceCheckIn_Latitude_Range",
            "[Latitude] >= -90 AND [Latitude] <= 90"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_AttendanceCheckIn_Longitude_Range",
            "[Longitude] >= -180 AND [Longitude] <= 180"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_AttendanceCheckIn_Distance_NonNegative",
            "[DistanceFromEventMeters] IS NULL OR [DistanceFromEventMeters] >= 0"));

        builder.HasOne(x => x.PlantationRegistration)
            .WithOne(x => x.AttendanceCheckIn)
            .HasForeignKey<AttendanceCheckIn>(x => x.PlantationRegistrationId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class EvidenceSubmissionConfiguration
    : IEntityTypeConfiguration<EvidenceSubmission>
{
    public void Configure(EntityTypeBuilder<EvidenceSubmission> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
        builder.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EvidenceStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.ReviewRemarks).HasMaxLength(2000);
        builder.Property(x => x.SubmittedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.ReviewedAtUtc).HasColumnType("datetime2");

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_EvidenceSubmission_EvidenceStatus",
            "[EvidenceStatus] IN ('Pending', 'Accepted', 'Rejected')"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_EvidenceSubmission_FileSize_Range",
            "[FileSizeBytes] >= 0 AND [FileSizeBytes] <= 52428800"));

        builder.HasOne(x => x.PlantationRegistration)
            .WithMany(x => x.EvidenceSubmissions)
            .HasForeignKey(x => x.PlantationRegistrationId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.SubmittedByUser)
            .WithMany()
            .HasForeignKey(x => x.SubmittedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.ReviewedByUser)
            .WithMany()
            .HasForeignKey(x => x.ReviewedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class CertificateConfiguration : IEntityTypeConfiguration<Certificate>
{
    public void Configure(EntityTypeBuilder<Certificate> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CertificateNumber).HasMaxLength(100).IsRequired();
        builder.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
        builder.Property(x => x.IssuedAtUtc).HasColumnType("datetime2");

        builder.HasIndex(x => x.PlantationRegistrationId).IsUnique();
        builder.HasIndex(x => x.CertificateNumber).IsUnique();

        builder.HasOne(x => x.PlantationRegistration)
            .WithOne(x => x.Certificate)
            .HasForeignKey<Certificate>(x => x.PlantationRegistrationId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.IssuedByUser)
            .WithMany()
            .HasForeignKey(x => x.IssuedByUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class NoiseCategoryConfiguration : IEntityTypeConfiguration<NoiseCategory>
{
    public void Configure(EntityTypeBuilder<NoiseCategory> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000).IsRequired();
    }
}

public sealed class NoiseReportConfiguration : IEntityTypeConfiguration<NoiseReport>
{
    public void Configure(EntityTypeBuilder<NoiseReport> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.LocationDescription).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.Description).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.UserEnteredDecibelReading).HasPrecision(5, 2);
        builder.Property(x => x.StorageKey).HasMaxLength(500);
        builder.Property(x => x.OriginalFileName).HasMaxLength(255);
        builder.Property(x => x.ContentType).HasMaxLength(100);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.OccurredAtUtc).HasColumnType("datetime2");

        builder.HasIndex(x => new { x.NoiseCategoryId, x.CreatedAtUtc });

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_NoiseReport_Latitude_Range",
            "[Latitude] >= -90 AND [Latitude] <= 90"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_NoiseReport_Longitude_Range",
            "[Longitude] >= -180 AND [Longitude] <= 180"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_NoiseReport_Decibel_Range",
            "[UserEnteredDecibelReading] IS NULL OR [UserEnteredDecibelReading] >= 0 AND [UserEnteredDecibelReading] <= 200"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_NoiseReport_FileSize_Range",
            "[FileSizeBytes] IS NULL OR [FileSizeBytes] >= 0 AND [FileSizeBytes] <= 52428800"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_NoiseReport_PhotoMetadata",
            "([StorageKey] IS NULL AND [OriginalFileName] IS NULL AND [ContentType] IS NULL AND [FileSizeBytes] IS NULL) OR ([StorageKey] IS NOT NULL AND [OriginalFileName] IS NOT NULL AND [ContentType] IS NOT NULL AND [FileSizeBytes] IS NOT NULL)"));

        builder.HasOne(x => x.ReporterUser)
            .WithMany()
            .HasForeignKey(x => x.ReporterUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.NoiseCategory)
            .WithMany(x => x.NoiseReports)
            .HasForeignKey(x => x.NoiseCategoryId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class PlantationIssueConfiguration
    : IEntityTypeConfiguration<PlantationIssue>
{
    public void Configure(EntityTypeBuilder<PlantationIssue> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.LocationDescription).HasMaxLength(500).IsRequired();
        builder.Property(x => x.EvidenceStorageKey).HasMaxLength(500);
        builder.Property(x => x.EvidenceOriginalFileName).HasMaxLength(255);
        builder.Property(x => x.EvidenceContentType).HasMaxLength(100);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.ReviewRemarks).HasMaxLength(2000);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.ReviewedAtUtc).HasColumnType("datetime2");

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_PlantationIssue_Status",
            "[Status] IN ('Reported', 'InReview', 'Resolved', 'Rejected')"));
        builder.HasIndex(x => new { x.Status, x.CreatedAtUtc });

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_PlantationIssue_Location",
            "(([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] >= -90 AND [Latitude] <= 90 AND [Longitude] >= -180 AND [Longitude] <= 180) OR ([Latitude] IS NULL AND [Longitude] IS NULL AND LEN([LocationDescription]) > 0))"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_PlantationIssue_FileSize_Range",
            "[EvidenceFileSizeBytes] IS NULL OR [EvidenceFileSizeBytes] >= 0 AND [EvidenceFileSizeBytes] <= 52428800"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_PlantationIssue_EvidenceMetadata",
            "([EvidenceStorageKey] IS NULL AND [EvidenceOriginalFileName] IS NULL AND [EvidenceContentType] IS NULL AND [EvidenceFileSizeBytes] IS NULL) OR ([EvidenceStorageKey] IS NOT NULL AND [EvidenceOriginalFileName] IS NOT NULL AND [EvidenceContentType] IS NOT NULL AND [EvidenceFileSizeBytes] IS NOT NULL)"));

        builder.HasOne(x => x.PlantationEvent)
            .WithMany(x => x.PlantationIssues)
            .HasForeignKey(x => x.PlantationEventId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.ReporterUser)
            .WithMany()
            .HasForeignKey(x => x.ReporterUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.ReviewedByUser)
            .WithMany()
            .HasForeignKey(x => x.ReviewedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class ComplaintConfiguration : IEntityTypeConfiguration<Complaint>
{
    public void Configure(EntityTypeBuilder<Complaint> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ComplaintReference).HasMaxLength(50).IsRequired();
        builder.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.CurrentRemarks).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.ClosedAtUtc).HasColumnType("datetime2");

        builder.HasIndex(x => x.ComplaintReference).IsUnique();
        builder.HasIndex(x => new { x.Status, x.UpdatedAtUtc });
        builder.HasIndex(x => x.PlantationIssueId)
            .IsUnique()
            .HasFilter("[PlantationIssueId] IS NOT NULL");
        builder.HasIndex(x => x.NoiseReportId)
            .IsUnique()
            .HasFilter("[NoiseReportId] IS NOT NULL");

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Complaint_SourceType",
            "[SourceType] IN ('PlantationIssue', 'NoiseReport')"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Complaint_Status",
            "[Status] IN ('Pending', 'InReview', 'Forwarded', 'Resolved', 'Rejected')"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Complaint_ExactlyOneSource",
            "(([PlantationIssueId] IS NOT NULL AND [NoiseReportId] IS NULL) OR ([PlantationIssueId] IS NULL AND [NoiseReportId] IS NOT NULL))"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Complaint_SourceTypeMatchesSource",
            "(([SourceType] = 'PlantationIssue' AND [PlantationIssueId] IS NOT NULL AND [NoiseReportId] IS NULL) OR ([SourceType] = 'NoiseReport' AND [PlantationIssueId] IS NULL AND [NoiseReportId] IS NOT NULL))"));

        builder.HasOne(x => x.ReporterUser)
            .WithMany()
            .HasForeignKey(x => x.ReporterUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.PlantationIssue)
            .WithOne(x => x.Complaint)
            .HasForeignKey<Complaint>(x => x.PlantationIssueId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.NoiseReport)
            .WithOne(x => x.Complaint)
            .HasForeignKey<Complaint>(x => x.NoiseReportId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ComplaintHistoryConfiguration
    : IEntityTypeConfiguration<ComplaintHistory>
{
    public void Configure(EntityTypeBuilder<ComplaintHistory> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Remarks).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.ChangedAtUtc).HasColumnType("datetime2");

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_ComplaintHistory_FromStatus",
            "[FromStatus] IS NULL OR [FromStatus] IN ('Pending', 'InReview', 'Forwarded', 'Resolved', 'Rejected')"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_ComplaintHistory_ToStatus",
            "[ToStatus] IN ('Pending', 'InReview', 'Forwarded', 'Resolved', 'Rejected')"));

        builder.HasOne(x => x.Complaint)
            .WithMany(x => x.History)
            .HasForeignKey(x => x.ComplaintId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.ChangedByUser)
            .WithMany()
            .HasForeignKey(x => x.ChangedByUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class ComplaintReferralConfiguration
    : IEntityTypeConfiguration<ComplaintReferral>
{
    public void Configure(EntityTypeBuilder<ComplaintReferral> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ReferralName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ReferralReference).HasMaxLength(100);
        builder.Property(x => x.ReferralNotes).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.ReferredAtUtc).HasColumnType("datetime2");

        builder.HasOne(x => x.Complaint)
            .WithMany(x => x.Referrals)
            .HasForeignKey(x => x.ComplaintId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.ReferredByUser)
            .WithMany()
            .HasForeignKey(x => x.ReferredByUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class InAppNotificationConfiguration
    : IEntityTypeConfiguration<InAppNotification>
{
    public void Configure(EntityTypeBuilder<InAppNotification> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Type).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Message).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.RelatedEntityType).HasMaxLength(100);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.ReadAtUtc).HasColumnType("datetime2");

        builder.HasIndex(x => new { x.RecipientUserId, x.IsRead, x.CreatedAtUtc });

        builder.HasOne(x => x.RecipientUser)
            .WithMany()
            .HasForeignKey(x => x.RecipientUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Action).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Summary).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.CorrelationId).HasMaxLength(100);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");

        builder.HasIndex(x => new { x.EntityType, x.EntityId });
        builder.HasIndex(x => x.CreatedAtUtc);

        builder.HasOne(x => x.ActorUser)
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }

}

public sealed class AwarenessCampaignConfiguration : IEntityTypeConfiguration<AwarenessCampaign>
    {
        public void Configure(EntityTypeBuilder<AwarenessCampaign> builder)
        {
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
            builder.Property(x => x.Content).HasMaxLength(12000).IsRequired();
            builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(50);
            builder.Property(x => x.Language).HasConversion<string>().HasMaxLength(20);
            builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            builder.Property(x => x.StartsAtUtc).HasColumnType("datetime2");
            builder.Property(x => x.EndsAtUtc).HasColumnType("datetime2");
            builder.Property(x => x.CoverStorageKey).HasMaxLength(500);
            builder.Property(x => x.CoverOriginalFileName).HasMaxLength(255);
            builder.Property(x => x.CoverContentType).HasMaxLength(100);
            builder.Property(x => x.PublishedAtUtc).HasColumnType("datetime2");
            builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
            builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2");
            builder.ToTable(table => table.HasCheckConstraint(
                "CK_AwarenessCampaign_Category",
                "[Category] IN ('PlantationAndTreeConservation', 'NoisePollutionAwareness', 'EnvironmentalProtection', 'CommunityParticipation', 'GeneralEnvironmentalAwareness')"));
            builder.ToTable(table => table.HasCheckConstraint(
                "CK_AwarenessCampaign_Language",
                "[Language] IN ('English', 'Urdu')"));
            builder.ToTable(table => table.HasCheckConstraint(
                "CK_AwarenessCampaign_Status",
                "[Status] IN ('Draft', 'Published', 'Archived')"));
            builder.ToTable(table => table.HasCheckConstraint(
                "CK_AwarenessCampaign_DateOrder",
                "[EndsAtUtc] IS NULL OR [StartsAtUtc] IS NULL OR [EndsAtUtc] > [StartsAtUtc]"));
            builder.ToTable(table => table.HasCheckConstraint(
                "CK_AwarenessCampaign_CoverMetadata",
                "([CoverStorageKey] IS NULL AND [CoverOriginalFileName] IS NULL AND [CoverContentType] IS NULL AND [CoverFileSizeBytes] IS NULL) OR ([CoverStorageKey] IS NOT NULL AND [CoverOriginalFileName] IS NOT NULL AND [CoverContentType] IS NOT NULL AND [CoverFileSizeBytes] IS NOT NULL AND [CoverFileSizeBytes] > 0)"));
            builder.HasIndex(x => new { x.Status, x.Category, x.StartsAtUtc });
            builder.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(x => x.PublishedByUser).WithMany().HasForeignKey(x => x.PublishedByUserId).OnDelete(DeleteBehavior.SetNull);
        }
    }
