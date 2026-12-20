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

    private static GeminiAiService Service(HttpClient http, IMemoryCache cache, string key, string? alias = null) =>
        new(http, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Ai:GeminiApiKey"] = key, ["GEMINI_API_KEY"] = alias, ["Ai:Model"] = "gemini-2.0-flash"
        }).Build(), cache, NullLogger<GeminiAiService>.Instance);

    private sealed class FakeGemini(string scenario) : HttpMessageHandler
    {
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
            if (scenario == "timeout") throw new TaskCanceledException();
            if (scenario == "error") return new HttpResponseMessage(HttpStatusCode.BadGateway);
            if (scenario == "quota") return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            if (scenario == "malformed") return new HttpResponseMessage { Content = new StringContent("{") };
            var text = scenario == "invented"
                ? JsonSerializer.Serialize(new { category = "Invented", priority = "Low", reason = "Unsupported" })
                : JsonSerializer.Serialize(new { description = scenario == "unsafe" ? "<script>test</script>" : "Join your neighbors",
                    highlights = new[] { "Plant a tree", "Care for it weekly" } });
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
