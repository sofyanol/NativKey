using System.Diagnostics;
using System.Reflection;
using System.Text.Json;

namespace QuickTranslateAI;

public sealed record UpdateInfo(
    Version RemoteVersion,
    string TagName,
    string DownloadUrl,
    string ReleaseUrl,
    string AssetName,
    bool IsSetupAsset);

public static class AutoUpdater
{
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/sofyanol/NativKey/releases/latest";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NativKey-AutoUpdater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static Version CurrentVersion
    {
        get
        {
            var ver = Assembly.GetExecutingAssembly().GetName().Version;
            return ver is null ? new Version(2, 9, 0) : new Version(ver.Major, ver.Minor, Math.Max(0, ver.Build));
        }
    }

    public static bool IsInstalledCopy()
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath)) return false;

        var installDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "QuickTranslateAI");

        return exePath.StartsWith(installDir, StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<UpdateInfo?> CheckForUpdateAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await Http.GetAsync(LatestReleaseApiUrl, ct);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("tag_name", out var tagElem)) return null;
            var tagName = tagElem.GetString()?.Trim() ?? string.Empty;
            var cleanTag = tagName.TrimStart('v', 'V');

            // Strip any pre-release suffix like -beta
            var dashIdx = cleanTag.IndexOf('-');
            if (dashIdx > 0) cleanTag = cleanTag[..dashIdx];

            if (!Version.TryParse(cleanTag, out var remoteVer)) return null;
            var normalizedRemote = new Version(remoteVer.Major, remoteVer.Minor, Math.Max(0, remoteVer.Build));

            if (normalizedRemote <= CurrentVersion) return null;

            var releaseUrl = root.TryGetProperty("html_url", out var htmlElem)
                ? htmlElem.GetString() ?? "https://github.com/sofyanol/NativKey/releases/latest"
                : "https://github.com/sofyanol/NativKey/releases/latest";

            var preferSetup = IsInstalledCopy();
            string? setupUrl = null;
            string? portableUrl = null;

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
                    var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                    if (string.IsNullOrWhiteSpace(url)) continue;

                    if (name.Equals("QuickTranslateAI-Setup.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        setupUrl = url;
                    }
                    else if (name.Equals("QuickTranslateAI.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        portableUrl = url;
                    }
                }
            }

            if (preferSetup && setupUrl is not null)
            {
                return new UpdateInfo(normalizedRemote, tagName, setupUrl, releaseUrl, "QuickTranslateAI-Setup.exe", true);
            }

            if (portableUrl is not null)
            {
                return new UpdateInfo(normalizedRemote, tagName, portableUrl, releaseUrl, "QuickTranslateAI.exe", false);
            }

            if (setupUrl is not null)
            {
                return new UpdateInfo(normalizedRemote, tagName, setupUrl, releaseUrl, "QuickTranslateAI-Setup.exe", true);
            }

            // Fallback: no direct .exe asset found, still let user open the release page
            return new UpdateInfo(normalizedRemote, tagName, string.Empty, releaseUrl, string.Empty, false);
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Auto-update check failed: {ex.Message}");
            return null;
        }
    }

    public static async Task<bool> DownloadAndApplyAsync(UpdateInfo update, bool silent = false, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(update.DownloadUrl))
        {
            Process.Start(new ProcessStartInfo(update.ReleaseUrl) { UseShellExecute = true });
            return false;
        }

        var tempFile = Path.Combine(
            Path.GetTempPath(),
            $"QuickTranslateAI-update-{update.RemoteVersion}-{(update.IsSetupAsset ? "setup" : "portable")}.exe");
        var partFile = tempFile + ".tmp";

        using (var response = await Http.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            response.EnsureSuccessStatusCode();
            await using var fs = new FileStream(partFile, FileMode.Create, FileAccess.Write, FileShare.None);
            await response.Content.CopyToAsync(fs, ct);
        }

        File.Move(partFile, tempFile, overwrite: true);

        if (update.IsSetupAsset)
        {
            var args = silent ? "--silent" : string.Empty;
            Process.Start(new ProcessStartInfo(tempFile, args) { UseShellExecute = true });
            return true;
        }

        var currentExe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentExe) ||
            !currentExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            Process.Start(new ProcessStartInfo(update.ReleaseUrl) { UseShellExecute = true });
            return false;
        }

        // Replace running portable exe via a short cmd script after this process exits.
        var script = $"ping 127.0.0.1 -n 3 > nul & move /y \"{tempFile}\" \"{currentExe}\" & start \"\" \"{currentExe}\"";
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c {script}")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden
        });

        return true;
    }
}
