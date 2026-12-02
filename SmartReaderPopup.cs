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
    private bool _scrollDragging;
    private float _scrollDragOffsetY;
    private bool _rightDragging;
    private Point _rightDragStartScreen;
    private Point _rightDragStartForm;
    private readonly List<(string Line, float Y, float Height)> _layoutLines = [];
    private Font _activeFont = new("IBM Plex Sans Arabic", 13F);

    public int IdealContentHeight => _contentHeight;

    public SmoothReaderCanvas()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);

        BackColor = Color.FromArgb(22, 24, 34);
        Padding = new Padding(24, 20, 24, 20);

        MouseWheel += (_, e) =>
        {
            if (_contentHeight <= Height) return;
            var delta = -e.Delta / 2;
            _scrollOffset = Math.Clamp(_scrollOffset + delta, 0, Math.Max(0, _contentHeight - Height));
            Invalidate();
        };

        MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && TryGetScrollbarMetrics(out var metrics) && e.X >= Width - 22)
            {
                _scrollDragging = true;
                Capture = true;
                if (e.Y >= metrics.ThumbY && e.Y <= metrics.ThumbY + metrics.ThumbH)
                {
                    _scrollDragOffsetY = e.Y - metrics.ThumbY;
                }
                else
                {
                    _scrollDragOffsetY = metrics.ThumbH / 2f;
                    ScrollToThumbY(e.Y - _scrollDragOffsetY, metrics);
                }
                Invalidate();
                return;
            }

            if (e.Button == MouseButtons.Right && FindForm() is { } form)
            {
                _rightDragging = true;
                _rightDragStartScreen = Cursor.Position;
                _rightDragStartForm = form.Location;
                Cursor = Cursors.SizeAll;
            }
        };

        MouseMove += (_, e) =>
        {
            if (_rightDragging && FindForm() is { } form)
            {
                var cur = Cursor.Position;
                form.Location = new Point(
                    _rightDragStartForm.X + (cur.X - _rightDragStartScreen.X),
                    _rightDragStartForm.Y + (cur.Y - _rightDragStartScreen.Y));
                return;
            }

            if (_scrollDragging && TryGetScrollbarMetrics(out var metrics))
            {
                ScrollToThumbY(e.Y - _scrollDragOffsetY, metrics);
                Invalidate();
                return;
            }

            var nearBar = _contentHeight > Height && e.X >= Width - 22;
            if (nearBar != _hoverScroll)
            {
                _hoverScroll = nearBar;
                Cursor = nearBar ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        };

        MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && _scrollDragging)
            {
                _scrollDragging = false;
                Capture = false;
                var nearBar = _contentHeight > Height && e.X >= Width - 22;
                _hoverScroll = nearBar;
                Cursor = nearBar ? Cursors.Hand : Cursors.Default;
                Invalidate();
                return;
            }

            if (e.Button == MouseButtons.Right && _rightDragging)
            {
                _rightDragging = false;
                Cursor = Cursors.Default;
            }
        };

        MouseLeave += (_, _) =>
        {
            if (!_rightDragging && !_scrollDragging && _hoverScroll)
            {
                _hoverScroll = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        };

        SizeChanged += (_, _) => RebuildLayout();
    }

    private static Font CreateBestReaderFont(bool isArabic, float fontSize, bool bold)
    {
        var style = bold ? FontStyle.Bold : FontStyle.Regular;
        string[] candidates = isArabic
            ? ["IBM Plex Sans Arabic", "Cairo", "Dubai", "Segoe UI Variable Text", "Segoe UI"]
            : ["IBM Plex Sans", "Inter", "Segoe UI Variable Text", "Segoe UI"];

        using var installed = new InstalledFontCollection();
        foreach (var name in candidates)
        {
            if (installed.Families.Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                return new Font(name, fontSize, style);
            }
        }
        return new Font("Segoe UI", fontSize, style);
    }

    public void SetContent(string text, bool isRtl, bool isError, bool isCompactWord, float fontSize = 13F)
    {
        _text = text;
        _isRtl = isRtl;
        _isError = isError;
        _isCompactWord = isCompactWord;
        _scrollOffset = 0;

        _activeFont.Dispose();
        _activeFont = CreateBestReaderFont(
            isRtl || GeminiTranslator.ContainsArabic(text),
            isCompactWord && !isError ? 17.5F : fontSize,
            isCompactWord && !isError);

        RebuildLayout();
        Invalidate();
    }

    public int MeasureIdealHeightForWidth(int targetWidth)
    {
        if (Width != targetWidth)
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
            _contentHeight = 48;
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

            y += 8f;
        }

        _contentHeight = (int)Math.Ceiling(y - 8f + Padding.Bottom);
        _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, _contentHeight - Height));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        // Subtle 1px dark border around pure card
        using (var borderPen = new Pen(Color.FromArgb(52, 57, 82), 1f))
        {
            g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
        }

        var fg = _isError ? Color.FromArgb(248, 113, 113) : Color.FromArgb(242, 244, 250);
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

        var extraY = (_isCompactWord && _contentHeight < Height) ? (Height - _contentHeight) / 2f : 0f;

        foreach (var (line, y, h) in _layoutLines)
        {
            var drawY = y - _scrollOffset + extraY;
            if (drawY + h < 0 || drawY > Height) continue;

            var rect = new Rectangle(Padding.Left, (int)drawY, Width - Padding.Left - Padding.Right - 8, (int)Math.Ceiling(h));
            TextRenderer.DrawText(g, line, _activeFont, rect, fg, flags);
        }

        // Sleek rounded pill scrollbar when overflowing
        if (TryGetScrollbarMetrics(out var metrics))
        {
            var active = _hoverScroll || _scrollDragging;
            var barW = active ? 6.5f : 4.5f;
            var barX = Width - barW - 6f;

            using var barPath = VectorIcons.CreateRoundedRect(new RectangleF(barX, metrics.ThumbY, barW, metrics.ThumbH), barW / 2f);
            using var barBrush = new SolidBrush(active ? Color.FromArgb(140, 155, 220) : Color.FromArgb(72, 78, 108));
            g.FillPath(barBrush, barPath);
        }
    }

    private readonly record struct ScrollbarMetrics(float TrackTop, float TrackH, float ThumbY, float ThumbH, int MaxScroll);

    private bool TryGetScrollbarMetrics(out ScrollbarMetrics metrics)
    {
        if (_contentHeight <= Height)
        {
            metrics = default;
            return false;
        }

        const float trackTop = 8f;
        var trackH = Math.Max(28f, Height - 16f);
        var thumbH = Math.Max(28f, trackH * ((float)Height / _contentHeight));
        var maxScroll = _contentHeight - Height;
        var scrollRatio = maxScroll > 0 ? (float)_scrollOffset / maxScroll : 0f;
        var thumbY = trackTop + scrollRatio * (trackH - thumbH);
        metrics = new ScrollbarMetrics(trackTop, trackH, thumbY, thumbH, maxScroll);
        return true;
    }

    private void ScrollToThumbY(float targetThumbY, ScrollbarMetrics metrics)
    {
        var usableTrack = Math.Max(1f, metrics.TrackH - metrics.ThumbH);
        var clampedThumbY = Math.Clamp(targetThumbY, metrics.TrackTop, metrics.TrackTop + usableTrack);
        var ratio = (clampedThumbY - metrics.TrackTop) / usableTrack;
        _scrollOffset = Math.Clamp((int)Math.Round(ratio * metrics.MaxScroll), 0, metrics.MaxScroll);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _activeFont.Dispose();
        base.Dispose(disposing);
    }
}

