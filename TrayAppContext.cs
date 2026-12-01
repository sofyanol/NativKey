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
    private SettingsForm? _openSettingsForm;
    private bool _isTranslating;

    public TrayAppContext()
    {
        _settings = AppSettings.Load();
        _appIcon = CreateBadgeIcon();

        _trayIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "QuickTranslate AI - Ready",
            Visible = true,
            ContextMenuStrip = BuildContextMenu()
        };

        _trayIcon.DoubleClick += (_, _) => OpenSettings();

        RegisterHotkeys();
        UpdateModeMenuChecks();

        AppLogger.Info($"Started. Model={_settings.Model}, Style={_settings.DefaultStyle}, Quick={_settings.QuickHotkey}");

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
        _askModeItem = new ToolStripMenuItem("AI Command Bar (Choose Style)", null, (_, _) => SetDefaultStyle(TranslationStyle.AskPopup));
        _casualModeItem = new ToolStripMenuItem("Always Casual", null, (_, _) => SetDefaultStyle(TranslationStyle.Casual));
        _proModeItem = new ToolStripMenuItem("Always Professional", null, (_, _) => SetDefaultStyle(TranslationStyle.Professional));
        modeMenu.DropDownItems.AddRange([_askModeItem, _casualModeItem, _proModeItem]);

        var settingsItem = new ToolStripMenuItem("Settings...", null, (_, _) => OpenSettings());
        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitApplication());

        menu.Items.Add(modeMenu);
        menu.Items.Add(settingsItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        return menu;
    }

    private void SetDefaultStyle(TranslationStyle style)
    {
        _settings.DefaultStyle = style;
        _settings.Save();
        UpdateModeMenuChecks();
    }

    private void UpdateModeMenuChecks()
    {
        _askModeItem.Checked = _settings.DefaultStyle == TranslationStyle.AskPopup;
        _casualModeItem.Checked = _settings.DefaultStyle == TranslationStyle.Casual;
        _proModeItem.Checked = _settings.DefaultStyle == TranslationStyle.Professional;
    }

    private void RegisterHotkeys()
    {
        _hotkeyManager.UnregisterAll();

        var errors = new List<string>();
        if (!_hotkeyManager.TryRegister(_settings.QuickHotkey, () => _ = HandleTranslateAsync(_settings.DefaultStyle), out var err1) && err1 is not null)
        {
            errors.Add(err1);
        }

        if (!_hotkeyManager.TryRegister(_settings.CasualHotkey, () => _ = HandleTranslateAsync(TranslationStyle.Casual), out var err2) && err2 is not null)
        {
            errors.Add(err2);
        }

        if (!_hotkeyManager.TryRegister(_settings.ProfessionalHotkey, () => _ = HandleTranslateAsync(TranslationStyle.Professional), out var err3) && err3 is not null)
        {
            errors.Add(err3);
        }

        if (errors.Count > 0)
        {
            AppLogger.Error("Hotkey registration failed: " + string.Join(" | ", errors));
            _trayIcon.ShowBalloonTip(5000, "Hotkey Warning", string.Join("\n", errors), ToolTipIcon.Warning);
        }
        else
        {
            AppLogger.Info($"Hotkeys registered: Quick={_settings.QuickHotkey}, Casual={_settings.CasualHotkey}, Pro={_settings.ProfessionalHotkey}");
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
            AppLogger.Info($"Hotkey triggered. RequestedStyle={requestedStyle}");

            if (string.IsNullOrWhiteSpace(_settings.ApiKey))
            {
                _statusPill.ShowStatus("Add your Google AI key in Settings", Color.FromArgb(224, 122, 95), null, cursorAnchor, 2500);
                OpenSettings();
                return;
            }

            if (_settings.RestoreClipboard && SafeClipboardContainsText())
            {
                previousClipboard = SafeClipboardGetText();
            }

            await NativeMethods.WaitForModifiersReleaseAsync();

            var capturedText = await CaptureActiveTextAsync();
            var textToTranslate = capturedText;
            var effectiveStyle = requestedStyle;
            var pasteBack = !string.IsNullOrWhiteSpace(capturedText);

            if (effectiveStyle == TranslationStyle.AskPopup || string.IsNullOrWhiteSpace(textToTranslate))
            {
                using var popup = new AICommandPopup(cursorAnchor, capturedText, _settings.Model);
                var decision = await popup.PickAsync();
                if (decision is null)
                {
                    if (targetWindow != 0) NativeMethods.SetForegroundWindow(targetWindow);
                    if (previousClipboard is not null) SafeClipboardSetText(previousClipboard);
                    return;
                }

                effectiveStyle = decision.Style;
                textToTranslate = decision.Text;
                pasteBack = decision.PasteBack;
            }

            _trayIcon.Text = "QuickTranslate AI - Translating...";
            _statusPill.ShowStatus("✦  Translating...", Color.FromArgb(99, 102, 241), null, cursorAnchor);

            var sw = Stopwatch.StartNew();
            var translated = await _translator.TranslateAsync(
                textToTranslate,
                effectiveStyle,
                _settings.ApiKey,
                _settings.Model);
            sw.Stop();

            AppLogger.Info($"Translated ({effectiveStyle}, {_settings.Model}) in {sw.ElapsedMilliseconds}ms.");

            SafeClipboardSetText(translated);

            if (pasteBack)
            {
                if (targetWindow != 0)
                {
                    NativeMethods.SetForegroundWindow(targetWindow);
                    await Task.Delay(45);
                }

                await NativeMethods.SendCtrlKeyAsync('V');

                if (_settings.ShowSuccessNotification)
                {
                    var label = effectiveStyle == TranslationStyle.Professional ? "Professional" : "Casual";
                    _statusPill.ShowStatus($"✓  Translated ({label})", Color.FromArgb(16, 185, 129), null, cursorAnchor, 1100);
                }
                else
                {
                    _statusPill.HideImmediate();
                }

                if (_settings.RestoreClipboard && previousClipboard is not null)
                {
                    await Task.Delay(180);
                    SafeClipboardSetText(previousClipboard);
                }
            }
            else
            {
                _statusPill.ShowStatus("✓  Translated & copied to clipboard", Color.FromArgb(16, 185, 129), null, cursorAnchor, 1800);
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("Translate failed: " + ex.Message);
            _statusPill.ShowStatus(ex.Message, Color.FromArgb(220, 76, 76), null, cursorAnchor, 3500);
        }
        finally
        {
            _trayIcon.Text = "QuickTranslate AI - Ready";
            _isTranslating = false;
        }
    }

    private async Task<string?> CaptureActiveTextAsync()
    {
        SafeClipboardClear();
        var seqBefore = NativeMethods.GetClipboardSequenceNumber();
        await NativeMethods.SendCtrlKeyAsync('C');

        var copied = await WaitForClipboardChangeAsync(seqBefore, timeoutMs: 260);
        var text = copied && SafeClipboardContainsText() ? SafeClipboardGetText() : null;

        if (string.IsNullOrWhiteSpace(text) && _settings.AutoSelectAllIfNoneSelected)
        {
            await NativeMethods.SendCtrlKeyAsync('A');
            await Task.Delay(55);

            seqBefore = NativeMethods.GetClipboardSequenceNumber();
            await NativeMethods.SendCtrlKeyAsync('C');
            copied = await WaitForClipboardChangeAsync(seqBefore, timeoutMs: 300);
            text = copied && SafeClipboardContainsText() ? SafeClipboardGetText() : null;
        }

        return string.IsNullOrWhiteSpace(text) ? null : text;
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

    private static void SafeClipboardClear()
    {
        try { Clipboard.Clear(); }
        catch { /* Ignore transient clipboard lock. */ }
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
            UpdateModeMenuChecks();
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

        using var path = new GraphicsPath();
        const int r = 8;
        path.AddArc(1, 1, r, r, 180, 90);
        path.AddArc(30 - r, 1, r, r, 270, 90);
        path.AddArc(30 - r, 30 - r, r, r, 0, 90);
        path.AddArc(1, 30 - r, r, r, 90, 90);
        path.CloseFigure();

        using var brush = new LinearGradientBrush(
            new Point(0, 0),
            new Point(32, 32),
            Color.FromArgb(224, 122, 95),
            Color.FromArgb(99, 102, 241));
        g.FillPath(brush, path);

        using var font = new Font("Segoe UI", 11F, FontStyle.Bold, GraphicsUnit.Pixel);
        using var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        g.DrawString("AI", font, Brushes.White, new RectangleF(0, 0, 32, 32), sf);

        var hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }
}
