using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Awaaz.Web.Data;
using Awaaz.Web.Models.ViewModels;
using Awaaz.Web.Services.Ai;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Awaaz.Web.Tests;

public sealed class GeminiServiceTests
{
    [Theory]
    [InlineData("missing")]
    [InlineData("timeout")]
    [InlineData("quota")]
    [InlineData("error")]
    [InlineData("malformed")]
    [InlineData("blocked")]
    [InlineData("unsafe")]
    public async Task ProviderFailuresUseEditableLocalCopy(string scenario)
    {
        var handler = new FakeGemini(scenario);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://provider.invalid/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var key = scenario == "missing" ? "" : Guid.NewGuid().ToString("N");
        var writer = new ContentWriter(Service(http, cache, key));
        var input = new DraftRequest { Title = "Greener streets", Location = "City park" };
        var result = await writer.DraftAsync(input, false, default);
        Assert.False(result.FromAi);
        Assert.Contains("Greener streets", result.Description);
        Assert.DoesNotContain("<script>", result.Description);
        Assert.InRange(result.Highlights.Length, 2, 3);
        if (scenario == "quota") await writer.DraftAsync(input, false, default);
        Assert.Equal(scenario == "missing" ? 0 : 1, handler.Requests);
    }

    [Fact]
    public async Task EnvironmentKeyIsSentOnlyInHeaderAndStructuredResponsesAreUsed()
    {
        var handler = new FakeGemini("success");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://provider.invalid/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var key = Guid.NewGuid().ToString("N");
        var writer = new ContentWriter(Service(http, cache, "", key));
        var result = await writer.DraftAsync(new DraftRequest { Title = "Plant trees" }, false, default);
        Assert.True(result.FromAi);
        Assert.Equal("Join your neighbors", result.Description);
        Assert.Equal(2, result.Highlights.Length);
        Assert.Equal(key, handler.Header);
        Assert.EndsWith("/models/gemini-3.1-flash-lite:generateContent", handler.Url);
        Assert.DoesNotContain(key, handler.Url);
        Assert.DoesNotContain(key, handler.Body);
        Assert.Contains("responseJsonSchema", handler.Body);
    }

