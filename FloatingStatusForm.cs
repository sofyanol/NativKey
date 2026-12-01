using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace QuickTranslateAI;

public enum StatusPillKind
{
    Loading,
    Success,
    Error
}

public sealed class FloatingStatusForm : Form
{
    private const int ShadowPad = 14;

    private static readonly Color SurfaceBg = Color.FromArgb(246, 23, 24, 30);
    private static readonly Color StarPrimary = Color.FromArgb(236, 148, 118);
    private static readonly Color StarSecondary = Color.FromArgb(165, 180, 252);
    private static readonly Color SuccessColor = Color.FromArgb(52, 211, 153);
    private static readonly Color ErrorColor = Color.FromArgb(248, 113, 113);

    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly System.Windows.Forms.Timer _hideTimer;

    private string _baseText = string.Empty;
    private StatusPillKind _kind = StatusPillKind.Loading;
    private float _starPhase;
    private float _checkProgress;
    private int _dotTick;
    private int _pillWidth = 220;
    private int _pillHeight = 42;
    private int _targetX;
    private int _targetY;
    private float _currentScale = 1f;
    private byte _currentAlpha;
    private DateTime _animStart;
    private enum AnimState { Hidden, Entering, Idle, Exiting }
    private AnimState _animState = AnimState.Hidden;

    public FloatingStatusForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        Size = new Size(248, 70);

        _animTimer = new System.Windows.Forms.Timer { Interval = 8 }; // 120fps
        _animTimer.Tick += OnAnimTick;

