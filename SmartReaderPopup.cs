using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace QuickTranslateAI;

internal sealed class SmoothReaderCanvas : Control
{
    private string _text = string.Empty;
    private bool _isRtl;
    private bool _isError;
    private bool _isCompactWord;
    private int _scrollOffset;
    private int _contentHeight;
    private bool _hoverScroll;
    private readonly List<(string Line, float Y, float Height)> _layoutLines = [];
    private Font _activeFont = new("Segoe UI", 10.8F);

    public int IdealContentHeight => _contentHeight;

    public SmoothReaderCanvas()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);

        BackColor = Color.FromArgb(26, 28, 40);
        Padding = new Padding(18, 14, 18, 14);

        MouseWheel += (_, e) =>
        {
            if (_contentHeight <= Height) return;
            var delta = -e.Delta / 2;
            _scrollOffset = Math.Clamp(_scrollOffset + delta, 0, Math.Max(0, _contentHeight - Height));
            Invalidate();
        };

        MouseMove += (_, e) =>
        {
            var nearBar = _contentHeight > Height && e.X >= Width - 16;
            if (nearBar != _hoverScroll)
            {
                _hoverScroll = nearBar;
                Invalidate();
            }
        };

        MouseLeave += (_, _) =>
        {
            if (_hoverScroll)
            {
                _hoverScroll = false;
                Invalidate();
            }
        };

        SizeChanged += (_, _) => RebuildLayout();
    }

    private static Font CreateBestReaderFont(bool isArabic, bool isCompactWord)
    {
        var size = isCompactWord ? 16F : 11.4F;
        var style = isCompactWord ? FontStyle.Bold : FontStyle.Regular;
        string[] candidates = isArabic
            ? ["IBM Plex Sans Arabic", "Cairo", "Dubai", "Segoe UI Variable Text", "Segoe UI"]
            : ["Inter", "Segoe UI Variable Text", "Segoe UI"];

        using var installed = new InstalledFontCollection();
        foreach (var name in candidates)
        {
            if (installed.Families.Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                return new Font(name, size, style);
            }
        }
        return new Font("Segoe UI", size, style);
    }

    public void SetContent(string text, bool isRtl, bool isError, bool isCompactWord)
    {
        _text = text;
        _isRtl = isRtl;
        _isError = isError;
        _isCompactWord = isCompactWord;
        _scrollOffset = 0;

        _activeFont.Dispose();
        _activeFont = CreateBestReaderFont(isRtl || GeminiTranslator.ContainsArabic(text), isCompactWord && !isError);

        RebuildLayout();
        Invalidate();
    }

    public int MeasureIdealHeightForWidth(int targetWidth)
    {
        var oldW = Width;
        if (oldW != targetWidth)
        {
            Width = targetWidth;
        }
        RebuildLayout();
        return _contentHeight;
    }

    private void RebuildLayout()
    {
        _layoutLines.Clear();
        if (string.IsNullOrEmpty(_text) || Width <= 40)
        {
            _contentHeight = 44;
            return;
        }

        var usableWidth = Math.Max(80, Width - Padding.Left - Padding.Right - 10);
        using var g = CreateGraphics();
        var baseLineH = _activeFont.GetHeight(g);
        var stepH = baseLineH * 1.48f;
        float y = Padding.Top;

        var paragraphs = _text.Replace("\r\n", "\n").Split('\n');
        foreach (var para in paragraphs)
        {
            if (string.IsNullOrWhiteSpace(para))
            {
                y += stepH * 0.55f;
                continue;
            }

            var words = para.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var currentLine = string.Empty;

            foreach (var word in words)
            {
                var candidate = string.IsNullOrEmpty(currentLine) ? word : $"{currentLine} {word}";
                var measured = TextRenderer.MeasureText(
                    g,
                    candidate,
                    _activeFont,
                    new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                if (measured.Width > usableWidth && !string.IsNullOrEmpty(currentLine))
                {
                    _layoutLines.Add((currentLine, y, stepH));
                    y += stepH;
                    currentLine = word;
                }
                else
                {
                    currentLine = candidate;
                }
            }

            if (!string.IsNullOrEmpty(currentLine))
            {
                _layoutLines.Add((currentLine, y, stepH));
                y += stepH;
            }

            y += 8f; // Clean paragraph gap
        }

        _contentHeight = (int)Math.Ceiling(y - 8f + Padding.Bottom);
        _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, _contentHeight - Height));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var fg = _isError ? Color.FromArgb(248, 113, 113) : Color.FromArgb(241, 243, 250);
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;
        if (_isCompactWord && !_isError && _layoutLines.Count <= 2)
        {
            flags |= TextFormatFlags.HorizontalCenter;
        }
        else if (_isRtl)
        {
            flags |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
        }
        else
        {
            flags |= TextFormatFlags.Left;
        }

        // Vertically center single-word results if container is slightly taller
        var extraY = (_isCompactWord && _contentHeight < Height) ? (Height - _contentHeight) / 2f : 0f;

        foreach (var (line, y, h) in _layoutLines)
        {
            var drawY = y - _scrollOffset + extraY;
            if (drawY + h < 0 || drawY > Height) continue;

            var rect = new Rectangle(Padding.Left, (int)drawY, Width - Padding.Left - Padding.Right - 8, (int)Math.Ceiling(h));
            TextRenderer.DrawText(g, line, _activeFont, rect, fg, flags);
        }

        // Sleek 5px dark rounded pill scrollbar (only when content overflows)
        if (_contentHeight > Height)
        {
            var trackH = Height - 16f;
            var thumbH = Math.Max(28f, trackH * ((float)Height / _contentHeight));
            var maxScroll = _contentHeight - Height;
            var scrollRatio = maxScroll > 0 ? (float)_scrollOffset / maxScroll : 0f;
            var thumbY = 8f + scrollRatio * (trackH - thumbH);
            var barW = _hoverScroll ? 6f : 4.5f;
            var barX = Width - barW - 6f;

            using var barPath = VectorIcons.CreateRoundedRect(new RectangleF(barX, thumbY, barW, thumbH), barW / 2f);
            using var barBrush = new SolidBrush(_hoverScroll ? Color.FromArgb(140, 155, 220) : Color.FromArgb(72, 78, 108));
            g.FillPath(barBrush, barPath);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _activeFont.Dispose();
        base.Dispose(disposing);
    }
}

