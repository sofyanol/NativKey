using System.Drawing.Drawing2D;

namespace QuickTranslateAI;

public enum StatusPillKind
{
    Loading,
    Success,
    Error
}

public sealed class FloatingStatusForm : Form
{
    private static readonly Color BgColor = Color.FromArgb(26, 27, 32);
    private static readonly Color BorderNormal = Color.FromArgb(54, 57, 68);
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
    private int _targetY;
    private DateTime _animStart;
    private enum AnimState { Hidden, Entering, Idle, Exiting }
    private AnimState _animState = AnimState.Hidden;

    public FloatingStatusForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = BgColor;
        Size = new Size(210, 42);
        Opacity = 0;

        _animTimer = new System.Windows.Forms.Timer { Interval = 15 };
        _animTimer.Tick += OnAnimTick;

        _hideTimer = new System.Windows.Forms.Timer();
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            BeginFadeOut();
        };

        Paint += OnPillPaint;
        SizeChanged += (_, _) => UpdateRoundedRegion();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.EnableRoundedCorners(Handle);
        UpdateRoundedRegion();
    }

    private void UpdateRoundedRegion()
    {
        if (Width <= 0 || Height <= 0) return;
        using var path = VectorIcons.CreateRoundedRect(new RectangleF(0, 0, Width, Height), 20);
        Region = new Region(path);
    }

    private void OnAnimTick(object? sender, EventArgs e)
    {
        _starPhase += 0.14f;
        var elapsed = (DateTime.UtcNow - _animStart).TotalMilliseconds;

        if (_animState == AnimState.Entering)
        {
            var t = Math.Clamp((float)(elapsed / 170.0), 0f, 1f);
            var ease = 1f - MathF.Pow(1f - t, 3f);
            Opacity = ease * 0.98;
            Top = _targetY + (int)MathF.Round((1f - ease) * 10f);

            if (t >= 1f)
            {
                _animState = AnimState.Idle;
                Opacity = 0.98;
                Top = _targetY;
            }
        }
        else if (_animState == AnimState.Exiting)
        {
            var t = Math.Clamp((float)(elapsed / 160.0), 0f, 1f);
            var ease = t * t * t;
            Opacity = (1f - ease) * 0.98;
            Top = _targetY + (int)MathF.Round(ease * 8f);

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
            // Stop 60fps repainting once idle unless twinkling stars are active.
            _animTimer.Stop();
            return;
        }

        Invalidate();
    }

    private void OnPillPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using var borderPath = VectorIcons.CreateRoundedRect(new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f), 19.5f);
        using var borderPen = new Pen(_borderColor, 1.2f);
        g.DrawPath(borderPen, borderPath);

        using var sheenPen = new Pen(Color.FromArgb(18, 255, 255, 255), 1f);
        g.DrawLine(sheenPen, 22, 1.5f, Width - 22, 1.5f);

        switch (_kind)
        {
            case StatusPillKind.Loading:
                VectorIcons.DrawTwinklingStarCluster(g, 14, 12, _starPhase, StarPrimary, StarSecondary);
                break;
            case StatusPillKind.Success:
                VectorIcons.DrawCheckmark(g, 16, 14, 13, SuccessColor);
                break;
            case StatusPillKind.Error:
                VectorIcons.DrawWarningDot(g, 15, 13, 15, ErrorColor);
                break;
        }

        using var font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        TextRenderer.DrawText(
            g,
            _text,
            font,
            new Rectangle(38, 0, Width - 52, Height),
            Color.FromArgb(238, 240, 246),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    public void ShowStatus(string text, StatusPillKind kind, Point? anchor = null, int autoHideMs = 0)
    {
        _hideTimer.Stop();
        _text = text;
        _kind = kind;
        _borderColor = kind switch
        {
            StatusPillKind.Success => Color.FromArgb(45, 130, 100),
            StatusPillKind.Error => Color.FromArgb(150, 62, 66),
            _ => BorderNormal
        };

        using var font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        var textWidth = TextRenderer.MeasureText(text, font).Width;
        var preferredWidth = Math.Clamp(textWidth + 60, 170, 440);
        Size = new Size(preferredWidth, 42);

        var pos = anchor ?? Cursor.Position;
        var screen = Screen.FromPoint(pos).WorkingArea;
        var x = Math.Clamp(pos.X - Width / 2, screen.Left + 14, screen.Right - Width - 14);
        _targetY = Math.Clamp(pos.Y - Height - 18, screen.Top + 14, screen.Bottom - Height - 14);

        if (!Visible || _animState is AnimState.Hidden or AnimState.Exiting)
        {
            Location = new Point(x, _targetY + 10);
            Opacity = 0;
            _animState = AnimState.Entering;
            _animStart = DateTime.UtcNow;
            Show();
        }
        else
        {
            Location = new Point(x, _targetY);
            Opacity = 0.98;
            _animState = AnimState.Idle;
        }

        if (!_animTimer.Enabled)
        {
            _animTimer.Start();
        }
        Invalidate();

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
