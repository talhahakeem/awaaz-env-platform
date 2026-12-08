using Awaaz.Web.Models;
using Microsoft.AspNetCore.Identity;

namespace Awaaz.Web.Services;

public sealed class IdentityInitializationService(
    RoleManager<IdentityRole<Guid>> roleManager,
    UserManager<ApplicationUser> userManager,
    IConfiguration configuration,
    ILogger<IdentityInitializationService> logger)
{
    private static readonly string[] ApplicationRoles = ["Admin", "Organization", "Volunteer"];

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        foreach (var roleName in ApplicationRoles)
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var result = await roleManager.CreateAsync(new IdentityRole<Guid>(roleName));
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Unable to create the '{roleName}' role: {FormatErrors(result.Errors)}");
            }
        }

        var adminEmail = configuration["AwaazAdmin:Email"];
        var adminPassword = configuration["AwaazAdmin:Password"];
        if (string.IsNullOrWhiteSpace(adminEmail) && string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogInformation(
                "Admin initialization skipped because AwaazAdmin:Email and AwaazAdmin:Password are not configured.");
            return;
        }

        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            throw new InvalidOperationException(
                "Both AwaazAdmin:Email and AwaazAdmin:Password must be configured together.");
        }

        var admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "Platform Administrator",
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow
            };

            var createResult = await userManager.CreateAsync(admin, adminPassword);
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Unable to create the configured admin account: {FormatErrors(createResult.Errors)}");
            }
        }

        if (!await userManager.IsInRoleAsync(admin, "Admin"))
        {
            var roleResult = await userManager.AddToRoleAsync(admin, "Admin");
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Unable to assign the Admin role: {FormatErrors(roleResult.Errors)}");
            }
        }

        logger.LogInformation("Admin role initialization completed for the configured account.");
    }

    private static string FormatErrors(IEnumerable<IdentityError> errors) =>
        string.Join("; ", errors.Select(error => error.Description));
}
