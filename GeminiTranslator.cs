using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace QuickTranslateAI;

public sealed class GeminiTranslator
{
    private const int MaxCacheEntries = 250;

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(60)
    };

    private static readonly string[] FallbackModels =
    [
        "gemini-3.1-flash-lite",
        "gemini-3-flash-preview",
        "gemini-flash-lite-latest",
        "gemini-flash-latest",
        "gemma-4-26b-a4b-it",
        "gemma-4-31b-it"
    ];

    private static readonly ConcurrentDictionary<string, DateTime> CooldownUntil = new(StringComparer.OrdinalIgnoreCase);

    private readonly record struct CacheKey(string Text, string TargetLanguage, TranslationStyle Style, bool ForReader);
    private sealed class CacheEntry(string value)
    {
        public string Value { get; } = value;
        public long LastAccessedTicks = Environment.TickCount64;
    }

    private static readonly ConcurrentDictionary<CacheKey, CacheEntry> TranslationCache = new();

    private static bool TryGetCached(CacheKey key, out string translated)
    {
        if (TranslationCache.TryGetValue(key, out var entry))
        {
            entry.LastAccessedTicks = Environment.TickCount64;
            translated = entry.Value;
            return true;
        }
        translated = string.Empty;
        return false;
    }

    private static void PutCache(CacheKey key, string translated)
    {
        if (string.IsNullOrWhiteSpace(translated) || key.Text.Length > 4000) return;

        TranslationCache[key] = new CacheEntry(translated);
        if (TranslationCache.Count > MaxCacheEntries)
        {
            // Evict oldest 40 entries
            foreach (var oldKey in TranslationCache
                .OrderBy(kv => kv.Value.LastAccessedTicks)
                .Take(40)
                .Select(kv => kv.Key)
                .ToList())
            {
                TranslationCache.TryRemove(oldKey, out _);
            }
        }
    }

    public static void ClearCache() => TranslationCache.Clear();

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

    public static bool IsRtlLanguage(string language)
    {
        if (string.IsNullOrWhiteSpace(language)) return false;
        return language.StartsWith("Arabic", StringComparison.OrdinalIgnoreCase)
            || language.StartsWith("Persian", StringComparison.OrdinalIgnoreCase)
            || language.StartsWith("Farsi", StringComparison.OrdinalIgnoreCase)
            || language.StartsWith("Urdu", StringComparison.OrdinalIgnoreCase)
            || language.StartsWith("Hebrew", StringComparison.OrdinalIgnoreCase)
            || language.StartsWith("Kurdish", StringComparison.OrdinalIgnoreCase)
            || language.StartsWith("Pashto", StringComparison.OrdinalIgnoreCase);
    }

    public static bool ContainsRtlScript(string text)
    {
        foreach (var ch in text)
        {
            if (ch is (>= '\u0590' and <= '\u05FF') // Hebrew
                or (>= '\u0600' and <= '\u06FF')    // Arabic / Persian / Urdu / Kurdish / Pashto
                or (>= '\u0750' and <= '\u077F')
                or (>= '\u08A0' and <= '\u08FF'))
            {
                return true;
            }
        }
        return false;
    }

    public static (string TargetLanguage, bool OpenReader) ResolveUniversalRoute(
        string sourceText,
        bool isEditable,
        AppSettings settings)
    {
        var native = string.IsNullOrWhiteSpace(settings.NativeLanguage) ? "Arabic" : settings.NativeLanguage.Trim();
        var target = string.IsNullOrWhiteSpace(settings.TargetLanguage) ? "English" : settings.TargetLanguage.Trim();
        if (native.Equals(target, StringComparison.OrdinalIgnoreCase))
        {
            target = native.Equals("English", StringComparison.OrdinalIgnoreCase) ? "Arabic" : "English";
        }

        if (!settings.SmartAutoDirection)
        {
            return (target, !isEditable);
        }

        // Script-aware detection for non-Latin native languages across world scripts
        if (native.StartsWith("Arabic", StringComparison.OrdinalIgnoreCase)
            || native.StartsWith("Persian", StringComparison.OrdinalIgnoreCase)
            || native.StartsWith("Farsi", StringComparison.OrdinalIgnoreCase)
            || native.StartsWith("Urdu", StringComparison.OrdinalIgnoreCase)
            || native.StartsWith("Pashto", StringComparison.OrdinalIgnoreCase)
            || native.StartsWith("Kurdish", StringComparison.OrdinalIgnoreCase))
        {
            return ContainsArabic(sourceText) ? (target, false) : (native, true);
        }

        if (native.StartsWith("Hebrew", StringComparison.OrdinalIgnoreCase))
        {
            var hasHe = sourceText.Any(c => c is >= '\u0590' and <= '\u05FF');
            return hasHe ? (target, false) : (native, true);
        }

        if (native.StartsWith("Japanese", StringComparison.OrdinalIgnoreCase))
        {
            var hasJp = sourceText.Any(c => c is >= '\u3040' and <= '\u30FF' or >= '\u4E00' and <= '\u9FFF');
            return hasJp ? (target, false) : (native, true);
        }

        if (native.StartsWith("Korean", StringComparison.OrdinalIgnoreCase))
        {
            var hasKo = sourceText.Any(c => c is >= '\uAC00' and <= '\uD7AF' or >= '\u1100' and <= '\u11FF');
            return hasKo ? (target, false) : (native, true);
        }

        if (native.StartsWith("Chinese", StringComparison.OrdinalIgnoreCase))
        {
            var hasZh = sourceText.Any(c => c is >= '\u4E00' and <= '\u9FFF');
            return hasZh ? (target, false) : (native, true);
        }

        if (native.StartsWith("Russian", StringComparison.OrdinalIgnoreCase)
            || native.StartsWith("Ukrainian", StringComparison.OrdinalIgnoreCase)
            || native.StartsWith("Bulgarian", StringComparison.OrdinalIgnoreCase)
            || native.StartsWith("Serbian", StringComparison.OrdinalIgnoreCase)
            || native.StartsWith("Kazakh", StringComparison.OrdinalIgnoreCase))
        {
            var hasCyr = sourceText.Any(c => c is >= '\u0400' and <= '\u04FF');
            return hasCyr ? (target, false) : (native, true);
        }

        if (native.StartsWith("Hindi", StringComparison.OrdinalIgnoreCase))
        {
            var hasHi = sourceText.Any(c => c is >= '\u0900' and <= '\u097F');
            return hasHi ? (target, false) : (native, true);
        }

        if (native.StartsWith("Bengali", StringComparison.OrdinalIgnoreCase))
        {
            var hasBn = sourceText.Any(c => c is >= '\u0980' and <= '\u09FF');
            return hasBn ? (target, false) : (native, true);
        }

        if (native.StartsWith("Thai", StringComparison.OrdinalIgnoreCase))
        {
            var hasTh = sourceText.Any(c => c is >= '\u0E00' and <= '\u0E7F');
            return hasTh ? (target, false) : (native, true);
        }

        if (native.StartsWith("Greek", StringComparison.OrdinalIgnoreCase))
        {
            var hasEl = sourceText.Any(c => c is >= '\u0370' and <= '\u03FF');
            return hasEl ? (target, false) : (native, true);
        }

        // For Latin-script native languages (English, French, Spanish, German, Turkish, Indonesian, etc.):
        // Any non-Latin script is definitely foreign -> translate to Native in Reader.
        var hasNonLatin = ContainsRtlScript(sourceText) ||
            sourceText.Any(c => c is (>= '\u0370' and <= '\u052F')
                or (>= '\u0900' and <= '\u0E7F')
                or (>= '\u3040' and <= '\u9FFF')
                or (>= '\uAC00' and <= '\uD7AF'));
        if (hasNonLatin)
        {
            return (native, true);
        }

        // Both are Latin script: editable field = writing in Native -> Target in-place; read-only = reading foreign -> Native in Reader.
        return isEditable ? (target, false) : (native, true);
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

    private static List<string> GetActiveCandidates(string model)
    {
        var now = DateTime.UtcNow;
        var ordered = new List<string>();
        if (!string.IsNullOrWhiteSpace(model)) ordered.Add(model);
        foreach (var fb in FallbackModels)
        {
            if (!ordered.Contains(fb, StringComparer.OrdinalIgnoreCase))
            {
                ordered.Add(fb);
            }
        }

        var activeCandidates = ordered
            .Where(m => !CooldownUntil.TryGetValue(m, out var until) || until <= now)
            .ToList();

        return activeCandidates.Count == 0 ? ordered : activeCandidates;
    }

    private static object BuildRequestBody(string model, string systemPrompt, string userText)
    {
        var isGemma = model.StartsWith("gemma", StringComparison.OrdinalIgnoreCase);
        return isGemma
            ? new
            {
                contents = new[]
                {
                    new
                    {
                        role = "user",
                        parts = new[] { new { text = $"{systemPrompt}\n\nText:\n{userText}" } }
                    }
                },
                generationConfig = new { temperature = 0.25 }
            }
            : new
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
                        parts = new[] { new { text = userText } }
                    }
                },
                generationConfig = new { temperature = 0.25 }
            };
    }

    private static void RecordModelCooldown(string candidate, ModelUnavailableException ex)
    {
        // Put 429/404 in cooldown for 10 mins, 503/408 for 45s so next call is instant.
        var cooldown = ex.StatusCode is HttpStatusCode.ServiceUnavailable or HttpStatusCode.RequestTimeout
            ? TimeSpan.FromSeconds(45)
            : TimeSpan.FromMinutes(10);
        CooldownUntil[candidate] = DateTime.UtcNow + cooldown;
        AppLogger.Info($"Model {candidate} skipped ({(int)ex.StatusCode}); trying next fallback.");
    }

    public async Task<string> TranslateAsync(
        string text,
        TranslationStyle style,
        string targetLanguage,
        string apiKey,
        string model,
        bool forReader = false,
        CancellationToken ct = default,
        bool bypassCache = false)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Google AI API key is missing. Open Settings to add it.");
        }

        var lang = string.IsNullOrWhiteSpace(targetLanguage) ? "English" : targetLanguage.Trim();
        var cacheKey = new CacheKey(text.Trim(), lang.ToLowerInvariant(), style, forReader);
        if (!bypassCache && TryGetCached(cacheKey, out var cached))
        {
            AppLogger.Info($"Cache hit ({style} -> {lang}, reader={forReader}).");
            return cached;
        }

        var systemPrompt = BuildSystemPrompt(lang, style, forReader);
        var activeCandidates = GetActiveCandidates(model);
        string? lastFriendlyError = null;

        foreach (var candidate in activeCandidates)
        {
            try
            {
                var result = await CallModelAsync(candidate, systemPrompt, text, apiKey, ct);
                if (!string.Equals(candidate, model, StringComparison.OrdinalIgnoreCase))
                {
                    AppLogger.Info($"Auto-fallback succeeded using {candidate} (preferred {model} unavailable).");
                }
                PutCache(cacheKey, result);
                return result;
            }
            catch (ModelUnavailableException ex)
            {
                RecordModelCooldown(candidate, ex);
                lastFriendlyError = ex.Message;
            }
        }

        throw new InvalidOperationException(lastFriendlyError ?? "All Google AI models are temporarily busy. Try again shortly.");
    }

    public async Task<string> TranslateStreamAsync(
        string text,
        TranslationStyle style,
        string targetLanguage,
        string apiKey,
        string model,
        Action<string> onPartialText,
        bool forReader = true,
        CancellationToken ct = default,
        bool bypassCache = false)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Google AI API key is missing. Open Settings to add it.");
        }

        var lang = string.IsNullOrWhiteSpace(targetLanguage) ? "English" : targetLanguage.Trim();
        var cacheKey = new CacheKey(text.Trim(), lang.ToLowerInvariant(), style, forReader);
        if (!bypassCache && TryGetCached(cacheKey, out var cached))
        {
            AppLogger.Info($"Stream cache hit ({style} -> {lang}, reader={forReader}).");
            onPartialText(cached);
            return cached;
        }

        var systemPrompt = BuildSystemPrompt(lang, style, forReader);
        var activeCandidates = GetActiveCandidates(model);
        string? lastFriendlyError = null;

        foreach (var candidate in activeCandidates)
        {
            try
            {
                var result = await StreamModelAsync(candidate, systemPrompt, text, apiKey, onPartialText, ct);
                if (!string.Equals(candidate, model, StringComparison.OrdinalIgnoreCase))
                {
                    AppLogger.Info($"Stream auto-fallback succeeded using {candidate} (preferred {model} unavailable).");
                }
                PutCache(cacheKey, result);
                return result;
            }
            catch (ModelUnavailableException ex)
            {
                RecordModelCooldown(candidate, ex);
                lastFriendlyError = ex.Message;
            }
        }

        throw new InvalidOperationException(lastFriendlyError ?? "All Google AI models are temporarily busy. Try again shortly.");
    }

    private static async Task<string> StreamModelAsync(
        string model,
        string systemPrompt,
        string userText,
        string apiKey,
        Action<string> onPartialText,
        CancellationToken ct)
    {
        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:streamGenerateContent?alt=sse&key={Uri.EscapeDataString(apiKey.Trim())}";
        var requestBody = BuildRequestBody(model, systemPrompt, userText);

        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(requestBody)
        };

        HttpResponseMessage response;
        try
        {
            response = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ModelUnavailableException(
                HttpStatusCode.RequestTimeout,
                "Translation timed out — the AI server took too long to respond. Please try again.");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var rawError = await response.Content.ReadAsStringAsync(ct);
                var friendly = FormatFriendlyError(rawError, response.StatusCode);
                if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.NotFound or HttpStatusCode.ServiceUnavailable)
                {
                    throw new ModelUnavailableException(response.StatusCode, friendly);
                }

                throw new InvalidOperationException(friendly);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var reader = new StreamReader(stream, Encoding.UTF8);

            var sb = new StringBuilder();
            while (!ct.IsCancellationRequested)
            {
                string? line;
                try
                {
                    line = await reader.ReadLineAsync(ct);
                }
                catch (TaskCanceledException) when (!ct.IsCancellationRequested)
                {
                    if (sb.Length > 0) break;
                    throw new ModelUnavailableException(
                        HttpStatusCode.RequestTimeout,
                        "Translation timed out — the AI server took too long to respond. Please try again.");
                }

                if (line is null) break;
                if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;

                var jsonPayload = line[5..].Trim();
                if (string.IsNullOrEmpty(jsonPayload) || jsonPayload == "[DONE]") continue;

                try
                {
                    using var doc = JsonDocument.Parse(jsonPayload);
                    var chunk = ExtractCandidateText(doc.RootElement);
                    if (!string.IsNullOrEmpty(chunk))
                    {
                        sb.Append(chunk);
                        onPartialText(sb.ToString().TrimStart());
                    }
                }
                catch (JsonException)
                {
                    // Ignore malformed SSE fragments
                }
            }

            var finalResult = sb.ToString().Trim();
            if (!string.IsNullOrEmpty(finalResult))
            {
                return finalResult;
            }
        }

        throw new InvalidOperationException("Gemini returned an empty response. Please try again.");
    }

    private static string? ExtractCandidateText(JsonElement root)
    {
        if (root.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
        {
            var first = candidates[0];
            if (first.TryGetProperty("content", out var content) &&
                content.TryGetProperty("parts", out var parts) &&
                parts.GetArrayLength() > 0)
            {
                var sb = new StringBuilder();
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("text", out var textElem))
                    {
                        var s = textElem.GetString();
                        if (!string.IsNullOrEmpty(s)) sb.Append(s);
                    }
                }
                return sb.Length > 0 ? sb.ToString() : null;
            }
        }
        return null;
    }

    private static async Task<string> CallModelAsync(
        string model,
        string systemPrompt,
        string userText,
        string apiKey,
        CancellationToken ct)
    {
        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(apiKey.Trim())}";
        var requestBody = BuildRequestBody(model, systemPrompt, userText);

        HttpResponseMessage response;
        string rawJson;
        try
        {
            response = await Http.PostAsJsonAsync(endpoint, requestBody, ct);
            rawJson = await response.Content.ReadAsStringAsync(ct);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ModelUnavailableException(
                HttpStatusCode.RequestTimeout,
                "Translation timed out — the AI server took too long to respond. Please try again.");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var friendly = FormatFriendlyError(rawJson, response.StatusCode);
                if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.NotFound or HttpStatusCode.ServiceUnavailable)
                {
                    throw new ModelUnavailableException(response.StatusCode, friendly);
                }

                throw new InvalidOperationException(friendly);
            }
        }

        using var doc = JsonDocument.Parse(rawJson);
        var result = ExtractCandidateText(doc.RootElement)?.Trim();
        if (!string.IsNullOrEmpty(result))
        {
            return result;
        }

        throw new InvalidOperationException("Gemini returned an empty response. Please try again.");
    }

    public async Task<(bool Ok, string Message)> TestConnectionAsync(string apiKey, string model, string targetLanguage = "English", CancellationToken ct = default)
    {
        try
        {
            var result = await TranslateAsync("السلام عليكم، كيف حالك؟", TranslationStyle.Casual, targetLanguage, apiKey, model, forReader: false, ct, bypassCache: true);
            return (true, $"Connected! Sample: {result}");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static string FormatFriendlyError(string rawJson, HttpStatusCode status)
    {
        if (status == HttpStatusCode.TooManyRequests)
        {
            return "Daily API quota reached — wait a moment or check AI Studio.";
        }
        if (status == HttpStatusCode.Unauthorized || status == HttpStatusCode.Forbidden)
        {
            return "Invalid Google AI API key. Check Settings.";
        }
        if (status == HttpStatusCode.ServiceUnavailable)
        {
            return "Google AI server is busy — retrying automatically.";
        }

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.TryGetProperty("error", out var err) &&
                err.TryGetProperty("message", out var msg))
            {
                var oneLine = (msg.GetString() ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
                return oneLine.Length > 75 ? oneLine[..75] + "..." : oneLine;
            }
        }
        catch { }

        return $"Google AI error ({(int)status}).";
    }

    private sealed class ModelUnavailableException(HttpStatusCode statusCode, string message) : Exception(message)
    {
        public HttpStatusCode StatusCode { get; } = statusCode;
    }
}
