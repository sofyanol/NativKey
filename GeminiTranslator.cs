using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuickTranslateAI;

public sealed class GeminiTranslator
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    private const string CasualSystemPrompt =
        """
        You are an expert native English translator and localization writer.
        Translate the user's text (from any language or dialect, including Arabic dialects such as Gulf/Saudi, Egyptian, Levantine, or MSA) into natural, everyday, casual English—the way native English speakers actually talk and text with friends or on social media.
        Rules:
        - Use natural contractions, idiomatic phrasing, and match the original tone, energy, humor, or emotion.
        - Avoid robotic, literal, or textbook phrasing.
        - Preserve emojis, line breaks, @mentions, and URLs.
        - Output ONLY the translated English text. Do NOT add quotes, explanations, notes, or prefixes.
        """;

    private const string ProfessionalSystemPrompt =
        """
        You are an expert executive communications specialist and native English translator.
        Translate the user's text (from any language or dialect, including Arabic dialects or MSA) into polished, clear, natural, professional English suitable for emails, Slack/Teams, business messages, and formal communication.
        Rules:
        - Keep it confident, courteous, and modern—never stiff, archaic, or robotic.
        - Preserve line breaks, @mentions, and URLs.
        - Output ONLY the translated English text. Do NOT add quotes, explanations, notes, or prefixes.
        """;

    public async Task<string> TranslateAsync(string text, TranslationStyle style, string apiKey, string model, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Google AI API key is missing. Open Settings to add your key.");
        }

        var systemPrompt = style == TranslationStyle.Professional
            ? ProfessionalSystemPrompt
            : CasualSystemPrompt;

        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(apiKey.Trim())}";

        var requestBody = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = systemPrompt } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text } }
                }
            },
            generationConfig = new { temperature = 0.25 }
        };

        using var response = await Http.PostAsJsonAsync(endpoint, requestBody, ct);
        var rawJson = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(ExtractErrorMessage(rawJson, (int)response.StatusCode));
        }

        using var doc = JsonDocument.Parse(rawJson);
        if (doc.RootElement.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
        {
            var first = candidates[0];
            if (first.TryGetProperty("content", out var content) &&
                content.TryGetProperty("parts", out var parts) &&
                parts.GetArrayLength() > 0 &&
                parts[0].TryGetProperty("text", out var textElem))
            {
                var result = textElem.GetString()?.Trim();
                if (!string.IsNullOrEmpty(result))
                {
                    return result;
                }
            }
        }

        throw new InvalidOperationException("Gemini returned an empty response. Please try again.");
    }

    public async Task<(bool Ok, string Message)> TestConnectionAsync(string apiKey, string model, CancellationToken ct = default)
    {
        try
        {
            var result = await TranslateAsync("السلام عليكم، كيف حالك؟", TranslationStyle.Casual, apiKey, model, ct);
            return (true, $"Connected! Sample: {result}");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static string ExtractErrorMessage(string rawJson, int statusCode)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.TryGetProperty("error", out var err) &&
                err.TryGetProperty("message", out var msg))
            {
                return $"Google AI ({statusCode}): {msg.GetString()}";
            }
        }
        catch
        {
            // Ignore JSON parse errors.
        }

        return $"Google AI request failed (HTTP {statusCode}).";
    }
}
