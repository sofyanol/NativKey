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
    private const int ShadowPad = 12;

    private static readonly Color SurfaceBg = Color.FromArgb(245, 25, 26, 32);
    private static readonly Color BorderNormal = Color.FromArgb(200, 62, 66, 79);
    private static readonly Color StarPrimary = Color.FromArgb(236, 148, 118);
    private static readonly Color StarSecondary = Color.FromArgb(165, 180, 252);
    private static readonly Color SuccessColor = Color.FromArgb(52, 211, 153);
    private static readonly Color ErrorColor = Color.FromArgb(248, 113, 113);

    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly System.Windows.Forms.Timer _hideTimer;

    private string _text = string.Empty;
    private StatusPillKind _kind = StatusPillKind.Loading;
    private Color _borderColor = BorderNormal;
    private float _starPhase;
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
        Size = new Size(244, 66);

        _animTimer = new System.Windows.Forms.Timer { Interval = 15 };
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
        _starPhase += 0.14f;
        var elapsed = (DateTime.UtcNow - _animStart).TotalMilliseconds;

        if (_animState == AnimState.Entering)
        {
            var t = Math.Clamp((float)(elapsed / 240.0), 0f, 1f);
            var ease = 1f - MathF.Pow(1f - t, 3f); // EaseOutCubic
            // Subtle spring overshoot on scale (0.90 -> 1.015 -> 1.0)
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
            var ease = t * t * t; // EaseInCubic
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
        else if (_kind != StatusPillKind.Loading && _animState == AnimState.Idle)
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

        // Apply smooth scale around center of the pill
        var cx = totalW / 2f;
        var cy = totalH / 2f;
        g.TranslateTransform(cx, cy);
        g.ScaleTransform(_currentScale, _currentScale);
        g.TranslateTransform(-cx, -cy);

        var pillRect = new RectangleF(ShadowPad, ShadowPad, _pillWidth, _pillHeight);
        LayeredRenderer.DrawSoftShadowAndSurface(g, pillRect, 20f, SurfaceBg, _borderColor, 1.25f);

        switch (_kind)
        {
            case StatusPillKind.Loading:
                VectorIcons.DrawTwinklingStarCluster(g, pillRect.X + 14, pillRect.Y + 12, _starPhase, StarPrimary, StarSecondary);
                break;
            case StatusPillKind.Success:
                VectorIcons.DrawCheckmark(g, pillRect.X + 16, pillRect.Y + 14, 13, SuccessColor);
                break;
            case StatusPillKind.Error:
                VectorIcons.DrawWarningDot(g, pillRect.X + 15, pillRect.Y + 13, 15, ErrorColor);
                break;
        }

        using var font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        var textBounds = new RectangleF(pillRect.X + 38, pillRect.Y, _pillWidth - 52, _pillHeight);
        LayeredRenderer.DrawTextAlphaSafe(g, _text, font, Color.FromArgb(242, 244, 250), textBounds);

        LayeredRenderer.ApplyBitmap(this, bmp, _currentAlpha);
    }

    public void ShowStatus(string text, StatusPillKind kind, Point? anchor = null, int autoHideMs = 0)
    {
        _hideTimer.Stop();
        _text = text;
        _kind = kind;
        _borderColor = kind switch
        {
            StatusPillKind.Success => Color.FromArgb(210, 52, 168, 128),
            StatusPillKind.Error => Color.FromArgb(210, 195, 76, 82),
            _ => BorderNormal
        };

        using var font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        var measured = TextRenderer.MeasureText(text, font).Width;
        _pillWidth = Math.Clamp(measured + 64, 180, 440);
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