public sealed class SmartReaderPopup : Form
{
    private static readonly Color BgDark = Color.FromArgb(20, 21, 30);
    private static readonly Color HeaderBg = Color.FromArgb(24, 26, 38);
    private static readonly Color BodyBg = Color.FromArgb(26, 28, 40);
    private static readonly Color BorderColor = Color.FromArgb(54, 59, 84);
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
    private readonly SmoothReaderCanvas _canvas;
    private readonly Label _statusLabel;
    private readonly SmoothButton _toneButton;
    private readonly SmoothButton _langButton;
    private readonly SmoothButton _copyButton;

    private TranslationStyle _currentStyle;
    private string _currentLanguage;
    private string _lastTranslatedText = string.Empty;
    private float _starPhase;
    private bool _isLoading = true;
    private bool _closing;
    private Point _dragStart;
    private bool _dragging;
    private readonly Point _anchorCursor;
    private readonly Rectangle _initialBounds;
    private int _targetWidth;
    private int _targetHeight;

    public SmartReaderPopup(
        Point cursorPos,
        string sourceText,
        TranslationStyle initialStyle,
        string initialLanguage,
        GeminiTranslator translator,
        string apiKey,
        string model)
    {
        _anchorCursor = cursorPos;
        _sourceText = sourceText;
        _currentStyle = initialStyle == TranslationStyle.AskPopup ? TranslationStyle.Casual : initialStyle;
        _currentLanguage = initialLanguage;
        _translator = translator;
        _apiKey = apiKey;
        _model = model;

        var (w, h) = sourceText.Length switch
        {
            <= 35 => (340, 198),
            <= 240 => (480, 260),
            <= 600 => (560, 360),
            _ => (660, 480)
        };
        _targetWidth = w;
        _targetHeight = h;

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
        _initialBounds = new Rectangle(x, y, w, h);

        // Header
        _headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = HeaderBg,
            Padding = new Padding(44, 0, 10, 0),
            Cursor = Cursors.SizeAll
        };
        _headerPanel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            VectorIcons.DrawTwinklingStarCluster(e.Graphics, 14, 13, _starPhase, AuroraCyan, AuroraCoral);
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawLine(pen, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
        };
        _headerPanel.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { _dragging = true; _dragStart = e.Location; } };
        _headerPanel.MouseMove += (_, e) => { if (_dragging) Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y); };
        _headerPanel.MouseUp += (_, _) => _dragging = false;

        var closeBtn = new SmoothButton("×")
        {
            Dock = DockStyle.Right,
            Width = 32,
            Height = 28,
            NormalColor = HeaderBg,
            HoverColor = Color.FromArgb(52, 56, 74),
            TextColor = TextMuted,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold),
            Margin = new Padding(0, 7, 0, 7)
        };
        closeBtn.Click += (_, _) => BeginClose();

        _statusLabel = new Label
        {
            Text = $"Translating to {_currentLanguage}...",
            Dock = DockStyle.Fill,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            UseMnemonic = false,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _statusLabel.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { _dragging = true; _dragStart = e.Location; } };
        _statusLabel.MouseMove += (_, e) => { if (_dragging) Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y); };
        _statusLabel.MouseUp += (_, _) => _dragging = false;

        _headerPanel.Controls.Add(_statusLabel);
        _headerPanel.Controls.Add(closeBtn);

        // Sleek custom-painted reading canvas (zero ugly white scrollbar!)
        _canvas = new SmoothReaderCanvas
        {
            Dock = DockStyle.Fill,
            BackColor = BodyBg
        };
        _canvas.SetContent("Translating...", isRtl: false, isError: false, isCompactWord: sourceText.Length <= 35);

        // Footer
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            BackColor = HeaderBg,
            Padding = new Padding(12, 8, 12, 8)
        };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };

        _toneButton = new SmoothButton(GetToneLabel())
        {
            Dock = DockStyle.Left,
            Width = 88,
            NormalColor = Color.FromArgb(37, 40, 56),
            HoverColor = Color.FromArgb(52, 57, 78),
            TextColor = TextPrimary,
            Font = new Font("Segoe UI", 8.6F, FontStyle.Bold)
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
            Width = 114,
            NormalColor = Color.FromArgb(34, 37, 54),
            HoverColor = Color.FromArgb(50, 55, 82),
            TextColor = Color.FromArgb(205, 224, 255),
            Font = new Font("Segoe UI", 8.6F, FontStyle.Bold)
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
            Width = 82,
            NormalColor = AuroraIndigo,
            HoverColor = Color.FromArgb(124, 127, 252),
            TextColor = Color.White,
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold)
        };
        _copyButton.Click += async (_, _) => await CopyResultAsync();

        var spacer = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = HeaderBg };

        footer.Controls.Add(_copyButton);
        footer.Controls.Add(_langButton);
        footer.Controls.Add(spacer);
        footer.Controls.Add(_toneButton);

        Controls.Add(_canvas);
        Controls.Add(footer);
        Controls.Add(_headerPanel);

        _animTimer = new System.Windows.Forms.Timer { Interval = 8 }; // 120fps
        _animTimer.Tick += (_, _) =>
        {
            _starPhase += 0.06f;
            if (!_closing && Opacity < 0.98)
            {
                Opacity = Math.Min(0.98, Opacity + 0.09);
            }
            else if (_closing)
            {
                Opacity = Math.Max(0, Opacity - 0.11);
                if (Opacity <= 0.02)
                {
                    _animTimer.Stop();
                    Close();
                    return;
                }
            }

            // Smooth 120fps adaptive resize to fit exact translation size
            if (Width != _targetWidth || Height != _targetHeight)
            {
                var nw = Width + (int)Math.Round((_targetWidth - Width) * 0.22);
                var nh = Height + (int)Math.Round((_targetHeight - Height) * 0.22);
                if (Math.Abs(_targetWidth - nw) <= 2) nw = _targetWidth;
                if (Math.Abs(_targetHeight - nh) <= 2) nh = _targetHeight;
                Size = new Size(nw, nh);
            }

            if (_isLoading)
            {
                _headerPanel.Invalidate(new Rectangle(10, 10, 32, 30));
            }
        };

        KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                BeginClose();
            }
            else if (e.Control && e.KeyCode == Keys.C)
            {
                await CopyResultAsync();
            }
        };

        Shown += async (_, _) =>
        {
            var translateTask = TranslateNowAsync();
            var orb = new MorphOrbForm(_initialBounds, () =>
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

    private string GetToneLabel() => _currentStyle == TranslationStyle.Professional ? "Pro" : "Casual";

    private async Task CopyResultAsync()
    {
        if (string.IsNullOrWhiteSpace(_lastTranslatedText)) return;
        try
        {
            Clipboard.SetDataObject(_lastTranslatedText, copy: true, retryTimes: 5, retryDelay: 20);
            _copyButton.Text = "✓ Copied";
            _copyButton.NormalColor = Color.FromArgb(16, 185, 129);
            _copyButton.Invalidate();
            await Task.Delay(1100);
            if (!IsDisposed)
            {
                _copyButton.Text = "Copy";
                _copyButton.NormalColor = AuroraIndigo;
                _copyButton.Invalidate();
            }
        }
        catch { }
    }

    private async Task TranslateNowAsync()
    {
        _isLoading = true;
        _statusLabel.Text = $"Translating to {_currentLanguage}...";
        _canvas.SetContent("Translating...", isRtl: false, isError: false, isCompactWord: _sourceText.Length <= 35);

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
            _lastTranslatedText = translated;
            _statusLabel.Text = $"{_currentLanguage}  •  {GetToneLabel()}";

            var isRtl = _currentLanguage.Equals("Arabic", StringComparison.OrdinalIgnoreCase) || GeminiTranslator.ContainsArabic(translated);
            var isCompact = _sourceText.Length <= 35 && translated.Length <= 45 && !translated.Contains('\n');
            _canvas.SetContent(translated, isRtl: isRtl, isError: false, isCompactWord: isCompact);

            // Dynamically adapt window size to exact text length
            var idealW = translated.Length switch
            {
                <= 35 => 330,
                <= 220 => 460,
                <= 600 => 560,
                _ => 660
            };
            var contentH = _canvas.MeasureIdealHeightForWidth(idealW);
            var totalH = Math.Clamp(contentH + 92, 175, 580);

            var screen = Screen.FromPoint(_anchorCursor).WorkingArea;
            _targetWidth = Math.Min(idealW, screen.Width - 28);
            _targetHeight = Math.Min(totalH, screen.Height - 28);
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            _isLoading = false;
            _statusLabel.Text = "Translation error";
            _canvas.SetContent(ex.Message, isRtl: false, isError: true, isCompactWord: false);
            _targetWidth = 440;
            _targetHeight = 220;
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