        _hideTimer = new System.Windows.Forms.Timer();
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            BeginFadeOut();
        };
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
        _starPhase += 0.07f;
        _dotTick++;

        if (_kind == StatusPillKind.Success && _checkProgress < 1f)
        {
            _checkProgress = Math.Min(1f, _checkProgress + 0.055f);
        }

        var elapsed = (DateTime.UtcNow - _animStart).TotalMilliseconds;

        if (_animState == AnimState.Entering)
        {
            var t = Math.Clamp((float)(elapsed / 250.0), 0f, 1f);
            var ease = 1f - MathF.Pow(1f - t, 3f);
            var back = 1f + 1.4f * MathF.Pow(t - 1f, 3f) + 0.4f * MathF.Pow(t - 1f, 2f);
            _currentScale = 0.90f + 0.10f * back;
            _currentAlpha = (byte)Math.Clamp((int)(ease * 255f), 0, 255);
            Location = new Point(_targetX, _targetY + (int)MathF.Round((1f - ease) * 16f));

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
            var t = Math.Clamp((float)(elapsed / 180.0), 0f, 1f);
            var ease = t * t * t;
            _currentScale = 1f - 0.06f * ease;
            _currentAlpha = (byte)Math.Clamp((int)((1f - ease) * 255f), 0, 255);
            Location = new Point(_targetX, _targetY + (int)MathF.Round(ease * 10f));

            if (t >= 1f)
            {
                _animState = AnimState.Hidden;
                _animTimer.Stop();
                Hide();
                return;
            }
        }
        else if (_kind != StatusPillKind.Loading && _checkProgress >= 1f && _animState == AnimState.Idle)
        {
            RenderLayered();
            _animTimer.Stop();
            return;
        }

        RenderLayered();
    }

    private void RenderLayered()
    {
        if (!IsHandleCreated) return;

        var totalW = _pillWidth + ShadowPad * 2;
        var totalH = _pillHeight + ShadowPad * 2;
        if (Width != totalW || Height != totalH)
        {
            Size = new Size(totalW, totalH);
        }

        using var bmp = new Bitmap(totalW, totalH, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);

        var cx = totalW / 2f;
        var cy = totalH / 2f;
        g.TranslateTransform(cx, cy);
        g.ScaleTransform(_currentScale, _currentScale);
        g.TranslateTransform(-cx, -cy);

        var pillRect = new RectangleF(ShadowPad, ShadowPad, _pillWidth, _pillHeight);
        var borderColor = _kind switch
        {
            StatusPillKind.Success => Color.FromArgb(200, 52, 168, 128),
            StatusPillKind.Error => Color.FromArgb(205, 195, 76, 82),
            _ => Color.FromArgb(190, 68, 72, 86)
        };

        LayeredRenderer.DrawSoftShadowAndSurface(g, pillRect, 20f, SurfaceBg, borderColor, 1.25f);

        // Subtle animated AI shimmer border while loading
        if (_kind == StatusPillKind.Loading)
        {
            using var shimmerPath = VectorIcons.CreateRoundedRect(pillRect, 20f);
            var angle = (_starPhase * 32f) % 360f;
            using var gradBrush = new LinearGradientBrush(
                pillRect,
                Color.FromArgb(170, StarPrimary),
                Color.FromArgb(170, StarSecondary),
                angle);
            using var gradPen = new Pen(gradBrush, 1.35f);
            g.DrawPath(gradPen, shimmerPath);
        }

        switch (_kind)
        {
            case StatusPillKind.Loading:
                VectorIcons.DrawTwinklingStarCluster(g, pillRect.X + 14, pillRect.Y + 12, _starPhase, StarPrimary, StarSecondary);
                break;
            case StatusPillKind.Success:
                VectorIcons.DrawCheckmark(g, pillRect.X + 16, pillRect.Y + 14, 13, SuccessColor, _checkProgress);
                break;
            case StatusPillKind.Error:
                VectorIcons.DrawWarningDot(g, pillRect.X + 15, pillRect.Y + 13, 15, ErrorColor);
                break;
        }

        var displayText = _kind == StatusPillKind.Loading
            ? _baseText.TrimEnd('.') + new string('.', (_dotTick / 34) % 4)
            : _baseText;

        using var font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        var textBounds = new RectangleF(pillRect.X + 38, pillRect.Y, _pillWidth - 52, _pillHeight);
        LayeredRenderer.DrawTextAlphaSafe(g, displayText, font, Color.FromArgb(242, 244, 250), textBounds);

        LayeredRenderer.ApplyBitmap(this, bmp, _currentAlpha);
    }

    public void ShowStatus(string text, StatusPillKind kind, Point? anchor = null, int autoHideMs = 0)
    {
        _hideTimer.Stop();
        // Keep pill text strictly single-line so it never clips vertically inside the 42px capsule.
        var clean = string.Join(" ", text.Replace("\r", " ").Replace("\n", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        _baseText = clean.Length > 72 ? clean[..72] + "..." : clean;
        _kind = kind;
        _checkProgress = kind == StatusPillKind.Success ? 0.05f : 1f;

        using var font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        var measured = TextRenderer.MeasureText(_baseText + "...", font).Width;
        _pillWidth = Math.Clamp(measured + 64, 180, 520);
        _pillHeight = 42;

        var totalW = _pillWidth + ShadowPad * 2;
        var totalH = _pillHeight + ShadowPad * 2;
        Size = new Size(totalW, totalH);

        var pos = anchor ?? Cursor.Position;
        var screen = Screen.FromPoint(pos).WorkingArea;
        _targetX = Math.Clamp(pos.X - totalW / 2, screen.Left + 8, screen.Right - totalW - 8);
        _targetY = Math.Clamp(pos.Y - totalH - 6, screen.Top + 8, screen.Bottom - totalH - 8);

        if (!Visible || _animState is AnimState.Hidden or AnimState.Exiting)
        {
            _currentScale = 0.90f;
            _currentAlpha = 0;
            Location = new Point(_targetX, _targetY + 16);
            _animState = AnimState.Entering;
            _animStart = DateTime.UtcNow;
            Show();
            RenderLayered();
        }
        else
        {
            _currentScale = 1f;
            _currentAlpha = 255;
            Location = new Point(_targetX, _targetY);
            _animState = AnimState.Idle;
            RenderLayered();
        }

        if (!_animTimer.Enabled)
        {
            _animTimer.Start();
        }

        if (autoHideMs > 0)
        {
            _hideTimer.Interval = autoHideMs;
            _hideTimer.Start();
        }
    }

    public void BeginFadeOut()
    {
        _hideTimer.Stop();
        if (!Visible || _animState is AnimState.Hidden or AnimState.Exiting)
        {
            return;
        }

        _animState = AnimState.Exiting;
        _animStart = DateTime.UtcNow;
        if (!_animTimer.Enabled)
        {
            _animTimer.Start();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hideTimer.Dispose();
            _animTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
