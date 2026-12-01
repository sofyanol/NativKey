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

    private ToolStripMenuItem _askModeItem = null!;
    private ToolStripMenuItem _casualModeItem = null!;
    private ToolStripMenuItem _proModeItem = null!;
    private readonly List<ToolStripMenuItem> _langItems = [];
    private SettingsForm? _openSettingsForm;
    private bool _isTranslating;

    public TrayAppContext()
    {
        _settings = AppSettings.Load();
        _appIcon = CreateBadgeIcon();

        _trayIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = $"QuickTranslate AI ({_settings.TargetLanguage})",
            Visible = true,
            ContextMenuStrip = BuildContextMenu()
        };

        _trayIcon.DoubleClick += (_, _) => OpenSettings();

        RegisterHotkeys();
        UpdateMenuChecks();

        AppLogger.Info($"Started. Model={_settings.Model}, Lang={_settings.TargetLanguage}, Style={_settings.DefaultStyle}, Quick={_settings.QuickHotkey}, Reader={_settings.ReaderHotkey}");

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

        var modeMenu = new ToolStripMenuItem("Quick Shortcut Mode");
        _askModeItem = new ToolStripMenuItem("Starry Prompt (Choose Style & Reader)", null, (_, _) => SetDefaultStyle(TranslationStyle.AskPopup));
        _casualModeItem = new ToolStripMenuItem("Always Casual", null, (_, _) => SetDefaultStyle(TranslationStyle.Casual));
        _proModeItem = new ToolStripMenuItem("Always Professional", null, (_, _) => SetDefaultStyle(TranslationStyle.Professional));
        modeMenu.DropDownItems.AddRange([_askModeItem, _casualModeItem, _proModeItem]);

        var langMenu = new ToolStripMenuItem("Primary Target Language");
        foreach (var lang in AppSettings.SupportedLanguages)
        {
            var item = new ToolStripMenuItem(lang, null, (_, _) => SetTargetLanguage(lang));
            _langItems.Add(item);
            langMenu.DropDownItems.Add(item);
        }

        var settingsItem = new ToolStripMenuItem("Settings...", null, (_, _) => OpenSettings());
        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitApplication());

        menu.Items.Add(modeMenu);
        menu.Items.Add(langMenu);
        menu.Items.Add(settingsItem);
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

    private void SetTargetLanguage(string language)
    {
        _settings.TargetLanguage = language;
        _settings.Save();
        _trayIcon.Text = $"QuickTranslate AI ({_settings.TargetLanguage})";
        UpdateMenuChecks();
    }

    private void UpdateMenuChecks()
    {
        _askModeItem.Checked = _settings.DefaultStyle == TranslationStyle.AskPopup;
        _casualModeItem.Checked = _settings.DefaultStyle == TranslationStyle.Casual;
        _proModeItem.Checked = _settings.DefaultStyle == TranslationStyle.Professional;

        foreach (var item in _langItems)
        {
            item.Checked = item.Text?.Equals(_settings.TargetLanguage, StringComparison.OrdinalIgnoreCase) == true;
        }
    }

    private void RegisterHotkeys()
    {
        _hotkeyManager.UnregisterAll();

        var errors = new List<string>();
        if (!_hotkeyManager.TryRegister(_settings.QuickHotkey, () => _ = HandleTranslateAsync(_settings.DefaultStyle, forceReader: false), out var err1) && err1 is not null)
        {
            errors.Add(err1);
        }

        if (!_hotkeyManager.TryRegister(_settings.CasualHotkey, () => _ = HandleTranslateAsync(TranslationStyle.Casual, forceReader: false), out var err2) && err2 is not null)
        {
            errors.Add(err2);
        }

        if (!_hotkeyManager.TryRegister(_settings.ProfessionalHotkey, () => _ = HandleTranslateAsync(TranslationStyle.Professional, forceReader: false), out var err3) && err3 is not null)
        {
            errors.Add(err3);
        }

        if (!_hotkeyManager.TryRegister(_settings.ReaderHotkey, () => _ = HandleTranslateAsync(TranslationStyle.Casual, forceReader: true), out var err4) && err4 is not null)
        {
            errors.Add(err4);
        }

        if (errors.Count > 0)
        {
            AppLogger.Error("Hotkey registration failed: " + string.Join(" | ", errors));
            _trayIcon.ShowBalloonTip(5000, "Hotkey Warning", string.Join("\n", errors), ToolTipIcon.Warning);
        }
        else
        {
            AppLogger.Info($"Hotkeys registered: Quick={_settings.QuickHotkey}, Casual={_settings.CasualHotkey}, Pro={_settings.ProfessionalHotkey}, Reader={_settings.ReaderHotkey}");
        }
    }

    private async Task HandleTranslateAsync(TranslationStyle requestedStyle, bool forceReader)
    {
        if (_isTranslating) return;
        _isTranslating = true;

        var targetWindow = NativeMethods.GetForegroundWindow();
        var cursorAnchor = Cursor.Position;
        string? previousClipboard = null;

        try
        {
            AppLogger.Info($"Hotkey triggered. Style={requestedStyle}, ForceReader={forceReader}");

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

            var effectiveStyle = requestedStyle;
            var targetLang = GeminiTranslator.ResolveSmartTargetLanguage(capturedText, _settings);
            // Single-shortcut intelligence: read-only selection -> Smart Reader; editable input -> Replace in-place.
            var openReader = forceReader || !isEditable;

            if (!forceReader && effectiveStyle == TranslationStyle.AskPopup)
            {
                using var popup = new StarPromptPopup(cursorAnchor, capturedText, _settings.TargetLanguage);
                var decision = await popup.PickAsync();
                if (decision is null)
                {
                    if (previousClipboard is not null) SafeClipboardSetText(previousClipboard);
                    return;
                }

                effectiveStyle = decision.Style;
                targetLang = decision.TargetLanguage;
                openReader = decision.Action == PromptAction.OpenReader;
            }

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
            _trayIcon.Text = $"QuickTranslate AI ({_settings.TargetLanguage})";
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
            _trayIcon.Text = $"QuickTranslate AI ({_settings.TargetLanguage})";
        }
        _openSettingsForm.Dispose();
        _openSettingsForm = null;
    }

    private void ExitApplication()
    {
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
