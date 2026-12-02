using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace QuickTranslateAI;

public sealed class SettingsForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(17, 18, 26);
    private static readonly Color HeaderBg = Color.FromArgb(22, 23, 34);
    private static readonly Color CardBg = Color.FromArgb(26, 28, 40);
    private static readonly Color CardBorder = Color.FromArgb(46, 50, 72);
    private static readonly Color InputBg = Color.FromArgb(38, 41, 56);
    private static readonly Color InputHover = Color.FromArgb(54, 58, 78);
    private static readonly Color AccentPrimary = Color.FromArgb(99, 102, 241);
    private static readonly Color AccentHover = Color.FromArgb(124, 127, 252);
    private static readonly Color StarPrimary = Color.FromArgb(56, 189, 248);
    private static readonly Color StarSecondary = Color.FromArgb(244, 114, 182);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 250);
    private static readonly Color TextMuted = Color.FromArgb(156, 163, 184);

    private static readonly string[] QuickLanguages =
    [
        "Arabic", "English", "French", "Spanish",
        "German", "Turkish", "Japanese", "Korean"
    ];

    private readonly AppSettings _settings;
    private readonly GeminiTranslator _translator = new();
    private readonly Func<float, bool> _frameCb;
    private readonly Panel _headerPanel;
    private float _starPhase;

    private readonly ModernInputBox _apiKeyBox;
    private readonly ModernPillGroup _nativeLangPills;
    private readonly ModernPillGroup _targetLangPills;
    private readonly ModernPillGroup _modelPills;
    private readonly ModernPillGroup _modePills;
    private readonly ModernInputBox _quickHotkeyBox;
    private readonly ModernToggle _smartAutoToggle;
    private readonly ModernToggle _autoSelectToggle;
    private readonly ModernToggle _restoreClipboardToggle;
    private readonly ModernToggle _startupToggle;
    private readonly ModernToggle _notifySuccessToggle;
    private readonly Label _testStatusLabel;
    private readonly SmoothButton _testButton;

    public SettingsForm(AppSettings settings)
    {
        _settings = settings;

        Text = "NativKey — Settings";
        ClientSize = new Size(640, 766);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        DoubleBuffered = true;
        Font = new Font("Segoe UI", 9.5F);
        BackColor = BgDark;
        ForeColor = TextPrimary;
        Opacity = 0;

        try
        {
            if (Environment.ProcessPath is { } exe)
            {
                Icon = Icon.ExtractAssociatedIcon(exe);
            }
        }
        catch { }

        _headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 62,
            BackColor = HeaderBg,
            Padding = new Padding(56, 11, 22, 8)
        };
        _headerPanel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            VectorIcons.DrawTwinklingStarCluster(e.Graphics, 22, 16, _starPhase, StarPrimary, StarSecondary);
            using var pen = new Pen(CardBorder, 1);
            e.Graphics.DrawLine(pen, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
        };

        _frameCb = dt =>
        {
            if (IsDisposed || !IsHandleCreated) return false;
            if (Opacity < 1.0)
            {
                Opacity = Math.Min(1.0, Opacity + dt * 7.5);
            }
            _starPhase += dt * 4.5f;
            _headerPanel.Invalidate(new Rectangle(16, 10, 34, 34));
            return true;
        };
        Shown += (_, _) => FrameScheduler.Subscribe(_frameCb);

        var titleLbl = new Label
        {
            Text = "NativKey",
            Font = new Font("Segoe UI", 12.2F, FontStyle.Bold),
            ForeColor = TextPrimary,
            Dock = DockStyle.Top,
            Height = 24,
            UseMnemonic = false
        };
        var subTitleLbl = new Label
        {
            Text = "Universal 1-shortcut AI translator (Native ↔ Target / Any → Native)",
            Font = new Font("Segoe UI", 8.4F),
            ForeColor = TextMuted,
            Dock = DockStyle.Fill,
            UseMnemonic = false
        };
        _headerPanel.Controls.Add(subTitleLbl);
        _headerPanel.Controls.Add(titleLbl);

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18, 10, 18, 8),
            ColumnCount = 1,
            RowCount = 4,
            BackColor = BgDark
        };
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 118)); // Card 1
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 294)); // Card 2 (Native + Target + Model + Tone)
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));  // Card 3 (Single Smart Shortcut)
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 124)); // Card 4 (Behavior toggles)

        // Card 1: Google AI
        var apiCard = CreateRoundedCard();
        var apiContent = CreateCardStack();
        apiContent.Controls.Add(CreateSectionLabel("GOOGLE AI ACCOUNT"));

        var apiLink = new LinkLabel
        {
            Text = "Get a free API key with your personal Google account →",
            LinkColor = StarPrimary,
            ActiveLinkColor = Color.White,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6)
        };
        apiLink.LinkClicked += (_, _) =>
        {
            Process.Start(new ProcessStartInfo("https://aistudio.google.com/apikey") { UseShellExecute = true });
        };
        apiContent.Controls.Add(apiLink);

        var apiRow = new TableLayoutPanel
        {
            Width = 572,
            Height = 32,
            ColumnCount = 3,
            Margin = new Padding(0, 0, 0, 4)
        };
        apiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        apiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 68));
        apiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 134));

        _apiKeyBox = new ModernInputBox(_settings.ApiKey, isPassword: true) { Dock = DockStyle.Fill };

        var showKeyBtn = new SmoothButton("Show")
        {
            Dock = DockStyle.Fill,
            NormalColor = InputBg,
            HoverColor = InputHover,
            TextColor = TextPrimary,
            Margin = new Padding(6, 0, 6, 0)
        };
        showKeyBtn.Click += (_, _) =>
        {
            _apiKeyBox.InnerTextBox.UseSystemPasswordChar = !_apiKeyBox.InnerTextBox.UseSystemPasswordChar;
            showKeyBtn.Text = _apiKeyBox.InnerTextBox.UseSystemPasswordChar ? "Show" : "Hide";
            showKeyBtn.Invalidate();
        };

        _testButton = new SmoothButton("Test Connection")
        {
            Dock = DockStyle.Fill,
            NormalColor = InputBg,
            HoverColor = InputHover,
            TextColor = TextPrimary
        };
        _testButton.Click += async (_, _) => await RunConnectionTestAsync();

        apiRow.Controls.Add(_apiKeyBox, 0, 0);
        apiRow.Controls.Add(showKeyBtn, 1, 0);
        apiRow.Controls.Add(_testButton, 2, 0);
        apiContent.Controls.Add(apiRow);

        _testStatusLabel = new Label
        {
            Width = 572,
            Height = 18,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.2F),
            UseMnemonic = false
        };
        apiContent.Controls.Add(_testStatusLabel);
        apiCard.Controls.Add(apiContent);

        // Card 2: Native Language + Target Language + Model + Tone
        var modelCard = CreateRoundedCard();
        var modelContent = CreateCardStack();

        modelContent.Controls.Add(CreateSectionLabel("MY NATIVE LANGUAGE  (WRITING -> REPLACES; READING -> READER)"));
        var nativeIdx = Array.FindIndex(QuickLanguages, l => l.Equals(_settings.NativeLanguage, StringComparison.OrdinalIgnoreCase));
        if (nativeIdx < 0) nativeIdx = 0;
        _nativeLangPills = new ModernPillGroup(QuickLanguages, nativeIdx, columns: 4, pillHeight: 26, gap: 5)
        {
            Width = 572,
            Margin = new Padding(0, 0, 0, 7)
        };
        modelContent.Controls.Add(_nativeLangPills);

        modelContent.Controls.Add(CreateSectionLabel("TRANSLATE TO  (TARGET LANGUAGE WHEN WRITING IN NATIVE)"));
        var targetIdx = Array.FindIndex(QuickLanguages, l => l.Equals(_settings.TargetLanguage, StringComparison.OrdinalIgnoreCase));
        if (targetIdx < 0) targetIdx = 1;
        _targetLangPills = new ModernPillGroup(QuickLanguages, targetIdx, columns: 4, pillHeight: 26, gap: 5)
        {
            Width = 572,
            Margin = new Padding(0, 0, 0, 7)
        };
        modelContent.Controls.Add(_targetLangPills);

        modelContent.Controls.Add(CreateSectionLabel("GEMINI MODEL & TONE"));
        var modelIdx = _settings.Model switch
        {
            "gemini-3-flash-preview" => 1,
            "gemini-3.1-pro-preview" => 2,
            _ => 0
        };
        _modelPills = new ModernPillGroup(["3.1 Flash Lite (Fast)", "Gemini 3 Flash", "3.1 Pro (Quality)"], modelIdx, columns: 3, pillHeight: 26, gap: 5)
        {
            Width = 572,
            Margin = new Padding(0, 0, 0, 5)
        };
        modelContent.Controls.Add(_modelPills);

        var modeIdx = _settings.DefaultStyle == TranslationStyle.Professional ? 1 : 0;
        _modePills = new ModernPillGroup(["Casual Tone (Natural)", "Professional Tone (Business)"], modeIdx, columns: 2, pillHeight: 26, gap: 5)
        {
            Width = 572
        };
        modelContent.Controls.Add(_modePills);
        modelCard.Controls.Add(modelContent);

        // Card 3: Single Global Smart Hotkey
        var hotkeyCard = CreateRoundedCard();
        var hotkeyContent = CreateCardStack();
        hotkeyContent.Controls.Add(CreateSectionLabel("GLOBAL SMART SHORTCUT  (CLICK BOX & PRESS KEYS)"));

        var hotkeyRow = new TableLayoutPanel
        {
            Width = 572,
            Height = 34,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = CardBg,
            Margin = new Padding(0, 2, 0, 0)
        };
        hotkeyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 275));
        hotkeyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var hotkeyDesc = new Label
        {
            Text = "Native → Target (Replace)  |  Other → Native (Reader)",
            Dock = DockStyle.Fill,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.4F),
            UseMnemonic = false,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _quickHotkeyBox = CreateHotkeyBox(_settings.QuickHotkey);
        _quickHotkeyBox.Dock = DockStyle.Fill;

        hotkeyRow.Controls.Add(hotkeyDesc, 0, 0);
        hotkeyRow.Controls.Add(_quickHotkeyBox, 1, 0);
        hotkeyContent.Controls.Add(hotkeyRow);
        hotkeyCard.Controls.Add(hotkeyContent);

        // Card 4: Behavior (2-column compact grid — zero clipping!)
        var optionsCard = CreateRoundedCard();
        optionsCard.Margin = new Padding(0);
        var optionsContent = CreateCardStack();
        optionsContent.Controls.Add(CreateSectionLabel("SMART BEHAVIOR"));

        _smartAutoToggle = new ModernToggle("Universal Auto-Detect (Native ↔ Target / Any → Native)", _settings.SmartAutoDirection, CardBg)
        {
            Size = new Size(572, 24)
        };

        var toggleGrid = new TableLayoutPanel
        {
            Width = 572,
            Height = 52,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = CardBg,
            Margin = new Padding(0, 2, 0, 0)
        };
        toggleGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        toggleGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        toggleGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        toggleGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

        _autoSelectToggle = new ModernToggle("Auto-select field text", _settings.AutoSelectAllIfNoneSelected, CardBg) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 0) };
        _restoreClipboardToggle = new ModernToggle("Restore clipboard", _settings.RestoreClipboard, CardBg) { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 0, 0) };
        _startupToggle = new ModernToggle("Start with Windows", _settings.RunAtStartup, CardBg) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 0) };
        _notifySuccessToggle = new ModernToggle("Show success pill", _settings.ShowSuccessNotification, CardBg) { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 0, 0) };

        toggleGrid.Controls.Add(_autoSelectToggle, 0, 0);
        toggleGrid.Controls.Add(_restoreClipboardToggle, 1, 0);
        toggleGrid.Controls.Add(_startupToggle, 0, 1);
        toggleGrid.Controls.Add(_notifySuccessToggle, 1, 1);

        optionsContent.Controls.Add(_smartAutoToggle);
        optionsContent.Controls.Add(toggleGrid);
        optionsCard.Controls.Add(optionsContent);

        mainLayout.Controls.Add(apiCard, 0, 0);
        mainLayout.Controls.Add(modelCard, 0, 1);
        mainLayout.Controls.Add(hotkeyCard, 0, 2);
        mainLayout.Controls.Add(optionsCard, 0, 3);

        // Footer
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            BackColor = HeaderBg,
            Padding = new Padding(20, 10, 20, 10)
        };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(CardBorder, 1);
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };

        var saveBtn = new SmoothButton("Save Settings")
        {
            Dock = DockStyle.Right,
            Width = 138,
            NormalColor = AccentPrimary,
            HoverColor = AccentHover,
            TextColor = Color.White,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
        };
        saveBtn.Click += (_, _) =>
        {
            SaveToSettings();
            DialogResult = DialogResult.OK;
            Close();
        };

        var cancelBtn = new SmoothButton("Cancel")
        {
            Dock = DockStyle.Left,
            Width = 94,
            NormalColor = InputBg,
            HoverColor = InputHover,
            TextColor = TextPrimary
        };
        cancelBtn.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        footer.Controls.Add(saveBtn);
        footer.Controls.Add(cancelBtn);

        Controls.Add(mainLayout);
        Controls.Add(footer);
        Controls.Add(_headerPanel);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.EnableDarkTitleBar(Handle);
        NativeMethods.EnableRoundedCorners(Handle);
    }

    private static Panel CreateRoundedCard()
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = CardBg,
            Padding = new Padding(15, 9, 15, 7),
            Margin = new Padding(0, 0, 0, 8)
        };
        card.SizeChanged += (_, _) =>
        {
            if (card.Width > 0 && card.Height > 0)
            {
                using var regionPath = VectorIcons.CreateRoundedRect(new RectangleF(0, 0, card.Width, card.Height), 12);
                card.Region = new Region(regionPath);
            }
        };
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = VectorIcons.CreateRoundedRect(new RectangleF(0.5f, 0.5f, card.Width - 2f, card.Height - 2f), 11.5f);
            using var pen = new Pen(CardBorder, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        return card;
    }

    private static FlowLayoutPanel CreateCardStack() => new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        BackColor = CardBg
    };

    private static Label CreateSectionLabel(string text) => new()
    {
        Text = text,
        Font = new Font("Segoe UI", 8F, FontStyle.Bold),
        ForeColor = TextMuted,
        AutoSize = true,
        UseMnemonic = false,
        Margin = new Padding(0, 0, 0, 5)
    };

    private static ModernInputBox CreateHotkeyBox(string initialValue)
    {
        var box = new ModernInputBox(initialValue, isPassword: false, readOnly: true, centerText: true);

        box.InnerTextBox.KeyDown += (_, e) =>
        {
            e.SuppressKeyPress = true;
            if (e.KeyCode is Keys.Back or Keys.Delete)
            {
                box.Text = string.Empty;
                return;
            }

            var formatted = HotkeyManager.FormatHotkey(e.KeyData);
            if (!string.IsNullOrEmpty(formatted))
            {
                box.Text = formatted;
            }
        };

        return box;
    }

    private string GetSelectedModelId() => _modelPills.SelectedIndex switch
    {
        1 => "gemini-3-flash-preview",
        2 => "gemini-3.1-pro-preview",
        _ => "gemini-3.1-flash-lite"
    };

    private async Task RunConnectionTestAsync()
    {
        _testButton.Enabled = false;
        _testButton.Invalidate();
        _testStatusLabel.ForeColor = TextMuted;
        _testStatusLabel.Text = "Testing connection to Google AI...";

        var (ok, message) = await _translator.TestConnectionAsync(_apiKeyBox.Text, GetSelectedModelId(), _targetLangPills.SelectedItem);

        _testStatusLabel.ForeColor = ok ? Color.FromArgb(52, 211, 153) : Color.FromArgb(248, 113, 113);
        _testStatusLabel.Text = message;
        _testButton.Enabled = true;
        _testButton.Invalidate();
    }

    private void SaveToSettings()
    {
        _settings.ApiKey = _apiKeyBox.Text.Trim();
        _settings.Model = GetSelectedModelId();
        _settings.NativeLanguage = _nativeLangPills.SelectedItem;
        _settings.TargetLanguage = _targetLangPills.SelectedItem;
        _settings.DefaultStyle = _modePills.SelectedIndex == 1
            ? TranslationStyle.Professional
            : TranslationStyle.Casual;
        _settings.QuickHotkey = _quickHotkeyBox.Text.Trim();
        _settings.SmartAutoDirection = _smartAutoToggle.Checked;
        _settings.AutoSelectAllIfNoneSelected = _autoSelectToggle.Checked;
        _settings.RestoreClipboard = _restoreClipboardToggle.Checked;
        _settings.RunAtStartup = _startupToggle.Checked;
        _settings.ShowSuccessNotification = _notifySuccessToggle.Checked;
        _settings.Save();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) FrameScheduler.Unsubscribe(_frameCb);
        base.Dispose(disposing);
    }
}
