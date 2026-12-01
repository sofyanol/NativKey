using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace QuickTranslateAI;

public enum PromptAction
{
    ReplaceInPlace,
    OpenReader
}

public sealed record StarPromptDecision(PromptAction Action, TranslationStyle Style, string TargetLanguage);

public sealed class StarPromptPopup : Form
{
    private const int ShadowPad = 16;
    private const int CardWidth = 408;
    private const int CardHeightCollapsed = 144;
    private const int CardHeightExpanded = 216;

    private static readonly string[] QuickLangs =
    [
        "English", "Arabic", "French", "Spanish",
        "German", "Turkish", "Japanese", "Korean"
    ];

    private static readonly Color CardBg = Color.FromArgb(248, 22, 23, 34);
    private static readonly Color ChipBg = Color.FromArgb(255, 31, 33, 46);
    private static readonly Color BorderBase = Color.FromArgb(190, 56, 61, 86);
    private static readonly Color TextPrimary = Color.FromArgb(244, 245, 250);
    private static readonly Color TextMuted = Color.FromArgb(156, 163, 184);

    private static readonly Color AuroraIndigo = Color.FromArgb(99, 102, 241);
    private static readonly Color AuroraViolet = Color.FromArgb(168, 85, 247);
    private static readonly Color AuroraCoral = Color.FromArgb(244, 114, 182);
    private static readonly Color AuroraCyan = Color.FromArgb(56, 189, 248);

    private static readonly Color CasualBg = Color.FromArgb(99, 102, 241);
    private static readonly Color CasualHover = Color.FromArgb(124, 127, 252);
    private static readonly Color ProBg = Color.FromArgb(37, 40, 56);
    private static readonly Color ProHover = Color.FromArgb(52, 57, 78);
    private static readonly Color ReaderBg = Color.FromArgb(44, 34, 54);
    private static readonly Color ReaderHover = Color.FromArgb(236, 72, 153);

    private readonly TaskCompletionSource<StarPromptDecision?> _tcs = new();
    private readonly string _previewText;
    private readonly string _charLabel;
    private readonly bool _isLongText;
    private readonly System.Windows.Forms.Timer _animTimer;
    private NativeMethods.PopupKeyInterceptor? _keyHook;

    private readonly Rectangle _langRect = new(ShadowPad + 206, ShadowPad + 12, 154, 24);
    private readonly Rectangle _closeRect = new(ShadowPad + 368, ShadowPad + 12, 24, 24);
    private readonly Rectangle _casualRect = new(ShadowPad + 16, ShadowPad + 92, 118, 36);
    private readonly Rectangle _proRect = new(ShadowPad + 142, ShadowPad + 92, 118, 36);
    private readonly Rectangle _readRect = new(ShadowPad + 268, ShadowPad + 92, 124, 36);

    private readonly int _targetX;
    private readonly int _targetY;
    private int _langIndex;
    private float _starPhase;
    private float _currentScale = 0.88f;
    private byte _currentAlpha;
    private int _hoverTarget; // 0=none, 1=casual, 2=pro, 3=read, 4=lang, 5=close
    private float _casualHoverT;
    private float _proHoverT;
    private float _readHoverT;
    private float _langHoverT;
    private float _closeHoverT;
    private bool _langMenuOpen;
    private int _hoverLangChip = -1;
    private bool _closing;
    private bool _completed;
    private DateTime _animStart;
    private enum AnimState { Entering, Idle, Exiting }
    private AnimState _animState = AnimState.Entering;

    private int CurrentCardHeight => _langMenuOpen ? CardHeightExpanded : CardHeightCollapsed;

