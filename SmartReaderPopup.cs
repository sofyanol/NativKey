using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace QuickTranslateAI;

public sealed class SmartReaderPopup : Form
{
    private const int Pad = 46; // Margin for soft shadow + elastic spring overshoot
    private const float OrbSize = 56f;

    private static readonly Color BodyBg = Color.FromArgb(248, 22, 24, 34);
    private static readonly Color BorderIdle = Color.FromArgb(185, 58, 63, 90);
    private static readonly Color AuroraIndigo = Color.FromArgb(99, 102, 241);
    private static readonly Color AuroraCyan = Color.FromArgb(56, 189, 248);
    private static readonly Color AuroraCoral = Color.FromArgb(244, 114, 182);
    private static readonly Color TextNormal = Color.FromArgb(242, 244, 250);
    private static readonly Color TextError = Color.FromArgb(248, 113, 113);

    private readonly GeminiTranslator _translator;
    private readonly string _sourceText;
    private readonly TranslationStyle _style;
    private readonly string _targetLanguage;
    private readonly string _apiKey;
    private readonly string _model;
    private readonly Point _anchorCursor;
    private readonly Rectangle _screenArea;

    private readonly Func<float, bool> _frameCb;
    private Bitmap? _backBmp;
    private Graphics? _backG;

    // Orb & Card Spring Physics (underdamped for lively elastic overshoot & settle)
    private SpringFloat _scaleSpring = new(0.25f, 360f, 17f) { Target = 1f };
    private SpringFloat _widthSpring = new(OrbSize, 260f, 16.5f);
    private SpringFloat _heightSpring = new(OrbSize, 260f, 16.5f);
    private SpringFloat _radiusSpring = new(OrbSize / 2f, 260f, 17f);
    private SpringFloat _cxSpring;
    private SpringFloat _cySpring;
    private float _alphaT;
    private float _textRevealT;
    private float _orbitAngle;
    private float _pulsePhase;

    // Content & Layout
    private string _lastTranslatedText = string.Empty;
    private string _displayText = string.Empty;
    private bool _hasTranslation;
    private bool _isRtl;
    private bool _isError;
    private bool _isCompactWord;
    private Font _activeFont = new("IBM Plex Sans Arabic", 13F);
    private readonly List<(string Line, float Y, float Height)> _layoutLines = [];
    private int _contentHeight;
    private int _layoutWidth;

    // Scrolling & Interaction
    private float _scrollOffsetF;
    private float _targetScrollOffset;
    private float _scrollBarHoverT;
    private bool _hoverScroll;
    private bool _scrollDragging;
    private float _scrollDragOffsetY;
    private bool _rightDragging;
    private Point _rightDragStartScreen;
    private Point _rightDragStartForm;
    private bool _closing;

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

        _screenArea = Screen.FromPoint(cursorPos).WorkingArea;
        var maxCardW = Math.Min(780, _screenArea.Width - 28);
        var maxCardH = Math.Min(660, _screenArea.Height - 36);
        var winW = maxCardW + Pad * 2;
        var winH = maxCardH + Pad * 2;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        Size = new Size(winW, winH);

        // Position fixed layered window so cursor & any expanded card fit inside with Pad margin
        var winX = Math.Clamp(cursorPos.X - winW / 2, _screenArea.Left - Pad + 10, _screenArea.Right - winW + Pad - 10);
        var winY = Math.Clamp(cursorPos.Y - 44, _screenArea.Top - Pad + 8, _screenArea.Bottom - winH + Pad - 8);
        Location = new Point(winX, winY);

        // Start orb right at cursor position (in local window coordinates)
        var orbCx = Math.Clamp(cursorPos.X - winX, Pad + OrbSize / 2f, winW - Pad - OrbSize / 2f);
        var orbCy = Math.Clamp(cursorPos.Y - winY + 12f, Pad + OrbSize / 2f, winH - Pad - OrbSize / 2f);
        _cxSpring = new SpringFloat(orbCx, 260f, 17.5f);
        _cySpring = new SpringFloat(orbCy, 260f, 17.5f);

