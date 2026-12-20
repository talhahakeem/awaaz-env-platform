using System.ComponentModel.DataAnnotations;
using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.ViewModels;

public sealed class PlantationEventInputViewModel : IValidatableObject
{
    [Display(Name = "Event cover (optional)")]
    public IFormFile? CoverImage { get; set; }
    public Guid Id { get; set; }

    [Required, StringLength(200)]
    [Display(Name = "Event name")]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(4000)]
    public string Description { get; set; } = string.Empty;

    private DateTime startAtUtc;
    [Required]
    [Display(Name = "Start date and time")]
    public DateTime StartAtUtc { get => startAtUtc; set => startAtUtc = Awaaz.Web.Services.WorkflowRules.UtcMinute(value); }

    private DateTime endAtUtc;
    [Required]
    [Display(Name = "End date and time")]
    public DateTime EndAtUtc { get => endAtUtc; set => endAtUtc = Awaaz.Web.Services.WorkflowRules.UtcMinute(value); }

    [Required, StringLength(500)]
    [Display(Name = "Location and address")]
    public string LocationDescription { get; set; } = string.Empty;

    [Range(-90, 90)]
    public decimal Latitude { get; set; }

    [Range(-180, 180)]
    public decimal Longitude { get; set; }

    [Range(1, int.MaxValue)]
    [Display(Name = "Volunteer capacity")]
    public int Capacity { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Awaaz.Web.Services.WorkflowRules.IsValidCoordinates(Latitude, Longitude))
            yield return new ValidationResult("Choose a valid event location.", [nameof(Latitude), nameof(Longitude)]);
        if (EndAtUtc <= StartAtUtc)
        {
            yield return new ValidationResult(
                "The end time must be later than the start time.",
                [nameof(EndAtUtc)]);
        }

        if (StartAtUtc <= DateTime.UtcNow)
        {
            yield return new ValidationResult(
                "The event must start in the future.",
                [nameof(StartAtUtc)]);
        }
    }
}

public sealed class OrganizationEventListViewModel
{
    public IReadOnlyList<OrganizationEventManagementItemViewModel> Events { get; init; } = [];
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public int TotalCount { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

public sealed class OrganizationEventManagementItemViewModel
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public PlantationEventApprovalStatus ApprovalStatus { get; init; }
    public DateTime StartAtUtc { get; init; }
    public DateTime EndAtUtc { get; init; }
    public int Capacity { get; init; }
    public int ActiveRegistrationCount { get; init; }
}

public sealed class EventDetailsViewModel
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public PlantationEventApprovalStatus ApprovalStatus { get; init; }
    public DateTime StartAtUtc { get; init; }
    public DateTime EndAtUtc { get; init; }
    public string LocationDescription { get; init; } = string.Empty;
    public decimal Latitude { get; init; }
    public decimal Longitude { get; init; }
    public int Capacity { get; init; }
    public int ActiveRegistrationCount { get; init; }
    public bool CanRegister { get; init; }
    public bool IsRegistered { get; init; }
    public bool CanEdit { get; init; }
    public bool CanCancel { get; init; }
}

public sealed class EventRegistrationItemViewModel
{
    public string VolunteerName { get; init; } = string.Empty;
    public string VolunteerEmail { get; init; } = string.Empty;
    public PlantationRegistrationStatus Status { get; init; }
    public DateTime RegisteredAtUtc { get; init; }
}

public sealed class EventRegistrationsViewModel
{
    public Guid EventId { get; init; }
    public string EventTitle { get; init; } = string.Empty;
    public IReadOnlyList<EventRegistrationItemViewModel> Registrations { get; init; } = [];
}

public sealed class AdminEventListViewModel
{
    public PlantationEventApprovalStatus? Status { get; init; }
    public IReadOnlyList<AdminEventItemViewModel> Events { get; init; } = [];
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public int TotalCount { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

public sealed class AdminEventItemViewModel
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public PlantationEventApprovalStatus ApprovalStatus { get; init; }
    public DateTime StartAtUtc { get; init; }
    public int RegistrationCount { get; init; }
}

public sealed class AdminEventReviewViewModel
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public PlantationEventApprovalStatus ApprovalStatus { get; init; }
    public DateTime StartAtUtc { get; init; }
    public DateTime EndAtUtc { get; init; }
    public string LocationDescription { get; init; } = string.Empty;
    public decimal Latitude { get; init; }
    public decimal Longitude { get; init; }
    public int Capacity { get; init; }
    public int RegistrationCount { get; init; }
    [StringLength(2000)]
    [Display(Name = "Review remarks")]
    public string? ApprovalRemarks { get; set; }
}

public sealed class VolunteerRegistrationListViewModel
{
    public IReadOnlyList<VolunteerRegistrationItemViewModel> Registrations { get; init; } = [];
}

public sealed class VolunteerRegistrationItemViewModel
{
    public ParticipationProgressViewModel Progress { get; init; } = new();
    public Guid? CertificateId { get; init; }
    public bool EligibleForCertificate { get; init; }
    public Guid RegistrationId { get; init; }
    public Guid EventId { get; init; }
    public string EventTitle { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public PlantationRegistrationStatus Status { get; init; }
    public DateTime StartAtUtc { get; init; }
    public bool CanCancel { get; init; }
}
