using System.Drawing.Drawing2D;

namespace QuickTranslateAI;

public sealed class SmartReaderPopup : Form
{
    private static readonly Color BgDark = Color.FromArgb(20, 21, 30);
    private static readonly Color HeaderBg = Color.FromArgb(25, 27, 39);
    private static readonly Color BodyBg = Color.FromArgb(28, 30, 43);
    private static readonly Color BorderColor = Color.FromArgb(56, 61, 86);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 250);
    private static readonly Color TextMuted = Color.FromArgb(156, 163, 184);
    private static readonly Color AuroraIndigo = Color.FromArgb(99, 102, 241);
    private static readonly Color AuroraCoral = Color.FromArgb(244, 114, 182);
    private static readonly Color AuroraCyan = Color.FromArgb(56, 189, 248);

    private readonly GeminiTranslator _translator;
    private readonly string _sourceText;
    private readonly string _apiKey;
    private readonly string _model;

    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly Panel _headerPanel;
    private readonly TextBox _resultBox;
    private readonly Label _statusLabel;
    private readonly SmoothButton _toneButton;
    private readonly SmoothButton _langButton;
    private readonly SmoothButton _copyButton;

    private TranslationStyle _currentStyle;
    private string _currentLanguage;
    private float _starPhase;
    private bool _isLoading = true;
    private bool _closing;
    private Point _dragStart;
    private bool _dragging;
    private readonly Rectangle _targetBounds;

    public SmartReaderPopup(
        Point cursorPos,
        string sourceText,
        TranslationStyle initialStyle,
        string initialLanguage,
        GeminiTranslator translator,
        string apiKey,
        string model)
    {
        _sourceText = sourceText;
        _currentStyle = initialStyle == TranslationStyle.AskPopup ? TranslationStyle.Casual : initialStyle;
        _currentLanguage = initialLanguage;
        _translator = translator;
        _apiKey = apiKey;
        _model = model;

        // Smart adaptive sizing based on content length
        var (w, h) = sourceText.Length switch
        {
            <= 45 => (430, 220),
            <= 380 => (530, 325),
            _ => (650, 500)
        };

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        BackColor = BgDark;
        ForeColor = TextPrimary;
        Size = new Size(w, h);
        Opacity = 0;

        try
        {
            if (Environment.ProcessPath is { } exe)
            {
                Icon = Icon.ExtractAssociatedIcon(exe);
            }
        }
        catch { }

        var screen = Screen.FromPoint(cursorPos).WorkingArea;
        var x = Math.Clamp(cursorPos.X - w / 2, screen.Left + 14, screen.Right - w - 14);
        var y = Math.Clamp(cursorPos.Y + 14, screen.Top + 14, screen.Bottom - h - 14);
        Location = new Point(x, y);
        _targetBounds = new Rectangle(x, y, w, h);

        // Header
        _headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = HeaderBg,
            Padding = new Padding(44, 0, 12, 0),
            Cursor = Cursors.SizeAll
        };
        _headerPanel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            VectorIcons.DrawTwinklingStarCluster(e.Graphics, 14, 15, _starPhase, AuroraCyan, AuroraCoral);
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawLine(pen, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
        };
        _headerPanel.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { _dragging = true; _dragStart = e.Location; } };
        _headerPanel.MouseMove += (_, e) => { if (_dragging) Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y); };
        _headerPanel.MouseUp += (_, _) => _dragging = false;

        var closeBtn = new SmoothButton("×")
        {
            Dock = DockStyle.Right,
            Width = 34,
            Height = 30,
            NormalColor = HeaderBg,
            HoverColor = Color.FromArgb(52, 56, 74),
            TextColor = TextMuted,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold),
            Margin = new Padding(0, 8, 0, 8)
        };
        closeBtn.Click += (_, _) => BeginClose();

        _statusLabel = new Label
        {
            Text = $"Translating to {_currentLanguage}...",
            Dock = DockStyle.Fill,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.8F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        _statusLabel.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { _dragging = true; _dragStart = e.Location; } };
        _statusLabel.MouseMove += (_, e) => { if (_dragging) Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y); };
        _statusLabel.MouseUp += (_, _) => _dragging = false;

        _headerPanel.Controls.Add(_statusLabel);
        _headerPanel.Controls.Add(closeBtn);

        // Source summary strip
        var singleLineSource = string.Join(" ", sourceText.Replace("\r", " ").Replace("\n", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var sourcePreview = singleLineSource.Length > 72 ? singleLineSource[..72] + "..." : singleLineSource;
        var sourceStrip = new Label
        {
            Dock = DockStyle.Top,
            Height = 28,
            BackColor = Color.FromArgb(24, 26, 36),
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.4F),
            Padding = new Padding(16, 0, 16, 0),
            Text = $"Source ({sourceText.Length:N0} chars): \"{sourcePreview}\"",
            TextAlign = ContentAlignment.MiddleLeft
        };

        // Main scrollable translation body
        var bodyWrap = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BodyBg,
            Padding = new Padding(16, 12, 16, 12)
        };

        _resultBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            ScrollBars = sourceText.Length > 380 ? ScrollBars.Vertical : ScrollBars.None,
            BackColor = BodyBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", sourceText.Length <= 45 ? 11.5F : 10.5F),
            Dock = DockStyle.Fill,
            Text = "✦  Generating natural translation..."
        };
        bodyWrap.Controls.Add(_resultBox);

        // Footer controls
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            BackColor = HeaderBg,
            Padding = new Padding(14, 9, 14, 9)
        };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };

        _toneButton = new SmoothButton(GetToneLabel())
        {
            Dock = DockStyle.Left,
            Width = 112,
            NormalColor = Color.FromArgb(37, 40, 56),
            HoverColor = Color.FromArgb(52, 57, 78),
            TextColor = TextPrimary,
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold)
        };
        _toneButton.Click += async (_, _) =>
        {
            _currentStyle = _currentStyle == TranslationStyle.Casual ? TranslationStyle.Professional : TranslationStyle.Casual;
            _toneButton.Text = GetToneLabel();
            _toneButton.Invalidate();
            await TranslateNowAsync();
        };

        _langButton = new SmoothButton($"→ {_currentLanguage} ⌄")
        {
            Dock = DockStyle.Left,
            Width = 140,
            NormalColor = Color.FromArgb(34, 37, 54),
            HoverColor = Color.FromArgb(50, 55, 82),
            TextColor = Color.FromArgb(205, 224, 255),
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            Margin = new Padding(8, 0, 0, 0)
        };
        _langButton.Click += async (_, _) =>
        {
            var idx = Array.FindIndex(AppSettings.SupportedLanguages, l => l.Equals(_currentLanguage, StringComparison.OrdinalIgnoreCase));
            idx = (idx + 1) % AppSettings.SupportedLanguages.Length;
            _currentLanguage = AppSettings.SupportedLanguages[idx];
            _langButton.Text = $"→ {_currentLanguage} ⌄";
            _langButton.Invalidate();
            await TranslateNowAsync();
        };

        _copyButton = new SmoothButton("Copy")
        {
            Dock = DockStyle.Right,
            Width = 96,
            NormalColor = AuroraIndigo,
            HoverColor = Color.FromArgb(124, 127, 252),
            TextColor = Color.White,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        _copyButton.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_resultBox.Text)) return;
            try
            {
                Clipboard.SetDataObject(_resultBox.Text, copy: true, retryTimes: 5, retryDelay: 20);
                _copyButton.Text = "✓ Copied";
                _copyButton.NormalColor = Color.FromArgb(16, 185, 129);
                _copyButton.Invalidate();
                await Task.Delay(1200);
                if (!IsDisposed)
                {
                    _copyButton.Text = "Copy";
                    _copyButton.NormalColor = AuroraIndigo;
                    _copyButton.Invalidate();
                }
            }
            catch { }
        };

        var spacer = new Panel { Dock = DockStyle.Left, Width = 8, BackColor = HeaderBg };

        footer.Controls.Add(_copyButton);
        footer.Controls.Add(_langButton);
        footer.Controls.Add(spacer);
        footer.Controls.Add(_toneButton);

        Controls.Add(bodyWrap);
        Controls.Add(sourceStrip);
        Controls.Add(footer);
        Controls.Add(_headerPanel);

        _animTimer = new System.Windows.Forms.Timer { Interval = 8 }; // 120fps
        _animTimer.Tick += (_, _) =>
        {
            _starPhase += 0.06f;
            if (!_closing && Opacity < 0.98)
            {
                Opacity = Math.Min(0.98, Opacity + 0.08);
            }
            else if (_closing)
            {
                Opacity = Math.Max(0, Opacity - 0.10);
                if (Opacity <= 0.02)
                {
                    _animTimer.Stop();
                    Close();
                    return;
                }
            }
            if (_isLoading)
            {
                _headerPanel.Invalidate(new Rectangle(10, 10, 32, 30));
            }
        };

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                BeginClose();
            }
        };

        Shown += async (_, _) =>
        {
            var translateTask = TranslateNowAsync();
            var orb = new MorphOrbForm(_targetBounds, () =>
            {
                if (!IsDisposed)
                {
                    Opacity = 0.98;
                    _animTimer.Start();
                }
            });
            orb.StartMorph();
            await translateTask;
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.EnableDarkTitleBar(Handle);
        NativeMethods.EnableRoundedCorners(Handle);
    }

    private string GetToneLabel() => _currentStyle == TranslationStyle.Professional ? "Professional" : "Casual";

    private async Task TranslateNowAsync()
    {
        _isLoading = true;
        _statusLabel.Text = $"Translating to {_currentLanguage}...";
        _resultBox.ForeColor = TextMuted;
        _resultBox.Text = "✦  Generating natural translation...";

        try
        {
            var translated = await _translator.TranslateAsync(
                _sourceText,
                _currentStyle,
                _currentLanguage,
                _apiKey,
                _model,
                forReader: true);

            if (IsDisposed) return;
            _isLoading = false;
            _statusLabel.Text = $"Translated to {_currentLanguage}  •  {GetToneLabel()}";
            _resultBox.ForeColor = TextPrimary;
            _resultBox.Text = translated;
            _resultBox.RightToLeft = _currentLanguage.Equals("Arabic", StringComparison.OrdinalIgnoreCase)
                ? RightToLeft.Yes
                : RightToLeft.No;
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            _isLoading = false;
            _statusLabel.Text = "Translation error";
            _resultBox.ForeColor = Color.FromArgb(248, 113, 113);
            _resultBox.Text = ex.Message;
        }
    }

    private void BeginClose()
    {
        if (_closing) return;
        _closing = true;
        if (!_animTimer.Enabled)
        {
            _animTimer.Start();
        }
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
