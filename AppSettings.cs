using System.Text.Json;
using Microsoft.Win32;

namespace QuickTranslateAI;

public enum TranslationStyle
{
    Casual,
    Professional,
    AskPopup
}

public sealed class AppSettings
{
    private const string StartupRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValueName = "QuickTranslateAI";

    public static readonly string[] PopularLanguages =
    [
        "Arabic",
        "English",
        "French",
        "Spanish",
        "German",
        "Turkish",
        "Japanese",
        "Korean",
        "Chinese (Simplified)",
        "Italian",
        "Portuguese",
        "Russian"
    ];

    public static readonly string[] SupportedLanguages =
    [
        "Arabic",
        "English",
        "French",
        "Spanish",
        "German",
        "Turkish",
        "Japanese",
        "Korean",
        "Chinese (Simplified)",
        "Chinese (Traditional)",
        "Italian",
        "Portuguese",
        "Russian",
        "Hindi",
        "Urdu",
        "Persian (Farsi)",
        "Indonesian",
        "Malay",
        "Thai",
        "Vietnamese",
        "Dutch",
        "Polish",
        "Swedish",
        "Norwegian",
        "Danish",
        "Finnish",
        "Greek",
        "Czech",
        "Slovak",
        "Romanian",
        "Hungarian",
        "Ukrainian",
        "Bulgarian",
        "Serbian",
        "Croatian",
        "Hebrew",
        "Bengali",
        "Tamil",
        "Telugu",
        "Punjabi",
        "Swahili",
        "Filipino (Tagalog)",
        "Somali",
        "Kurdish",
        "Pashto",
        "Catalan",
        "Georgian",
        "Armenian",
        "Azerbaijani",
        "Kazakh",
        "Uzbek",
        "Amharic",
        "Hausa",
        "Afrikaans",
        "Latin"
    ];

    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gemini-3.1-flash-lite";
    public string NativeLanguage { get; set; } = "Arabic";
    public string TargetLanguage { get; set; } = "English";
    public bool SmartAutoDirection { get; set; } = true;
    public TranslationStyle DefaultStyle { get; set; } = TranslationStyle.Casual;

    public string QuickHotkey { get; set; } = "Ctrl+Alt+T";
    public string CasualHotkey { get; set; } = "Ctrl+Alt+C";
    public string ProfessionalHotkey { get; set; } = "Ctrl+Alt+P";
    public string ReaderHotkey { get; set; } = "Ctrl+Alt+R";

    public bool AutoSelectAllIfNoneSelected { get; set; } = true;
    public bool RestoreClipboard { get; set; } = true;
    public bool RunAtStartup { get; set; } = false;
    public bool ShowSuccessNotification { get; set; } = false;

    private static string SettingsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickTranslateAI");

    private static string SettingsFilePath => Path.Combine(SettingsDirectory, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                var json = File.ReadAllText(SettingsFilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    if (string.IsNullOrWhiteSpace(loaded.NativeLanguage))
                    {
                        loaded.NativeLanguage = "Arabic";
                    }
                    if (string.IsNullOrWhiteSpace(loaded.TargetLanguage))
                    {
                        loaded.TargetLanguage = "English";
                    }
                    if (string.IsNullOrWhiteSpace(loaded.ReaderHotkey))
                    {
                        loaded.ReaderHotkey = "Ctrl+Alt+R";
                    }
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults if settings file is corrupted.
        }

        return new AppSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(SettingsDirectory);
        var json = JsonSerializer.Serialize(this, JsonOptions);
        File.WriteAllText(SettingsFilePath, json);
        ApplyStartupSetting();
    }

    public void ApplyStartupSetting()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, writable: true);
            if (key is null) return;

            if (RunAtStartup)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    key.SetValue(StartupValueName, $"\"{exePath}\"");
                }
            }
            else
            {
                key.DeleteValue(StartupValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Ignore registry permission errors if any.
        }
    }
}
