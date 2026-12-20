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
public sealed class AttendanceController(ApplicationDbContext dbContext, CertificateIssuanceService issuance, TimeProvider clock) : Controller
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
                AlreadyCheckedIn = x.AttendanceCheckIn != null && x.AttendanceCheckIn.GpsResult == GpsResult.WithinExpectedArea,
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

        if (registration.AttendanceCheckIn?.GpsResult == GpsResult.WithinExpectedArea)
        {
            TempData["ErrorMessage"] = "This registration already has a check-in.";
            return RedirectToAction(nameof(CheckIn), new { registrationId });
        }

        var now = clock.GetUtcNow().UtcDateTime;
        if (registration.RegistrationStatus == PlantationRegistrationStatus.Cancelled ||
            registration.PlantationEvent.ApprovalStatus != PlantationEventApprovalStatus.Approved ||
            now < registration.PlantationEvent.StartAtUtc ||
            now > registration.PlantationEvent.EndAtUtc)
        {
            TempData["ErrorMessage"] = "Check-in is available only during the approved event.";
            return RedirectToAction(nameof(CheckIn), new { registrationId });
        }

        if (!ModelState.IsValid)
            return View(await BuildModelAsync(registrationId, userId));

        var hasCoordinates = model.Latitude.HasValue && model.Longitude.HasValue;
        if (!hasCoordinates || !WorkflowRules.IsValidCoordinates(model.Latitude!.Value, model.Longitude!.Value))
        {
            ModelState.AddModelError(string.Empty, "Provide a valid GPS location and retry while you are within 100 metres of the event.");
            return View(await BuildModelAsync(registrationId, userId));
        }

        var latitude = model.Latitude!.Value;
        var longitude = model.Longitude!.Value;
        if (!WorkflowRules.IsValidCoordinates(registration.PlantationEvent.Latitude, registration.PlantationEvent.Longitude))
        {
            ModelState.AddModelError(string.Empty, "The event location is invalid. Please contact the organizer.");
            return View(await BuildModelAsync(registrationId, userId));
        }
        var distance = (decimal)WorkflowRules.CalculateDistanceMeters((double)latitude, (double)longitude,
            (double)registration.PlantationEvent.Latitude, (double)registration.PlantationEvent.Longitude);
        var result = distance <= 100 ? GpsResult.WithinExpectedArea : GpsResult.OutsideExpectedArea;
        var notes = model.Notes?.Trim();

        if (result != GpsResult.WithinExpectedArea)
        {
            ModelState.AddModelError(string.Empty, "You are outside the event area. Move within 100 metres and retry during the event.");
            return View(await BuildModelAsync(registrationId, userId));
        }
        var checkIn = registration.AttendanceCheckIn;
        if (checkIn is null)
        {
            checkIn = new AttendanceCheckIn { Id = Guid.NewGuid(), PlantationRegistrationId = registration.Id };
            dbContext.AttendanceCheckIns.Add(checkIn);
        }
        checkIn.CheckedInAtUtc = now;
        checkIn.Latitude = latitude;
        checkIn.Longitude = longitude;
        checkIn.DistanceFromEventMeters = distance;
        checkIn.GpsResult = result;
        checkIn.Notes = notes;
        try { await dbContext.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            // A simultaneous valid check-in won the existing unique registration index.
            dbContext.ChangeTracker.Clear();
            if (!await dbContext.AttendanceCheckIns.AnyAsync(x => x.PlantationRegistrationId == registrationId &&
                x.GpsResult == GpsResult.WithinExpectedArea)) throw;
        }
        await issuance.TryIssueAsync(registrationId, User);
        TempData["StatusMessage"] = "Check-in recorded within the expected event area.";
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
                AlreadyCheckedIn = x.AttendanceCheckIn != null && x.AttendanceCheckIn.GpsResult == GpsResult.WithinExpectedArea,
                ExistingResult = x.AttendanceCheckIn == null ? null : x.AttendanceCheckIn.GpsResult
            }).SingleAsync();

    private Guid GetUserId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("The authenticated user ID is invalid.");

}
