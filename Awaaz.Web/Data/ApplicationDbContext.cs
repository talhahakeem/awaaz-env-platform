using Awaaz.Web.Models;
using Awaaz.Web.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Data;

public class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<OrganizationProfile> OrganizationProfiles => Set<OrganizationProfile>();

    public DbSet<PlantationEvent> PlantationEvents => Set<PlantationEvent>();

    public DbSet<PlantationRegistration> PlantationRegistrations => Set<PlantationRegistration>();

    public DbSet<AttendanceCheckIn> AttendanceCheckIns => Set<AttendanceCheckIn>();

    public DbSet<EvidenceSubmission> EvidenceSubmissions => Set<EvidenceSubmission>();

    public DbSet<Certificate> Certificates => Set<Certificate>();

    public DbSet<NoiseCategory> NoiseCategories => Set<NoiseCategory>();

    public DbSet<NoiseReport> NoiseReports => Set<NoiseReport>();

    public DbSet<PlantationIssue> PlantationIssues => Set<PlantationIssue>();

    public DbSet<Complaint> Complaints => Set<Complaint>();

    public DbSet<ComplaintHistory> ComplaintHistories => Set<ComplaintHistory>();

    public DbSet<ComplaintReferral> ComplaintReferrals => Set<ComplaintReferral>();

    public DbSet<InAppNotification> InAppNotifications => Set<InAppNotification>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<AwarenessCampaign> AwarenessCampaigns => Set<AwarenessCampaign>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
