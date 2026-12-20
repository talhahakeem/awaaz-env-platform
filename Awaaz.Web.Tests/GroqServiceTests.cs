using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services.Ai;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Awaaz.Web.Tests;

public sealed class GroqServiceTests
{
    [Theory]
    [InlineData("success", "groq", 1, 0)]
    [InlineData("absent", "gemini", 0, 1)]
    [InlineData("no-keys", "local", 0, 0)]
    [InlineData("quota", "gemini", 1, 1)]
    [InlineData("timeout", "gemini", 1, 1)]
    [InlineData("error", "gemini", 1, 1)]
    [InlineData("truncated", "gemini", 1, 1)]
    [InlineData("malformed", "gemini", 1, 1)]
    [InlineData("unsafe", "gemini", 1, 1)]
    [InlineData("both-down", "local", 1, 1)]
    public async Task DraftUsesFirstValidResult(string scenario, string provider, int primaryCalls, int secondaryCalls)
    {
        var handler = new ProviderHandler(scenario);
        using var groq = new HttpClient(handler) { BaseAddress = new Uri("https://api.groq.com/openai/v1/") };
        using var gemini = new HttpClient(handler) { BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["GROQ_API_KEY"] = scenario is "absent" or "no-keys" ? "" : Guid.NewGuid().ToString("N"),
            ["Ai:GeminiApiKey"] = scenario is "no-keys" ? "" : Guid.NewGuid().ToString("N")
        }).Build();
        var writer = new ContentWriter(new AwaazAiService(
            new GroqAiService(groq, config, cache, NullLogger<GroqAiService>.Instance),
            new GeminiAiService(gemini, config, cache, NullLogger<GeminiAiService>.Instance)));
        var draft = new DraftRequest { Title = "Green streets" };
        var result = await writer.DraftAsync(draft, false, default);
        Assert.Equal(provider, result.Provider);
        Assert.Equal(provider != "local", result.FromAi);
        Assert.DoesNotContain("<script>", result.Description);
        Assert.Equal(primaryCalls, handler.GroqRequests.Count);
        Assert.Equal(secondaryCalls, handler.GeminiCalls);
        Assert.False(handler.CrossedCredentials);
        if (scenario == "quota")
        {
            Assert.Equal("gemini", (await writer.DraftAsync(draft, true, default)).Provider);
            Assert.Single(handler.GroqRequests);
            Assert.Equal(2, handler.GeminiCalls);
        }
    }

    [Theory]
    [InlineData("401", "groq-auth")]
    [InlineData("model_permission_blocked_org", "groq-org-model")]
    [InlineData("model_permission_blocked_project", "groq-project-model")]
    [InlineData("unsupported_country_region_territory", "groq-region")]
    [InlineData("error code: 1010", "groq-edge")]
    [InlineData("other", "groq-forbidden")]
    public async Task AccessFailuresOnlyExposeFixedCodes(string rejection, string expected)
    {
        var handler = new ProviderHandler("denied") { Rejection = rejection };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.groq.com/openai/v1/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var key = Guid.NewGuid().ToString("N");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Ai:GroqApiKey"] = "Bearer " + key }).Build();
        var service = new GroqAiService(http, config, cache, NullLogger<GroqAiService>.Instance);
        var result = await service.GenerateAsync<object>("test", new { }, new { }, default);
        Assert.Null(result.Value);
        Assert.Equal(expected, result.UnavailableReason);
        Assert.Equal("Bearer " + key, Assert.Single(handler.GroqRequests).Authorization);
        Assert.Equal("AAWAZ/1.0", handler.Agent);
    }

    [Fact]
    public async Task TypedClientUsesBearerAndValidatedSchemasOnAllFourMvcRoutes()
    {
        using var parent = new TestApplicationFactory();
        var handler = new ProviderHandler("success");
        var key = Guid.NewGuid().ToString("N");
        using var factory = parent.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Ai:GroqApiKey"] = key, ["GROQ_API_KEY"] = Guid.NewGuid().ToString("N"),
                ["Ai:GroqModel"] = "openai/gpt-oss-20b", ["Ai:GeminiApiKey"] = Guid.NewGuid().ToString("N")
            }));
            builder.ConfigureTestServices(services => services.PostConfigureAll<HttpClientFactoryOptions>(options =>
                options.HttpMessageHandlerBuilderActions.Add(b => b.PrimaryHandler = handler)));
        });
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.OrganizationProfiles.Add(new OrganizationProfile
        {
            Id = Guid.NewGuid(), UserId = Guid.Parse("f0000000-0000-0000-0000-000000000001"),
            VerificationStatus = OrganizationVerificationStatus.Approved
        });
        db.NoiseCategories.Add(new NoiseCategory { Id = Guid.NewGuid(), Name = "Construction" });
        await db.SaveChangesAsync();

        async Task CheckAsync(string? role, string action, object input)
        {
            using var client = factory.CreateClient();
            if (role != null) client.DefaultRequestHeaders.Add("X-Test-Role", role);
            var html = await client.GetStringAsync("/");
            var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            client.DefaultRequestHeaders.Add("RequestVerificationToken", WebUtility.HtmlDecode(token));
            using var response = await client.PostAsJsonAsync("/Ai/" + action, input);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.True(payload.RootElement.GetProperty("fromAi").GetBoolean());
            Assert.Equal("groq", payload.RootElement.GetProperty("provider").GetString());
        }

        await CheckAsync(null, "Chat", new { message = "How do I join an event?" });
        await CheckAsync("Volunteer", "Triage", new
        {
            kind = "noise", description = "Construction drilling outside secret-landmark",
            location = "private-location", latitude = 31.57654, longitude = 74.34
        });
        await CheckAsync("Organization", "EventDraft", new { title = "Park planting" });
        await CheckAsync("Admin", "CampaignDraft", new { title = "Preserve young trees" });

        Assert.Equal(4, handler.GroqRequests.Count);
        Assert.Equal(0, handler.GeminiCalls);
        foreach (var (url, auth, body) in handler.GroqRequests)
        {
            Assert.Equal("https://api.groq.com/openai/v1/chat/completions", url);
            Assert.Equal("Bearer " + key, auth);
            Assert.DoesNotContain(key, body);
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            Assert.Equal("openai/gpt-oss-20b", root.GetProperty("model").GetString());
            var format = root.GetProperty("response_format").GetProperty("json_schema");
            Assert.True(format.GetProperty("strict").GetBoolean());
            Assert.False(format.GetProperty("schema").GetProperty("additionalProperties").GetBoolean());
        }
        var triage = handler.GroqRequests[1].Body;
        Assert.Contains("drilling", triage);
        Assert.DoesNotContain("secret-landmark", triage);
        Assert.DoesNotContain("private-location", triage);
        Assert.DoesNotContain("31.57654", triage);
        Assert.Empty(db.PlantationEvents);
        Assert.Empty(db.AwarenessCampaigns);
        Assert.Empty(db.NoiseReports);
    }

    private sealed class ProviderHandler(string scenario) : HttpMessageHandler
    {
        public List<(string Url, string Authorization, string Body)> GroqRequests { get; } = [];
        public string? Rejection { get; init; }
        public string? Agent { get; private set; }
        public int GeminiCalls { get; private set; }
        public bool CrossedCredentials { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!;
            var draft = JsonSerializer.Serialize(new { description = "Care for trees", highlights = new[] { "Water", "Mulch" } });
            if (url.Host == "generativelanguage.googleapis.com")
            {
                GeminiCalls++;
                CrossedCredentials |= request.Headers.Authorization != null;
                if (scenario == "both-down") return new HttpResponseMessage(HttpStatusCode.BadRequest);
                return new HttpResponseMessage { Content = JsonContent.Create(new
                {
                    candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text = draft } } } } }
                }) };
            }
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            GroqRequests.Add((url.AbsoluteUri, request.Headers.Authorization?.ToString() ?? "", body));
            CrossedCredentials |= request.Headers.Contains("x-goog-api-key");
            Agent = request.Headers.UserAgent.ToString();
            if (scenario == "denied")
                return new HttpResponseMessage(Rejection == "401" ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden)
                {
                    Content = JsonContent.Create(new { error = new { code = Rejection, message = "Sensitive error content" } })
                };
            if (scenario == "timeout") throw new TaskCanceledException();
            if (scenario == "quota") return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            if (scenario is "error" or "both-down") return new HttpResponseMessage(HttpStatusCode.BadGateway);
            var content = scenario switch
            {
                "unsafe" => draft.Replace("Care for trees", "<script>unsafe</script>"),
                "malformed" => "{",
                _ when body.Contains("Eco-Assistant") => JsonSerializer.Serialize(new { answer = "Browse the events page." }),
                _ when body.Contains("Classify these") => JsonSerializer.Serialize(new
                    { category = "Construction", priority = "Medium", reason = "Ongoing drilling." }),
                _ => draft
            };
            var finish = scenario == "truncated" ? "length" : "stop";
            return new HttpResponseMessage { Content = JsonContent.Create(new
            {
                choices = new[] { new { finish_reason = finish, message = new { content } } }
            }) };
        }
    }
}
