using System.Diagnostics;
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
    private const int ShadowPad = 18;
    private const int MaxPillWidth = 520;
    private const int PillHeight = 44;
    private const int LoadingCapsuleWidth = 112;

    private static readonly Color SurfaceBg = Color.FromArgb(246, 22, 24, 34);
    private static readonly Color AuroraIndigo = Color.FromArgb(99, 102, 241);
    private static readonly Color AuroraCyan = Color.FromArgb(56, 189, 248);
    private static readonly Color AuroraCoral = Color.FromArgb(244, 114, 182);
    private static readonly Color ProGold = Color.FromArgb(245, 180, 66);
    private static readonly Color ProViolet = Color.FromArgb(168, 85, 247);
    private static readonly Color SuccessColor = Color.FromArgb(52, 211, 153);
    private static readonly Color ErrorColor = Color.FromArgb(248, 113, 113);
    private static readonly Font PillFont = new("Segoe UI", 9.5F, FontStyle.Bold);
    private static readonly Font ToneTagFont = new("Segoe UI", 8.8F, FontStyle.Bold);

    private readonly System.Windows.Forms.Timer _hideTimer;
    private readonly Func<float, bool> _frameCb;
    private readonly Stopwatch _stateSw = new();

    private Bitmap? _backBmp;
    private Graphics? _backG;
    private string _baseText = string.Empty;
    private StatusPillKind _kind = StatusPillKind.Loading;
    private bool _isPro;
    private float _starPhase;
    private float _pulsePhase;
    private float _checkProgress;
    private SpringFloat _widthSpring = new(LoadingCapsuleWidth, 340f, 26f);
    private SpringFloat _scaleSpring = new(0.76f, 420f, 21f);
    private SpringFloat _offsetYSpring = new(16f, 380f, 24f);
    private int _targetPillWidth = LoadingCapsuleWidth;
    private int _targetX;
    private int _targetY;
    private byte _currentAlpha;
    private enum AnimState { Hidden, Entering, Idle, Exiting }
    private AnimState _animState = AnimState.Hidden;

    public FloatingStatusForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        Size = new Size(MaxPillWidth + ShadowPad * 2, PillHeight + ShadowPad * 2);

        _frameCb = OnFrame;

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

    private bool OnFrame(float dt)
    {
        if (IsDisposed || !IsHandleCreated) return false;

        _starPhase += dt * 5.8f;
        _pulsePhase += dt * 5.0f;

        if (_kind == StatusPillKind.Success && _checkProgress < 1f)
        {
            _checkProgress = Math.Min(1f, _checkProgress + dt * 4.5f);
        }

        var widthMoving = _widthSpring.Step(dt, 0.3f);
        var scaleMoving = _scaleSpring.Step(dt, 0.002f);
        var yMoving = _offsetYSpring.Step(dt, 0.15f);

        var elapsed = _stateSw.Elapsed.TotalMilliseconds;

        if (_animState == AnimState.Entering)
        {
            var t = Math.Clamp((float)(elapsed / 190.0), 0f, 1f);
            _currentAlpha = (byte)Math.Clamp((int)(AnimMath.EaseOutCubic(t) * 255f), 0, 255);
            Location = new Point(_targetX, _targetY + (int)MathF.Round(_offsetYSpring.Value));

            if (t >= 1f && !scaleMoving && !yMoving)
            {
                _animState = AnimState.Idle;
                _currentAlpha = 255;
                Location = new Point(_targetX, _targetY);
            }
        }
        else if (_animState == AnimState.Exiting)
        {
            var t = Math.Clamp((float)(elapsed / 185.0), 0f, 1f);
            var ease = AnimMath.EaseInCubic(t);
            _currentAlpha = (byte)Math.Clamp((int)((1f - ease) * 255f), 0, 255);
            Location = new Point(_targetX, _targetY + (int)MathF.Round(_offsetYSpring.Value));

            if (t >= 1f)
            {
                _animState = AnimState.Hidden;
                Hide();
                return false;
            }
        }
        else
        {
            Location = new Point(_targetX, _targetY + (int)MathF.Round(_offsetYSpring.Value));
            if (_kind != StatusPillKind.Loading && _checkProgress >= 1f && !widthMoving && !scaleMoving && !yMoving)
            {
                RenderLayered();
                return false;
            }
        }

        RenderLayered();
        return true;
    }

    private void RenderLayered()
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

        var pillW = Math.Max(44f, _widthSpring.Value);
        var cx = Width / 2f;
        var cy = Height / 2f;
        var scale = Math.Clamp(_scaleSpring.Value, 0.5f, 1.15f);

        g.ResetTransform();
        g.TranslateTransform(cx, cy);
        g.ScaleTransform(scale, scale);
        g.TranslateTransform(-cx, -cy);

        var pillRect = new RectangleF((Width - pillW) / 2f, ShadowPad, pillW, PillHeight);
        var radius = PillHeight / 2f;

        var accentA = _isPro ? ProGold : AuroraCyan;
        var accentB = _isPro ? ProViolet : AuroraIndigo;
        var accentC = _isPro ? ProGold : AuroraCoral;

        // Subtle breathing ambient glow while loading
        if (_kind == StatusPillKind.Loading)
        {
            var glowA = 0.65f + 0.35f * MathF.Sin(_pulsePhase);
            var haloRect = new RectangleF(pillRect.X - 6f, pillRect.Y - 6f, pillRect.Width + 12f, pillRect.Height + 12f);
            using var haloPath = VectorIcons.CreateRoundedRect(haloRect, radius + 6f);
            using var haloPen = new Pen(Color.FromArgb((int)(34 * glowA), accentA), 5f);
            g.DrawPath(haloPen, haloPath);
        }

        var borderColor = _kind switch
        {
            StatusPillKind.Success => Color.FromArgb(200, 52, 168, 128),
            StatusPillKind.Error => Color.FromArgb(205, 195, 76, 82),
            _ => Color.FromArgb(190, 68, 72, 92)
        };

        LayeredRenderer.DrawSoftShadowAndSurface(g, pillRect, radius, SurfaceBg, borderColor, 1.25f);

        if (_kind == StatusPillKind.Loading)
        {
            using var shimmerPath = VectorIcons.CreateRoundedRect(pillRect, radius);
            var angle = (_starPhase * 34f) % 360f;
            using var gradBrush = new LinearGradientBrush(
                pillRect,
                Color.FromArgb(195, accentB),
                Color.FromArgb(195, accentC),
                angle);
            using var gradPen = new Pen(gradBrush, 1.55f);
            g.DrawPath(gradPen, shimmerPath);
        }

        switch (_kind)
        {
            case StatusPillKind.Loading:
                // Orbiting star cluster + clear Casual / Pro badge so user always knows active tone
                VectorIcons.DrawOrbitingStarCluster(
                    g,
                    pillRect.X + 24f,
                    pillRect.Y + PillHeight / 2f,
                    _starPhase * 0.78f,
                    accentA,
                    accentC,
                    Color.FromArgb(165, 180, 252),
                    scale: 0.96f);

                var toneLabel = _isPro ? "Pro" : "Casual";
                var tagRect = new RectangleF(pillRect.X + 44f, pillRect.Y, pillW - 54f, PillHeight);
                LayeredRenderer.DrawTextAlphaSafe(g, toneLabel, ToneTagFont, accentA, tagRect, StringAlignment.Center, StringAlignment.Center);
                break;

            case StatusPillKind.Success:
                VectorIcons.DrawCheckmark(g, pillRect.X + 16, pillRect.Y + 15, 13, SuccessColor, AnimMath.EaseOutCubic(_checkProgress));
                break;

            case StatusPillKind.Error:
                VectorIcons.DrawWarningDot(g, pillRect.X + 15, pillRect.Y + 14, 15, ErrorColor);
                break;
        }

        if (_kind != StatusPillKind.Loading && pillW > 70f)
        {
            var textBounds = new RectangleF(pillRect.X + 38, pillRect.Y, pillW - 52, PillHeight);
            LayeredRenderer.DrawTextAlphaSafe(g, _baseText, PillFont, Color.FromArgb(242, 244, 250), textBounds);
        }

        g.ResetTransform();
        LayeredRenderer.ApplyBitmap(this, _backBmp, _currentAlpha);
    }

    public void ShowStatus(string text, StatusPillKind kind, Point? anchor = null, int autoHideMs = 0, bool isPro = false)
    {
        _hideTimer.Stop();
        var clean = string.Join(" ", text.Replace("\r", " ").Replace("\n", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        _baseText = clean.Length > 72 ? clean[..72] + "..." : clean;
        _kind = kind;
        _isPro = isPro;
        _checkProgress = kind == StatusPillKind.Success ? 0.02f : 1f;

        if (kind == StatusPillKind.Loading)
        {
            _targetPillWidth = isPro ? 96 : LoadingCapsuleWidth;
        }
        else
        {
            var measured = TextRenderer.MeasureText(_baseText, PillFont).Width;
            _targetPillWidth = Math.Clamp(measured + 64, 160, MaxPillWidth);
        }
        _widthSpring.Target = _targetPillWidth;

        var pos = anchor ?? Cursor.Position;
        var screen = Screen.FromPoint(pos).WorkingArea;

        var halfPad = (Width - _targetPillWidth) / 2;
        var minWinX = screen.Left + 8 - halfPad;
        var maxWinX = screen.Right - 8 - _targetPillWidth - halfPad;
        _targetX = Math.Clamp(pos.X - Width / 2, minWinX, maxWinX);
        _targetY = Math.Clamp(pos.Y - Height - 6, screen.Top + 8, screen.Bottom - Height - 8);

        if (!Visible || _animState is AnimState.Hidden or AnimState.Exiting)
        {
            _widthSpring.Snap(_targetPillWidth);
            _scaleSpring.Snap(0.76f);
            _scaleSpring.Target = 1f;
            _offsetYSpring.Snap(16f);
            _offsetYSpring.Target = 0f;
            _currentAlpha = 0;
            Location = new Point(_targetX, _targetY + 16);
            _animState = AnimState.Entering;
            _stateSw.Restart();
            Show();
            RenderLayered();
        }
        else
        {
            _scaleSpring.Target = 1f;
            _offsetYSpring.Target = 0f;
            _currentAlpha = 255;
            Location = new Point(_targetX, _targetY);
            _animState = AnimState.Idle;
            RenderLayered();
        }

        FrameScheduler.Subscribe(_frameCb);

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
        _scaleSpring.Target = 0.88f;
        _offsetYSpring.Target = 10f;
        _stateSw.Restart();
        FrameScheduler.Subscribe(_frameCb);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            FrameScheduler.Unsubscribe(_frameCb);
            _hideTimer.Dispose();
            _backG?.Dispose();
            _backBmp?.Dispose();
        }
        base.Dispose(disposing);
    }
}
