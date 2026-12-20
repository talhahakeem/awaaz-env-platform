using System.Security.Claims;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Controllers;

[ValidateAntiForgeryToken, EnableRateLimiting("Ai"), RequestSizeLimit(32 * 1024)]
[Consumes("application/json"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AiController(EcoAssistant assistant, ComplaintTriage triage, ContentWriter writer,
    ApplicationDbContext db) : Controller
{
    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Chat([FromBody] ChatRequest? request, CancellationToken token)
    {
        if (!ModelState.IsValid || request is null || AiText.Plain(request.Message, 600).Length == 0)
            return BadRequest(new { message = "Enter a question of up to 600 characters." });
        return Ok(await assistant.ReplyAsync(AiText.Plain(request.Message, 600), token));
    }

    [HttpPost, Authorize(Roles = "Volunteer")]
    public async Task<IActionResult> Triage([FromBody] TriageRequest? request, CancellationToken token)
    {
        if (!ModelState.IsValid || request is null || AiText.Plain(request.Description, 4000).Length < 5)
            return BadRequest(new { message = "Check the location and enter a description of 5 to 4,000 characters." });
        return Ok(await triage.SuggestAsync(request, token));
    }

    [HttpPost, Authorize(Roles = "Organization")]
    public async Task<IActionResult> EventDraft([FromBody] DraftRequest? request, CancellationToken token)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !await db.OrganizationProfiles.AsNoTracking().AnyAsync(p => p.UserId == id &&
                p.VerificationStatus == OrganizationVerificationStatus.Approved, token))
            return Forbid();
        return await Draft(request, false, token);
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public Task<IActionResult> CampaignDraft([FromBody] DraftRequest? request, CancellationToken token) =>
        Draft(request, true, token);

    private async Task<IActionResult> Draft(DraftRequest? request, bool campaign, CancellationToken token)
    {
        if (!ModelState.IsValid || request is null || AiText.Plain(request.Title, 200).Length == 0)
            return BadRequest(new { message = "Check the date and location and enter a title of up to 200 characters." });
        return Ok(await writer.DraftAsync(request, campaign, token));
    }
}
