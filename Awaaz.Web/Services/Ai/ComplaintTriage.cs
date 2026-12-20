using System.Text.RegularExpressions;
using Awaaz.Web.Data;
using Awaaz.Web.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Services.Ai;

public sealed record TriageResult(string? Category, string Priority, string Reason, bool? Duplicate, bool FromAi, string Provider = "local");

public sealed class ComplaintTriage(ApplicationDbContext db, IAwaazAiService ai, TimeProvider clock,
    ILogger<ComplaintTriage> logger)
{
    private sealed record Suggestion(string Category, string Priority, string Reason);
    private static readonly string[] Priorities = ["Low", "Medium", "High"];
    private static readonly string[] Critical =
        ["danger", "dangerous", "emergency", "fire", "injured", "hazard", "falling", "illegal", "chainsaw", "deafening"];
    private static readonly string[] Persistent =
        ["night", "nightly", "continuous", "constantly", "daily", "hours", "repeated", "hospital", "school", "dying", "damaged"];
    private static readonly Dictionary<string, string[]> Topics = new()
    {
        ["cutting"] = ["cutting", "cut", "chopping", "chainsaw", "logging", "felled", "felling"],
        ["dying"] = ["dry", "dead", "dying", "wilted", "neglected", "withered", "water", "watering"],
        ["requiring"] = ["empty", "bare", "vacant", "barren", "shade", "need", "needed", "planting"],
        ["damaged"] = ["damage", "damaged", "broken", "vandalism", "destroyed", "uprooted", "trampled", "fallen"],
        ["construction"] = ["construction", "drilling", "drill", "building", "hammering", "demolition", "excavator"],
        ["traffic"] = ["traffic", "road", "car", "bus", "motorcycle", "vehicles", "vehicle", "horn", "horns", "honking", "trucks"],
        ["industrial"] = ["factory", "industrial", "industry", "machinery", "machines", "workshop"],
        ["music"] = ["music", "speaker", "speakers", "wedding", "loudspeaker", "party", "concert", "amplified"],
        ["residential"] = ["residential", "neighbors", "neighbours", "house", "apartment", "dogs", "barking"],
        ["generator"] = ["generator", "generators", "engine", "diesel"]
    };

    public async Task<TriageResult> SuggestAsync(TriageRequest request, CancellationToken token)
    {
        var noise = request.Kind == "noise";
        var categories = noise ? await ActiveNoiseCategoriesAsync(token) : PlantationIssueInputViewModel.Categories;
        var words = Words($"{request.Title} {request.Description}");
        var urgent = words.Overlaps(Critical);
        var repeated = words.Overlaps(Persistent);
        string? category = categories.OrderByDescending(name => Score(name, words))
            .ThenByDescending(name => name.Contains("other", StringComparison.OrdinalIgnoreCase)).FirstOrDefault();
        var priority = urgent ? "High" : repeated ? "Medium" : "Low";
        var reason = urgent ? "Possible immediate harm or illegal activity needs prompt review."
            : repeated ? "Ongoing disruption or damage merits a timely review."
            : "The description does not mention an immediate hazard or repeated disruption.";
        var provider = "local";

        // Only allowlisted signals leave AAWAZ. Never send report text, photos, GPS or neighboring records.
        var signals = Topics.Values.SelectMany(x => x).Concat(Critical).Concat(Persistent)
            .Where(words.Contains).Distinct().ToArray();
        if (categories.Count > 0 && signals.Length > 0)
        {
            var response = await ai.GenerateAsync<Suggestion>(
                "Classify these environmental report signals using exactly one allowed category and priority. " +
                "High means immediate harm; medium means persistent or significant impact. Give one short reason under 160 characters.",
                new { request.Kind, signals, categories },
                new { type = "object", properties = new {
                    category = new { type = "string", @enum = categories },
                    priority = new { type = "string", @enum = Priorities },
                    reason = new { type = "string" }
                }, required = new[] { "category", "priority", "reason" } },
                value => categories.Contains(value.Category) && Priorities.Contains(value.Priority) &&
                    AiText.Safe(value.Reason, 160) && (!urgent || value.Priority == "High"), token);
            if (response.Value is { } result)
            {
                (category, priority, reason) = (result.Category, result.Priority, AiText.Plain(result.Reason, 160));
                provider = response.Provider;
            }
        }
        var duplicate = category is null ? null : await HasDuplicateAsync(request, category, token);
        return new(category, priority, reason, duplicate, provider != "local", provider);
    }

    private async Task<IReadOnlyList<string>> ActiveNoiseCategoriesAsync(CancellationToken token)
    {
        using var lookup = CancellationTokenSource.CreateLinkedTokenSource(token);
        lookup.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            return await db.NoiseCategories.AsNoTracking().Where(c => c.IsActive)
                .OrderBy(c => c.Name).Take(100).Select(c => c.Name).ToListAsync(lookup.Token);
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            logger.LogWarning("Noise categories unavailable. Suggesting priority only.");
            return [];
        }
    }

    private static int Score(string category, HashSet<string> words)
    {
        var label = Words(category);
        label.ExceptWith(["trees", "tree", "plantation", "plants", "noise", "area", "sites", "areas", "pollution"]);
        var score = label.Count(words.Contains) * 2;
        foreach (var (topic, keywords) in Topics)
            if (label.Contains(topic) || label.Overlaps(keywords))
                score += keywords.Count(words.Contains);
        return score;
    }

    private sealed class NearbyReport
    {
        public required string Description { get; init; }
        public required string Location { get; init; }
        public decimal? Latitude { get; init; }
        public decimal? Longitude { get; init; }
        public DateTime Created { get; init; }
    }

    private async Task<bool?> HasDuplicateAsync(TriageRequest request, string category, CancellationToken token)
    {
        var lat = request.Latitude.GetValueOrDefault();
        var lon = request.Longitude.GetValueOrDefault();
        var gps = request.Latitude.HasValue && request.Longitude.HasValue && WorkflowRules.IsValidCoordinates(lat, lon);
        var area = request.Location?.Trim().ToLowerInvariant() ?? "";
        if (!gps && area.Length < 3) return null;
        var since = clock.GetUtcNow().UtcDateTime.AddDays(-30);
        // Allow for narrowing longitude degrees near the poles and wrapping at the date line.
        var parallel = Math.Cos(Math.Min(90, Math.Abs((double)lat) + 0.002) * Math.PI / 180);
        var longitudeSpan = (decimal)Math.Min(180, 0.002 / Math.Max(0.00001, parallel));
        using var lookup = CancellationTokenSource.CreateLinkedTokenSource(token);
        lookup.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            var query = request.Kind == "noise"
                ? db.NoiseReports.AsNoTracking()
                    .Where(x => x.Complaint != null && x.CreatedAtUtc >= since && x.NoiseCategory.Name == category)
                    .Select(x => new NearbyReport { Description = x.Description, Location = x.LocationDescription,
                        Latitude = x.Latitude, Longitude = x.Longitude, Created = x.CreatedAtUtc })
                : db.PlantationIssues.AsNoTracking()
                    .Where(x => x.Complaint != null && x.CreatedAtUtc >= since && x.Title == category)
                    .Select(x => new NearbyReport { Description = x.Description, Location = x.LocationDescription,
                        Latitude = x.Latitude, Longitude = x.Longitude, Created = x.CreatedAtUtc });

            // Bound the SQL candidate set before doing exact distance and token comparisons.
            var nearby = await query.Where(x =>
                (gps && x.Latitude >= lat - 0.002m && x.Latitude <= lat + 0.002m &&
                    ((x.Longitude >= lon - longitudeSpan && x.Longitude <= lon + longitudeSpan) ||
                     x.Longitude >= lon + 360 - longitudeSpan || x.Longitude <= lon - 360 + longitudeSpan)) ||
                (area.Length >= 3 && (!gps || x.Latitude == null || x.Longitude == null ||
                    (x.Latitude == 0 && x.Longitude == 0)) && x.Location.Trim().ToLower() == area))
                .OrderByDescending(x => x.Created).Take(60).ToListAsync(lookup.Token);
            return nearby.Any(x =>
            {
                var sameArea = gps && x.Latitude is decimal y && x.Longitude is decimal z && WorkflowRules.IsValidCoordinates(y, z)
                    ? WorkflowRules.CalculateDistanceMeters((double)lat, (double)lon, (double)y, (double)z) <= 200
                    : area.Length >= 3 && string.Equals(area, x.Location.Trim(), StringComparison.OrdinalIgnoreCase);
                return sameArea && Similar(request.Description, x.Description);
            });
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            logger.LogWarning("Local complaint comparison temporarily unavailable.");
            return null;
        }
    }

    private static HashSet<string> Words(string text) =>
        Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{M}\p{Nd}]+").Select(m => m.Value).ToHashSet();

    public static bool Similar(string left, string right)
    {
        var a = Words(left);
        var b = Words(right);
        string[] common = ["a", "an", "the", "and", "is", "on", "at", "in", "of", "to", "by", "are", "it", "for"];
        a.ExceptWith(common);
        b.ExceptWith(common);
        if (a.Count == 2 && a.SetEquals(b)) return true;
        var overlap = a.Count(b.Contains);
        // Sørensen–Dice similarity, with a minimum signal for short descriptions.
        return overlap >= 3 && 2.0 * overlap / (a.Count + b.Count) >= 0.8;
    }
}
