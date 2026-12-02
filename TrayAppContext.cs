using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace QuickTranslateAI;

public sealed class TrayAppContext : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly HotkeyManager _hotkeyManager = new();
    private readonly GeminiTranslator _translator = new();
    private readonly FloatingStatusForm _statusPill = new();
    private readonly NotifyIcon _trayIcon;
    private readonly Icon _appIcon;

    private ToolStripMenuItem _casualModeItem = null!;
    private ToolStripMenuItem _proModeItem = null!;
    private ToolStripMenuItem _updateMenuItem = null!;
    private readonly List<ToolStripMenuItem> _nativeLangItems = [];
    private readonly List<ToolStripMenuItem> _langItems = [];
    private SettingsForm? _openSettingsForm;
    private UpdateInfo? _availableUpdate;
    private System.Windows.Forms.Timer? _periodicUpdateTimer;
    private bool _isCheckingUpdate;
    private bool _isUpdatingSilently;
    private bool _isTranslating;

    public TrayAppContext()
    {
        _settings = AppSettings.Load();
        _appIcon = CreateBadgeIcon();

        _trayIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = $"QuickTranslate AI ({_settings.NativeLanguage} ↔ {_settings.TargetLanguage})",
            Visible = true,
            ContextMenuStrip = BuildContextMenu()
        };

        _trayIcon.DoubleClick += (_, _) => OpenSettings();
        _trayIcon.BalloonTipClicked += (_, _) =>
        {
            if (_availableUpdate is not null)
            {
                _ = PromptAndInstallUpdateAsync(_availableUpdate);
            }
        };

        RegisterHotkeys();
        UpdateMenuChecks();
        ScheduleStartupUpdateCheck();

        AppLogger.Info($"Started. Model={_settings.Model}, Native={_settings.NativeLanguage}, Target={_settings.TargetLanguage}, Style={_settings.DefaultStyle}, Hotkey={_settings.QuickHotkey}");

        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            _trayIcon.ShowBalloonTip(
                4000,
                "QuickTranslate AI",
                "Welcome! Add your personal Google AI Studio API key in Settings to get started.",
                ToolTipIcon.Info);
            OpenSettings();
        }
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip();

        var modeMenu = new ToolStripMenuItem("Translation Tone");
        _casualModeItem = new ToolStripMenuItem("Casual (Natural)", null, (_, _) => SetDefaultStyle(TranslationStyle.Casual));
        _proModeItem = new ToolStripMenuItem("Professional (Business)", null, (_, _) => SetDefaultStyle(TranslationStyle.Professional));
        modeMenu.DropDownItems.AddRange([_casualModeItem, _proModeItem]);

        var nativeMenu = new ToolStripMenuItem("My Native Language");
        foreach (var lang in AppSettings.SupportedLanguages)
        {
            var item = new ToolStripMenuItem(lang, null, (_, _) => SetNativeLanguage(lang));
            _nativeLangItems.Add(item);
            nativeMenu.DropDownItems.Add(item);
        }

        var langMenu = new ToolStripMenuItem("Translate To");
        foreach (var lang in AppSettings.SupportedLanguages)
        {
            var item = new ToolStripMenuItem(lang, null, (_, _) => SetTargetLanguage(lang));
            _langItems.Add(item);
            langMenu.DropDownItems.Add(item);
        }

        var settingsItem = new ToolStripMenuItem("Settings...", null, (_, _) => OpenSettings());
        _updateMenuItem = new ToolStripMenuItem($"Check for Updates (v{AutoUpdater.CurrentVersion.ToString(3)})", null, (_, _) => _ = HandleUpdateMenuClickAsync());
        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitApplication());

        menu.Items.Add(nativeMenu);
        menu.Items.Add(langMenu);
        menu.Items.Add(modeMenu);
        menu.Items.Add(settingsItem);
        menu.Items.Add(_updateMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        return menu;
    }

    private void SetDefaultStyle(TranslationStyle style)
    {
        _settings.DefaultStyle = style;
        _settings.Save();
        UpdateMenuChecks();
    }

    private void SetNativeLanguage(string language)
    {
        _settings.NativeLanguage = language;
        _settings.Save();
        _trayIcon.Text = $"QuickTranslate AI ({_settings.NativeLanguage} ↔ {_settings.TargetLanguage})";
        UpdateMenuChecks();
    }

    private void SetTargetLanguage(string language)
    {
        _settings.TargetLanguage = language;
        _settings.Save();
        _trayIcon.Text = $"QuickTranslate AI ({_settings.NativeLanguage} ↔ {_settings.TargetLanguage})";
        UpdateMenuChecks();
    }

    private void UpdateMenuChecks()
    {
        _casualModeItem.Checked = _settings.DefaultStyle != TranslationStyle.Professional;
        _proModeItem.Checked = _settings.DefaultStyle == TranslationStyle.Professional;

        foreach (var item in _nativeLangItems)
        {
            item.Checked = item.Text?.Equals(_settings.NativeLanguage, StringComparison.OrdinalIgnoreCase) == true;
        }

        foreach (var item in _langItems)
        {
            item.Checked = item.Text?.Equals(_settings.TargetLanguage, StringComparison.OrdinalIgnoreCase) == true;
        }
    }

    private void RegisterHotkeys()
    {
        _hotkeyManager.UnregisterAll();

        if (!_hotkeyManager.TryRegister(_settings.QuickHotkey, () => _ = HandleTranslateAsync(_settings.DefaultStyle), out var err) && err is not null)
        {
            AppLogger.Error("Hotkey registration failed: " + err);
            _trayIcon.ShowBalloonTip(5000, "Hotkey Warning", err, ToolTipIcon.Warning);
        }
        else
        {
            AppLogger.Info($"Single smart hotkey registered: {_settings.QuickHotkey}");
        }
    }

    private async Task HandleTranslateAsync(TranslationStyle requestedStyle)
    {
        if (_isTranslating) return;
        _isTranslating = true;

        var targetWindow = NativeMethods.GetForegroundWindow();
        var cursorAnchor = Cursor.Position;
        string? previousClipboard = null;

        try
        {
            AppLogger.Info($"Smart hotkey triggered. Style={requestedStyle}");

            if (string.IsNullOrWhiteSpace(_settings.ApiKey))
            {
                _statusPill.ShowStatus("Add your Google AI key in Settings", StatusPillKind.Error, cursorAnchor, 2500);
                OpenSettings();
                return;
            }

            if (_settings.RestoreClipboard && SafeClipboardContainsText())
            {
                previousClipboard = SafeClipboardGetText();
            }

            await NativeMethods.WaitForModifiersReleaseAsync(1200);

            var isEditable = NativeMethods.IsFocusedElementEditable();
            var (capturedText, accessDenied) = await CaptureActiveTextAsync(allowSelectAll: isEditable);
            if (accessDenied)
            {
                _statusPill.ShowStatus("Target app is elevated (Run QuickTranslate as Admin)", StatusPillKind.Error, cursorAnchor, 2800);
                if (previousClipboard is not null) SafeClipboardSetText(previousClipboard);
                return;
            }

            if (string.IsNullOrWhiteSpace(capturedText))
            {
                AppLogger.Info("No text captured from active window.");
                _statusPill.ShowStatus("Highlight text or focus a text field first", StatusPillKind.Error, cursorAnchor, 2200);
                if (previousClipboard is not null) SafeClipboardSetText(previousClipboard);
                return;
            }

            var effectiveStyle = requestedStyle == TranslationStyle.AskPopup ? TranslationStyle.Casual : requestedStyle;
            var (targetLang, openReader) = GeminiTranslator.ResolveUniversalRoute(capturedText, isEditable, _settings);

            if (openReader)
            {
                if (previousClipboard is not null) SafeClipboardSetText(previousClipboard);
                var reader = new SmartReaderPopup(
                    cursorAnchor,
                    capturedText,
                    effectiveStyle,
                    targetLang,
                    _translator,
                    _settings.ApiKey,
                    _settings.Model);
                reader.Show();
                return;
            }

            _trayIcon.Text = "QuickTranslate AI - Translating...";
            _statusPill.ShowStatus($"Translating to {targetLang}...", StatusPillKind.Loading, cursorAnchor);

            var sw = Stopwatch.StartNew();
            var translated = await _translator.TranslateAsync(
                capturedText,
                effectiveStyle,
                targetLang,
                _settings.ApiKey,
                _settings.Model);
            sw.Stop();

            AppLogger.Info($"Translated ({effectiveStyle} -> {targetLang}, {_settings.Model}) in {sw.ElapsedMilliseconds}ms.");

            if (targetWindow != 0 && NativeMethods.GetForegroundWindow() != targetWindow)
            {
                NativeMethods.SetForegroundWindow(targetWindow);
                await Task.Delay(35);
            }

            SafeClipboardSetText(translated);
            await NativeMethods.SendCtrlKeyAsync('V');

            if (_settings.ShowSuccessNotification)
            {
                var label = effectiveStyle == TranslationStyle.Professional ? "Pro" : "Casual";
                _statusPill.ShowStatus($"Translated to {targetLang} ({label})", StatusPillKind.Success, cursorAnchor, 1150);
            }
            else
            {
                _statusPill.BeginFadeOut();
            }

            if (_settings.RestoreClipboard && previousClipboard is not null)
            {
                await Task.Delay(180);
                SafeClipboardSetText(previousClipboard);
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("Translate failed: " + ex.Message);
            _statusPill.ShowStatus(ex.Message, StatusPillKind.Error, cursorAnchor, 3500);
        }
        finally
        {
            _trayIcon.Text = $"QuickTranslate AI ({_settings.NativeLanguage} ↔ {_settings.TargetLanguage})";
            _isTranslating = false;
        }
    }

    private async Task<(string? Text, bool AccessDenied)> CaptureActiveTextAsync(bool allowSelectAll)
    {
        var seqBefore = NativeMethods.GetClipboardSequenceNumber();
        if (!await NativeMethods.SendCtrlKeyAsync('C'))
        {
            return (null, true);
        }

        var copied = await WaitForClipboardChangeAsync(seqBefore, timeoutMs: 320);
        var text = copied && SafeClipboardContainsText() ? SafeClipboardGetText() : null;

        if (string.IsNullOrWhiteSpace(text) && allowSelectAll && _settings.AutoSelectAllIfNoneSelected)
        {
            if (!await NativeMethods.SendCtrlKeyAsync('A'))
            {
                return (null, true);
            }
            await Task.Delay(70);

            seqBefore = NativeMethods.GetClipboardSequenceNumber();
            if (!await NativeMethods.SendCtrlKeyAsync('C'))
            {
                return (null, true);
            }
            copied = await WaitForClipboardChangeAsync(seqBefore, timeoutMs: 350);
            text = copied && SafeClipboardContainsText() ? SafeClipboardGetText() : null;
        }

        return (string.IsNullOrWhiteSpace(text) ? null : text, false);
    }

    private static async Task<bool> WaitForClipboardChangeAsync(uint sequenceBefore, int timeoutMs)
    {
        const int stepMs = 15;
        for (var elapsed = 0; elapsed < timeoutMs; elapsed += stepMs)
        {
            await Task.Delay(stepMs);
            if (NativeMethods.GetClipboardSequenceNumber() != sequenceBefore)
            {
                return true;
            }
        }

        return NativeMethods.GetClipboardSequenceNumber() != sequenceBefore;
    }

    private static bool SafeClipboardContainsText()
    {
        try { return Clipboard.ContainsText(); }
        catch { return false; }
    }

    private static string? SafeClipboardGetText()
    {
        try { return Clipboard.GetText(); }
        catch { return null; }
    }

    private static void SafeClipboardSetText(string text)
    {
        try
        {
            Clipboard.SetDataObject(text, copy: true, retryTimes: 6, retryDelay: 25);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Clipboard set failed: " + ex.Message);
        }
    }

    private void OpenSettings()
    {
        if (_openSettingsForm is { IsDisposed: false })
        {
            _openSettingsForm.Activate();
            return;
        }

        _openSettingsForm = new SettingsForm(_settings);
        if (_openSettingsForm.ShowDialog() == DialogResult.OK)
        {
            RegisterHotkeys();
            UpdateMenuChecks();
            _trayIcon.Text = $"QuickTranslate AI ({_settings.NativeLanguage} ↔ {_settings.TargetLanguage})";
        }
        _openSettingsForm.Dispose();
        _openSettingsForm = null;
    }

    private void ScheduleStartupUpdateCheck()
    {
        var startupTimer = new System.Windows.Forms.Timer { Interval = 5000 };
        startupTimer.Tick += async (_, _) =>
        {
            startupTimer.Stop();
            startupTimer.Dispose();
            await CheckForUpdatesAsync(silent: true);
        };
        startupTimer.Start();

        _periodicUpdateTimer = new System.Windows.Forms.Timer { Interval = 60 * 60 * 1000 }; // Every 1 hour
        _periodicUpdateTimer.Tick += async (_, _) =>
        {
            if (!_isTranslating)
            {
                await CheckForUpdatesAsync(silent: true);
            }
        };
        _periodicUpdateTimer.Start();
    }

    private async Task HandleUpdateMenuClickAsync()
    {
        if (_availableUpdate is not null)
        {
            await PromptAndInstallUpdateAsync(_availableUpdate);
            return;
        }

        await CheckForUpdatesAsync(silent: false);
    }

    private async Task CheckForUpdatesAsync(bool silent)
    {
        if (_isCheckingUpdate || _isUpdatingSilently) return;
        _isCheckingUpdate = true;

        if (!silent)
        {
            _updateMenuItem.Text = "Checking for updates...";
            _updateMenuItem.Enabled = false;
        }

        try
        {
            var update = await AutoUpdater.CheckForUpdateAsync();
            if (update is not null)
            {
                _availableUpdate = update;
                _updateMenuItem.Text = $"Update Available ({update.TagName}) — Click to Install";

                if (silent)
                {
                    if (AutoUpdater.IsInstalledCopy() && !string.IsNullOrWhiteSpace(update.DownloadUrl) && !_isTranslating)
                    {
                        _isUpdatingSilently = true;
                        _updateMenuItem.Text = $"Updating to {update.TagName}...";
                        _updateMenuItem.Enabled = false;
                        try
                        {
                            var shouldExit = await AutoUpdater.DownloadAndApplyAsync(update, silent: true);
                            if (shouldExit)
                            {
                                ExitApplication();
                                return;
                            }
                        }
                        catch (Exception ex)
                        {
                            AppLogger.Error($"Silent auto-update failed: {ex.Message}");
                        }
                        finally
                        {
                            _isUpdatingSilently = false;
                        }
                    }

                    _trayIcon.ShowBalloonTip(
                        6000,
                        "NativKey Update Available",
                        $"Version {update.TagName} is ready! Click here to update automatically.",
                        ToolTipIcon.Info);
                }
                else
                {
                    await PromptAndInstallUpdateAsync(update);
                }
            }
            else
            {
                _updateMenuItem.Text = $"Check for Updates (v{AutoUpdater.CurrentVersion.ToString(3)})";
                if (!silent)
                {
                    MessageBox.Show(
                        $"You are using the latest version (v{AutoUpdater.CurrentVersion.ToString(3)}).",
                        "NativKey — Up to Date",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
        }
        finally
        {
            _isCheckingUpdate = false;
            _updateMenuItem.Enabled = true;
        }
    }

    private async Task PromptAndInstallUpdateAsync(UpdateInfo update)
    {
        var answer = MessageBox.Show(
            $"A new version of NativKey ({update.TagName}) is available.\n\nCurrent version: v{AutoUpdater.CurrentVersion.ToString(3)}\nNew version: {update.TagName}\n\nDo you want to download and install it now?",
            "NativKey Update Available",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Information);

        if (answer != DialogResult.Yes) return;

        _updateMenuItem.Text = "Downloading update...";
        _updateMenuItem.Enabled = false;

        try
        {
            var shouldExit = await AutoUpdater.DownloadAndApplyAsync(update);
            if (shouldExit)
            {
                ExitApplication();
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Failed to download update: {ex.Message}");
            _updateMenuItem.Text = $"Update Available ({update.TagName}) — Click to Install";
            _updateMenuItem.Enabled = true;
            MessageBox.Show(
                $"Failed to download the update automatically:\n{ex.Message}\n\nYou can download it manually from GitHub Releases.",
                "NativKey Update Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void ExitApplication()
    {
        _periodicUpdateTimer?.Stop();
        _periodicUpdateTimer?.Dispose();
        _trayIcon.Visible = false;
        _statusPill.Dispose();
        _hotkeyManager.Dispose();
        _trayIcon.Dispose();
        _appIcon.Dispose();
        Application.Exit();
    }

    private static Icon CreateBadgeIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var path = VectorIcons.CreateRoundedRect(new RectangleF(1, 1, 30, 30), 8);
        using var brush = new LinearGradientBrush(
            new Point(0, 0),
            new Point(32, 32),
            Color.FromArgb(99, 102, 241),
            Color.FromArgb(244, 114, 182));
        g.FillPath(brush, path);

        VectorIcons.DrawFourPointStar(g, 16, 16, 9.5f, Color.White);
        VectorIcons.DrawFourPointStar(g, 23.5f, 8.5f, 3.8f, Color.FromArgb(230, 255, 255, 255));

        var hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }
}
