using Awaaz.Web.Models.Enums;

namespace Awaaz.Web.Models.ViewModels;

public sealed class AdminNoiseMapViewModel
{
    public Guid? CategoryId { get; init; }
    public ComplaintStatus? Status { get; init; }
    public IReadOnlyList<NoiseCategoryMapFilterItem> Categories { get; init; } = [];
}

public sealed class NoiseCategoryMapFilterItem
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
}

public sealed class AdminPlantationIssueMapViewModel
{
    public string? Category { get; init; }
    public ComplaintStatus? Status { get; init; }
    public IReadOnlyList<string> Categories { get; init; } = [];
}

public sealed class MapMarkerViewModel
{
    public string Type { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Details { get; init; } = string.Empty;
    public decimal Latitude { get; init; }
    public decimal Longitude { get; init; }
    public string DetailsUrl { get; init; } = string.Empty;
    public string? ImageUrl { get; init; }
    public string Color { get; init; } = "#198754";
}
