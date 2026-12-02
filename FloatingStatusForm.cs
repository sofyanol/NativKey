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
    private const int ShadowPad = 14;
    private const int MaxPillWidth = 520;
    private const int PillHeight = 44;
    private const int LoadingOrbSize = 44;

    private static readonly Color SurfaceBg = Color.FromArgb(246, 23, 24, 30);
    private static readonly Color StarPrimary = Color.FromArgb(236, 148, 118);
    private static readonly Color StarSecondary = Color.FromArgb(165, 180, 252);
    private static readonly Color SuccessColor = Color.FromArgb(52, 211, 153);
    private static readonly Color ErrorColor = Color.FromArgb(248, 113, 113);
    private static readonly Font PillFont = new("Segoe UI", 9.5F, FontStyle.Bold);

    private readonly System.Windows.Forms.Timer _hideTimer;
    private readonly Func<float, bool> _frameCb;
    private readonly Stopwatch _stateSw = new();

    private Bitmap? _backBmp;
    private Graphics? _backG;
    private string _baseText = string.Empty;
    private StatusPillKind _kind = StatusPillKind.Loading;
    private float _starPhase;
    private float _checkProgress;
    private float _dotTime;
    private SpringFloat _widthSpring = new(220f, 340f, 36f);
    private int _targetPillWidth = 220;
    private int _targetX;
    private int _targetY;
    private float _currentScale = 1f;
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

        _starPhase += dt * 5.6f;
        _dotTime += dt;

        if (_kind == StatusPillKind.Success && _checkProgress < 1f)
        {
            _checkProgress = Math.Min(1f, _checkProgress + dt * 4.2f);
        }

        var widthMoving = _widthSpring.Step(dt, 0.35f);

        var elapsed = _stateSw.Elapsed.TotalMilliseconds;

        if (_animState == AnimState.Entering)
        {
            var t = Math.Clamp((float)(elapsed / 220.0), 0f, 1f);
            var ease = AnimMath.EaseOutCubic(t);
            _currentScale = 0.92f + 0.08f * ease;
            _currentAlpha = (byte)Math.Clamp((int)(ease * 255f), 0, 255);
            Location = new Point(_targetX, _targetY + (int)MathF.Round((1f - ease) * 14f));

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
            var ease = AnimMath.EaseInCubic(t);
            _currentScale = 1f - 0.06f * ease;
            _currentAlpha = (byte)Math.Clamp((int)((1f - ease) * 255f), 0, 255);
            Location = new Point(_targetX, _targetY + (int)MathF.Round(ease * 10f));

            if (t >= 1f)
            {
                _animState = AnimState.Hidden;
                Hide();
                return false;
            }
        }
        else if (_kind != StatusPillKind.Loading && _checkProgress >= 1f && !widthMoving && _animState == AnimState.Idle)
        {
            RenderLayered();
            return false;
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

        var pillW = Math.Max(LoadingOrbSize, _widthSpring.Value);
        var cx = Width / 2f;
        var cy = Height / 2f;

        g.ResetTransform();
        g.TranslateTransform(cx, cy);
        g.ScaleTransform(_currentScale, _currentScale);
        g.TranslateTransform(-cx, -cy);

        var pillRect = new RectangleF((Width - pillW) / 2f, ShadowPad, pillW, PillHeight);
        var radius = PillHeight / 2f;
        var borderColor = _kind switch
        {
            StatusPillKind.Success => Color.FromArgb(200, 52, 168, 128),
            StatusPillKind.Error => Color.FromArgb(205, 195, 76, 82),
            _ => Color.FromArgb(190, 68, 72, 86)
        };

        LayeredRenderer.DrawSoftShadowAndSurface(g, pillRect, radius, SurfaceBg, borderColor, 1.25f);

        if (_kind == StatusPillKind.Loading)
        {
            using var shimmerPath = VectorIcons.CreateRoundedRect(pillRect, radius);
            var angle = (_starPhase * 32f) % 360f;
            using var gradBrush = new LinearGradientBrush(
                pillRect,
                Color.FromArgb(185, Color.FromArgb(99, 102, 241)),
                Color.FromArgb(185, Color.FromArgb(244, 114, 182)),
                angle);
            using var gradPen = new Pen(gradBrush, 1.45f);
            g.DrawPath(gradPen, shimmerPath);
        }

        switch (_kind)
        {
            case StatusPillKind.Loading:
                // Stars-only glowing orb (no "Translating..." text)
                VectorIcons.DrawOrbitingStarCluster(
                    g,
                    pillRect.X + pillRect.Width / 2f,
                    pillRect.Y + PillHeight / 2f,
                    _starPhase * 0.72f,
                    Color.FromArgb(56, 189, 248),
                    Color.FromArgb(244, 114, 182),
                    Color.FromArgb(165, 180, 252),
                    scale: 1.08f);
                break;
            case StatusPillKind.Success:
                VectorIcons.DrawCheckmark(g, pillRect.X + 16, pillRect.Y + 15, 13, SuccessColor, AnimMath.EaseOutCubic(_checkProgress));
                break;
            case StatusPillKind.Error:
                VectorIcons.DrawWarningDot(g, pillRect.X + 15, pillRect.Y + 14, 15, ErrorColor);
                break;
        }

        if (_kind != StatusPillKind.Loading && pillW > LoadingOrbSize + 24f)
        {
            var textBounds = new RectangleF(pillRect.X + 38, pillRect.Y, pillW - 52, PillHeight);
            LayeredRenderer.DrawTextAlphaSafe(g, _baseText, PillFont, Color.FromArgb(242, 244, 250), textBounds);
        }

        g.ResetTransform();
        LayeredRenderer.ApplyBitmap(this, _backBmp, _currentAlpha);
    }

    public void ShowStatus(string text, StatusPillKind kind, Point? anchor = null, int autoHideMs = 0)
    {
        _hideTimer.Stop();
        var clean = string.Join(" ", text.Replace("\r", " ").Replace("\n", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        _baseText = clean.Length > 72 ? clean[..72] + "..." : clean;
        _kind = kind;
        _checkProgress = kind == StatusPillKind.Success ? 0.02f : 1f;

        if (kind == StatusPillKind.Loading)
        {
            _targetPillWidth = LoadingOrbSize;
        }
        else
        {
            var measured = TextRenderer.MeasureText(_baseText, PillFont).Width;
            _targetPillWidth = Math.Clamp(measured + 64, 160, MaxPillWidth);
        }
        _widthSpring.Target = _targetPillWidth;

        var pos = anchor ?? Cursor.Position;
        var screen = Screen.FromPoint(pos).WorkingArea;

        // Clamp based on target pill edges inside the fixed-size layered canvas
        var halfPad = (Width - _targetPillWidth) / 2;
        var minWinX = screen.Left + 8 - halfPad;
        var maxWinX = screen.Right - 8 - _targetPillWidth - halfPad;
        _targetX = Math.Clamp(pos.X - Width / 2, minWinX, maxWinX);
        _targetY = Math.Clamp(pos.Y - Height - 6, screen.Top + 8, screen.Bottom - Height - 8);

        if (!Visible || _animState is AnimState.Hidden or AnimState.Exiting)
        {
            _widthSpring.Snap(_targetPillWidth);
            _currentScale = 0.90f;
            _currentAlpha = 0;
            Location = new Point(_targetX, _targetY + 16);
            _animState = AnimState.Entering;
            _stateSw.Restart();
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
