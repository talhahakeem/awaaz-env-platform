using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Controllers;

[Authorize]
public sealed class NotificationsController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var userId = GetUserId();
        var notifications = await db.InAppNotifications.AsNoTracking()
            .Where(x => x.RecipientUserId == userId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(100)
            .Select(x => new NotificationListItemViewModel
            {
                Id = x.Id, Title = x.Title, Message = x.Message,
                RelatedEntityType = x.RelatedEntityType, RelatedEntityId = x.RelatedEntityId,
                IsRead = x.IsRead, CreatedAtUtc = x.CreatedAtUtc
            }).ToListAsync();
        return View(new NotificationListViewModel
        {
            UnreadCount = notifications.Count(x => !x.IsRead),
            Notifications = notifications
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAsRead(Guid id, string? returnUrl = null)
    {
        var notification = await db.InAppNotifications
            .SingleOrDefaultAsync(x => x.Id == id && x.RecipientUserId == GetUserId());
        if (notification is null) return NotFound();
        notification.IsRead = true;
        notification.ReadAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return RedirectToLocal(returnUrl);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllAsRead()
    {
        var userId = GetUserId();
        var unread = await db.InAppNotifications
            .Where(x => x.RecipientUserId == userId && !x.IsRead)
            .ToListAsync();
        var now = DateTime.UtcNow;
        foreach (var notification in unread)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = now;
        }
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private IActionResult RedirectToLocal(string? returnUrl) =>
        !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl)
            : RedirectToAction(nameof(Index));

    private Guid GetUserId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id
        : throw new InvalidOperationException("The authenticated user ID is invalid.");
}
