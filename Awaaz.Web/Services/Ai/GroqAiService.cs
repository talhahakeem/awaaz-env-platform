using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;

namespace Awaaz.Web.Services.Ai;

public sealed class GroqAiService(HttpClient client, IConfiguration configuration, IMemoryCache cache,
    ILogger<GroqAiService> logger)
{
    private const string Cooldown = "ai:groq:cooldown";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { MaxDepth = 16 };

    public async Task<ProviderResult<T>> GenerateAsync<T>(string instruction, object data, object schema, CancellationToken token)
        where T : class
    {
        var key = configuration["Ai:GroqApiKey"];
        if (string.IsNullOrWhiteSpace(key)) key = configuration["GROQ_API_KEY"];
        key = key?.Trim().Trim('"', '\'').Trim();
        if (string.IsNullOrWhiteSpace(key)) return new(null, "setup");
        if (key.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) key = key[7..].Trim();
        if (cache.TryGetValue<string>(Cooldown, out var reason)) return new(null, reason);

        var model = configuration["Ai:GroqModel"]?.Trim();
        if (string.IsNullOrEmpty(model)) model = "openai/gpt-oss-20b";
        if (!Regex.IsMatch(model, @"\A[a-zA-Z0-9][a-zA-Z0-9._/-]{0,99}\z")) return new(null, "model");

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
            request.Headers.UserAgent.ParseAdd("AAWAZ/1.0");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            request.Content = CreateContent(model, instruction, data, schema);
            using var response = await client.SendAsync(request, token);
            if (!response.IsSuccessStatusCode)
            {
                var failure = response.StatusCode switch
                {
                    HttpStatusCode.TooManyRequests => "quota",
                    HttpStatusCode.Unauthorized => "groq-auth",
                    HttpStatusCode.Forbidden => await ClassifyForbiddenAsync(response, token),
                    HttpStatusCode.NotFound => "model",
                    >= HttpStatusCode.InternalServerError => "service",
                    _ => "request"
                };
                if (failure != "request")
                {
                    var retry = response.Headers.RetryAfter?.Delta?.TotalSeconds ?? 60;
                    cache.Set(Cooldown, failure, TimeSpan.FromSeconds(failure == "quota" ? Math.Clamp(retry, 1, 300) : 15));
                }
                logger.LogWarning("Groq unavailable ({StatusCode}, {Reason}).", (int)response.StatusCode, failure);
                return new(null, failure);
            }

            using var payload = await response.Content.ReadFromJsonAsync<JsonDocument>(Json, token);
            if (payload is null || !payload.RootElement.TryGetProperty("choices", out var choices) ||
                choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0) return new(null, "output");
            var choice = choices[0];
            if (choice.GetProperty("finish_reason").GetString() != "stop") return new(null, "output");
            var message = choice.GetProperty("message");
            if (message.TryGetProperty("refusal", out var refusal) && refusal.ValueKind != JsonValueKind.Null)
                return new(null, "output");
            if (message.GetProperty("content").GetString() is not { Length: > 0 and <= 8192 } text)
                return new(null, "output");
            var result = JsonSerializer.Deserialize<T>(text, Json);
            return result is null ? new(null, "output") : new(result);
        }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            var failure = ex switch
            {
                OperationCanceledException => "timeout",
                HttpRequestException => "network",
                _ => "output"
            };
            if (failure != "output") cache.Set(Cooldown, failure, TimeSpan.FromSeconds(15));
            logger.LogWarning("Groq response unavailable ({FailureType}).", ex.GetType().Name);
            return new(null, failure);
        }
    }

    // Use only fixed codes. Provider messages may contain account information or parts of a key.
    private static async Task<string> ClassifyForbiddenAsync(HttpResponseMessage response, CancellationToken token)
    {
        var body = await response.Content.ReadAsStringAsync(token);
        bool Has(string term) => body.Contains(term, StringComparison.OrdinalIgnoreCase);
        if (Has("model_permission_blocked_project")) return "groq-project-model";
        if (Has("model_permission_blocked_org")) return "groq-org-model";
        if (Has("unsupported_country") || Has("country is not supported") || Has("unsupported_region") ||
            Has("not available in your region") || Has("not supported in your region") ||
            Has("not available in your country") || Has("error code: 1009")) return "groq-region";
        if (Has("error code: 1010") || Has("cloudflare")) return "groq-edge";
        return "groq-forbidden";
    }

    private static HttpContent CreateContent(string model, string instruction, object data, object schema)
    {
        var body = new Dictionary<string, object> { ["model"] = model, ["max_completion_tokens"] = 1024 };
        instruction += AiInstructions.Safety;
        if (model is "openai/gpt-oss-20b" or "openai/gpt-oss-120b")
        {
            // All AAWAZ schemas are single objects with required properties, including string-array highlights.
            var strict = JsonSerializer.SerializeToNode(schema, Json)!.AsObject();
            strict["additionalProperties"] = false;
            body["response_format"] = new
            {
                type = "json_schema", json_schema = new { name = "awaaz_reply", strict = true, schema = strict }
            };
            body["reasoning_effort"] = "low";
            body["include_reasoning"] = false;
        }
        else
        {
            body["response_format"] = new { type = "json_object" };
            instruction += " Return one JSON object matching this schema: " + JsonSerializer.Serialize(schema, Json);
        }
        body["messages"] = new[]
        {
            new { role = "system", content = instruction },
            new { role = "user", content = JsonSerializer.Serialize(data, Json) }
        };
        return JsonContent.Create(body, options: Json);
    }
}