public sealed class SmartReaderPopup : Form
{
    private static readonly Color BodyBg = Color.FromArgb(22, 24, 34);

    private readonly GeminiTranslator _translator;
    private readonly string _sourceText;
    private readonly TranslationStyle _style;
    private readonly string _targetLanguage;
    private readonly string _apiKey;
    private readonly string _model;

    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly SmoothReaderCanvas _canvas;

    private string _lastTranslatedText = string.Empty;
    private bool _closing;
    private bool _readyForDeactivate;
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
        _style = initialStyle == TranslationStyle.AskPopup ? TranslationStyle.Casual : initialStyle;
        _targetLanguage = initialLanguage;
        _translator = translator;
        _apiKey = apiKey;
        _model = model;

        var (w, h) = sourceText.Length switch
        {
            <= 35 => (280, 90),
            <= 240 => (440, 160),
            <= 600 => (540, 280),
            _ => (650, 420)
        };
        _targetWidth = w;
        _targetHeight = h;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        BackColor = BodyBg;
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

        // Pure, distraction-free translation card (no header, no footer buttons)
        _canvas = new SmoothReaderCanvas
        {
            Dock = DockStyle.Fill,
            BackColor = BodyBg
        };
        _canvas.SetContent("✦", isRtl: false, isError: false, isCompactWord: true);
        Controls.Add(_canvas);