        try
        {
            if (Environment.ProcessPath is { } exe)
            {
                Icon = Icon.ExtractAssociatedIcon(exe);
            }
        }
        catch { }

        _frameCb = OnFrame;

        MouseWheel += (_, e) =>
        {
            if (!_hasTranslation) return;
            var curH = (int)MathF.Round(_heightSpring.Target);
            if (_contentHeight <= curH) return;
            var delta = -e.Delta * 0.55f;
            var maxScroll = Math.Max(0, _contentHeight - curH);
            _scrollOffsetF = Math.Clamp(_scrollOffsetF + delta, 0, maxScroll);
            _targetScrollOffset = _scrollOffsetF;
            RenderFrame();
        };

        MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && TryGetScrollbarMetrics(out var metrics) && e.X >= metrics.BarHitLeft)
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
                FrameScheduler.Subscribe(_frameCb);
                return;
            }

            if (e.Button == MouseButtons.Right)
            {
                _rightDragging = true;
                _rightDragStartScreen = Cursor.Position;
                _rightDragStartForm = Location;
                Cursor = Cursors.SizeAll;
            }
        };

        MouseMove += (_, e) =>
        {
            if (_rightDragging)
            {
                var cur = Cursor.Position;
                Location = new Point(
                    _rightDragStartForm.X + (cur.X - _rightDragStartScreen.X),
                    _rightDragStartForm.Y + (cur.Y - _rightDragStartScreen.Y));
                return;
            }

            if (_scrollDragging && TryGetScrollbarMetrics(out var metrics))
            {
                ScrollToThumbY(e.Y - _scrollDragOffsetY, metrics);
                FrameScheduler.Subscribe(_frameCb);
                return;
            }

            var nearBar = _hasTranslation && TryGetScrollbarMetrics(out var m) && e.X >= m.BarHitLeft && e.Y >= m.CardTop && e.Y <= m.CardBottom;
            if (nearBar != _hoverScroll)
            {
                _hoverScroll = nearBar;
                Cursor = nearBar ? Cursors.Hand : Cursors.Default;
                FrameScheduler.Subscribe(_frameCb);
            }
        };

        MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && _scrollDragging)
            {
                _scrollDragging = false;
                Capture = false;
                _hoverScroll = TryGetScrollbarMetrics(out var m) && e.X >= m.BarHitLeft;
                Cursor = _hoverScroll ? Cursors.Hand : Cursors.Default;
                FrameScheduler.Subscribe(_frameCb);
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
                FrameScheduler.Subscribe(_frameCb);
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

        Deactivate += (_, _) => BeginClose();

        Shown += async (_, _) =>
        {
            Activate();
            RenderFrame();
            FrameScheduler.Subscribe(_frameCb);
            await TranslateNowAsync();
        };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    private bool OnFrame(float dt)
    {
        if (IsDisposed || !IsHandleCreated) return false;

        _orbitAngle += dt * 3.8f;
        _pulsePhase += dt * 4.5f;

        var scaleMoving = _scaleSpring.Step(dt, 0.002f);
        var wMoving = _widthSpring.Step(dt, 0.25f);
        var hMoving = _heightSpring.Step(dt, 0.25f);
        var rMoving = _radiusSpring.Step(dt, 0.1f);
        var cxMoving = _cxSpring.Step(dt, 0.25f);
        var cyMoving = _cySpring.Step(dt, 0.25f);

        if (_closing)
        {
            _alphaT = Math.Max(0f, _alphaT - dt * 7.5f);
            if (_alphaT <= 0.01f)
            {
                Close();
                return false;
            }
        }
        else if (_alphaT < 1f)
        {
            _alphaT = Math.Min(1f, _alphaT + dt * 8.5f);
        }

        if (_hasTranslation && _textRevealT < 1f)
        {
            _textRevealT = Math.Min(1f, _textRevealT + dt * 5.2f);
        }

        var maxScroll = Math.Max(0, _contentHeight - (int)MathF.Round(_heightSpring.Value));
        _scrollOffsetF = Math.Clamp(_scrollOffsetF, 0, maxScroll);
        _targetScrollOffset = _scrollOffsetF;

        var barTarget = (_hoverScroll || _scrollDragging) ? 1f : 0f;
        var barDiff = MathF.Abs(barTarget - _scrollBarHoverT);
        _scrollBarHoverT = barDiff > 0.008f ? AnimMath.Damp(_scrollBarHoverT, barTarget, 18f, dt) : barTarget;

        RenderFrame();

        // Keep running while loading (orb spins), closing, or any spring is settling
        var anyMoving = !_hasTranslation || _closing || _alphaT < 1f || (_hasTranslation && _textRevealT < 1f)
            || scaleMoving || wMoving || hMoving || rMoving || cxMoving || cyMoving
            || barDiff > 0.008f;

        return anyMoving;
    }

    private void RenderFrame()
    {
        if (!IsHandleCreated) return;

        if (_backBmp is null || _backBmp.Width != Width || _backBmp.Height != Height)
        {
            _backG?.Dispose();
            _backBmp?.Dispose();
            _backBmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            _backG = Graphics.FromImage(_backBmp);
        }

        var g = _backG!;
        g.Clear(Color.Transparent);

        var curW = Math.Max(24f, _widthSpring.Value * _scaleSpring.Value);
        var curH = Math.Max(24f, _heightSpring.Value * _scaleSpring.Value);
        var radius = Math.Clamp(_radiusSpring.Value * _scaleSpring.Value, 6f, Math.Min(curW, curH) / 2f);
        var cx = _cxSpring.Value;
        var cy = _cySpring.Value;
        var cardRect = new RectangleF(cx - curW / 2f, cy - curH / 2f, curW, curH);

        var expandProgress = _hasTranslation
            ? Math.Clamp((curW - OrbSize) / Math.Max(1f, _widthSpring.Target - OrbSize), 0f, 1f)
            : 0f;

        var borderCol = ColorLerp.Lerp(AuroraCyan, BorderIdle, expandProgress);
        LayeredRenderer.DrawSoftShadowAndSurface(g, cardRect, radius, BodyBg, borderCol, 1.3f);

        // Rotating Aurora shimmer ring (brighter in orb state, subtle in card state)
        using (var shimmerPath = VectorIcons.CreateRoundedRect(cardRect, radius))
        {
            var ringAlpha = (int)(185 - expandProgress * 95);
            var angle = (_orbitAngle * 55f) % 360f;
            using var gradBrush = new LinearGradientBrush(
                cardRect,
                Color.FromArgb(ringAlpha, AuroraIndigo),
                Color.FromArgb(ringAlpha, AuroraCoral),
                angle);
            using var gradPen = new Pen(gradBrush, 1.55f - expandProgress * 0.45f);
            g.DrawPath(gradPen, shimmerPath);
        }

        // Loading Orb: Prettier luminous center star + 3 smaller orbiting stars
        var starAlpha = _hasTranslation ? (int)((1f - Math.Clamp(expandProgress * 1.4f, 0f, 1f)) * 255f) : 255;
        if (starAlpha > 4)
        {
            var s = _scaleSpring.Value * 1.42f;
            VectorIcons.DrawOrbitingStarCluster(
                g,
                cx,
                cy,
                _orbitAngle,
                Color.FromArgb(starAlpha, AuroraCyan),
                Color.FromArgb(starAlpha, AuroraCoral),
                Color.FromArgb(starAlpha, 165, 180, 252),
                scale: s);
        }

        // Translated Text Content (clipped to rounded card)
        if (_hasTranslation && _textRevealT > 0.02f && curW > 90f && curH > 45f)
        {
            using var clipPath = VectorIcons.CreateRoundedRect(cardRect, radius);
            var prevClip = g.Clip;
            g.SetClip(clipPath);

            var textAlpha = (int)(Math.Clamp(_textRevealT, 0f, 1f) * 255f);
            var fg = Color.FromArgb(textAlpha, _isError ? TextError : TextNormal);
            using var brush = new SolidBrush(fg);
            using var sf = CreateReaderStringFormat();

            const float padX = 28f;
            var textW = Math.Max(40f, cardRect.Width - padX * 2f - 10f);
            var extraY = (_isCompactWord && _contentHeight < cardRect.Height)
                ? (cardRect.Height - _contentHeight) / 2f
                : 0f;

            foreach (var (line, y, h) in _layoutLines)
            {
                var drawY = cardRect.Y + y - _scrollOffsetF + extraY;
                if (drawY + h < cardRect.Y || drawY > cardRect.Bottom) continue;

                var lineRect = new RectangleF(cardRect.X + padX, drawY, textW, h + 2f);
                g.DrawString(line, _activeFont, brush, lineRect, sf);
            }

            if (TryGetScrollbarMetrics(out var metrics))
            {
                var barW = 4.5f + _scrollBarHoverT * 2.5f;
                var barX = cardRect.Right - barW - 7f;
                var barCol = ColorLerp.Lerp(
                    Color.FromArgb((int)(textAlpha * 0.55f), 72, 78, 108),
                    Color.FromArgb(textAlpha, 148, 163, 232),
                    _scrollBarHoverT);

                using var barPath = VectorIcons.CreateRoundedRect(new RectangleF(barX, metrics.ThumbY, barW, metrics.ThumbH), barW / 2f);
                using var barBrush = new SolidBrush(barCol);
                g.FillPath(barBrush, barPath);
            }

            g.Clip = prevClip;
        }

        var masterAlpha = (byte)Math.Clamp((int)(_alphaT * 255f), 0, 255);
        LayeredRenderer.ApplyBitmap(this, _backBmp, masterAlpha);
    }

    private StringFormat CreateReaderStringFormat()
    {
        var sf = new StringFormat(StringFormatFlags.NoWrap)
        {
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.None
        };

        if (_isCompactWord && !_isError && _layoutLines.Count <= 2)
        {
            sf.Alignment = StringAlignment.Center;
            if (_isRtl) sf.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
        }
        else if (_isRtl)
        {
            sf.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
            sf.Alignment = StringAlignment.Near; // Near = Right in RTL
        }
        else
        {
            sf.Alignment = StringAlignment.Near;
        }
        return sf;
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

    private int MeasureAndBuildLayout(int cardWidth)
    {
        _layoutLines.Clear();
        _layoutWidth = cardWidth;

        const float padX = 28f;
        const float padY = 22f;
        var availW = Math.Max(80f, cardWidth - padX * 2f - 10f);

        using var tmpBmp = new Bitmap(1, 1, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(tmpBmp);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var sf = CreateReaderStringFormat();

        var lineH = _activeFont.GetHeight(g);
        var stepH = MathF.Ceiling(lineH * 1.28f);
        var y = padY;

        var paragraphs = _displayText.Replace("\r", "").Split('\n');
        foreach (var para in paragraphs)
        {
            if (string.IsNullOrWhiteSpace(para))
            {
                _layoutLines.Add((string.Empty, y, stepH * 0.55f));
                y += stepH * 0.55f;
                continue;
            }

            var words = para.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var currentLine = string.Empty;

            foreach (var word in words)
            {
                var candidate = string.IsNullOrEmpty(currentLine) ? word : $"{currentLine} {word}";
                var w = g.MeasureString(candidate, _activeFont, 10000, sf).Width;
                if (w > availW && !string.IsNullOrEmpty(currentLine))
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

            y += 7f;
        }

        _contentHeight = (int)Math.Ceiling(y - 7f + padY);
        return _contentHeight;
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
            _displayText = translated;
            _isError = false;
            _isRtl = _targetLanguage.Equals("Arabic", StringComparison.OrdinalIgnoreCase) || GeminiTranslator.ContainsArabic(translated);
            _isCompactWord = _sourceText.Length <= 35 && translated.Length <= 45 && !translated.Contains('\n');

            var fontSize = _isCompactWord switch
            {
                true => 21.0F,
                false => translated.Length switch
                {
                    <= 120 => 18.5F,
                    <= 450 => 17.5F,
                    _ => 16.5F
                }
            };
            _activeFont.Dispose();
            _activeFont = CreateBestReaderFont(_isRtl, fontSize, bold: _isCompactWord);

            var idealW = translated.Length switch
            {
                <= 25 => 330,
                <= 70 => 460,
                <= 240 => 580,
                <= 550 => 700,
                _ => 780
            };
            idealW = Math.Min(idealW, _screenArea.Width - 28);
            var contentH = MeasureAndBuildLayout(idealW);
            var maxH = Math.Min(660, _screenArea.Height - 36);
            var totalH = Math.Clamp(contentH + 6, 84, maxH);

            ExpandToTarget(idealW, totalH);
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            _displayText = ex.Message;
            _isError = true;
            _isRtl = false;
            _isCompactWord = false;
            _activeFont.Dispose();
            _activeFont = CreateBestReaderFont(false, 15.0F, bold: false);

            var idealW = 420;
            var contentH = MeasureAndBuildLayout(idealW);
            var totalH = Math.Clamp(contentH + 4, 96, 300);
            ExpandToTarget(idealW, totalH);
        }
    }

    private void ExpandToTarget(int targetW, int targetH)
    {
        _hasTranslation = true;
        _textRevealT = 0f;
        _scrollOffsetF = 0f;
        _targetScrollOffset = 0f;

        // Compute ideal screen-clamped card position, then convert to local window coordinates
        var screenX = Math.Clamp(_anchorCursor.X - targetW / 2, _screenArea.Left + 14, _screenArea.Right - targetW - 14);
        var screenY = Math.Clamp(_anchorCursor.Y + 14, _screenArea.Top + 14, _screenArea.Bottom - targetH - 14);

        var targetCx = Math.Clamp((screenX + targetW / 2f) - Left, Pad + targetW / 2f - 10f, Width - Pad - targetW / 2f + 10f);
        var targetCy = Math.Clamp((screenY + targetH / 2f) - Top, Pad + targetH / 2f - 10f, Height - Pad - targetH / 2f + 10f);

        _widthSpring.Target = targetW;
        _heightSpring.Target = targetH;
        _radiusSpring.Target = 16f;
        _cxSpring.Target = targetCx;
        _cySpring.Target = targetCy;

        if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb);
    }

    private readonly record struct ScrollbarMetrics(float CardTop, float CardBottom, float BarHitLeft, float TrackTop, float TrackH, float ThumbY, float ThumbH, int MaxScroll);

    private bool TryGetScrollbarMetrics(out ScrollbarMetrics metrics)
    {
        var curH = _heightSpring.Value;
        var curW = _widthSpring.Value;
        if (!_hasTranslation || _contentHeight <= curH)
        {
            metrics = default;
            return false;
        }

        var cardTop = _cySpring.Value - curH / 2f;
        var cardRight = _cxSpring.Value + curW / 2f;
        var trackTop = cardTop + 10f;
        var trackH = Math.Max(28f, curH - 20f);
        var thumbH = Math.Max(28f, trackH * (curH / _contentHeight));
        var maxScroll = Math.Max(1, _contentHeight - (int)MathF.Round(curH));
        var scrollRatio = Math.Clamp(_scrollOffsetF / maxScroll, 0f, 1f);
        var thumbY = trackTop + scrollRatio * (trackH - thumbH);

        metrics = new ScrollbarMetrics(cardTop, cardTop + curH, cardRight - 24f, trackTop, trackH, thumbY, thumbH, maxScroll);
        return true;
    }

    private void ScrollToThumbY(float targetThumbY, ScrollbarMetrics metrics)
    {
        var usableTrack = Math.Max(1f, metrics.TrackH - metrics.ThumbH);
        var clampedThumbY = Math.Clamp(targetThumbY, metrics.TrackTop, metrics.TrackTop + usableTrack);
        var ratio = (clampedThumbY - metrics.TrackTop) / usableTrack;
        var next = Math.Clamp((int)Math.Round(ratio * metrics.MaxScroll), 0, metrics.MaxScroll);
        _scrollOffsetF = next;
        _targetScrollOffset = next;
    }

    private void BeginClose()
    {
        if (_closing) return;
        _closing = true;
        _scaleSpring.Target = 0.84f;
        if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            FrameScheduler.Unsubscribe(_frameCb);
            _activeFont.Dispose();
            _backG?.Dispose();
            _backBmp?.Dispose();
        }
        base.Dispose(disposing);
    }
}
