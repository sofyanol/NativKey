using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace QuickTranslateAI;

public sealed class SmartReaderPopup : Form
{
    private const int Pad = 48; // Margin for soft shadow + elastic spring overshoot
    private const float OrbSize = 56f;

    private static readonly Color BodyBg = Color.FromArgb(248, 22, 24, 34);
    private static readonly Color BorderIdle = Color.FromArgb(185, 58, 63, 90);
    private static readonly Color AuroraIndigo = Color.FromArgb(99, 102, 241);
    private static readonly Color AuroraCyan = Color.FromArgb(56, 189, 248);
    private static readonly Color AuroraCoral = Color.FromArgb(244, 114, 182);
    private static readonly Color ProGold = Color.FromArgb(245, 180, 66);
    private static readonly Color ProViolet = Color.FromArgb(168, 85, 247);
    private static readonly Color SuccessGreen = Color.FromArgb(52, 211, 153);
    private static readonly Color TextNormal = Color.FromArgb(242, 244, 250);
    private static readonly Color TextMuted = Color.FromArgb(172, 178, 202);
    private static readonly Color TextError = Color.FromArgb(248, 113, 113);

    private static string? _cachedArabicFont;
    private static string? _cachedLatinFont;
    private static readonly Font ActionPillFont = new("Segoe UI", 8.2F, FontStyle.Bold);

    private readonly GeminiTranslator _translator;
    private readonly string _sourceText;
    private TranslationStyle _style;
    private readonly string _targetLanguage;
    private readonly string _apiKey;
    private readonly string _model;
    private readonly Action<string, string>? _onTranslated;
    private readonly Action? _onOpenSettings;
    private readonly Point _anchorCursor;
    private readonly Rectangle _screenArea;

    private readonly Func<float, bool> _frameCb;
    private Bitmap? _backBmp;
    private Graphics? _backG;
    private Bitmap? _measureBmp;
    private Graphics? _measureG;
    private CancellationTokenSource? _cts;

    // Orb & Card Spring Physics (lively elastic overshoot & silky settle)
    private SpringFloat _scaleSpring = new(0.22f, 390f, 18.5f) { Target = 1f };
    private SpringFloat _widthSpring = new(OrbSize, 275f, 18.5f);
    private SpringFloat _heightSpring = new(OrbSize, 275f, 18.5f);
    private SpringFloat _radiusSpring = new(OrbSize / 2f, 275f, 19f);
    private SpringFloat _cxSpring;
    private SpringFloat _cySpring;
    private SpringFloat _hoverPillX = new(0f, 440f, 34f);
    private SpringFloat _hoverPillW = new(0f, 440f, 34f);
    private bool _hoverPillInit;
    private float _hoverPillAlpha;
    private float _alphaT;
    private float _textRevealT;
    private float _closeDriftY;
    private float _orbitAngle;
    private float _pulsePhase;
    private float _proToneT;

    // Content & Layout
    private string _lastTranslatedText = string.Empty;
    private string _displayText = string.Empty;
    private bool _hasTranslation;
    private bool _isStreaming;
    private bool _isRtl;
    private bool _isError;
    private bool _isCompactWord;
    private Font _activeFont = new("Segoe UI", 13F);
    private readonly List<(string Line, float Y, float Height)> _layoutLines = [];
    private int _contentHeight;
    private int _currentCardW;

    // Scrolling, Hover Controls & Interaction
    private float _scrollOffsetF;
    private float _targetScrollOffset;
    private float _scrollBarHoverT;
    private bool _hoverScroll;
    private bool _scrollDragging;
    private float _scrollDragOffsetY;

    private bool _cardHovered;
    private float _toolbarExpandT;
    private int _hoveredActionIdx = -1; // 0 = Tone, 1 = Copy, 2 = Pin, 3 = Settings
    private readonly RectangleF[] _actionRects = new RectangleF[4];
    private float _copiedToastTimer;
    private bool _isPinned;

    private bool _draggingWindow;
    private Point _dragStartScreen;
    private Point _dragStartForm;
    private bool _closing;

    public bool IsPinned => _isPinned;

