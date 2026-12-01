using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace QuickTranslateAI;

/// <summary>
/// 120fps layered window that pops in as a small glowing Aurora star orb (circle)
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
    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly DateTime _startTime;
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

        _startTime = DateTime.UtcNow;
        _animTimer = new System.Windows.Forms.Timer { Interval = 8 }; // 120fps
        _animTimer.Tick += OnTick;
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
        Show();
        RenderFrame(0f);
        _animTimer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _starPhase += 0.12f;
        var elapsed = (float)(DateTime.UtcNow - _startTime).TotalMilliseconds;

        // 0..320ms: 0..100ms orb pop-in, 100..320ms orb-to-card morph
        const float totalMs = 310f;
        var p = Math.Clamp(elapsed / totalMs, 0f, 1f);
        RenderFrame(p);

        if (p >= 1f && !_finished)
        {
            _finished = true;
            _animTimer.Stop();
            _onMorphComplete();
            Close();
        }
    }

    private void RenderFrame(float p)
    {
        if (!IsHandleCreated) return;

        // Phase A (0..0.32): Small glowing circle pops in & rises slightly
        // Phase B (0.32..1.0): Circle smoothly expands into full card bounds
        float morphT = p <= 0.32f ? 0f : Math.Clamp((p - 0.32f) / 0.68f, 0f, 1f);
        float easeMorph = 1f - MathF.Pow(1f - morphT, 3f);

        float popT = Math.Clamp(p / 0.32f, 0f, 1f);
        float easePop = 1f - MathF.Pow(1f - popT, 3f);
        float orbScale = p <= 0.32f ? (0.45f + 0.55f * easePop) : 1f;

        float curW = (OrbSize * orbScale) + (_targetCardBounds.Width - OrbSize) * easeMorph;
        float curH = (OrbSize * orbScale) + (_targetCardBounds.Height - OrbSize) * easeMorph;
        float radius = (curH / 2f) * (1f - easeMorph) + 12f * easeMorph;

        float cx = Width / 2f;
        float cy = Height / 2f + (1f - easePop) * 14f;
        var rect = new RectangleF(cx - curW / 2f, cy - curH / 2f, curW, curH);

        byte alpha = (byte)Math.Clamp((int)(easePop * 255f), 0, 255);

        using var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);

        var borderCol = ColorLerp.Lerp(AuroraCyan, Color.FromArgb(70, 76, 106), easeMorph);
        LayeredRenderer.DrawSoftShadowAndSurface(g, rect, radius, SurfaceBg, borderCol, 1.4f);

        // Glowing aurora ring during orb/morph phase
        using (var path = VectorIcons.CreateRoundedRect(rect, radius))
        {
            var angle = (_starPhase * 40f) % 360f;
            using var gradBrush = new LinearGradientBrush(rect, AuroraIndigo, AuroraCoral, angle);
            using var pen = new Pen(gradBrush, 1.6f * (1f - easeMorph * 0.5f));
            g.DrawPath(pen, path);
        }

        // Twinkling star inside orb that fades out as card opens
        if (easeMorph < 0.85f)
        {
            var starAlpha = (int)((1f - easeMorph / 0.85f) * 255f);
            VectorIcons.DrawFourPointStar(g, cx, cy, 8.5f * orbScale, Color.FromArgb(starAlpha, AuroraCyan));
            VectorIcons.DrawFourPointStar(g, cx + 6f, cy - 6f, 3.8f * orbScale, Color.FromArgb(starAlpha, AuroraCoral));
        }

        LayeredRenderer.ApplyBitmap(this, bmp, alpha);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _animTimer.Dispose();
        base.Dispose(disposing);
    }
}
