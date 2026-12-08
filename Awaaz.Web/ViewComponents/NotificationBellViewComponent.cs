using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.ViewComponents;

public sealed class NotificationBellViewComponent(ApplicationDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (!(UserClaimsPrincipal.Identity?.IsAuthenticated == true) ||
            !Guid.TryParse(UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return View(new NotificationBellViewModel());
        }

        var unreadCount = await db.InAppNotifications.AsNoTracking()
            .CountAsync(x => x.RecipientUserId == userId && !x.IsRead);
        return View(new NotificationBellViewModel { UnreadCount = unreadCount });
    }
}
