using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Awaaz.Web.Models;

namespace Awaaz.Web.Security;

public sealed class ActiveUserCookieEvents(
    UserManager<ApplicationUser> userManager,
    ILogger<ActiveUserCookieEvents> logger) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var user = context.Principal is null
            ? null
            : await userManager.GetUserAsync(context.Principal);
        if (user is null || !user.IsActive)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            logger.LogInformation("Rejected an authentication cookie for an inactive or missing user.");
        }
    }
}
