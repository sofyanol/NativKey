using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace QuickTranslateAI;

public sealed class SettingsForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(18, 19, 26);
    private static readonly Color HeaderBg = Color.FromArgb(24, 25, 35);
    private static readonly Color CardBg = Color.FromArgb(29, 31, 43);
    private static readonly Color CardBorder = Color.FromArgb(48, 52, 74);
    private static readonly Color InputBg = Color.FromArgb(38, 41, 56);
    private static readonly Color InputHover = Color.FromArgb(54, 58, 78);
    private static readonly Color AccentPrimary = Color.FromArgb(99, 102, 241);
    private static readonly Color AccentHover = Color.FromArgb(124, 127, 252);
    private static readonly Color StarPrimary = Color.FromArgb(56, 189, 248);
    private static readonly Color StarSecondary = Color.FromArgb(244, 114, 182);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 250);
    private static readonly Color TextMuted = Color.FromArgb(156, 163, 184);

    private readonly AppSettings _settings;
    private readonly GeminiTranslator _translator = new();
    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly Panel _headerPanel;
    private float _starPhase;

    private readonly TextBox _apiKeyBox;
    private readonly ComboBox _modelCombo;
    private readonly ComboBox _languageCombo;
    private readonly ComboBox _defaultStyleCombo;
    private readonly TextBox _quickHotkeyBox;
    private readonly TextBox _casualHotkeyBox;
    private readonly TextBox _proHotkeyBox;
    private readonly TextBox _readerHotkeyBox;
    private readonly ModernToggle _autoSelectToggle;
    private readonly ModernToggle _restoreClipboardToggle;
    private readonly ModernToggle _startupToggle;
    private readonly ModernToggle _notifySuccessToggle;
    private readonly Label _testStatusLabel;
    private readonly SmoothButton _testButton;

    public SettingsForm(AppSettings settings)
    {
        _settings = settings;

        Text = "QuickTranslate AI — Settings";
        ClientSize = new Size(584, 770);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        DoubleBuffered = true;
        Font = new Font("Segoe UI", 9.5F);
        BackColor = BgDark;
        ForeColor = TextPrimary;
        Opacity = 0;

        _headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 68,
            BackColor = HeaderBg,
            Padding = new Padding(56, 14, 22, 10)
        };
        _headerPanel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            VectorIcons.DrawTwinklingStarCluster(e.Graphics, 22, 18, _starPhase, StarPrimary, StarSecondary);
            using var pen = new Pen(CardBorder, 1);
            e.Graphics.DrawLine(pen, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
        };

        _animTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _animTimer.Tick += (_, _) =>
        {
            if (Opacity < 1.0)
            {
                Opacity = Math.Min(1.0, Opacity + 0.14);
            }
            _starPhase += 0.08f;
            _headerPanel.Invalidate(new Rectangle(16, 10, 34, 34));
        };
        Shown += (_, _) => _animTimer.Start();

        var titleLbl = new Label
        {
            Text = "QuickTranslate AI",
            Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
            ForeColor = TextPrimary,
            Dock = DockStyle.Top,
            Height = 25
        };
        var subTitleLbl = new Label
        {
            Text = "Multi-language instant AI translator & smart reader",
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = TextMuted,
            Dock = DockStyle.Fill
        };
        _headerPanel.Controls.Add(subTitleLbl);
        _headerPanel.Controls.Add(titleLbl);

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20, 14, 20, 12),
            ColumnCount = 1,
            RowCount = 4,
            BackColor = BgDark
        };
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 134));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 158));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 190));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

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
            Margin = new Padding(0, 0, 0, 8)
        };
        apiLink.LinkClicked += (_, _) =>
        {
            Process.Start(new ProcessStartInfo("https://aistudio.google.com/apikey") { UseShellExecute = true });
        };
        apiContent.Controls.Add(apiLink);

        var apiRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 32,
            ColumnCount = 3,
            Margin = new Padding(0, 0, 0, 6)
        };
        apiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        apiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 68));
        apiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));

        _apiKeyBox = CreateStyledTextBox(_settings.ApiKey);
        _apiKeyBox.UseSystemPasswordChar = true;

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
            _apiKeyBox.UseSystemPasswordChar = !_apiKeyBox.UseSystemPasswordChar;
            showKeyBtn.Text = _apiKeyBox.UseSystemPasswordChar ? "Show" : "Hide";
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
            Dock = DockStyle.Top,
            Height = 20,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.5F)
        };
        apiContent.Controls.Add(_testStatusLabel);
        apiCard.Controls.Add(apiContent);

        // Card 2: Model, Primary Language & Style
        var modelCard = CreateRoundedCard();
        var modelContent = CreateCardStack();
        modelContent.Controls.Add(CreateSectionLabel("MODEL, PRIMARY LANGUAGE & STYLE"));

        var modelGrid = CreateTwoColumnGrid(165, 3);
        _modelCombo = CreateStyledComboBox();
        _modelCombo.Items.AddRange(
        [
            "gemini-3-flash-preview  (Recommended)",
            "gemini-3.1-flash-lite  (Ultra Fast)",
            "gemini-3.1-pro-preview  (Highest Quality)"
        ]);
        _modelCombo.SelectedIndex = _settings.Model switch
        {
            "gemini-3.1-flash-lite" => 1,
            "gemini-3.1-pro-preview" => 2,
            _ => 0
        };

        _languageCombo = CreateStyledComboBox();
        _languageCombo.DropDownStyle = ComboBoxStyle.DropDown; // Allows choosing preset or typing any language
        _languageCombo.Items.AddRange(AppSettings.SupportedLanguages);
        _languageCombo.Text = _settings.TargetLanguage;

        _defaultStyleCombo = CreateStyledComboBox();
        _defaultStyleCombo.Items.AddRange(
        [
            "Starry Prompt (Confirm & Choose Style / Reader)",
            "Always Casual (Natural Everyday)",
            "Always Professional (Business & Email)"
        ]);
        _defaultStyleCombo.SelectedIndex = _settings.DefaultStyle switch
        {
            TranslationStyle.AskPopup => 0,
            TranslationStyle.Casual => 1,
            TranslationStyle.Professional => 2,
            _ => 0
        };

        modelGrid.Controls.Add(CreateFieldLabel("Gemini Model"), 0, 0);
        modelGrid.Controls.Add(_modelCombo, 1, 0);
        modelGrid.Controls.Add(CreateFieldLabel("Default Target Language"), 0, 1);
        modelGrid.Controls.Add(_languageCombo, 1, 1);
        modelGrid.Controls.Add(CreateFieldLabel("Quick Shortcut Mode"), 0, 2);
        modelGrid.Controls.Add(_defaultStyleCombo, 1, 2);
        modelContent.Controls.Add(modelGrid);
        modelCard.Controls.Add(modelContent);

        // Card 3: Global Hotkeys (4 shortcuts including Smart Reader)
        var hotkeyCard = CreateRoundedCard();
        var hotkeyContent = CreateCardStack();
        hotkeyContent.Controls.Add(CreateSectionLabel("GLOBAL HOTKEYS  (CLICK BOX & PRESS KEYS)"));

        var hotkeyGrid = CreateTwoColumnGrid(195, 4);
        _quickHotkeyBox = CreateHotkeyBox(_settings.QuickHotkey);
        _casualHotkeyBox = CreateHotkeyBox(_settings.CasualHotkey);
        _proHotkeyBox = CreateHotkeyBox(_settings.ProfessionalHotkey);
        _readerHotkeyBox = CreateHotkeyBox(_settings.ReaderHotkey);

        hotkeyGrid.Controls.Add(CreateFieldLabel("Quick Translate"), 0, 0);
        hotkeyGrid.Controls.Add(_quickHotkeyBox, 1, 0);
        hotkeyGrid.Controls.Add(CreateFieldLabel("Direct Casual"), 0, 1);
        hotkeyGrid.Controls.Add(_casualHotkeyBox, 1, 1);
        hotkeyGrid.Controls.Add(CreateFieldLabel("Direct Professional"), 0, 2);
        hotkeyGrid.Controls.Add(_proHotkeyBox, 1, 2);
        hotkeyGrid.Controls.Add(CreateFieldLabel("Smart Reader Window"), 0, 3);
        hotkeyGrid.Controls.Add(_readerHotkeyBox, 1, 3);
        hotkeyContent.Controls.Add(hotkeyGrid);
        hotkeyCard.Controls.Add(hotkeyContent);

        // Card 4: Behavior
        var optionsCard = CreateRoundedCard();
        optionsCard.Margin = new Padding(0);
        var optionsContent = CreateCardStack();
        optionsContent.Controls.Add(CreateSectionLabel("BEHAVIOR"));

        _autoSelectToggle = new ModernToggle("Auto-select all text in field if nothing is highlighted", _settings.AutoSelectAllIfNoneSelected, CardBg);
        _restoreClipboardToggle = new ModernToggle("Restore previous clipboard content after translating", _settings.RestoreClipboard, CardBg);
        _startupToggle = new ModernToggle("Start automatically in background with Windows", _settings.RunAtStartup, CardBg);
        _notifySuccessToggle = new ModernToggle("Show brief confirmation pill after each translation", _settings.ShowSuccessNotification, CardBg);

        optionsContent.Controls.Add(_autoSelectToggle);
        optionsContent.Controls.Add(_restoreClipboardToggle);
        optionsContent.Controls.Add(_startupToggle);
        optionsContent.Controls.Add(_notifySuccessToggle);
        optionsCard.Controls.Add(optionsContent);

        mainLayout.Controls.Add(apiCard, 0, 0);
        mainLayout.Controls.Add(modelCard, 0, 1);
        mainLayout.Controls.Add(hotkeyCard, 0, 2);
        mainLayout.Controls.Add(optionsCard, 0, 3);

        // Footer
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 60,
            BackColor = HeaderBg,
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
            Width = 136,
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
            Width = 92,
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
            Padding = new Padding(15, 11, 15, 10),
            Margin = new Padding(0, 0, 0, 10)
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

    private static TableLayoutPanel CreateTwoColumnGrid(int labelWidth, int rows)
    {
        var grid = new TableLayoutPanel
        {
            Width = 512,
            Height = rows * 34,
            ColumnCount = 2,
            RowCount = rows,
            BackColor = CardBg
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, labelWidth));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < rows; i++)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        }
        return grid;
    }

    private static Label CreateSectionLabel(string text) => new()
    {
        Text = text,
        Font = new Font("Segoe UI", 8F, FontStyle.Bold),
        ForeColor = TextMuted,
        AutoSize = true,
        Margin = new Padding(0, 0, 0, 6)
    };

    private static Label CreateFieldLabel(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        ForeColor = TextPrimary,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private static TextBox CreateStyledTextBox(string initial) => new()
    {
        Text = initial,
        Dock = DockStyle.Fill,
        BackColor = InputBg,
        ForeColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle
    };

    private static ComboBox CreateStyledComboBox() => new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Dock = DockStyle.Fill,
        BackColor = InputBg,
        ForeColor = Color.White,
        FlatStyle = FlatStyle.Flat
    };

    private static TextBox CreateHotkeyBox(string initialValue)
    {
        var box = CreateStyledTextBox(initialValue);
        box.ReadOnly = true;
        box.TextAlign = HorizontalAlignment.Center;

        box.KeyDown += (_, e) =>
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

    private string GetSelectedModelId() => _modelCombo.SelectedIndex switch
    {
        1 => "gemini-3.1-flash-lite",
        2 => "gemini-3.1-pro-preview",
        _ => "gemini-3-flash-preview"
    };

    private async Task RunConnectionTestAsync()
    {
        _testButton.Enabled = false;
        _testButton.Invalidate();
        _testStatusLabel.ForeColor = TextMuted;
        _testStatusLabel.Text = "Testing connection to Google AI...";

        var lang = string.IsNullOrWhiteSpace(_languageCombo.Text) ? "English" : _languageCombo.Text.Trim();
        var (ok, message) = await _translator.TestConnectionAsync(_apiKeyBox.Text, GetSelectedModelId(), lang);

        _testStatusLabel.ForeColor = ok ? Color.FromArgb(52, 211, 153) : Color.FromArgb(248, 113, 113);
        _testStatusLabel.Text = message;
        _testButton.Enabled = true;
        _testButton.Invalidate();
    }

    private void SaveToSettings()
    {
        _settings.ApiKey = _apiKeyBox.Text.Trim();
        _settings.Model = GetSelectedModelId();
        _settings.TargetLanguage = string.IsNullOrWhiteSpace(_languageCombo.Text) ? "English" : _languageCombo.Text.Trim();
        _settings.DefaultStyle = _defaultStyleCombo.SelectedIndex switch
        {
            0 => TranslationStyle.AskPopup,
            1 => TranslationStyle.Casual,
            2 => TranslationStyle.Professional,
            _ => TranslationStyle.AskPopup
        };
        _settings.QuickHotkey = _quickHotkeyBox.Text.Trim();
        _settings.CasualHotkey = _casualHotkeyBox.Text.Trim();
        _settings.ProfessionalHotkey = _proHotkeyBox.Text.Trim();
        _settings.ReaderHotkey = _readerHotkeyBox.Text.Trim();
        _settings.AutoSelectAllIfNoneSelected = _autoSelectToggle.Checked;
        _settings.RestoreClipboard = _restoreClipboardToggle.Checked;
        _settings.RunAtStartup = _startupToggle.Checked;
        _settings.ShowSuccessNotification = _notifySuccessToggle.Checked;
        _settings.Save();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
