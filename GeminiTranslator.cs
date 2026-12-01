using System.Net.Http.Json;
using System.Text.Json;

namespace QuickTranslateAI;

public sealed class GeminiTranslator
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    private static string BuildSystemPrompt(string targetLanguage, TranslationStyle style, bool forReader, int sourceLength)
    {
        var toneDesc = style == TranslationStyle.Professional
            ? $"polished, clear, natural, professional {targetLanguage} suitable for emails, business messages, and formal communication"
            : $"natural, everyday, casual {targetLanguage}—the way native speakers actually talk and text";

        if (forReader && sourceLength <= 45)
        {
            return $"""
                You are an expert bilingual dictionary and AI translator.
                Translate the user's word or short phrase into {targetLanguage} ({toneDesc}).
                Format cleanly in plain text (no markdown # or **):
                Line 1: The best natural translation.
                Line 2: A brief 1-sentence explanation of meaning/nuance in {targetLanguage}.
                Line 3: One short natural example sentence.
                """;
        }

        if (forReader)
        {
            return $"""
                You are an expert native {targetLanguage} translator.
                Translate the user's text accurately and naturally into {toneDesc}.
                Rules:
                - Preserve paragraph breaks, structure, lists, and meaning cleanly.
                - Output ONLY the translated {targetLanguage} text in clean plain text (no markdown ** or ##, no intro/outro).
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
        var systemPrompt = BuildSystemPrompt(lang, style, forReader, text.Trim().Length);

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
