namespace Awaaz.Web.Models.ViewModels;

public sealed class PagedList<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public int TotalCount { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

public sealed class PaginationViewModel
{
    public int Page { get; init; }
    public int TotalPages { get; init; }
    public string Action { get; init; } = "Index";
    public string? Controller { get; init; }
    public string? FilterName { get; init; }
    public string? FilterValue { get; init; }
}

public static class PaginationRules
{
    public static (int Page, int PageSize) Normalize(int page, int pageSize) =>
        (Math.Clamp(page, 1, 1_000_000), Math.Clamp(pageSize, 1, 100));
}