    public StarPromptPopup(Point cursorPos, string selectedText, string defaultLanguage)
    {
        _isLongText = selectedText.Length > 320;
        var singleLine = string.Join(" ", selectedText
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        _previewText = singleLine.Length > 48 ? singleLine[..48] + "..." : singleLine;
        _charLabel = $"{selectedText.Length:N0} chars";

        _langIndex = Array.FindIndex(
            AppSettings.SupportedLanguages,
            l => l.Equals(defaultLanguage, StringComparison.OrdinalIgnoreCase));
        if (_langIndex < 0) _langIndex = 0;

        var totalW = CardWidth + ShadowPad * 2;
        var totalH = CardHeightCollapsed + ShadowPad * 2;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        Size = new Size(totalW, totalH);

        var screen = Screen.FromPoint(cursorPos).WorkingArea;
        _targetX = Math.Clamp(cursorPos.X - totalW / 2, screen.Left + 8, screen.Right - totalW - 8);
        _targetY = Math.Clamp(cursorPos.Y + 8, screen.Top + 8, screen.Bottom - totalH - 8);
        Location = new Point(_targetX, _targetY + 20);

        _animStart = DateTime.UtcNow;
        _animTimer = new System.Windows.Forms.Timer { Interval = 8 }; // 120fps
        _animTimer.Tick += OnAnimTick;

        MouseMove += OnCanvasMouseMove;
        MouseLeave += (_, _) =>
        {
            if (_hoverTarget != 0)
            {
                _hoverTarget = 0;
                Cursor = Cursors.Default;
            }
        };
        MouseUp += OnCanvasMouseUp;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    private string CurrentLanguage => AppSettings.SupportedLanguages[_langIndex];

    private Rectangle GetLangChipRect(int index)
    {
        var col = index % 4;
        var row = index / 4;
        return new Rectangle(ShadowPad + 16 + col * 95, ShadowPad + 140 + row * 31, 89, 25);
    }

    private void ToggleLanguageMenu()
    {
        _langMenuOpen = !_langMenuOpen;
        Size = new Size(CardWidth + ShadowPad * 2, CurrentCardHeight + ShadowPad * 2);
        RenderLayered();
    }

    private void OnAnimTick(object? sender, EventArgs e)
    {
        _starPhase += 0.06f;

        _casualHoverT += ((_hoverTarget == 1 ? 1f : 0f) - _casualHoverT) * 0.16f;
        _proHoverT += ((_hoverTarget == 2 ? 1f : 0f) - _proHoverT) * 0.16f;
        _readHoverT += ((_hoverTarget == 3 ? 1f : 0f) - _readHoverT) * 0.16f;
        _langHoverT += ((_hoverTarget == 4 ? 1f : 0f) - _langHoverT) * 0.16f;
        _closeHoverT += ((_hoverTarget == 5 ? 1f : 0f) - _closeHoverT) * 0.16f;

        var elapsed = (DateTime.UtcNow - _animStart).TotalMilliseconds;

        if (_animState == AnimState.Entering)
        {
            var t = Math.Clamp((float)(elapsed / 260.0), 0f, 1f);
            var ease = 1f - MathF.Pow(1f - t, 3f);
            var back = 1f + 1.35f * MathF.Pow(t - 1f, 3f) + 0.35f * MathF.Pow(t - 1f, 2f);
            _currentScale = 0.88f + 0.12f * back;
            _currentAlpha = (byte)Math.Clamp((int)(ease * 255f), 0, 255);
            Location = new Point(_targetX, _targetY + (int)MathF.Round((1f - ease) * 20f));

            if (t >= 1f)
            {
                _animState = AnimState.Idle;
                _currentScale = 1f;
                _currentAlpha = 255;
                Location = new Point(_targetX, _targetY);
            }
        }
        else if (_animState == AnimState.Exiting)
        {
            var t = Math.Clamp((float)(elapsed / 170.0), 0f, 1f);
            var ease = t * t * t;
            _currentScale = 1f - 0.06f * ease;
            _currentAlpha = (byte)Math.Clamp((int)((1f - ease) * 255f), 0, 255);
            Location = new Point(_targetX, _targetY + (int)MathF.Round(ease * 12f));

            if (t >= 1f)
            {
                _animTimer.Stop();
                Close();
                return;
            }
        }

        RenderLayered();
    }

    private void OnCanvasMouseMove(object? sender, MouseEventArgs e)
    {
        var hitLang = -1;
        if (_langMenuOpen)
        {
            for (var i = 0; i < QuickLangs.Length; i++)
            {
                if (GetLangChipRect(i).Contains(e.Location)) { hitLang = i; break; }
            }
        }
        _hoverLangChip = hitLang;

        var next = hitLang >= 0 ? 6
            : _casualRect.Contains(e.Location) ? 1
            : _proRect.Contains(e.Location) ? 2
            : _readRect.Contains(e.Location) ? 3
            : _langRect.Contains(e.Location) ? 4
            : _closeRect.Contains(e.Location) ? 5
            : 0;

        if (next != _hoverTarget)
        {
            _hoverTarget = next;
            Cursor = next == 0 ? Cursors.Default : Cursors.Hand;
        }
    }

    private void OnCanvasMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        if (_langMenuOpen)
        {
            for (var i = 0; i < QuickLangs.Length; i++)
            {
                if (GetLangChipRect(i).Contains(e.Location))
                {
                    var chosen = QuickLangs[i];
                    var idx = Array.FindIndex(AppSettings.SupportedLanguages, l => l.Equals(chosen, StringComparison.OrdinalIgnoreCase));
                    if (idx >= 0) _langIndex = idx;
                    ToggleLanguageMenu();
                    return;
                }
            }
        }

        if (_casualRect.Contains(e.Location))
        {
            Finish(new StarPromptDecision(_isLongText ? PromptAction.OpenReader : PromptAction.ReplaceInPlace, TranslationStyle.Casual, CurrentLanguage));
        }
        else if (_proRect.Contains(e.Location))
        {
            Finish(new StarPromptDecision(_isLongText ? PromptAction.OpenReader : PromptAction.ReplaceInPlace, TranslationStyle.Professional, CurrentLanguage));
        }
        else if (_readRect.Contains(e.Location))
        {
            Finish(new StarPromptDecision(PromptAction.OpenReader, TranslationStyle.Casual, CurrentLanguage));
        }
        else if (_langRect.Contains(e.Location))
        {
            ToggleLanguageMenu();
        }
        else if (_closeRect.Contains(e.Location))
        {
            Finish(null);
        }
    }

    private void RenderLayered()
    {
        if (!IsHandleCreated) return;

        using var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);

        var cx = Width / 2f;
        var cy = Height / 2f;
        g.TranslateTransform(cx, cy);
        g.ScaleTransform(_currentScale, _currentScale);
        g.TranslateTransform(-cx, -cy);

        var cardRect = new RectangleF(ShadowPad, ShadowPad, CardWidth, CurrentCardHeight);
        LayeredRenderer.DrawSoftShadowAndSurface(g, cardRect, 18f, CardBg, BorderBase, 1.25f);

        // Rotating aurora gradient border shimmer
        using (var shimmerPath = VectorIcons.CreateRoundedRect(cardRect, 18f))
        {
            var angle = (_starPhase * 28f) % 360f;
            using var gradBrush = new LinearGradientBrush(
                cardRect,
                Color.FromArgb(145, AuroraIndigo),
                Color.FromArgb(145, AuroraCoral),
                angle);
            using var gradPen = new Pen(gradBrush, 1.35f);
            g.DrawPath(gradPen, shimmerPath);
        }

        // Twinkling 4-point aurora stars + Title
        VectorIcons.DrawTwinklingStarCluster(g, cardRect.X + 16, cardRect.Y + 13, _starPhase, AuroraCyan, AuroraCoral);

        using var titleFont = new Font("Segoe UI", 9.8F, FontStyle.Bold);
        LayeredRenderer.DrawTextAlphaSafe(
            g,
            "Translate selection",
            titleFont,
            TextPrimary,
            new RectangleF(cardRect.X + 41, cardRect.Y + 11, 162, 26));

        // Target Language selector pill
        var langBg = ColorLerp.Lerp(Color.FromArgb(34, 37, 54), Color.FromArgb(50, 55, 82), _langHoverT);
        using (var langPath = VectorIcons.CreateRoundedRect(_langRect, 8))
        using (var langBrush = new SolidBrush(langBg))
        using (var langPen = new Pen(ColorLerp.Lerp(Color.FromArgb(62, 68, 98), AuroraCyan, _langHoverT * 0.7f), 1f))
        {
            g.FillPath(langBrush, langPath);
            g.DrawPath(langPen, langPath);
        }

        using var langFont = new Font("Segoe UI", 8.2F, FontStyle.Bold);
        LayeredRenderer.DrawTextAlphaSafe(
            g,
            $"→ {CurrentLanguage} ⌄",
            langFont,
            Color.FromArgb(205, 224, 255),
            _langRect,
            StringAlignment.Center);

        // Close button
        if (_closeHoverT > 0.02f)
        {
            using var closeBg = VectorIcons.CreateRoundedRect(_closeRect, 6);
            using var closeBrush = new SolidBrush(Color.FromArgb((int)(_closeHoverT * 60), 255, 255, 255));
            g.FillPath(closeBrush, closeBg);
        }
        VectorIcons.DrawCloseCross(g, _closeRect.X + 12f, _closeRect.Y + 12f, 4.2f, ColorLerp.Lerp(TextMuted, TextPrimary, _closeHoverT));

        // Preview chip
        var chipRect = new RectangleF(cardRect.X + 16, cardRect.Y + 46, CardWidth - 32, 34);
        using (var chipPath = VectorIcons.CreateRoundedRect(chipRect, 10))
        using (var chipBrush = new SolidBrush(ChipBg))
        using (var chipPen = new Pen(Color.FromArgb(48, 52, 70), 1f))
        {
            g.FillPath(chipBrush, chipPath);
            g.DrawPath(chipPen, chipPath);
        }

        using var chipFont = new Font("Segoe UI", 9F);
        using var countFont = new Font("Segoe UI", 7.8F);

        LayeredRenderer.DrawTextAlphaSafe(
            g,
            _charLabel,
            countFont,
            TextMuted,
            new RectangleF(chipRect.Right - 76, chipRect.Y, 66, chipRect.Height),
            StringAlignment.Far);

        LayeredRenderer.DrawTextAlphaSafe(
            g,
            $"\"{_previewText}\"",
            chipFont,
            Color.FromArgb(215, 222, 238),
            new RectangleF(chipRect.X + 10, chipRect.Y, chipRect.Width - 88, chipRect.Height));

        // 3 Action Pills
        DrawActionButton(
            g,
            _casualRect,
            "Casual",
            "1",
            ColorLerp.Lerp(CasualBg, CasualHover, _casualHoverT),
            Color.White,
            Color.FromArgb(45, 0, 0, 0),
            Color.FromArgb(240, 242, 255),
            AuroraCyan);

        DrawActionButton(
            g,
            _proRect,
            "Pro",
            "2",
            ColorLerp.Lerp(ProBg, ProHover, _proHoverT),
            TextPrimary,
            Color.FromArgb(62, 66, 86),
            TextMuted,
            AuroraViolet,
            borderColor: ColorLerp.Lerp(Color.FromArgb(64, 68, 88), AuroraViolet, _proHoverT * 0.65f));

        DrawActionButton(
            g,
            _readRect,
            "Read View",
            "3",
            ColorLerp.Lerp(_isLongText ? Color.FromArgb(190, 62, 130) : ReaderBg, ReaderHover, _readHoverT),
            TextPrimary,
            Color.FromArgb(58, 0, 0, 0),
            Color.FromArgb(245, 225, 240),
            AuroraCoral,
            borderColor: ColorLerp.Lerp(Color.FromArgb(130, 72, 120), AuroraCoral, _readHoverT));

        if (_langMenuOpen)
        {
            using var chipFontSmall = new Font("Segoe UI", 8.2F, FontStyle.Bold);
            for (var i = 0; i < QuickLangs.Length; i++)
            {
                var r = GetLangChipRect(i);
                var isSel = QuickLangs[i].Equals(CurrentLanguage, StringComparison.OrdinalIgnoreCase);
                var bg = isSel ? AuroraIndigo : (i == _hoverLangChip ? Color.FromArgb(50, 55, 80) : Color.FromArgb(34, 37, 54));
                var border = isSel ? AuroraCyan : Color.FromArgb(56, 62, 88);
                using var p = VectorIcons.CreateRoundedRect(r, 7);
                using var b = new SolidBrush(bg);
                using var pen = new Pen(border, 1f);
                g.FillPath(b, p);
                g.DrawPath(pen, p);
                LayeredRenderer.DrawTextAlphaSafe(g, QuickLangs[i], chipFontSmall, isSel ? Color.White : TextMuted, r, StringAlignment.Center);
            }
        }

        LayeredRenderer.ApplyBitmap(this, bmp, _currentAlpha);
    }

