using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.ViewModels;

public sealed class HomeViewModel
{
    public HomeStatistics Statistics { get; init; } = new();
    public IReadOnlyList<HomeEventViewModel> UpcomingEvents { get; init; } = [];
    public IReadOnlyList<HomeCampaignViewModel> Campaigns { get; init; } = [];
}

public sealed class HomeStatistics
{
    public int CommunityMembers { get; init; }
    public int ApprovedEvents { get; init; }
    public int ReportsReceived { get; init; }
    public int PublishedCampaigns { get; init; }
}

public sealed class HomeEventViewModel
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string OrganizationName { get; init; } = string.Empty;
    public DateTime StartAtUtc { get; init; }
    public string LocationDescription { get; init; } = string.Empty;
    public int Capacity { get; init; }
    public int RegistrationCount { get; init; }
}

public sealed class HomeCampaignViewModel
{
    public bool HasCover { get; init; }
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public AwarenessCampaignCategory Category { get; init; }
    public AwarenessCampaignLanguage Language { get; init; }
    public DateTime? StartsAtUtc { get; init; }
}
