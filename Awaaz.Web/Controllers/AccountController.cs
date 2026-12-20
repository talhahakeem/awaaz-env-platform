using Awaaz.Web.Data;
using Awaaz.Web.Models;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Controllers;

public sealed class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ApplicationDbContext dbContext,
    IAuditService audit) : Controller
{
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) =>
        View(new LoginViewModel { ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(
            user, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            return await RedirectToLocalOrDashboardAsync(model.ReturnUrl, user);
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "This account is temporarily locked. Try again later.");
        }
        else
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
        }

        return View(model);
    }

    [AllowAnonymous]
    public IActionResult RegisterVolunteer() => View(new VolunteerRegistrationViewModel());

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> RegisterVolunteer(VolunteerRegistrationViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = model.Email,
            Email = model.Email,
            FullName = model.FullName.Trim(),
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
        var result = await userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(model);
        }

        var roleResult = await userManager.AddToRoleAsync(user, "Volunteer");
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user);
            AddIdentityErrors(roleResult);
            return View(model);
        }

        await signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToAction("Volunteer", "Dashboard");
    }

    [AllowAnonymous]
    public IActionResult RegisterOrganization() => View(new OrganizationRegistrationViewModel());

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> RegisterOrganization(OrganizationRegistrationViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        return await dbContext.Database.CreateExecutionStrategy().ExecuteAsync(() =>
        {
            dbContext.ChangeTracker.Clear();
            return RegisterOrganizationCoreAsync(model);
        });
    }

    private async Task<IActionResult> RegisterOrganizationCoreAsync(OrganizationRegistrationViewModel model)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = model.ContactEmail,
            Email = model.ContactEmail,
            FullName = model.OrganizationName.Trim(),
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
        var result = await userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(model);
        }

        var roleResult = await userManager.AddToRoleAsync(user, "Organization");
        if (!roleResult.Succeeded)
        {
            AddIdentityErrors(roleResult);
            return View(model);
        }

        var organizationProfile = new OrganizationProfile
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            OrganizationName = model.OrganizationName.Trim(),
            Description = model.Description.Trim(),
            RegistrationNumber = string.IsNullOrWhiteSpace(model.RegistrationNumber)
                ? null
                : model.RegistrationNumber.Trim(),
            ContactEmail = model.ContactEmail.Trim(),
            ContactPhone = model.ContactPhone.Trim(),
            Address = model.Address.Trim(),
            VerificationStatus = OrganizationVerificationStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
        dbContext.OrganizationProfiles.Add(organizationProfile);
        audit.Add("OrganizationApplicationSubmitted", "OrganizationProfile", organizationProfile.Id,
            "Organization application submitted for verification.", User);
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        await signInManager.SignInAsync(user, isPersistent: false);
        TempData["StatusMessage"] = "Your organization application is pending administrator verification.";
        return RedirectToAction("Organization", "Dashboard");
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        TempData["StatusMessage"] = "You’re signed out.";
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private async Task<IActionResult> RedirectToLocalOrDashboardAsync(string? returnUrl, ApplicationUser user)
    {
        if (Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        if (await userManager.IsInRoleAsync(user, "Admin"))
        {
            return RedirectToAction("Admin", "Dashboard")!;
        }

        if (await userManager.IsInRoleAsync(user, "Organization"))
        {
            return RedirectToAction("Organization", "Dashboard")!;
        }

        return RedirectToAction("Volunteer", "Dashboard")!;
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}