    private static void DrawActionButton(
        Graphics g,
        Rectangle rect,
        string label,
        string keyHint,
        Color bgColor,
        Color textColor,
        Color badgeBg,
        Color badgeText,
        Color starColor,
        Color? borderColor = null)
    {
        using var path = VectorIcons.CreateRoundedRect(rect, 10);
        using var brush = new SolidBrush(bgColor);
        g.FillPath(brush, path);

        if (borderColor is not null)
        {
            using var pen = new Pen(borderColor.Value, 1f);
            g.DrawPath(pen, path);
        }

        VectorIcons.DrawFourPointStar(g, rect.X + 17f, rect.Y + rect.Height / 2f, 4.6f, starColor);

        using var btnFont = new Font("Segoe UI", 8.8F, FontStyle.Bold);
        LayeredRenderer.DrawTextAlphaSafe(
            g,
            label,
            btnFont,
            textColor,
            new RectangleF(rect.X + 26, rect.Y, rect.Width - 52, rect.Height));

        var badgeRect = new RectangleF(rect.Right - 25, rect.Y + 9, 18, 18);
        using var badgePath = VectorIcons.CreateRoundedRect(badgeRect, 5);
        using var badgeBrush = new SolidBrush(badgeBg);
        g.FillPath(badgeBrush, badgePath);

        using var keyFont = new Font("Segoe UI", 7.6F, FontStyle.Bold);
        LayeredRenderer.DrawTextAlphaSafe(
            g,
            keyHint,
            keyFont,
            badgeText,
            badgeRect,
            StringAlignment.Center);
    }