        _animTimer = new System.Windows.Forms.Timer { Interval = 8 }; // 120fps
        _animTimer.Tick += (_, _) =>
        {
            if (!_closing && Opacity < 0.98)
            {
                Opacity = Math.Min(0.98, Opacity + 0.10);
            }
            else if (_closing)
            {
                Opacity = Math.Max(0, Opacity - 0.14);
                if (Opacity <= 0.02)
                {
                    _animTimer.Stop();
                    Close();
                    return;
                }
            }

            if (Width != _targetWidth || Height != _targetHeight)
            {
                var nw = Width + (int)Math.Round((_targetWidth - Width) * 0.24);
                var nh = Height + (int)Math.Round((_targetHeight - Height) * 0.24);
                if (Math.Abs(_targetWidth - nw) <= 2) nw = _targetWidth;
                if (Math.Abs(_targetHeight - nh) <= 2) nh = _targetHeight;
                Size = new Size(nw, nh);

                // Keep card inside working area so it never overlaps the taskbar.
                var wa = Screen.FromControl(this).WorkingArea;
                if (Bottom > wa.Bottom - 8) Top = Math.Max(wa.Top + 8, wa.Bottom - Height - 8);
                if (Right > wa.Right - 8) Left = Math.Max(wa.Left + 8, wa.Right - Width - 8);
            }
        };

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                BeginClose();
            }
            else if (e.Control && e.KeyCode == Keys.C && !string.IsNullOrWhiteSpace(_lastTranslatedText))
            {
                try { Clipboard.SetDataObject(_lastTranslatedText, copy: true, retryTimes: 4, retryDelay: 20); } catch { }
            }
        };

        // Clicking anywhere outside with the mouse dismisses smoothly!
        Deactivate += (_, _) =>
        {
            if (_readyForDeactivate)
            {
                BeginClose();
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
                    Activate();
                    _readyForDeactivate = true;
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

    private async Task TranslateNowAsync()
    {
        try
        {
            var translated = await _translator.TranslateAsync(
                _sourceText,
                _style,
                _targetLanguage,
                _apiKey,
                _model,
                forReader: true);

            if (IsDisposed) return;
            _lastTranslatedText = translated;

            var isRtl = _targetLanguage.Equals("Arabic", StringComparison.OrdinalIgnoreCase) || GeminiTranslator.ContainsArabic(translated);
            var isCompact = _sourceText.Length <= 35 && translated.Length <= 45 && !translated.Contains('\n');
            var fontSize = translated.Length switch
            {
                <= 120 => 13.5F,
                <= 450 => 13.0F,
                _ => 12.8F
            };
            _canvas.SetContent(translated, isRtl: isRtl, isError: false, isCompactWord: isCompact, fontSize: fontSize);

            var idealW = translated.Length switch
            {
                <= 25 => 270,
                <= 70 => 390,
                <= 240 => 500,
                <= 550 => 620,
                _ => 740
            };
            var contentH = _canvas.MeasureIdealHeightForWidth(idealW);
            var screen = Screen.FromPoint(_anchorCursor).WorkingArea;
            var maxH = Math.Min(640, screen.Height - 36);
            var totalH = Math.Clamp(contentH + 6, 72, maxH);

            _targetWidth = Math.Min(idealW, screen.Width - 28);
            _targetHeight = totalH;
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            _canvas.SetContent(ex.Message, isRtl: false, isError: true, isCompactWord: false);
            _targetWidth = 420;
            _targetHeight = 120;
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
        if (disposing) _animTimer.Dispose();
        base.Dispose(disposing);
    }
}
