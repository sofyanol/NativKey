using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace QuickTranslateAI;

public sealed class StarPromptPopup : Form
{
    private const int ShadowPad = 14;
    private const int CardWidth = 362;
    private const int CardHeight = 138;

    private static readonly Color CardBg = Color.FromArgb(248, 23, 24, 30);
    private static readonly Color ChipBg = Color.FromArgb(255, 34, 36, 44);
    private static readonly Color BorderColor = Color.FromArgb(200, 62, 66, 80);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 248);
    private static readonly Color TextMuted = Color.FromArgb(156, 163, 175);
    private static readonly Color StarPrimary = Color.FromArgb(236, 148, 118);
    private static readonly Color StarSecondary = Color.FromArgb(165, 180, 252);
    private static readonly Color CasualBg = Color.FromArgb(224, 122, 95);
    private static readonly Color CasualHover = Color.FromArgb(242, 142, 114);
    private static readonly Color ProBg = Color.FromArgb(40, 43, 53);
    private static readonly Color ProHover = Color.FromArgb(58, 63, 78);

    private readonly TaskCompletionSource<TranslationStyle?> _tcs = new();
    private readonly string _previewText;
    private readonly string _charLabel;
    private readonly System.Windows.Forms.Timer _animTimer;
    private NativeMethods.PopupKeyInterceptor? _keyHook;

    private readonly Rectangle _closeRect = new(ShadowPad + 324, ShadowPad + 12, 24, 24);
    private readonly Rectangle _casualRect = new(ShadowPad + 16, ShadowPad + 88, 159, 36);
    private readonly Rectangle _proRect = new(ShadowPad + 185, ShadowPad + 88, 161, 36);

    private readonly int _targetX;
    private readonly int _targetY;
    private float _starPhase;
    private float _currentScale = 0.90f;
    private byte _currentAlpha;
    private int _hoverTarget; // 0=none, 1=casual, 2=pro, 3=close
    private float _casualHoverT;
    private float _proHoverT;
    private float _closeHoverT;
    private bool _closing;
    private bool _completed;
    private DateTime _animStart;
    private enum AnimState { Entering, Idle, Exiting }
    private AnimState _animState = AnimState.Entering;

    public StarPromptPopup(Point cursorPos, string selectedText)
    {
        var singleLine = string.Join(" ", selectedText
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        _previewText = singleLine.Length > 46 ? singleLine[..46] + "..." : singleLine;
        _charLabel = $"{selectedText.Length} chars";

        var totalW = CardWidth + ShadowPad * 2;
        var totalH = CardHeight + ShadowPad * 2;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        Size = new Size(totalW, totalH);

        var screen = Screen.FromPoint(cursorPos).WorkingArea;
        _targetX = Math.Clamp(cursorPos.X - totalW / 2, screen.Left + 8, screen.Right - totalW - 8);
        _targetY = Math.Clamp(cursorPos.Y + 8, screen.Top + 8, screen.Bottom - totalH - 8);
        Location = new Point(_targetX, _targetY + 18);

        _animStart = DateTime.UtcNow;
        _animTimer = new System.Windows.Forms.Timer { Interval = 15 };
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

    private void OnAnimTick(object? sender, EventArgs e)
    {
        _starPhase += 0.12f;

        // Smooth 60fps hover color interpolation
        _casualHoverT += ((_hoverTarget == 1 ? 1f : 0f) - _casualHoverT) * 0.25f;
        _proHoverT += ((_hoverTarget == 2 ? 1f : 0f) - _proHoverT) * 0.25f;
        _closeHoverT += ((_hoverTarget == 3 ? 1f : 0f) - _closeHoverT) * 0.25f;

        var elapsed = (DateTime.UtcNow - _animStart).TotalMilliseconds;

        if (_animState == AnimState.Entering)
        {
            var t = Math.Clamp((float)(elapsed / 250.0), 0f, 1f);
            var ease = 1f - MathF.Pow(1f - t, 3f);
            var back = 1f + 1.3f * MathF.Pow(t - 1f, 3f) + 0.3f * MathF.Pow(t - 1f, 2f);
            _currentScale = 0.90f + 0.10f * back;
            _currentAlpha = (byte)Math.Clamp((int)(ease * 255f), 0, 255);
            Location = new Point(_targetX, _targetY + (int)MathF.Round((1f - ease) * 18f));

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
            Location = new Point(_targetX, _targetY + (int)MathF.Round(ease * 10f));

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
        var next = _casualRect.Contains(e.Location) ? 1
            : _proRect.Contains(e.Location) ? 2
            : _closeRect.Contains(e.Location) ? 3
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

        if (_casualRect.Contains(e.Location))
        {
            Finish(TranslationStyle.Casual);
        }
        else if (_proRect.Contains(e.Location))
        {
            Finish(TranslationStyle.Professional);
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

        var cardRect = new RectangleF(ShadowPad, ShadowPad, CardWidth, CardHeight);
        LayeredRenderer.DrawSoftShadowAndSurface(g, cardRect, 18f, CardBg, BorderColor, 1.25f);

        // Subtle rotating AI gradient sheen along border
        using (var shimmerPath = VectorIcons.CreateRoundedRect(cardRect, 18f))
        {
            var angle = (_starPhase * 24f) % 360f;
            using var gradBrush = new LinearGradientBrush(
                cardRect,
                Color.FromArgb(95, StarPrimary),
                Color.FromArgb(95, StarSecondary),
                angle);
            using var gradPen = new Pen(gradBrush, 1.2f);
            g.DrawPath(gradPen, shimmerPath);
        }

        // Twinkling 4-point star cluster + Title
        VectorIcons.DrawTwinklingStarCluster(g, cardRect.X + 16, cardRect.Y + 13, _starPhase, StarPrimary, StarSecondary);

        using var titleFont = new Font("Segoe UI", 9.8F, FontStyle.Bold);
        LayeredRenderer.DrawTextAlphaSafe(
            g,
            "Translate selected text?",
            titleFont,
            TextPrimary,
            new RectangleF(cardRect.X + 41, cardRect.Y + 11, 260, 26));

        // Smooth hover close button
        if (_closeHoverT > 0.02f)
        {
            using var closeBg = VectorIcons.CreateRoundedRect(_closeRect, 6);
            using var closeBrush = new SolidBrush(Color.FromArgb((int)(_closeHoverT * 58), 255, 255, 255));
            g.FillPath(closeBrush, closeBg);
        }
        VectorIcons.DrawCloseCross(g, _closeRect.X + 12f, _closeRect.Y + 12f, 4.2f, ColorLerp.Lerp(TextMuted, TextPrimary, _closeHoverT));

        // Read-only selected text preview chip
        var chipRect = new RectangleF(cardRect.X + 16, cardRect.Y + 45, CardWidth - 32, 32);
        using (var chipPath = VectorIcons.CreateRoundedRect(chipRect, 9))
        using (var chipBrush = new SolidBrush(ChipBg))
        using (var chipPen = new Pen(Color.FromArgb(48, 52, 64), 1f))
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
            new RectangleF(chipRect.Right - 64, chipRect.Y, 56, chipRect.Height),
            StringAlignment.Far);

        LayeredRenderer.DrawTextAlphaSafe(
            g,
            $"\"{_previewText}\"",
            chipFont,
            Color.FromArgb(215, 220, 232),
            new RectangleF(chipRect.X + 10, chipRect.Y, chipRect.Width - 78, chipRect.Height));

        // Casual & Professional action pills with smooth hover color lerp
        DrawActionButton(
            g,
            _casualRect,
            "Casual",
            "1",
            ColorLerp.Lerp(CasualBg, CasualHover, _casualHoverT),
            Color.FromArgb(20, 21, 25),
            Color.FromArgb(40, 0, 0, 0),
            Color.FromArgb(24, 24, 28),
            starColor: Color.FromArgb(20, 21, 25));

        DrawActionButton(
            g,
            _proRect,
            "Professional",
            "2",
            ColorLerp.Lerp(ProBg, ProHover, _proHoverT),
            TextPrimary,
            Color.FromArgb(62, 66, 80),
            TextMuted,
            starColor: StarSecondary,
            borderColor: ColorLerp.Lerp(Color.FromArgb(64, 68, 82), StarSecondary, _proHoverT * 0.45f));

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

        VectorIcons.DrawFourPointStar(g, rect.X + 20f, rect.Y + rect.Height / 2f, 5f, starColor);

        using var btnFont = new Font("Segoe UI", 9.2F, FontStyle.Bold);
        LayeredRenderer.DrawTextAlphaSafe(
            g,
            label,
            btnFont,
            textColor,
            new RectangleF(rect.X + 31, rect.Y, rect.Width - 62, rect.Height));

        var badgeRect = new RectangleF(rect.Right - 27, rect.Y + 9, 19, 18);
        using var badgePath = VectorIcons.CreateRoundedRect(badgeRect, 5);
        using var badgeBrush = new SolidBrush(badgeBg);
        g.FillPath(badgeBrush, badgePath);

        using var keyFont = new Font("Segoe UI", 7.8F, FontStyle.Bold);
        LayeredRenderer.DrawTextAlphaSafe(
            g,
            keyHint,
            keyFont,
            badgeText,
            badgeRect,
            StringAlignment.Center);
    }

    public Task<TranslationStyle?> PickAsync()
    {
        _keyHook = new NativeMethods.PopupKeyInterceptor(key =>
        {
            if (key is Keys.D1 or Keys.NumPad1 or Keys.Return)
            {
                BeginInvoke(() => Finish(TranslationStyle.Casual));
                return true;
            }

            if (key is Keys.D2 or Keys.NumPad2)
            {
                BeginInvoke(() => Finish(TranslationStyle.Professional));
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

    private void Finish(TranslationStyle? result)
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