    [Fact]
    public async Task TriageSendsOnlySignalsAndRejectsUnrecognizedCategories()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var handler = new FakeGemini("invented");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://provider.invalid/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var triage = new ComplaintTriage(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
            Service(http, cache, Guid.NewGuid().ToString("N")), TimeProvider.System, NullLogger<ComplaintTriage>.Instance);
        var result = await triage.SuggestAsync(new TriageRequest
        {
            Kind = "plantation", Title = "Private-title", Location = "Private-area",
            Description = "Dying trees outside private-home", Latitude = 41.123456m, Longitude = -74.3m
        }, default);
        Assert.Contains("dying", handler.Body);
        Assert.DoesNotContain("private", handler.Body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("41.123456", handler.Body);
        Assert.False(result.FromAi);
        Assert.Equal("Neglected or dying plants", result.Category);
    }

    [Theory]
    [InlineData("User location is not supported for the API use.", "region")]
    [InlineData("API_KEY_INVALID", "invalid-key")]
    [InlineData("Enable billing", "billing")]
    [InlineData("Invalid argument", "request")]
    public async Task BadRequestUsesSafeDiagnosticWithoutBlindRetry(string message, string expected)
    {
        var handler = new FakeGemini("rejected") { Rejection = message + " sensitive prompt" };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://provider.invalid/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = Service(http, cache, Guid.NewGuid().ToString("N"));
        var result = await service.GenerateAsync<object>("Test", new { }, new { }, _ => true, default);
        Assert.Null(result.Value);
        Assert.Equal(expected, result.UnavailableReason);
        Assert.Equal(1, handler.Requests);
    }

    [Fact]
    public async Task ExplicitSchemaRejectionUsesJsonModeAndRetainsDraftValidation()
    {
        var handler = new FakeGemini("schema");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://provider.invalid/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var key = Guid.NewGuid().ToString("N");
        var writer = new ContentWriter(Service(http, cache, " \"" + key + "\" "));
        var input = new DraftRequest { Title = "Water young trees" };
        Assert.True((await writer.DraftAsync(input, false, default)).FromAi);
        Assert.Equal(key, handler.Header);
        Assert.Equal(2, handler.Requests);
        using var json = JsonDocument.Parse(handler.Body);
        var config = json.RootElement.GetProperty("generationConfig");
        Assert.False(config.TryGetProperty("responseJsonSchema", out _));
        Assert.Equal("application/json", config.GetProperty("responseMimeType").GetString());
        Assert.Contains("highlights", json.RootElement.GetProperty("systemInstruction").GetRawText());
        Assert.True((await writer.DraftAsync(input, true, default)).FromAi);
        Assert.Equal(3, handler.Requests);
    }

    [Fact]
    public async Task ValidatedProviderOutputDrivesChatAndBothTriageForms()
    {
        using var factory = new TestApplicationFactory();
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<Awaaz.Web.Services.NoiseCategoryInitializer>().EnsureAsync();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var handler = new FakeGemini("chat");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://provider.invalid/") };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = Service(http, cache, Guid.NewGuid().ToString("N"));
        var assistant = new EcoAssistant(db, service, TimeProvider.System, NullLogger<EcoAssistant>.Instance);
        var reply = await assistant.ReplyAsync("Upcoming events", default);
        Assert.True(reply.FromAi);
        Assert.Null(reply.FallbackReason);
        var triage = new ComplaintTriage(db, service, TimeProvider.System, NullLogger<ComplaintTriage>.Instance);
        foreach (var (kind, description) in new[] { ("noise", "Construction drilling"), ("plantation", "Trees need watering") })
        {
            handler.ResponseCategory = kind == "noise" ? "Construction" : "Neglected or dying plants";
            var result = await triage.SuggestAsync(new TriageRequest { Kind = kind, Description = description }, default);
            Assert.True(result.FromAi);
            Assert.Equal(handler.ResponseCategory, result.Category);
        }
    }

    private static IAwaazAiService Service(HttpClient http, IMemoryCache cache, string key, string? alias = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Ai:GeminiApiKey"] = key, ["GEMINI_API_KEY"] = alias, ["Ai:Model"] = "gemini-2.0-flash"
        }).Build();
        return new AwaazAiService(new GroqAiService(http, config, cache, NullLogger<GroqAiService>.Instance),
            new GeminiAiService(http, config, cache, NullLogger<GeminiAiService>.Instance));
    }

    private sealed class FakeGemini(string scenario) : HttpMessageHandler
    {
        public string? Rejection { get; init; }
        public string? ResponseCategory { get; set; }
        public int Requests { get; private set; }
        public string Url { get; private set; } = "";
        public string Header { get; private set; } = "";
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            Url = request.RequestUri!.AbsoluteUri;
            Header = request.Headers.GetValues("x-goog-api-key").Single();
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            if (scenario == "rejected" || scenario == "schema" && Body.Contains("responseJsonSchema"))
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = JsonContent.Create(new { error = new { message = Rejection ?? "Unsupported responseJsonSchema" } })
                };
            if (scenario == "timeout") throw new TaskCanceledException();
            if (scenario == "error") return new HttpResponseMessage(HttpStatusCode.BadGateway);
            if (scenario == "quota") return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            if (scenario == "malformed") return new HttpResponseMessage { Content = new StringContent("{") };
            var text = scenario == "invented"
                ? JsonSerializer.Serialize(new { category = "Invented", priority = "Low", reason = "Unsupported" })
                : JsonSerializer.Serialize(new { description = scenario == "unsafe" ? "<script>test</script>" : "Join your neighbors",
                    highlights = new[] { "Plant a tree", "Care for it weekly" } });
            if (scenario == "chat")
                text = ResponseCategory is null ? JsonSerializer.Serialize(new { answer = "Browse the event directory." })
                    : JsonSerializer.Serialize(new { category = ResponseCategory, priority = "Medium", reason = "Review required." });
            return new HttpResponseMessage
            {
                Content = JsonContent.Create(new
                {
                    candidates = new[] { new { finishReason = scenario == "blocked" ? "SAFETY" : "STOP",
                        content = new { parts = new[] { new { text } } } } }
                })
            };
        }
    }
}
