namespace Awaaz.Web.Models.ViewModels;

public sealed class NotificationListItemViewModel
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string? RelatedEntityType { get; init; }
    public Guid? RelatedEntityId { get; init; }
    public bool IsRead { get; init; }
    public DateTime CreatedAtUtc { get; init; }
}

public sealed class NotificationListViewModel
{
    public int UnreadCount { get; init; }
    public IReadOnlyList<NotificationListItemViewModel> Notifications { get; init; } = [];
}

public sealed class NotificationBellViewModel
{
    public int UnreadCount { get; init; }
}
