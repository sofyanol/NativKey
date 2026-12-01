using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace QuickTranslateAI;

public sealed class SettingsForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(22, 23, 27);
    private static readonly Color HeaderBg = Color.FromArgb(26, 27, 32);
    private static readonly Color CardBg = Color.FromArgb(31, 33, 39);
    private static readonly Color CardBorder = Color.FromArgb(48, 51, 60);
    private static readonly Color InputBg = Color.FromArgb(40, 42, 50);
    private static readonly Color CoralAccent = Color.FromArgb(224, 122, 95);
    private static readonly Color CoralHover = Color.FromArgb(236, 138, 111);
    private static readonly Color TextPrimary = Color.FromArgb(241, 243, 247);
    private static readonly Color TextMuted = Color.FromArgb(156, 163, 175);

    private readonly AppSettings _settings;
    private readonly GeminiTranslator _translator = new();

    private readonly TextBox _apiKeyBox;
    private readonly ComboBox _modelCombo;
    private readonly ComboBox _defaultStyleCombo;
    private readonly TextBox _quickHotkeyBox;
    private readonly TextBox _casualHotkeyBox;
    private readonly TextBox _proHotkeyBox;
    private readonly CheckBox _autoSelectCheck;
    private readonly CheckBox _restoreClipboardCheck;
    private readonly CheckBox _startupCheck;
    private readonly CheckBox _notifySuccessCheck;
    private readonly Label _testStatusLabel;
    private readonly Button _testButton;

    public SettingsForm(AppSettings settings)
    {
        _settings = settings;

        Text = "QuickTranslate AI — Settings";
        ClientSize = new Size(560, 672);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Font = new Font("Segoe UI", 9.5F);
        BackColor = BgDark;
        ForeColor = TextPrimary;

        // Header
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 64,
            BackColor = HeaderBg,
            Padding = new Padding(22, 12, 22, 10)
        };
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(CardBorder, 1);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        var titleLbl = new Label
        {
            Text = "✦  QuickTranslate AI",
            Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
            ForeColor = TextPrimary,
            Dock = DockStyle.Top,
            Height = 25
        };
        var subTitleLbl = new Label
        {
            Text = "Instant background AI translation anywhere on Windows",
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = TextMuted,
            Dock = DockStyle.Fill
        };
        header.Controls.Add(subTitleLbl);
        header.Controls.Add(titleLbl);

        // Main layout container (zero scrollbars)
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
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 122));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 156));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Card 1: Google AI Key
        var apiCard = CreateCard();
        var apiContent = CreateCardStack();
        apiContent.Controls.Add(CreateSectionLabel("GOOGLE AI ACCOUNT"));

        var apiLink = new LinkLabel
        {
            Text = "Get a free API key with your personal Google account →",
            LinkColor = Color.FromArgb(147, 165, 255),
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
        apiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64));
        apiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 124));

        _apiKeyBox = CreateStyledTextBox(_settings.ApiKey);
        _apiKeyBox.UseSystemPasswordChar = true;

        var showKeyBtn = CreateSecondaryButton("Show");
        showKeyBtn.Margin = new Padding(6, 0, 6, 0);
        showKeyBtn.Click += (_, _) =>
        {
            _apiKeyBox.UseSystemPasswordChar = !_apiKeyBox.UseSystemPasswordChar;
            showKeyBtn.Text = _apiKeyBox.UseSystemPasswordChar ? "Show" : "Hide";
        };

        _testButton = CreateSecondaryButton("Test Connection");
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

        // Card 2: Model & Style
        var modelCard = CreateCard();
        var modelContent = CreateCardStack();
        modelContent.Controls.Add(CreateSectionLabel("MODEL & TRANSLATION STYLE"));

        var modelGrid = CreateTwoColumnGrid(155, 2);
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

        _defaultStyleCombo = CreateStyledComboBox();
        _defaultStyleCombo.Items.AddRange(
        [
            "AI Command Bar (Choose Casual or Pro)",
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
        modelGrid.Controls.Add(CreateFieldLabel("Quick Shortcut Mode"), 0, 1);
        modelGrid.Controls.Add(_defaultStyleCombo, 1, 1);
        modelContent.Controls.Add(modelGrid);
        modelCard.Controls.Add(modelContent);

        // Card 3: Global Hotkeys
        var hotkeyCard = CreateCard();
        var hotkeyContent = CreateCardStack();
        hotkeyContent.Controls.Add(CreateSectionLabel("GLOBAL HOTKEYS  (CLICK BOX & PRESS KEYS)"));

        var hotkeyGrid = CreateTwoColumnGrid(190, 3);
        _quickHotkeyBox = CreateHotkeyBox(_settings.QuickHotkey);
        _casualHotkeyBox = CreateHotkeyBox(_settings.CasualHotkey);
        _proHotkeyBox = CreateHotkeyBox(_settings.ProfessionalHotkey);

        hotkeyGrid.Controls.Add(CreateFieldLabel("Quick Translate"), 0, 0);
        hotkeyGrid.Controls.Add(_quickHotkeyBox, 1, 0);
        hotkeyGrid.Controls.Add(CreateFieldLabel("Direct Casual"), 0, 1);
        hotkeyGrid.Controls.Add(_casualHotkeyBox, 1, 1);
        hotkeyGrid.Controls.Add(CreateFieldLabel("Direct Professional"), 0, 2);
        hotkeyGrid.Controls.Add(_proHotkeyBox, 1, 2);
        hotkeyContent.Controls.Add(hotkeyGrid);
        hotkeyCard.Controls.Add(hotkeyContent);

        // Card 4: Behavior
        var optionsCard = CreateCard();
        optionsCard.Margin = new Padding(0);
        var optionsContent = CreateCardStack();
        optionsContent.Controls.Add(CreateSectionLabel("BEHAVIOR"));

        _autoSelectCheck = CreateCheckBox("Auto-select all text in field if nothing is highlighted", _settings.AutoSelectAllIfNoneSelected);
        _restoreClipboardCheck = CreateCheckBox("Restore previous clipboard content after translating", _settings.RestoreClipboard);
        _startupCheck = CreateCheckBox("Start automatically in background with Windows", _settings.RunAtStartup);
        _notifySuccessCheck = CreateCheckBox("Show brief confirmation pill after each translation", _settings.ShowSuccessNotification);

        optionsContent.Controls.Add(_autoSelectCheck);
        optionsContent.Controls.Add(_restoreClipboardCheck);
        optionsContent.Controls.Add(_startupCheck);
        optionsContent.Controls.Add(_notifySuccessCheck);
        optionsCard.Controls.Add(optionsContent);

        mainLayout.Controls.Add(apiCard, 0, 0);
        mainLayout.Controls.Add(modelCard, 0, 1);
        mainLayout.Controls.Add(hotkeyCard, 0, 2);
        mainLayout.Controls.Add(optionsCard, 0, 3);

        // Footer
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            BackColor = HeaderBg,
            Padding = new Padding(20, 11, 20, 11)
        };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(CardBorder, 1);
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };

        var saveBtn = new Button
        {
            Text = "Save Settings",
            Width = 128,
            Height = 36,
            Dock = DockStyle.Right,
            BackColor = CoralAccent,
            ForeColor = Color.FromArgb(20, 20, 24),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        saveBtn.FlatAppearance.BorderSize = 0;
        saveBtn.FlatAppearance.MouseOverBackColor = CoralHover;
        saveBtn.Click += (_, _) =>
        {
            SaveToSettings();
            DialogResult = DialogResult.OK;
            Close();
        };

        var cancelBtn = new Button
        {
            Text = "Cancel",
            Width = 90,
            Height = 36,
            Dock = DockStyle.Left,
            BackColor = InputBg,
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        cancelBtn.FlatAppearance.BorderSize = 0;
        cancelBtn.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        footer.Controls.Add(saveBtn);
        footer.Controls.Add(cancelBtn);

        Controls.Add(mainLayout);
        Controls.Add(footer);
        Controls.Add(header);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.EnableDarkTitleBar(Handle);
        NativeMethods.EnableRoundedCorners(Handle);
    }

    private static Panel CreateCard()
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = CardBg,
            Padding = new Padding(14, 11, 14, 10),
            Margin = new Padding(0, 0, 0, 10)
        };
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(CardBorder, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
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
            Width = 490,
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

    private static Button CreateSecondaryButton(string text)
    {
        var btn = new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            BackColor = InputBg,
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    private static CheckBox CreateCheckBox(string text, bool checkedState) => new()
    {
        Text = text,
        Checked = checkedState,
        ForeColor = TextPrimary,
        AutoSize = true,
        Margin = new Padding(0, 1, 0, 3)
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
        _testStatusLabel.ForeColor = TextMuted;
        _testStatusLabel.Text = "Testing connection to Google AI...";

        var (ok, message) = await _translator.TestConnectionAsync(_apiKeyBox.Text, GetSelectedModelId());

        _testStatusLabel.ForeColor = ok ? Color.FromArgb(52, 211, 153) : Color.FromArgb(248, 113, 113);
        _testStatusLabel.Text = message;
        _testButton.Enabled = true;
    }

    private void SaveToSettings()
    {
        _settings.ApiKey = _apiKeyBox.Text.Trim();
        _settings.Model = GetSelectedModelId();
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
        _settings.AutoSelectAllIfNoneSelected = _autoSelectCheck.Checked;
        _settings.RestoreClipboard = _restoreClipboardCheck.Checked;
        _settings.RunAtStartup = _startupCheck.Checked;
        _settings.ShowSuccessNotification = _notifySuccessCheck.Checked;
        _settings.Save();
    }
}
