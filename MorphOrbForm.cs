using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace QuickTranslateAI;

/// <summary>
/// VSync-locked layered window that pops in as a glowing Aurora star orb
/// and smoothly morphs/expands into the target card dimensions.
/// </summary>
public sealed class MorphOrbForm : Form
{
    private const int ShadowPad = 14;
    private const float OrbSize = 38f;

    private static readonly Color SurfaceBg = Color.FromArgb(248, 22, 23, 34);
    private static readonly Color AuroraIndigo = Color.FromArgb(99, 102, 241);
    private static readonly Color AuroraCyan = Color.FromArgb(56, 189, 248);
    private static readonly Color AuroraCoral = Color.FromArgb(244, 114, 182);

    private readonly Rectangle _targetCardBounds;
    private readonly Action _onMorphComplete;
    private readonly Stopwatch _sw = new();
    private readonly Func<float, bool> _frameCb;
    private Bitmap? _backBmp;
    private Graphics? _backG;
    private float _starPhase;
    private bool _finished;

    public MorphOrbForm(Rectangle targetCardBounds, Action onMorphComplete)
    {
        _targetCardBounds = targetCardBounds;
        _onMorphComplete = onMorphComplete;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;

        Location = new Point(targetCardBounds.X - ShadowPad, targetCardBounds.Y - ShadowPad);
        Size = new Size(targetCardBounds.Width + ShadowPad * 2, targetCardBounds.Height + ShadowPad * 2);

        _frameCb = OnFrame;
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

    public void StartMorph()
    {
        _sw.Restart();
        Show();
        RenderFrame(0f);
        FrameScheduler.Subscribe(_frameCb);
    }

    private bool OnFrame(float dt)
    {
        if (IsDisposed || !IsHandleCreated) return false;

        _starPhase += dt * 9.5f;
        var elapsed = (float)_sw.Elapsed.TotalMilliseconds;

        const float totalMs = 280f;
        var p = Math.Clamp(elapsed / totalMs, 0f, 1f);
        RenderFrame(p);

        if (p >= 1f && !_finished)
        {
            _finished = true;
            _onMorphComplete();
            Close();
            return false;
        }
        return true;
    }

    private void RenderFrame(float p)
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

        float morphT = p <= 0.30f ? 0f : Math.Clamp((p - 0.30f) / 0.70f, 0f, 1f);
        float easeMorph = AnimMath.EaseOutQuint(morphT);

        float popT = Math.Clamp(p / 0.30f, 0f, 1f);
        float easePop = AnimMath.EaseOutCubic(popT);
        float orbScale = p <= 0.30f ? (0.42f + 0.58f * AnimMath.EaseOutBack(popT, 1.15f)) : 1f;

        float curW = (OrbSize * orbScale) + (_targetCardBounds.Width - OrbSize) * easeMorph;
        float curH = (OrbSize * orbScale) + (_targetCardBounds.Height - OrbSize) * easeMorph;
        float radius = (curH / 2f) * (1f - easeMorph) + 12f * easeMorph;

        float cx = Width / 2f;
        float cy = Height / 2f + (1f - easePop) * 14f;
        var rect = new RectangleF(cx - curW / 2f, cy - curH / 2f, curW, curH);

        byte alpha = (byte)Math.Clamp((int)(easePop * 255f), 0, 255);

        var borderCol = ColorLerp.Lerp(AuroraCyan, Color.FromArgb(70, 76, 106), easeMorph);
        LayeredRenderer.DrawSoftShadowAndSurface(g, rect, radius, SurfaceBg, borderCol, 1.4f);

        using (var path = VectorIcons.CreateRoundedRect(rect, radius))
        {
            var angle = (_starPhase * 40f) % 360f;
            using var gradBrush = new LinearGradientBrush(rect, AuroraIndigo, AuroraCoral, angle);
            using var pen = new Pen(gradBrush, 1.6f * (1f - easeMorph * 0.5f));
            g.DrawPath(pen, path);
        }

        if (easeMorph < 0.85f)
        {
            var starAlpha = (int)((1f - easeMorph / 0.85f) * 255f);
            VectorIcons.DrawFourPointStar(g, cx, cy, 8.5f * orbScale, Color.FromArgb(starAlpha, AuroraCyan));
            VectorIcons.DrawFourPointStar(g, cx + 6f, cy - 6f, 3.8f * orbScale, Color.FromArgb(starAlpha, AuroraCoral));
        }

        LayeredRenderer.ApplyBitmap(this, _backBmp, alpha);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            FrameScheduler.Unsubscribe(_frameCb);
            _backG?.Dispose();
            _backBmp?.Dispose();
        }
        base.Dispose(disposing);
    }
}
