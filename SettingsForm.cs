using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace QuickTranslateAI;

public sealed class SettingsForm : Form
{
    private static readonly Color BgCanvas = Color.FromArgb(14, 16, 24);
    private static readonly Color SurfaceHeader = Color.FromArgb(19, 21, 32);
    private static readonly Color CardBg = Color.FromArgb(23, 26, 39);
    private static readonly Color CardBorder = Color.FromArgb(42, 47, 68);
    private static readonly Color InputBg = Color.FromArgb(32, 36, 52);
    private static readonly Color InputHover = Color.FromArgb(46, 51, 74);
    private static readonly Color AccentPrimary = Color.FromArgb(99, 102, 241);
    private static readonly Color AccentHover = Color.FromArgb(124, 127, 252);
    private static readonly Color AuroraCyan = Color.FromArgb(56, 189, 248);
    private static readonly Color AuroraCoral = Color.FromArgb(244, 114, 182);
    private static readonly Color ProGold = Color.FromArgb(245, 180, 66);
    private static readonly Color SuccessGreen = Color.FromArgb(52, 211, 153);
    private static readonly Color TextPrimary = Color.FromArgb(244, 245, 252);
    private static readonly Color TextMuted = Color.FromArgb(152, 160, 186);

    private static readonly string[] QuickFavoriteLangs = ["Arabic", "English", "French", "Spanish", "Turkish", "Japanese"];

    private readonly AppSettings _settings;
    private readonly GeminiTranslator _translator = new();
    private readonly Action<UpdateInfo>? _onUpdateFound;
    private readonly Func<UpdateInfo, Task>? _onInstallUpdate;
    private readonly Func<float, bool> _frameCb;
    private readonly Panel _headerPanel;
    private float _starPhase;

    // Navigation
    private readonly ModernPillGroup _navTabs;
    private readonly Panel[] _tabPages = new Panel[3];

    // Tab 0: Translation
    private readonly ComboBox _nativeCombo;
    private readonly ComboBox _targetCombo;
    private readonly ToneOptionCard _casualCard;
    private readonly ToneOptionCard _proCard;
    private readonly ModernPillGroup _modelPills;
    private TranslationStyle _selectedTone;

    // Tab 1: Shortcut & Behavior
    private readonly ModernInputBox _quickHotkeyBox;
    private readonly ModernToggle _smartAutoToggle;
    private readonly ModernToggle _autoSelectToggle;
    private readonly ModernToggle _restoreClipboardToggle;
    private readonly ModernToggle _startupToggle;
    private readonly ModernToggle _notifySuccessToggle;

    // Tab 2: API & Updates
    private readonly ModernInputBox _apiKeyBox;
    private readonly Label _testStatusLabel;
    private readonly SmoothButton _testButton;
    private readonly Label _updateStatusLabel;
    private readonly SmoothButton _checkUpdateBtn;
    private readonly SmoothButton _footerUpdatePill;
    private UpdateInfo? _knownUpdate;

    public SettingsForm(
        AppSettings settings,
        UpdateInfo? availableUpdate = null,
        Action<UpdateInfo>? onUpdateFound = null,
        Func<UpdateInfo, Task>? onInstallUpdate = null)
    {
        _settings = settings;
        _knownUpdate = availableUpdate;
        _onUpdateFound = onUpdateFound;
        _onInstallUpdate = onInstallUpdate;
        _selectedTone = settings.DefaultStyle == TranslationStyle.Professional
            ? TranslationStyle.Professional
            : TranslationStyle.Casual;

        Text = "NativKey — Settings";
        AutoScaleMode = AutoScaleMode.Dpi;
        var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(
            Math.Min(640, workArea.Width - 40),
            Math.Min(590, workArea.Height - 48));
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        DoubleBuffered = true;
        Font = new Font("Segoe UI", 9.5F);
        BackColor = BgCanvas;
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

        // ── Top Aurora Gradient Accent Strip + Header ──────────────────────
        _headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 72,
            BackColor = SurfaceHeader,
            Padding = new Padding(58, 15, 18, 10)
        };
        _headerPanel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            // Sleek 3px Aurora gradient bar across top edge
            using (var grad = new LinearGradientBrush(
                new RectangleF(0, 0, _headerPanel.Width, 3),
                AuroraCyan,
                AuroraCoral,
                0f))
            {
                e.Graphics.FillRectangle(grad, 0, 0, _headerPanel.Width, 3);
            }

