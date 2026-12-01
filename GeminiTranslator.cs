using System.Net.Http.Json;
using System.Text.Json;

namespace QuickTranslateAI;

public sealed class GeminiTranslator
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    public static bool ContainsArabic(string text)
    {
        foreach (var ch in text)
        {
            if (ch is >= '\u0600' and <= '\u06FF' or >= '\u0750' and <= '\u077F' or >= '\u08A0' and <= '\u08FF')
            {
                return true;
            }
        }
        return false;
    }

    public static string ResolveSmartTargetLanguage(string sourceText, AppSettings settings)
    {
        if (!settings.SmartAutoDirection)
        {
            return settings.TargetLanguage;
        }

        if (ContainsArabic(sourceText))
        {
            return settings.TargetLanguage.Equals("Arabic", StringComparison.OrdinalIgnoreCase)
                ? "English"
                : settings.TargetLanguage;
        }

        return "Arabic";
    }

    private static string BuildSystemPrompt(string targetLanguage, TranslationStyle style, bool forReader)
    {
        var toneDesc = style == TranslationStyle.Professional
            ? $"polished, clear, natural, professional {targetLanguage} suitable for emails, business messages, and formal communication"
            : $"natural, everyday, casual {targetLanguage}—the way native speakers actually talk";

        if (forReader)
        {
            return $"""
                You are an expert native {targetLanguage} translator.
                Translate the user's text (whether a single word, phrase, or full article) directly and naturally into {toneDesc}.
                Rules:
                - For a single word or short phrase, output ONLY the direct {targetLanguage} translation (never add definitions, explanations, or example sentences).
                - For paragraphs or articles, preserve paragraph breaks and structure cleanly.
                - Output ONLY the translated {targetLanguage} text. No markdown (** or ##), no quotes, no intro/outro.
                """;
        }

        return $"""
            You are an expert native {targetLanguage} translator and localization writer.
            Translate the user's text (from any language or dialect, including Arabic dialects such as Gulf/Saudi, Egyptian, Levantine, or MSA) into {toneDesc}.
            Rules:
            - Avoid robotic, literal, or textbook phrasing.
            - Preserve emojis, line breaks, @mentions, and URLs.
            - Output ONLY the translated {targetLanguage} text. Do NOT add quotes, explanations, notes, or prefixes.
            """;
    }

    public async Task<string> TranslateAsync(
        string text,
        TranslationStyle style,
        string targetLanguage,
        string apiKey,
        string model,
        bool forReader = false,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Google AI API key is missing. Open Settings to add your key.");
        }

        var lang = string.IsNullOrWhiteSpace(targetLanguage) ? "English" : targetLanguage.Trim();
        var systemPrompt = BuildSystemPrompt(lang, style, forReader);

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

    public async Task<(bool Ok, string Message)> TestConnectionAsync(string apiKey, string model, string targetLanguage = "English", CancellationToken ct = default)
    {
        try
        {
            var result = await TranslateAsync("السلام عليكم، كيف حالك؟", TranslationStyle.Casual, targetLanguage, apiKey, model, forReader: false, ct);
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