    public Task<StarPromptDecision?> PickAsync()
    {
        _keyHook = new NativeMethods.PopupKeyInterceptor(key =>
        {
            if (key is Keys.D1 or Keys.NumPad1 or Keys.Return)
            {
                BeginInvoke(() => Finish(new StarPromptDecision(
                    _isLongText ? PromptAction.OpenReader : PromptAction.ReplaceInPlace,
                    TranslationStyle.Casual,
                    CurrentLanguage)));
                return true;
            }

            if (key is Keys.D2 or Keys.NumPad2)
            {
                BeginInvoke(() => Finish(new StarPromptDecision(
                    _isLongText ? PromptAction.OpenReader : PromptAction.ReplaceInPlace,
                    TranslationStyle.Professional,
                    CurrentLanguage)));
                return true;
            }

            if (key is Keys.D3 or Keys.NumPad3)
            {
                BeginInvoke(() => Finish(new StarPromptDecision(
                    PromptAction.OpenReader,
                    TranslationStyle.Casual,
                    CurrentLanguage)));
                return true;
            }

            if (key == Keys.Tab)
            {
                BeginInvoke(ToggleLanguageMenu);
                return true;
            }

            if (key == Keys.Escape)
            {
                BeginInvoke(() => Finish(null));
                return true;
            }

            return false;
        });

        Show();
        RenderLayered();
        _animTimer.Start();
        return _tcs.Task;
    }

    private void Finish(StarPromptDecision? result)
    {
        if (_completed) return;
        _completed = true;

        _keyHook?.Dispose();
        _keyHook = null;

        _tcs.TrySetResult(result);

        if (!_closing)
        {
            _closing = true;
            _animState = AnimState.Exiting;
            _animStart = DateTime.UtcNow;
            if (!_animTimer.Enabled)
            {
                _animTimer.Start();
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _keyHook?.Dispose();
            _animTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
