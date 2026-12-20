using System.Globalization;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;

namespace Awaaz.Web.Services.Ai;

public sealed record ContentDraft(string Description, string[] Highlights, bool FromAi, string Provider = "local");

public sealed class ContentWriter(IAwaazAiService ai)
{
    private sealed record Copy(string Description, string[] Highlights);

    public async Task<ContentDraft> DraftAsync(DraftRequest request, bool campaign, CancellationToken token)
    {
        var title = AiText.Plain(request.Title, 200);
        var location = AiText.Plain(request.Location, 500);
        var date = request.Date?.ToString("d MMMM yyyy 'at' HH:mm 'UTC'", CultureInfo.InvariantCulture);
        var language = campaign ? request.Language : AwarenessCampaignLanguage.English;
        var subject = campaign ? "awareness campaign" : "plantation event";
        var response = await ai.GenerateAsync<Copy>(
            $"Write an inviting AAWAZ {subject} description in {language} and two or three practical highlights. " +
            "Use the supplied title and details. Omit unknown facts. No inventions, promises, statistics, supplies or sign-up deadlines. " +
            "Keep the paragraph under 650 characters and each highlight under 120 characters.",
            new { title, location, date, topic = campaign ? request.Category.ToString() : "Tree planting" },
            new { type = "object", properties = new {
                description = new { type = "string" },
                highlights = new { type = "array", minItems = 2, maxItems = 3, items = new { type = "string" } }
            }, required = new[] { "description", "highlights" } },
            copy => copy.Highlights is { Length: 2 or 3 } highlights && AiText.Safe(copy.Description, 650) &&
                highlights.All(h => AiText.Safe(h, 120)) &&
                highlights.Distinct(StringComparer.OrdinalIgnoreCase).Count() == highlights.Length, token);

        if (response.Value is { } generated)
            return new(AiText.Plain(generated.Description, 650),
                generated.Highlights.Select(h => AiText.Plain(h, 120)).ToArray(), true, response.Provider);

        var where = location.Length == 0 ? "" : $" at {location}";
        var when = date == null ? "" : $" on {date}";
        if (!campaign)
            return new($"Join us for {title}{where}{when}. Help plant young trees and give them a healthy start. " +
                "Bring a neighbor and learn how to care for the trees after planting day.",
                ["Register before the event starts.", "Check in at the planting site and follow the organizer’s guidance.",
                 "Share a planting photo as evidence of your work."], false);

        var (action, urdu) = request.Category switch
        {
            AwarenessCampaignCategory.NoisePollutionAwareness =>
                ("Keep music low at night and avoid unnecessary honking.", "رات کو موسیقی کی آواز کم رکھیں اور بلا ضرورت ہارن نہ بجائیں۔"),
            AwarenessCampaignCategory.PlantationAndTreeConservation =>
                ("Check on a young tree in your street and arrange regular watering.", "اپنی گلی کے پودوں کی دیکھ بھال اور باقاعدہ پانی دینے کا انتظام کریں۔"),
            AwarenessCampaignCategory.CommunityParticipation =>
                ("Invite a neighbor to join a local planting drive.", "کسی پڑوسی کو مقامی شجرکاری مہم میں شامل ہونے کی دعوت دیں۔"),
            _ => ("Choose one single-use item to replace with a reusable alternative.", "ایک بار استعمال ہونے والی چیز کا قابلِ استعمال متبادل اپنائیں۔")
        };
        if (language == AwarenessCampaignLanguage.Urdu)
        {
            var details = string.Join(" · ", new[] { location, request.Date?.ToString("dd/MM/yyyy HH:mm 'UTC'") }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            return new($"مہم «{title}» میں شامل ہوں۔ {details} اپنے محلے کے ماحول کو بہتر بنانے کے لیے آج ہی ایک چھوٹا قدم اٹھائیں۔",
                [urdu, "اپنا تجربہ دوستوں اور پڑوسیوں سے بانٹیں۔"], false);
        }
        return new($"Take part in {title}{where}{when}. Start with one practical change in your neighborhood. " +
            "Share what worked so others can try it too.",
            [action, "Ask a friend to try it with you.", "Compare notes after a week and share one useful tip."], false);
    }
}
