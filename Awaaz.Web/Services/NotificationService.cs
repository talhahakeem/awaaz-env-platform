using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Services;

public interface INotificationService
{
    Task CreateAsync(
        Guid recipientUserId,
        string type,
        string title,
        string message,
        string? relatedEntityType = null,
        Guid? relatedEntityId = null,
        CancellationToken cancellationToken = default);
}

public sealed class NotificationService(ApplicationDbContext db) : INotificationService
{
    public async Task CreateAsync(
        Guid recipientUserId,
        string type,
        string title,
        string message,
        string? relatedEntityType = null,
        Guid? relatedEntityId = null,
        CancellationToken cancellationToken = default)
    {
        if (!await db.Users.AnyAsync(x => x.Id == recipientUserId && x.IsActive, cancellationToken))
        {
            throw new InvalidOperationException("The notification recipient is not an active user.");
        }

        var exists = await db.InAppNotifications.AnyAsync(x =>
            x.RecipientUserId == recipientUserId &&
            x.Type == type &&
            x.Title == title &&
            x.Message == message &&
            x.RelatedEntityType == relatedEntityType &&
            x.RelatedEntityId == relatedEntityId, cancellationToken);
        if (exists)
        {
            return;
        }

        db.InAppNotifications.Add(new InAppNotification
        {
            Id = Guid.NewGuid(),
            RecipientUserId = recipientUserId,
            Type = type,
            Title = title,
            Message = message,
            RelatedEntityType = relatedEntityType,
            RelatedEntityId = relatedEntityId,
            IsRead = false,
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}
