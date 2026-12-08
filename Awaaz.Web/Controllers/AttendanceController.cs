using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Controllers;

[Authorize(Roles = "Volunteer")]
public sealed class AttendanceController(ApplicationDbContext dbContext) : Controller
{
    [HttpGet]
    public async Task<IActionResult> CheckIn(Guid registrationId)
    {
        var userId = GetUserId();
        var model = await dbContext.PlantationRegistrations
            .AsNoTracking()
            .Where(x => x.Id == registrationId && x.VolunteerUserId == userId &&
                        x.RegistrationStatus != PlantationRegistrationStatus.Cancelled)
            .Select(x => new CheckInViewModel
            {
                RegistrationId = x.Id,
                EventTitle = x.PlantationEvent.Title,
                StartAtUtc = x.PlantationEvent.StartAtUtc,
                EndAtUtc = x.PlantationEvent.EndAtUtc,
                EventLatitude = x.PlantationEvent.Latitude,
                EventLongitude = x.PlantationEvent.Longitude,
                AlreadyCheckedIn = x.AttendanceCheckIn != null,
                ExistingResult = x.AttendanceCheckIn == null
                    ? null
                    : x.AttendanceCheckIn.GpsResult
            })
            .SingleOrDefaultAsync();

        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("Sensitive")]
    public async Task<IActionResult> CheckIn(Guid registrationId, CheckInViewModel model)
    {
        var userId = GetUserId();
        var registration = await dbContext.PlantationRegistrations
            .Include(x => x.PlantationEvent)
            .Include(x => x.AttendanceCheckIn)
            .SingleOrDefaultAsync(x => x.Id == registrationId && x.VolunteerUserId == userId);

        if (registration is null)
        {
            return NotFound();
        }

        if (registration.AttendanceCheckIn is not null)
        {
            TempData["ErrorMessage"] = "This registration already has a check-in.";
            return RedirectToAction(nameof(CheckIn), new { registrationId });
        }

        var now = DateTime.UtcNow;
        if (registration.RegistrationStatus == PlantationRegistrationStatus.Cancelled ||
            registration.PlantationEvent.ApprovalStatus != PlantationEventApprovalStatus.Approved ||
            now < registration.PlantationEvent.StartAtUtc ||
            now > registration.PlantationEvent.EndAtUtc)
        {
            TempData["ErrorMessage"] = "Check-in is available only during the approved event.";
            return RedirectToAction(nameof(CheckIn), new { registrationId });
        }

        var hasCoordinates = model.Latitude.HasValue && model.Longitude.HasValue;
        if (hasCoordinates &&
            (model.Latitude is < -90 or > 90 || model.Longitude is < -180 or > 180))
        {
            ModelState.AddModelError(string.Empty, "The received GPS coordinates are invalid.");
            return View(await BuildModelAsync(registrationId, userId));
        }

        var result = GpsResult.Unavailable;
        decimal latitude = 0;
        decimal longitude = 0;
        decimal? distance = null;
        var notes = model.Notes?.Trim();

        if (hasCoordinates)
        {
            latitude = model.Latitude!.Value;
            longitude = model.Longitude!.Value;
            distance = (decimal)WorkflowRules.CalculateDistanceMeters(
                (double)latitude,
                (double)longitude,
                (double)registration.PlantationEvent.Latitude,
                (double)registration.PlantationEvent.Longitude);
            result = distance <= 100
                ? GpsResult.WithinExpectedArea
                : GpsResult.OutsideExpectedArea;
        }
        else
        {
            notes = string.IsNullOrWhiteSpace(notes)
                ? "Browser location was unavailable or permission was denied."
                : notes;
        }

        dbContext.AttendanceCheckIns.Add(new AttendanceCheckIn
        {
            Id = Guid.NewGuid(),
            PlantationRegistrationId = registration.Id,
            CheckedInAtUtc = now,
            Latitude = latitude,
            Longitude = longitude,
            DistanceFromEventMeters = distance,
            GpsResult = result,
            Notes = notes
        });
        await dbContext.SaveChangesAsync();
        TempData["StatusMessage"] = result == GpsResult.WithinExpectedArea
            ? "Check-in recorded within the expected event area."
            : "Check-in recorded. GPS location was not within the expected area; this does not verify participation.";
        return RedirectToAction(nameof(CheckIn), new { registrationId });
    }

    private async Task<CheckInViewModel> BuildModelAsync(Guid registrationId, Guid userId) =>
        await dbContext.PlantationRegistrations.AsNoTracking()
            .Where(x => x.Id == registrationId && x.VolunteerUserId == userId)
            .Select(x => new CheckInViewModel
            {
                RegistrationId = x.Id,
                EventTitle = x.PlantationEvent.Title,
                StartAtUtc = x.PlantationEvent.StartAtUtc,
                EndAtUtc = x.PlantationEvent.EndAtUtc,
                EventLatitude = x.PlantationEvent.Latitude,
                EventLongitude = x.PlantationEvent.Longitude,
                AlreadyCheckedIn = x.AttendanceCheckIn != null,
                ExistingResult = x.AttendanceCheckIn == null ? null : x.AttendanceCheckIn.GpsResult
            }).SingleAsync();

    private Guid GetUserId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("The authenticated user ID is invalid.");

}
