using Awaaz.Web.Data;
using Awaaz.Web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Services.Ai;

public sealed record ResourceLink(string Label, string Url);
public sealed record ChatReply(string Answer, ResourceLink[] Links, bool FromAi, string? FallbackReason = null, string Provider = "local");

public sealed class EcoAssistant(ApplicationDbContext db, IAwaazAiService ai, TimeProvider clock,
    ILogger<EcoAssistant> logger)
{
    private sealed record AnswerText(string Answer);
    private sealed record PublicItem(string Title, string Detail, string Path);
    private static readonly ResourceLink Events = new("Browse events", "/PlantationEvents");
    private static readonly ResourceLink Campaigns = new("Browse campaigns", "/Awareness");
    private static readonly ResourceLink Registrations = new("My registrations", "/PlantationEvents/MyRegistrations");
    private static readonly ResourceLink Certificates = new("My certificates", "/Certificates");
    private static readonly ResourceLink Verify = new("Verify a certificate", "/Certificates/Verify");
    private static readonly ResourceLink Noise = new("Report noise", "/NoiseReports/Create");
    private static readonly ResourceLink Plant = new("Report a plantation issue", "/PlantationIssues/Create");
    private const string Participation = "Join an approved event before it starts. During the event's UTC window, " +
        "open My registrations and check in with GPS within 100 metres of the site. Upload a photo as evidence. " +
        "Once the organizer accepts it and your check-in is verified, the certificate is issued automatically. " +
        "Check My registrations for missing steps or open My certificates to retry.";
    private const string Reporting = "Sign in as a volunteer. Choose a noise report or plantation issue, select a category, " +
        "describe what happened and add a location. Noise reports require coordinates. You can attach a photo. " +
        "Submit the report, then track it from the corresponding list in your account.";
    private const string Verification = "Open Verify a certificate and enter the printed certificate number, or scan its QR code. " +
        "The public verification page shows the recipient, organizer, event and issue date for a valid number.";

    public async Task<ChatReply> ReplyAsync(string message, CancellationToken token)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        PublicItem[] events = [], campaigns = [];
        var available = true;
        using var lookup = CancellationTokenSource.CreateLinkedTokenSource(token);
        lookup.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            var upcoming = await db.PlantationEvents.AsNoTracking()
                .Where(e => e.ApprovalStatus == PlantationEventApprovalStatus.Approved && e.StartAtUtc > now)
                .OrderBy(e => e.StartAtUtc).ThenBy(e => e.Id).Take(4)
                .Select(e => new { e.Id, e.Title, e.StartAtUtc, e.LocationDescription }).ToListAsync(lookup.Token);
            events = upcoming.Select(e => new PublicItem(AiText.Plain(e.Title, 90),
                $"{e.StartAtUtc:dd MMM yyyy, HH:mm} UTC · {AiText.Plain(e.LocationDescription, 100)}",
                $"/PlantationEvents/Details/{e.Id}")).ToArray();
            var active = await db.AwarenessCampaigns.AsNoTracking()
                .Where(c => c.Status == AwarenessCampaignStatus.Published &&
                    (c.StartsAtUtc == null || c.StartsAtUtc <= now) && (c.EndsAtUtc == null || c.EndsAtUtc >= now))
                .OrderByDescending(c => c.StartsAtUtc ?? c.CreatedAtUtc).ThenBy(c => c.Id).Take(4)
                .Select(c => new { c.Id, c.Title, Excerpt = c.Content.Length <= 180 ? c.Content : c.Content.Substring(0, 180) }).ToListAsync(lookup.Token);
            campaigns = active.Select(c => new PublicItem(AiText.Plain(c.Title, 90),
                AiText.Plain(c.Excerpt, 160), $"/Awareness/Details/{c.Id}")).ToArray();
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            available = false;
            logger.LogWarning("Public activity lookup unavailable. Using the AAWAZ guide.");
        }

        var local = Guide(message, events, campaigns, available);
        var response = await ai.GenerateAsync<AnswerText>(
            "You are the AAWAZ Eco-Assistant. Answer only questions about AAWAZ and environmental participation. " +
            "Use only the directory, guide and live items provided. Do not invent dates, eligibility or availability. " +
            "If records are unavailable, direct people to the directory. Use at most 650 characters.",
            new { question = message, asOfUtc = now, available, events, campaigns,
                guide = new { participation = Participation, reporting = Reporting, verification = Verification },
                directory = new[] { Events, Campaigns, Registrations, Certificates, Verify, Noise, Plant } },
            new { type = "object", properties = new { answer = new { type = "string" } }, required = new[] { "answer" } },
            result => AiText.Safe(result.Answer, 650), token);
        return response.Value is { } result
            ? local with { Answer = AiText.Plain(result.Answer, 650), FromAi = true, Provider = response.Provider }
            : local with { FallbackReason = response.UnavailableReason ?? "output" };
    }

    private static ChatReply Guide(string question, PublicItem[] events, PublicItem[] campaigns, bool available)
    {
        var q = question.ToLowerInvariant();
        bool Has(params string[] words) => words.Any(word => q.Contains(word, StringComparison.Ordinal));
        if (Has("verify", "verification", "qr code", "valid certificate"))
            return new(Verification, [Verify, Certificates], false);
        if (Has("certificate", "check in", "check-in", "gps", "evidence", "attendance", "proof"))
            return new(Participation, [Registrations, Certificates, Verify], false);
        if (Has("complaint", "report", "noise", "pollution", "cutting", "issue", "dying"))
            return new(Reporting, [Noise, Plant], false);
        if (Has("campaign", "awareness"))
            return Listings(campaigns, Campaigns, "Active campaigns", available);
        if (Has("map", "near me", "nearby"))
            return new("Explore the map, select a marker and open the event to see its location and UTC schedule.",
                [new("Explore map", "/Maps/EventsPage"), Events], false);
        if (Has("join", "register", "sign up") && Has("event", "drive", "plantation"))
            return new("Sign in as a volunteer, open an upcoming event and choose Register for event. " +
                "Registration closes when the event starts or all places are taken. Find your place under My registrations.",
                [Events, Registrations], false);
        if (Has("event", "drive", "plant", "tree", "join", "upcoming"))
            return Listings(events, Events, "Upcoming plantation events", available);
        if (Has("volunteer", "register", "sign up", "organization"))
            return new("Register as a volunteer to join events and file reports. Organizations can propose events after administrator approval.",
                [new("Join as a volunteer", "/Account/RegisterVolunteer"), new("Apply as an organization", "/Account/RegisterOrganization")], false);
        return new("I can help you find planting events and awareness campaigns, file a report, check in or verify a certificate. What would you like to do?",
            [Events, Campaigns, Verify], false);
    }

    private static ChatReply Listings(PublicItem[] items, ResourceLink directory, string heading, bool available)
    {
        var answer = items.Length == 0
            ? available ? $"No {heading.ToLowerInvariant()} are listed right now." : "Live listings are temporarily unavailable. Try the directory below."
            : heading + "\n" + string.Join("\n", items.Select(x => $"• {x.Title} — {x.Detail}"));
        return new(answer, [.. items.Select(x => new ResourceLink(x.Title, x.Path)), directory], false);
    }
}