            VectorIcons.DrawTwinklingStarCluster(e.Graphics, 22, 22, _starPhase, AuroraCyan, AuroraCoral);
            using var pen = new Pen(CardBorder, 1);
            e.Graphics.DrawLine(pen, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
        };

        var guideBtn = new SmoothButton("? Guide / تعليمات")
        {
            Dock = DockStyle.Fill,
            NormalColor = InputBg,
            HoverColor = InputHover,
            TextColor = AuroraCyan,
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            CornerRadius = 8f
        };
        guideBtn.Click += (_, _) =>
        {
            using var guide = new GuideForm(_quickHotkeyBox?.Text ?? _settings.QuickHotkey);
            guide.ShowDialog(this);
        };
        var guideHost = new Panel { Dock = DockStyle.Right, Width = 132, BackColor = SurfaceHeader, Padding = new Padding(4, 8, 0, 8) };
        guideHost.Controls.Add(guideBtn);

        var titleStack = new Panel { Dock = DockStyle.Fill, BackColor = SurfaceHeader };
        var titleLbl = new Label
        {
            Text = $"NativKey  v{AutoUpdater.CurrentVersion.ToString(3)}",
            Font = new Font("Segoe UI", 12.6F, FontStyle.Bold),
            ForeColor = TextPrimary,
            Dock = DockStyle.Top,
            Height = 26,
            UseMnemonic = false
        };
        var subLbl = new Label
        {
            Text = "Universal AI Translator · 55+ Languages · Live Streaming",
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = TextMuted,
            Dock = DockStyle.Fill,
            UseMnemonic = false
        };
        titleStack.Controls.Add(subLbl);
        titleStack.Controls.Add(titleLbl);
        _headerPanel.Controls.Add(titleStack);
        _headerPanel.Controls.Add(guideHost);