    public SmartReaderPopup(
        Point cursorPos,
        string sourceText,
        TranslationStyle initialStyle,
        string initialLanguage,
        GeminiTranslator translator,
        string apiKey,
        string model,
        Action<string, string>? onTranslated = null,
        Action? onOpenSettings = null)
    {
        _anchorCursor = cursorPos;
        _sourceText = sourceText;
        _style = initialStyle == TranslationStyle.AskPopup ? TranslationStyle.Casual : initialStyle;
        _proToneT = _style == TranslationStyle.Professional ? 1f : 0f;
        _targetLanguage = initialLanguage;
        _translator = translator;
        _apiKey = apiKey;
        _model = model;
        _onTranslated = onTranslated;
        _onOpenSettings = onOpenSettings;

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
        _cxSpring = new SpringFloat(orbCx, 275f, 19f);
        _cySpring = new SpringFloat(orbCy, 275f, 19f);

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
            var delta = -e.Delta * 0.65f;
            var maxScroll = Math.Max(0, _contentHeight - curH);
            _targetScrollOffset = Math.Clamp(_targetScrollOffset + delta, 0, maxScroll);
            FrameScheduler.Subscribe(_frameCb);
        };

        MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_hasTranslation && !_isError)
                {
                    var hitAction = HitTestAction(e.Location);
                    if (hitAction >= 0)
                    {
                        HandleActionClick(hitAction);
                        return;
                    }
                }

                if (TryGetScrollbarMetrics(out var metrics) && e.X >= metrics.BarHitLeft && e.Y >= metrics.CardTop && e.Y <= metrics.CardBottom)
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

                if (GetCurrentCardRect().Contains(e.Location))
                {
                    _draggingWindow = true;
                    _dragStartScreen = Cursor.Position;
                    _dragStartForm = Location;
                    Cursor = Cursors.SizeAll;
                }
                return;
            }

            if (e.Button == MouseButtons.Right)
            {
                _draggingWindow = true;
                _dragStartScreen = Cursor.Position;
                _dragStartForm = Location;
                Cursor = Cursors.SizeAll;
            }
        };

        MouseMove += (_, e) =>
        {
            if (_draggingWindow)
            {
                var cur = Cursor.Position;
                Location = new Point(
                    _dragStartForm.X + (cur.X - _dragStartScreen.X),
                    _dragStartForm.Y + (cur.Y - _dragStartScreen.Y));
                return;
            }

            if (_scrollDragging && TryGetScrollbarMetrics(out var metrics))
            {
                ScrollToThumbY(e.Y - _scrollDragOffsetY, metrics);
                FrameScheduler.Subscribe(_frameCb);
                return;
            }

            var inCard = GetCurrentCardRect().Contains(e.Location);
            var hitAction = (_hasTranslation && !_isError && inCard) ? HitTestAction(e.Location) : -1;
            var nearBar = _hasTranslation && hitAction < 0 && TryGetScrollbarMetrics(out var m) && e.X >= m.BarHitLeft && e.Y >= m.CardTop && e.Y <= m.CardBottom;

            var changed = inCard != _cardHovered || hitAction != _hoveredActionIdx || nearBar != _hoverScroll;
            _cardHovered = inCard;
            _hoveredActionIdx = hitAction;
            _hoverScroll = nearBar;

            if (hitAction >= 0 && _actionRects[hitAction].Width > 0)
            {
                var hr = _actionRects[hitAction];
                if (!_hoverPillInit)
                {
                    _hoverPillX.Snap(hr.X);
                    _hoverPillW.Snap(hr.Width);
                    _hoverPillInit = true;
                }
                else
                {
                    _hoverPillX.Target = hr.X;
                    _hoverPillW.Target = hr.Width;
                }
            }

            if (changed)
            {
                Cursor = (hitAction >= 0 || nearBar) ? Cursors.Hand : Cursors.Default;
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

            if (_draggingWindow && (e.Button is MouseButtons.Left or MouseButtons.Right))
            {
                _draggingWindow = false;
                Cursor = _hoveredActionIdx >= 0 || _hoverScroll ? Cursors.Hand : Cursors.Default;
            }
        };

        MouseLeave += (_, _) =>
        {
            if (!_draggingWindow && !_scrollDragging && (_hoverScroll || _cardHovered || _hoveredActionIdx >= 0))
            {
                _hoverScroll = false;
                _cardHovered = false;
                _hoveredActionIdx = -1;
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
                CopyTranslationWithFeedback();
            }
        };

        Deactivate += (_, _) =>
        {
            if (!_isPinned)
            {
                BeginClose();
            }
        };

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

    private RectangleF GetCurrentCardRect()
    {
        var curW = Math.Max(24f, _widthSpring.Value * _scaleSpring.Value);
        var curH = Math.Max(24f, _heightSpring.Value * _scaleSpring.Value);
        var cx = _cxSpring.Value;
        var cy = _cySpring.Value + _closeDriftY;
        return new RectangleF(cx - curW / 2f, cy - curH / 2f, curW, curH);
    }

    private int HitTestAction(Point pt)
    {
        var count = _toolbarExpandT > 0.25f ? 4 : 1; // Tone badge is always clickable; full bar when expanded
        for (var i = 0; i < count; i++)
        {
            if (_actionRects[i].Width > 0 && _actionRects[i].Contains(pt))
            {
                return i;
            }
        }
        return -1;
    }

    private void HandleActionClick(int idx)
    {
        switch (idx)
        {
            case 0: // Swap Casual <-> Pro
                _style = _style == TranslationStyle.Professional
                    ? TranslationStyle.Casual
                    : TranslationStyle.Professional;
                _ = TranslateNowAsync();
                break;
            case 1: // Copy
                CopyTranslationWithFeedback();
                break;
            case 2: // Pin
                _isPinned = !_isPinned;
                FrameScheduler.Subscribe(_frameCb);
                break;
            case 3: // Settings
                var openSettings = _onOpenSettings;
                var uiCtx = SynchronizationContext.Current;
                if (!_isPinned) BeginClose();
                if (openSettings is not null)
                {
                    if (uiCtx is not null)
                        uiCtx.Post(_ => openSettings(), null);
                    else
                        BeginInvoke(openSettings);
                }
                break;
        }
    }

    private void CopyTranslationWithFeedback()
    {
        if (string.IsNullOrWhiteSpace(_lastTranslatedText)) return;
        try
        {
            Clipboard.SetDataObject(_lastTranslatedText, copy: true, retryTimes: 4, retryDelay: 20);
            _copiedToastTimer = 1.35f;
            FrameScheduler.Subscribe(_frameCb);
        }
        catch { }
    }

    private bool OnFrame(float dt)
    {
        if (IsDisposed || !IsHandleCreated) return false;

        _orbitAngle += dt * 4.2f;
        _pulsePhase += dt * 5.0f;

        var scaleMoving = _scaleSpring.Step(dt, 0.002f);
        var wMoving = _widthSpring.Step(dt, 0.25f);
        var hMoving = _heightSpring.Step(dt, 0.25f);
        var rMoving = _radiusSpring.Step(dt, 0.1f);
        var cxMoving = _cxSpring.Step(dt, 0.25f);
        var cyMoving = _cySpring.Step(dt, 0.25f);
        var hpXMoving = _hoverPillX.Step(dt, 0.25f);
        var hpWMoving = _hoverPillW.Step(dt, 0.25f);

        if (_closing)
        {
            _alphaT = Math.Max(0f, _alphaT - dt * 7.8f);
            _closeDriftY = AnimMath.Damp(_closeDriftY, 12f, 16f, dt);
            if (_alphaT <= 0.01f)
            {
                Close();
                return false;
            }
        }
        else if (_alphaT < 1f)
        {
            _alphaT = Math.Min(1f, _alphaT + dt * 9.0f);
        }

        if (_hasTranslation && _textRevealT < 1f)
        {
            _textRevealT = Math.Min(1f, _textRevealT + dt * 5.6f);
        }

        // Smooth tone color cross-fade (0 = Casual Cyan/Indigo, 1 = Pro Gold/Violet)
        var toneTarget = _style == TranslationStyle.Professional ? 1f : 0f;
        var toneDiff = MathF.Abs(toneTarget - _proToneT);
        _proToneT = toneDiff > 0.006f ? AnimMath.Damp(_proToneT, toneTarget, 14f, dt) : toneTarget;

        // Smooth kinetic scrolling
        var maxScroll = Math.Max(0, _contentHeight - (int)MathF.Round(_heightSpring.Value));
        _targetScrollOffset = Math.Clamp(_targetScrollOffset, 0, maxScroll);
        var scrollDiff = MathF.Abs(_targetScrollOffset - _scrollOffsetF);
        _scrollOffsetF = scrollDiff > 0.35f ? AnimMath.Damp(_scrollOffsetF, _targetScrollOffset, 18f, dt) : _targetScrollOffset;

        var barTarget = (_hoverScroll || _scrollDragging) ? 1f : 0f;
        var barDiff = MathF.Abs(barTarget - _scrollBarHoverT);
        _scrollBarHoverT = barDiff > 0.008f ? AnimMath.Damp(_scrollBarHoverT, barTarget, 18f, dt) : barTarget;

        // Expand action bar smoothly on hover/pin/copied
        var expandBar = _hasTranslation && !_isError && (_cardHovered || _isPinned || _copiedToastTimer > 0f);
        var expandTarget = expandBar ? 1f : 0f;
        var expandDiff = MathF.Abs(expandTarget - _toolbarExpandT);
        _toolbarExpandT = expandDiff > 0.008f ? AnimMath.Damp(_toolbarExpandT, expandTarget, 16f, dt) : expandTarget;

        var hpAlphaTarget = (_hoveredActionIdx >= 0 && _toolbarExpandT > 0.25f) ? 1f : 0f;
        var hpAlphaDiff = MathF.Abs(hpAlphaTarget - _hoverPillAlpha);
        _hoverPillAlpha = hpAlphaDiff > 0.008f ? AnimMath.Damp(_hoverPillAlpha, hpAlphaTarget, 20f, dt) : hpAlphaTarget;

        if (_copiedToastTimer > 0f)
        {
            _copiedToastTimer = Math.Max(0f, _copiedToastTimer - dt);
        }

        RenderFrame();

        var anyMoving = !_hasTranslation || _isStreaming || _closing || _alphaT < 1f || (_hasTranslation && _textRevealT < 1f)
            || scaleMoving || wMoving || hMoving || rMoving || cxMoving || cyMoving
            || hpXMoving || hpWMoving || toneDiff > 0.006f
            || scrollDiff > 0.35f || barDiff > 0.008f || expandDiff > 0.008f || hpAlphaDiff > 0.008f || _copiedToastTimer > 0f;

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
        var cy = _cySpring.Value + _closeDriftY;
        var cardRect = new RectangleF(cx - curW / 2f, cy - curH / 2f, curW, curH);

        var expandProgress = _hasTranslation
            ? Math.Clamp((curW - OrbSize) / Math.Max(1f, _widthSpring.Target - OrbSize), 0f, 1f)
            : 0f;

        // Tone-aware Aurora palette (Casual: Cyan/Indigo/Coral | Pro: Gold/Violet/Indigo)
        var accentA = ColorLerp.Lerp(AuroraCyan, ProGold, _proToneT);
        var accentB = ColorLerp.Lerp(AuroraIndigo, ProViolet, _proToneT);
        var accentC = ColorLerp.Lerp(AuroraCoral, ProGold, _proToneT);

        // Breathing luminous halo behind the loading orb
        if (expandProgress < 0.8f)
        {
            var haloStrength = (1f - expandProgress / 0.8f) * (0.72f + 0.28f * MathF.Sin(_pulsePhase));
            var haloR = Math.Max(curW, curH) * 0.78f;
            using var haloPath = new GraphicsPath();
            haloPath.AddEllipse(cx - haloR, cy - haloR, haloR * 2f, haloR * 2f);
            using var haloBrush = new PathGradientBrush(haloPath)
            {
                CenterColor = Color.FromArgb((int)(52 * haloStrength), accentA),
                SurroundColors = [Color.FromArgb(0, accentA)]
            };
            g.FillPath(haloBrush, haloPath);
        }

        var borderCol = _isPinned
            ? ColorLerp.Lerp(accentA, Color.FromArgb(200, accentA), 0.5f)
            : ColorLerp.Lerp(accentA, BorderIdle, expandProgress);
        LayeredRenderer.DrawSoftShadowAndSurface(g, cardRect, radius, BodyBg, borderCol, 1.3f);

        // Rotating Aurora shimmer ring (breathing & brighter while loading/streaming)
        using (var shimmerPath = VectorIcons.CreateRoundedRect(cardRect, radius))
        {
            var pulseBoost = _isStreaming ? (int)(22 * MathF.Sin(_pulsePhase)) : 0;
            var ringAlpha = Math.Clamp(_isStreaming ? 180 + pulseBoost : (int)(195 - expandProgress * 90), 50, 235);
            var angle = (_orbitAngle * 58f) % 360f;
            using var gradBrush = new LinearGradientBrush(
                cardRect,
                Color.FromArgb(ringAlpha, accentB),
                Color.FromArgb(ringAlpha, accentC),
                angle);
            using var gradPen = new Pen(gradBrush, _isStreaming ? 1.65f : (1.6f - expandProgress * 0.45f));
            g.DrawPath(gradPen, shimmerPath);
        }

        // Loading Orb: luminous center star + 3 smaller orbiting stars
        var starAlpha = _hasTranslation ? (int)((1f - Math.Clamp(expandProgress * 1.45f, 0f, 1f)) * 255f) : 255;
        if (starAlpha > 4)
        {
            var s = _scaleSpring.Value * (1.42f + 0.06f * MathF.Sin(_pulsePhase));
            VectorIcons.DrawOrbitingStarCluster(
                g,
                cx,
                cy,
                _orbitAngle,
                Color.FromArgb(starAlpha, accentA),
                Color.FromArgb(starAlpha, accentC),
                Color.FromArgb(starAlpha, 165, 180, 252),
                scale: s);
        }

        // Translated Text Content (clipped to rounded card, with smooth glide-up reveal)
        if (_hasTranslation && _textRevealT > 0.02f && curW > 90f && curH > 45f)
        {
            using var clipPath = VectorIcons.CreateRoundedRect(cardRect, radius);
            var prevClip = g.Clip;
            g.SetClip(clipPath);

            var revealEase = AnimMath.EaseOutCubic(_textRevealT);
            var revealOffsetY = (1f - revealEase) * 9f;
            var textAlpha = (int)(Math.Clamp(revealEase, 0f, 1f) * 255f);
            var fg = Color.FromArgb(textAlpha, _isError ? TextError : TextNormal);
            using var brush = new SolidBrush(fg);
            using var sf = CreateReaderStringFormat();

            const float padX = 28f;
            var textW = Math.Max(40f, cardRect.Width - padX * 2f - 10f);
            var extraY = (_isCompactWord && _contentHeight < cardRect.Height)
                ? (cardRect.Height - _contentHeight) / 2f - 6f
                : 0f;

            foreach (var (line, y, h) in _layoutLines)
            {
                var drawY = cardRect.Y + y - _scrollOffsetF + extraY + revealOffsetY;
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

            // Always-visible Tone Badge that smoothly morphs into full Action Pill (Tone | Copy | Pin | Settings)
            if (!_isError && curW >= 200f && revealEase > 0.15f)
            {
                DrawActionToolbar(g, cardRect, revealEase, accentA);
            }

            g.Clip = prevClip;
        }

        var masterAlpha = (byte)Math.Clamp((int)(_alphaT * 255f), 0, 255);
        LayeredRenderer.ApplyBitmap(this, _backBmp, masterAlpha);
    }

    private void DrawActionToolbar(Graphics g, RectangleF cardRect, float revealAlpha, Color toneAccent)
    {
        var expand = AnimMath.EaseOutCubic(_toolbarExpandT);
        var isPro = _style == TranslationStyle.Professional;
        var toneLabel = isPro ? "✦ Pro" : "✦ Casual";
        var copyLabel = _copiedToastTimer > 0f ? "✓ Copied" : "Copy";
        var pinLabel = _isPinned ? "Pinned" : "Pin";

        const float btnH = 22f;
        const float gap = 4f;
        var toneW = isPro ? 54f : 66f;
        var copyW = _copiedToastTimer > 0f ? 62f : 46f;
        var pinW = _isPinned ? 52f : 36f;
        const float gearW = 24f;

        var extraW = (copyW + pinW + gearW + gap * 3f) * expand;
        var totalW = toneW + extraW + 10f;
        var pillH = btnH + 6f;

        // Place in bottom-left for RTL, bottom-right for LTR
        var pillX = _isRtl
            ? cardRect.Left + 12f
            : cardRect.Right - totalW - 14f;
        var pillY = cardRect.Bottom - pillH - 8f;

        var pillAlpha = (0.76f + 0.24f * expand) * revealAlpha;
        var pillRect = new RectangleF(pillX, pillY, totalW, pillH);
        using (var pillPath = VectorIcons.CreateRoundedRect(pillRect, pillH / 2f))
        {
            using var pillBg = new SolidBrush(Color.FromArgb((int)(225 * pillAlpha), 17, 19, 29));
            g.FillPath(pillBg, pillPath);
            var borderCol = ColorLerp.Lerp(Color.FromArgb((int)(135 * pillAlpha), toneAccent), Color.FromArgb((int)(150 * pillAlpha), 78, 84, 120), expand * 0.55f);
            using var pillBorder = new Pen(borderCol, 1f);
            g.DrawPath(pillBorder, pillPath);
        }

        // Compute button rects
        var x = pillX + 5f;
        var y = pillY + 3f;
        _actionRects[0] = new RectangleF(x, y, toneW, btnH);
        x += toneW + gap;
        _actionRects[1] = new RectangleF(x, y, copyW, btnH);
        x += copyW + gap;
        _actionRects[2] = new RectangleF(x, y, pinW, btnH);
        x += pinW + gap;
        _actionRects[3] = new RectangleF(x, y, gearW, btnH);

        // Spring-animated sliding hover pill behind active hovered button
        if (_hoverPillAlpha > 0.02f && _hoverPillW.Value > 4f)
        {
            var slideRect = new RectangleF(_hoverPillX.Value, y, _hoverPillW.Value, btnH);
            using var slidePath = VectorIcons.CreateRoundedRect(slideRect, btnH / 2f);
            using var slideBrush = new SolidBrush(Color.FromArgb((int)(135 * _hoverPillAlpha * revealAlpha), 58, 64, 96));
            g.FillPath(slideBrush, slidePath);
        }

        // Button 0: Always-visible Tone Badge (Casual / Pro)
        {
            var r = _actionRects[0];
            using var badgePath = VectorIcons.CreateRoundedRect(r, btnH / 2f);
            using var badgeBg = new SolidBrush(Color.FromArgb((int)((42 + (isPro ? 18 : 0)) * revealAlpha), toneAccent));
            g.FillPath(badgeBg, badgePath);
            var fg = Color.FromArgb((int)(255 * revealAlpha), toneAccent);
            LayeredRenderer.DrawTextAlphaSafe(g, toneLabel, ActionPillFont, fg, r, StringAlignment.Center, StringAlignment.Center);
        }

        // Buttons 1..3 fade in smoothly as the pill expands on hover
        if (expand > 0.15f)
        {
            var subAlpha = Math.Clamp((expand - 0.15f) / 0.85f, 0f, 1f) * revealAlpha;

            // Button 1: Copy
            var rCopy = _actionRects[1];
            var isCopied = _copiedToastTimer > 0f;
            if (isCopied)
            {
                using var p = VectorIcons.CreateRoundedRect(rCopy, btnH / 2f);
                using var b = new SolidBrush(Color.FromArgb((int)(55 * subAlpha), SuccessGreen));
                g.FillPath(b, p);
            }
            var copyFg = isCopied
                ? Color.FromArgb((int)(255 * subAlpha), SuccessGreen)
                : _hoveredActionIdx == 1
                    ? Color.FromArgb((int)(255 * subAlpha), Color.White)
                    : Color.FromArgb((int)(230 * subAlpha), TextMuted);
            LayeredRenderer.DrawTextAlphaSafe(g, copyLabel, ActionPillFont, copyFg, rCopy, StringAlignment.Center, StringAlignment.Center);

            // Button 2: Pin
            var rPin = _actionRects[2];
            if (_isPinned)
            {
                using var p = VectorIcons.CreateRoundedRect(rPin, btnH / 2f);
                using var b = new SolidBrush(Color.FromArgb((int)(55 * subAlpha), AuroraCyan));
                g.FillPath(b, p);
            }
            var pinFg = _isPinned
                ? Color.FromArgb((int)(255 * subAlpha), AuroraCyan)
                : _hoveredActionIdx == 2
                    ? Color.FromArgb((int)(255 * subAlpha), Color.White)
                    : Color.FromArgb((int)(230 * subAlpha), TextMuted);
            LayeredRenderer.DrawTextAlphaSafe(g, pinLabel, ActionPillFont, pinFg, rPin, StringAlignment.Center, StringAlignment.Center);

            // Button 3: Compact Settings Gear Icon
            var rGear = _actionRects[3];
            var gearCol = _hoveredActionIdx == 3
                ? Color.FromArgb((int)(255 * subAlpha), Color.White)
                : Color.FromArgb((int)(220 * subAlpha), TextMuted);
            VectorIcons.DrawGearIcon(g, rGear.X + rGear.Width / 2f, rGear.Y + rGear.Height / 2f, 6.2f, gearCol);
        }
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

    private static string ResolveBestFontName(bool isArabic)
    {
        if (isArabic && _cachedArabicFont is not null) return _cachedArabicFont;
        if (!isArabic && _cachedLatinFont is not null) return _cachedLatinFont;

        string[] candidates = isArabic
            ? ["IBM Plex Sans Arabic", "Cairo", "Dubai", "Segoe UI Variable Text", "Segoe UI"]
            : ["IBM Plex Sans", "Inter", "Segoe UI Variable Text", "Segoe UI"];

        using var installed = new InstalledFontCollection();
        var resolved = "Segoe UI";
        foreach (var name in candidates)
        {
            if (installed.Families.Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                resolved = name;
                break;
            }
        }

        if (isArabic) _cachedArabicFont = resolved;
        else _cachedLatinFont = resolved;
        return resolved;
    }

    private static Font CreateBestReaderFont(bool isArabic, float fontSize, bool bold)
    {
        var style = bold ? FontStyle.Bold : FontStyle.Regular;
        return new Font(ResolveBestFontName(isArabic), fontSize, style);
    }

    private int MeasureAndBuildLayout(int cardWidth)
    {
        _layoutLines.Clear();
        _currentCardW = cardWidth;

        const float padX = 28f;
        const float padY = 22f;
        var availW = Math.Max(80f, cardWidth - padX * 2f - 10f);

        if (_measureBmp is null || _measureG is null)
        {
            _measureBmp = new Bitmap(1, 1, PixelFormat.Format32bppPArgb);
            _measureG = Graphics.FromImage(_measureBmp);
            _measureG.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        var g = _measureG;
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
                if (w > availW)
                {
                    if (!string.IsNullOrEmpty(currentLine))
                    {
                        _layoutLines.Add((currentLine, y, stepH));
                        y += stepH;
                        currentLine = string.Empty;
                    }

                    if (g.MeasureString(word, _activeFont, 10000, sf).Width > availW)
                    {
                        var chunk = string.Empty;
                        foreach (var ch in word)
                        {
                            var nextChunk = chunk + ch;
                            if (chunk.Length > 0 && g.MeasureString(nextChunk, _activeFont, 10000, sf).Width > availW)
                            {
                                _layoutLines.Add((chunk, y, stepH));
                                y += stepH;
                                chunk = ch.ToString();
                            }
                            else
                            {
                                chunk = nextChunk;
                            }
                        }
                        currentLine = chunk;
                    }
                    else
                    {
                        currentLine = word;
                    }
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

        // Reserve clean bottom breathing room so the tone badge / action pill never overlaps text
        var bottomPad = padY + 26f;
        _contentHeight = (int)Math.Ceiling(y - 7f + bottomPad);
        return _contentHeight;
    }

    private void ApplyStreamedOrFinalText(string text, bool isFinal)
    {
        if (IsDisposed || !IsHandleCreated) return;

        _lastTranslatedText = text;
        _displayText = text;
        _isError = false;
        _isRtl = GeminiTranslator.IsRtlLanguage(_targetLanguage) || GeminiTranslator.ContainsRtlScript(text);

        var effectiveLen = Math.Max(_sourceText.Length, text.Length);
        _isCompactWord = isFinal
            ? (_sourceText.Length <= 35 && text.Length <= 45 && !text.Contains('\n'))
            : (_sourceText.Length <= 30 && text.Length <= 40 && !text.Contains('\n'));

        var fontSize = _isCompactWord switch
        {
            true => 21.0F,
            false => effectiveLen switch
            {
                <= 120 => 18.5F,
                <= 450 => 17.5F,
                _ => 16.5F
            }
        };

        var targetFontName = ResolveBestFontName(_isRtl);
        var targetStyle = _isCompactWord ? FontStyle.Bold : FontStyle.Regular;
        if (!string.Equals(_activeFont.Name, targetFontName, StringComparison.OrdinalIgnoreCase)
            || MathF.Abs(_activeFont.Size - fontSize) > 0.1f
            || _activeFont.Style != targetStyle)
        {
            _activeFont.Dispose();
            _activeFont = CreateBestReaderFont(_isRtl, fontSize, bold: _isCompactWord);
        }

        var idealW = effectiveLen switch
        {
            <= 25 => 340,
            <= 70 => 460,
            <= 240 => 580,
            <= 550 => 700,
            _ => 780
        };
        if (_hasTranslation && !isFinal && idealW < _currentCardW)
        {
            idealW = _currentCardW;
        }
        idealW = Math.Min(idealW, _screenArea.Width - 28);

        var contentH = MeasureAndBuildLayout(idealW);
        var maxH = Math.Min(660, _screenArea.Height - 36);
        var totalH = Math.Clamp(contentH + 6, 98, maxH);

        ExpandToTarget(idealW, totalH, resetReveal: !_hasTranslation);
    }

    private async Task TranslateNowAsync()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _isStreaming = true;
        if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb);

        var lastUiUpdateTick = 0L;

        try
        {
            var translated = await _translator.TranslateStreamAsync(
                _sourceText,
                _style,
                _targetLanguage,
                _apiKey,
                _model,
                partial =>
                {
                    if (ct.IsCancellationRequested || IsDisposed) return;
                    var now = Environment.TickCount64;
                    if (now - lastUiUpdateTick < 32 && _hasTranslation) return;
                    lastUiUpdateTick = now;

                    try
                    {
                        if (InvokeRequired)
                            BeginInvoke(() => ApplyStreamedOrFinalText(partial, isFinal: false));
                        else
                            ApplyStreamedOrFinalText(partial, isFinal: false);
                    }
                    catch { }
                },
                forReader: true,
                ct: ct);

            if (ct.IsCancellationRequested || IsDisposed) return;

            _isStreaming = false;
            ApplyStreamedOrFinalText(translated, isFinal: true);
            _onTranslated?.Invoke(_targetLanguage, translated);
        }
        catch (OperationCanceledException)
        {
            _isStreaming = false;
        }
        catch (Exception ex)
        {
            if (ct.IsCancellationRequested || IsDisposed) return;
            _isStreaming = false;
            _displayText = ex.Message;
            _isError = true;
            _isRtl = false;
            _isCompactWord = false;
            _activeFont.Dispose();
            _activeFont = CreateBestReaderFont(false, 15.0F, bold: false);

            var idealW = 420;
            var contentH = MeasureAndBuildLayout(idealW);
            var totalH = Math.Clamp(contentH + 4, 96, 300);
            ExpandToTarget(idealW, totalH, resetReveal: !_hasTranslation);
        }
    }

    private void ExpandToTarget(int targetW, int targetH, bool resetReveal)
    {
        var wasOpen = _hasTranslation;
        _hasTranslation = true;
        if (resetReveal)
        {
            _textRevealT = 0f;
            _scrollOffsetF = 0f;
            _targetScrollOffset = 0f;
        }

        var screenX = Math.Clamp(_anchorCursor.X - targetW / 2, _screenArea.Left + 14, _screenArea.Right - targetW - 14);
        var screenY = Math.Clamp(_anchorCursor.Y + 14, _screenArea.Top + 14, _screenArea.Bottom - targetH - 14);

        var targetCx = Math.Clamp((screenX + targetW / 2f) - Left, Pad + targetW / 2f - 10f, Width - Pad - targetW / 2f + 10f);
        var targetCy = Math.Clamp((screenY + targetH / 2f) - Top, Pad + targetH / 2f - 10f, Height - Pad - targetH / 2f + 10f);

        var prevTargetH = _heightSpring.Target;
        _widthSpring.Target = targetW;
        _heightSpring.Target = targetH;
        _radiusSpring.Target = 16f;
        if (!wasOpen)
        {
            _cxSpring.Target = targetCx;
            _cySpring.Target = targetCy;
        }
        else
        {
            var currentTop = _cySpring.Target - prevTargetH / 2f;
            var desiredCy = Math.Clamp(currentTop + targetH / 2f, Pad + targetH / 2f - 10f, Height - Pad - targetH / 2f + 10f);
            _cxSpring.Target = targetCx;
            _cySpring.Target = desiredCy;
        }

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

    public void BeginClose()
    {
        if (_closing) return;
        _closing = true;
        _cts?.Cancel();
        _scaleSpring.Target = 0.82f;
        if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cts?.Cancel();
            _cts?.Dispose();
            FrameScheduler.Unsubscribe(_frameCb);
            _activeFont.Dispose();
            _measureG?.Dispose();
            _measureBmp?.Dispose();
            _backG?.Dispose();
            _backBmp?.Dispose();
        }
        base.Dispose(disposing);
    }
}