        // ── Segmented Navigation Bar ───────────────────────────────────────
        var navBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 52,
            BackColor = BgCanvas,
            Padding = new Padding(20, 12, 20, 6)
        };
        var updatesTabLabel = _knownUpdate is not null ? "API & Updates ●" : "API & Updates";
        var initialTab = string.IsNullOrWhiteSpace(_settings.ApiKey) ? 2 : 0;
        _navTabs = new ModernPillGroup(["Translation", "Shortcut & Behavior", updatesTabLabel], initialTab, columns: 3, pillHeight: 32, gap: 8)
        {
            Dock = DockStyle.Fill,
            BackColor = BgCanvas
        };
        _navTabs.SelectionChanged += (_, _) => SwitchTab(_navTabs.SelectedIndex);
        navBar.Controls.Add(_navTabs);

        // ── Tab Content Host ───────────────────────────────────────────────
        var contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgCanvas,
            Padding = new Padding(20, 6, 20, 10)
        };

        // ═══ TAB 0: TRANSLATION (ALL LANGUAGES + TONE + MODEL) ═════════════
        var tab0 = CreateTabContainer();

        // Card A: All-Language Pair Picker
        var langCard = CreateRoundedCard(rows: 4);
        langCard.Controls.Add(CreateSectionLabel("LANGUAGES  (PICK ANY OF 55+ LANGUAGES OR TYPE ANY DIALECT)"), 0, 0);

        var pairGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Height = 56,
            ColumnCount = 3,
            RowCount = 2,
            BackColor = CardBg,
            Margin = new Padding(0, 2, 0, 8)
        };
        pairGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        pairGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12));
        pairGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        pairGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        pairGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        var nativeLbl = new Label { Text = "My Native Language", ForeColor = TextMuted, BackColor = CardBg, Font = new Font("Segoe UI", 8.2F), Dock = DockStyle.Fill, UseMnemonic = false };
        var targetLbl = new Label { Text = "Translate To (Target)", ForeColor = TextMuted, BackColor = CardBg, Font = new Font("Segoe UI", 8.2F), Dock = DockStyle.Fill, UseMnemonic = false };

        _nativeCombo = CreateLanguageComboBox(_settings.NativeLanguage);
        _targetCombo = CreateLanguageComboBox(_settings.TargetLanguage);

        var swapBtn = new SmoothButton("⇄")
        {
            Dock = DockStyle.Fill,
            NormalColor = InputBg,
            HoverColor = InputHover,
            TextColor = AuroraCyan,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold),
            CornerRadius = 9f,
            Margin = new Padding(8, 1, 8, 1)
        };
        swapBtn.Click += (_, _) =>
        {
            var a = _nativeCombo.Text;
            _nativeCombo.Text = _targetCombo.Text;
            _targetCombo.Text = a;
        };

        pairGrid.Controls.Add(nativeLbl, 0, 0);
        pairGrid.Controls.Add(targetLbl, 2, 0);
        pairGrid.Controls.Add(_nativeCombo, 0, 1);
        pairGrid.Controls.Add(swapBtn, 1, 1);
        pairGrid.Controls.Add(_targetCombo, 2, 1);
        langCard.Controls.Add(pairGrid, 0, 1);

        var quickRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            BackColor = CardBg,
            Margin = new Padding(0)
        };
        var quickLbl = new Label
        {
            Text = "Quick Target:",
            ForeColor = TextMuted,
            BackColor = CardBg,
            Font = new Font("Segoe UI", 8.1F),
            AutoSize = true,
            Margin = new Padding(0, 5, 6, 0)
        };
        quickRow.Controls.Add(quickLbl);
        foreach (var lang in QuickFavoriteLangs)
        {
            var chip = new SmoothButton(lang)
            {
                Size = new Size(74, 24),
                NormalColor = InputBg,
                HoverColor = InputHover,
                TextColor = TextPrimary,
                Font = new Font("Segoe UI", 8.1F, FontStyle.Bold),
                CornerRadius = 7f,
                Margin = new Padding(0, 0, 5, 0)
            };
            var captured = lang;
            chip.Click += (_, _) => _targetCombo.Text = captured;
            quickRow.Controls.Add(chip);
        }
        langCard.Controls.Add(quickRow, 0, 2);

        // Card B: Tone Selector (Visual Cards: Casual vs Pro)
        var toneCard = CreateRoundedCard(rows: 2);
        toneCard.Controls.Add(CreateSectionLabel("TRANSLATION TONE  (COLOR-CODED IN READER & LOADING CAPSULE)"), 0, 0);

        var toneGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Height = 76,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = CardBg,
            Margin = new Padding(0, 2, 0, 0)
        };
        toneGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        toneGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        toneGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _casualCard = new ToneOptionCard(
            "✦ Casual  (العامية)",
            "Natural, everyday native phrasing",
            AuroraCyan,
            _selectedTone == TranslationStyle.Casual)
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 6, 0)
        };
        _proCard = new ToneOptionCard(
            "✦ Pro  (الاحترافية)",
            "Polished, formal emails & business",
            ProGold,
            _selectedTone == TranslationStyle.Professional)
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 0, 0, 0)
        };
        _casualCard.Click += (_, _) => SelectTone(TranslationStyle.Casual);
        _proCard.Click += (_, _) => SelectTone(TranslationStyle.Professional);

        toneGrid.Controls.Add(_casualCard, 0, 0);
        toneGrid.Controls.Add(_proCard, 1, 0);
        toneCard.Controls.Add(toneGrid, 0, 1);

        // Card C: AI Model
        var modelCard = CreateRoundedCard(rows: 2);
        modelCard.Margin = new Padding(0);
        modelCard.Controls.Add(CreateSectionLabel("GEMINI AI MODEL"), 0, 0);
        var modelIdx = _settings.Model switch
        {
            "gemini-3-flash-preview" => 1,
            "gemini-3.1-pro-preview" => 2,
            _ => 0
        };
        _modelPills = new ModernPillGroup(["3.1 Flash Lite (Fast)", "Gemini 3 Flash", "3.1 Pro (Quality)"], modelIdx, columns: 3, pillHeight: 30, gap: 8)
        {
            Dock = DockStyle.Fill,
            BackColor = CardBg
        };
        modelCard.Controls.Add(_modelPills, 0, 1);

        tab0.Controls.Add(modelCard);
        tab0.Controls.Add(toneCard);
        tab0.Controls.Add(langCard);

        // ═══ TAB 1: SHORTCUT & BEHAVIOR ════════════════════════════════════
        var tab1 = CreateTabContainer();

        var hotkeyCard = CreateRoundedCard(rows: 3);
        hotkeyCard.Controls.Add(CreateSectionLabel("GLOBAL SMART SHORTCUT  (CLICK BOX & PRESS KEYS)"), 0, 0);
        _quickHotkeyBox = CreateHotkeyBox(_settings.QuickHotkey);
        _quickHotkeyBox.Dock = DockStyle.Fill;
        _quickHotkeyBox.Height = 38;
        _quickHotkeyBox.Margin = new Padding(0, 2, 0, 8);
        hotkeyCard.Controls.Add(_quickHotkeyBox, 0, 1);

        var hotkeyHint = new Label
        {
            Text = "Writing in Native → Translates & replaces in-place   |   Reading Foreign → Opens Smart Reader",
            ForeColor = TextMuted,
            BackColor = CardBg,
            Font = new Font("Segoe UI", 8.4F),
            AutoSize = true,
            UseMnemonic = false
        };
        hotkeyCard.Controls.Add(hotkeyHint, 0, 2);

        var behaviorCard = CreateRoundedCard(rows: 6);
        behaviorCard.Margin = new Padding(0);
        behaviorCard.Controls.Add(CreateSectionLabel("SMART BEHAVIOR"), 0, 0);

        _smartAutoToggle = new ModernToggle("Universal Auto-Detect (Native ↔ Target / Any → Native)", _settings.SmartAutoDirection, CardBg) { Dock = DockStyle.Fill, Height = 34 };
        _autoSelectToggle = new ModernToggle("Auto-select entire field when nothing is highlighted", _settings.AutoSelectAllIfNoneSelected, CardBg) { Dock = DockStyle.Fill, Height = 34 };
        _restoreClipboardToggle = new ModernToggle("Restore original clipboard after replacing text", _settings.RestoreClipboard, CardBg) { Dock = DockStyle.Fill, Height = 34 };
        _startupToggle = new ModernToggle("Launch NativKey automatically with Windows", _settings.RunAtStartup, CardBg) { Dock = DockStyle.Fill, Height = 34 };
        _notifySuccessToggle = new ModernToggle("Show floating confirmation pill after in-place replace", _settings.ShowSuccessNotification, CardBg) { Dock = DockStyle.Fill, Height = 34 };

        behaviorCard.Controls.Add(_smartAutoToggle, 0, 1);
        behaviorCard.Controls.Add(_autoSelectToggle, 0, 2);
        behaviorCard.Controls.Add(_restoreClipboardToggle, 0, 3);
        behaviorCard.Controls.Add(_startupToggle, 0, 4);
        behaviorCard.Controls.Add(_notifySuccessToggle, 0, 5);

        tab1.Controls.Add(behaviorCard);
        tab1.Controls.Add(hotkeyCard);

        // ═══ TAB 2: API & LIVE UPDATES ═════════════════════════════════════
        var tab2 = CreateTabContainer();

        var apiCard = CreateRoundedCard(rows: 4);
        apiCard.Controls.Add(CreateSectionLabel("GOOGLE AI STUDIO API KEY"), 0, 0);

        var apiLink = new LinkLabel
        {
            Text = "Get a free personal API key from Google AI Studio →",
            LinkColor = AuroraCyan,
            ActiveLinkColor = Color.White,
            BackColor = CardBg,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8)
        };
        apiLink.LinkClicked += (_, _) =>
        {
            Process.Start(new ProcessStartInfo("https://aistudio.google.com/apikey") { UseShellExecute = true });
        };
        apiCard.Controls.Add(apiLink, 0, 1);

        var apiRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Height = 36,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = CardBg,
            Margin = new Padding(0, 0, 0, 6)
        };
        apiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        apiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 74));
        apiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 142));
        apiRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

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
        apiCard.Controls.Add(apiRow, 0, 2);

        _testStatusLabel = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            MinimumSize = new Size(0, 20),
            BackColor = CardBg,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.5F),
            UseMnemonic = false
        };
        apiCard.Controls.Add(_testStatusLabel, 0, 3);

        // Live GitHub Releases Update Card
        var updateCard = CreateRoundedCard(rows: 3);
        updateCard.Margin = new Padding(0);
        updateCard.Controls.Add(CreateSectionLabel("SOFTWARE UPDATES  (LIVE GITHUB RELEASES)"), 0, 0);

        var updateRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Height = 40,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = CardBg,
            Margin = new Padding(0, 2, 0, 6)
        };
        updateRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        updateRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 185));
        updateRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var verLbl = new Label
        {
            Text = $"Installed Version: v{AutoUpdater.CurrentVersion.ToString(3)}",
            ForeColor = TextPrimary,
            BackColor = CardBg,
            Font = new Font("Segoe UI", 9.6F, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        _checkUpdateBtn = new SmoothButton("Check for Updates")
        {
            Dock = DockStyle.Fill,
            NormalColor = InputBg,
            HoverColor = InputHover,
            TextColor = AuroraCyan,
            Font = new Font("Segoe UI", 9.0F, FontStyle.Bold)
        };
        _checkUpdateBtn.Click += async (_, _) => await HandleUpdateButtonAsync();

        updateRow.Controls.Add(verLbl, 0, 0);
        updateRow.Controls.Add(_checkUpdateBtn, 1, 0);
        updateCard.Controls.Add(updateRow, 0, 1);

        _updateStatusLabel = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            MinimumSize = new Size(0, 22),
            BackColor = CardBg,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.5F),
            Text = "Automatic checks run on startup & every hour via GitHub Releases.",
            UseMnemonic = false
        };
        updateCard.Controls.Add(_updateStatusLabel, 0, 2);

        tab2.Controls.Add(updateCard);
        tab2.Controls.Add(apiCard);

        _tabPages[0] = tab0;
        _tabPages[1] = tab1;
        _tabPages[2] = tab2;
        contentHost.Controls.Add(tab0);
        contentHost.Controls.Add(tab1);
        contentHost.Controls.Add(tab2);

        // ── Footer Bar ─────────────────────────────────────────────────────
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 60,
            BackColor = SurfaceHeader,
            Padding = new Padding(20, 12, 20, 12)
        };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(CardBorder, 1);
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };

        var saveBtn = new SmoothButton("Save Settings")
        {
            Dock = DockStyle.Right,
            Width = 144,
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
            Width = 96,
            NormalColor = InputBg,
            HoverColor = InputHover,
            TextColor = TextPrimary
        };
        cancelBtn.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        _footerUpdatePill = new SmoothButton("✦ Update Available")
        {
            Dock = DockStyle.Left,
            Width = 195,
            Visible = false,
            NormalColor = Color.FromArgb(24, 68, 56),
            HoverColor = Color.FromArgb(30, 90, 72),
            TextColor = SuccessGreen,
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            Margin = new Padding(10, 0, 0, 0)
        };
        _footerUpdatePill.Click += (_, _) =>
        {
            _navTabs.SelectedIndex = 2;
            SwitchTab(2);
        };

        var footerSpacer = new Panel { Dock = DockStyle.Left, Width = 10, BackColor = SurfaceHeader };
        footer.Controls.Add(saveBtn);
        footer.Controls.Add(_footerUpdatePill);
        footer.Controls.Add(footerSpacer);
        footer.Controls.Add(cancelBtn);

        Controls.Add(contentHost);
        Controls.Add(navBar);
        Controls.Add(footer);
        Controls.Add(_headerPanel);

        SwitchTab(initialTab);
        RefreshUpdateUi();

        _frameCb = dt =>
        {
            if (IsDisposed || !IsHandleCreated) return false;
            if (Opacity < 1.0) Opacity = Math.Min(1.0, Opacity + dt * 8.5);
            _starPhase += dt * 4.5f;
            _headerPanel.Invalidate(new Rectangle(12, 12, 40, 40));
            return true;
        };
        Shown += (_, _) =>
        {
            FrameScheduler.Subscribe(_frameCb);
            Activate();
            BringToFront();
        };
    }

    private void SwitchTab(int index)
    {
        for (var i = 0; i < _tabPages.Length; i++)
        {
            _tabPages[i].Visible = i == index;
        }
    }

    private void SelectTone(TranslationStyle style)
    {
        _selectedTone = style;
        _casualCard.Selected = style == TranslationStyle.Casual;
        _proCard.Selected = style == TranslationStyle.Professional;
    }

    private void RefreshUpdateUi()
    {
        if (_knownUpdate is not null)
        {
            _checkUpdateBtn.Text = $"Install {_knownUpdate.TagName}";
            _checkUpdateBtn.NormalColor = Color.FromArgb(24, 72, 58);
            _checkUpdateBtn.HoverColor = Color.FromArgb(32, 96, 76);
            _checkUpdateBtn.TextColor = SuccessGreen;
            _checkUpdateBtn.Invalidate();

            _updateStatusLabel.ForeColor = SuccessGreen;
            _updateStatusLabel.Text = $"✦ New version {_knownUpdate.TagName} is available on GitHub! Click to install now.";

            _footerUpdatePill.Text = $"✦ Update {_knownUpdate.TagName} Ready";
            _footerUpdatePill.Visible = true;
            _footerUpdatePill.Invalidate();
        }
    }

    private async Task HandleUpdateButtonAsync()
    {
        if (_knownUpdate is not null)
        {
            _checkUpdateBtn.Enabled = false;
            _checkUpdateBtn.Text = "Downloading...";
            _checkUpdateBtn.Invalidate();
            _updateStatusLabel.ForeColor = AuroraCyan;
            _updateStatusLabel.Text = $"Downloading {_knownUpdate.TagName} from GitHub Releases...";

            try
            {
                if (_onInstallUpdate is not null)
                {
                    await _onInstallUpdate(_knownUpdate);
                }
                else
                {
                    await AutoUpdater.DownloadAndApplyAsync(_knownUpdate);
                }
            }
            catch (Exception ex)
            {
                _updateStatusLabel.ForeColor = Color.FromArgb(248, 113, 113);
                _updateStatusLabel.Text = $"Update failed: {ex.Message}";
            }
            finally
            {
                if (!IsDisposed)
                {
                    _checkUpdateBtn.Enabled = true;
                    RefreshUpdateUi();
                }
            }
            return;
        }

        _checkUpdateBtn.Enabled = false;
        _checkUpdateBtn.Text = "Checking...";
        _checkUpdateBtn.Invalidate();
        _updateStatusLabel.ForeColor = TextMuted;
        _updateStatusLabel.Text = "Checking GitHub Releases for the latest version...";

        try
        {
            var found = await AutoUpdater.CheckForUpdateAsync();
            if (IsDisposed) return;

            if (found is not null)
            {
                _knownUpdate = found;
                _onUpdateFound?.Invoke(found);
                RefreshUpdateUi();
            }
            else
            {
                _checkUpdateBtn.Text = "Check for Updates";
                _updateStatusLabel.ForeColor = SuccessGreen;
                _updateStatusLabel.Text = $"✓ You're up to date! (v{AutoUpdater.CurrentVersion.ToString(3)})";
            }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            _checkUpdateBtn.Text = "Check for Updates";
            _updateStatusLabel.ForeColor = Color.FromArgb(248, 113, 113);
            _updateStatusLabel.Text = $"Could not check updates: {ex.Message}";
        }
        finally
        {
            if (!IsDisposed)
            {
                _checkUpdateBtn.Enabled = true;
                _checkUpdateBtn.Invalidate();
            }
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.EnableDarkTitleBar(Handle);
        NativeMethods.EnableRoundedCorners(Handle);
    }

    private static Panel CreateTabContainer() => new()
    {
        Dock = DockStyle.Fill,
        BackColor = BgCanvas,
        Visible = false
    };

    private static ComboBox CreateLanguageComboBox(string initialValue)
    {
        var cb = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDown,
            AutoCompleteMode = AutoCompleteMode.SuggestAppend,
            AutoCompleteSource = AutoCompleteSource.ListItems,
            FlatStyle = FlatStyle.Flat,
            BackColor = InputBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            MaxDropDownItems = 12,
            IntegralHeight = false
        };
        cb.Items.AddRange(AppSettings.SupportedLanguages);
        cb.Text = string.IsNullOrWhiteSpace(initialValue) ? "Arabic" : initialValue;
        return cb;
    }

    private static TableLayoutPanel CreateRoundedCard(int rows)
    {
        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = rows,
            BackColor = BgCanvas,
            Padding = new Padding(16, 13, 16, 13),
            Margin = new Padding(0, 0, 0, 12)
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < rows; i++) card.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(0.5f, 0.5f, card.Width - 2f, card.Height - 2f);
            using var path = VectorIcons.CreateRoundedRect(rect, 13f);
            using var bgBrush = new SolidBrush(CardBg);
            e.Graphics.FillPath(bgBrush, path);
            using var pen = new Pen(CardBorder, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        return card;
    }

    private static Label CreateSectionLabel(string text) => new()
    {
        Text = text,
        Font = new Font("Segoe UI", 7.9F, FontStyle.Bold),
        BackColor = CardBg,
        ForeColor = TextMuted,
        AutoSize = true,
        UseMnemonic = false,
        Margin = new Padding(0, 0, 0, 7)
    };

    private static ModernInputBox CreateHotkeyBox(string initialValue)
    {
        var box = new ModernInputBox(initialValue, isPassword: false, readOnly: true, centerText: true);
        box.InnerTextBox.Font = new Font("Segoe UI", 11F, FontStyle.Bold);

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

        var targetLang = string.IsNullOrWhiteSpace(_targetCombo.Text) ? "English" : _targetCombo.Text.Trim();
        var (ok, message) = await _translator.TestConnectionAsync(_apiKeyBox.Text, GetSelectedModelId(), targetLang);

        _testStatusLabel.ForeColor = ok ? SuccessGreen : Color.FromArgb(248, 113, 113);
        _testStatusLabel.Text = message;
        _testButton.Enabled = true;
        _testButton.Invalidate();
    }

    private void SaveToSettings()
    {
        _settings.ApiKey = _apiKeyBox.Text.Trim();
        _settings.Model = GetSelectedModelId();
        _settings.NativeLanguage = string.IsNullOrWhiteSpace(_nativeCombo.Text) ? "Arabic" : _nativeCombo.Text.Trim();
        _settings.TargetLanguage = string.IsNullOrWhiteSpace(_targetCombo.Text) ? "English" : _targetCombo.Text.Trim();
        _settings.DefaultStyle = _selectedTone;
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

    /// <summary>
    /// Smoothly animated selectable card for Casual vs Pro tone with luminous accent border.
    /// </summary>
    private sealed class ToneOptionCard : Control
    {
        private readonly string _title;
        private readonly string _subtitle;
        private readonly Color _accent;
        private readonly Func<float, bool> _cb;
        private bool _selected;
        private bool _hovered;
        private float _selT;
        private float _hoverT;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Selected
        {
            get => _selected;
            set
            {
                if (_selected == value) return;
                _selected = value;
                if (IsHandleCreated) FrameScheduler.Subscribe(_cb);
                Invalidate();
            }
        }

        public ToneOptionCard(string title, string subtitle, Color accent, bool selected)
        {
            _title = title;
            _subtitle = subtitle;
            _accent = accent;
            _selected = selected;
            _selT = selected ? 1f : 0f;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);

            Cursor = Cursors.Hand;
            BackColor = CardBg;
            _cb = OnFrame;

            MouseEnter += (_, _) => { _hovered = true; if (IsHandleCreated) FrameScheduler.Subscribe(_cb); };
            MouseLeave += (_, _) => { _hovered = false; if (IsHandleCreated) FrameScheduler.Subscribe(_cb); };
        }

        private bool OnFrame(float dt)
        {
            if (IsDisposed || !IsHandleCreated) return false;
            var sTarget = _selected ? 1f : 0f;
            var hTarget = _hovered ? 1f : 0f;
            _selT = AnimMath.Damp(_selT, sTarget, 16f, dt);
            _hoverT = AnimMath.Damp(_hoverT, hTarget, 18f, dt);
            var keep = MathF.Abs(sTarget - _selT) > 0.006f || MathF.Abs(hTarget - _hoverT) > 0.006f;
            if (!keep) { _selT = sTarget; _hoverT = hTarget; }
            Invalidate();
            return keep;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var rect = new RectangleF(1f, 1f, Width - 3f, Height - 3f);
            using var path = VectorIcons.CreateRoundedRect(rect, 11f);

            var bgBase = ColorLerp.Lerp(InputBg, InputHover, _hoverT);
            var bgSel = Color.FromArgb(255,
                Math.Min(255, InputBg.R + _accent.R / 10),
                Math.Min(255, InputBg.G + _accent.G / 10),
                Math.Min(255, InputBg.B + _accent.B / 10));
            var bg = ColorLerp.Lerp(bgBase, bgSel, _selT);

            using (var br = new SolidBrush(bg)) g.FillPath(br, path);

            var borderCol = ColorLerp.Lerp(ColorLerp.Lerp(CardBorder, Color.FromArgb(84, 92, 126), _hoverT), _accent, _selT);
            using (var pen = new Pen(borderCol, 1.1f + _selT * 0.8f)) g.DrawPath(pen, path);

            using var titleFont = new Font("Segoe UI", 10F, FontStyle.Bold);
            using var subFont = new Font("Segoe UI", 8.2F);
            var titleCol = ColorLerp.Lerp(TextPrimary, _accent, _selT);

            TextRenderer.DrawText(g, _title, titleFont, new Rectangle(14, 13, Width - 28, 24), titleCol, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, _subtitle, subFont, new Rectangle(14, 39, Width - 28, 22), TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) FrameScheduler.Unsubscribe(_cb);
            base.Dispose(disposing);
        }
    }
}
