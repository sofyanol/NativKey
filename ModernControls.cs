using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace QuickTranslateAI;

internal static class ColorLerp
{
    public static Color Lerp(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t),
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }
}

public sealed class ModernToggle : Control
{
    private static readonly Color TrackOff = Color.FromArgb(52, 55, 66);
    private static readonly Color TrackOn = Color.FromArgb(224, 122, 95);
    private static readonly Color TextNormal = Color.FromArgb(229, 232, 240);
    private static readonly Color TextHover = Color.White;

    private readonly System.Windows.Forms.Timer _animTimer;
    private bool _checked;
    private bool _hovered;
    private float _thumbT;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            if (!IsHandleCreated)
            {
                _thumbT = _checked ? 1f : 0f;
            }
            else if (!_animTimer.Enabled)
            {
                _animTimer.Start();
            }
            Invalidate();
        }
    }

    public ModernToggle(string text, bool initialChecked, Color? backColor = null)
    {
        Text = text;
        _checked = initialChecked;
        _thumbT = initialChecked ? 1f : 0f;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);

        Cursor = Cursors.Hand;
        Size = new Size(510, 28);
        BackColor = backColor ?? Color.FromArgb(29, 31, 43);
        Font = new Font("Segoe UI", 9.2F);

        _animTimer = new System.Windows.Forms.Timer { Interval = 15 };
        _animTimer.Tick += (_, _) =>
        {
            var target = _checked ? 1f : 0f;
            var diff = target - _thumbT;
            if (MathF.Abs(diff) < 0.02f)
            {
                _thumbT = target;
                _animTimer.Stop();
            }
            else
            {
                _thumbT += diff * 0.28f;
            }
            Invalidate();
        };

        Click += (_, _) => Checked = !Checked;
        MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
        MouseLeave += (_, _) => { _hovered = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        // Label on the left
        var textRect = new Rectangle(0, 0, Width - 52, Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            _hovered ? TextHover : TextNormal,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        // Toggle pill on the right
        const int trackW = 38;
        const int trackH = 20;
        var trackX = Width - trackW - 2;
        var trackY = (Height - trackH) / 2;
        var trackRect = new RectangleF(trackX, trackY, trackW, trackH);

        var trackColor = ColorLerp.Lerp(TrackOff, TrackOn, _thumbT);
        using (var path = VectorIcons.CreateRoundedRect(trackRect, trackH / 2f))
        using (var brush = new SolidBrush(trackColor))
        {
            g.FillPath(brush, path);
        }

        const float knobSize = 14f;
        var knobX = trackX + 3f + _thumbT * (trackW - knobSize - 6f);
        var knobY = trackY + (trackH - knobSize) / 2f;
        using var knobBrush = new SolidBrush(Color.White);
        g.FillEllipse(knobBrush, knobX, knobY, knobSize, knobSize);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}

public sealed class SmoothButton : Control
{
    private readonly System.Windows.Forms.Timer _animTimer;
    private float _hoverT;
    private bool _hovered;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color NormalColor { get; set; } = Color.FromArgb(39, 42, 50);
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverColor { get; set; } = Color.FromArgb(54, 58, 70);
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color TextColor { get; set; } = Color.FromArgb(241, 243, 247);
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float CornerRadius { get; set; } = 9f;

    public SmoothButton(string text)
    {
        Text = text;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);

        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 9.2F);

        _animTimer = new System.Windows.Forms.Timer { Interval = 15 };
        _animTimer.Tick += (_, _) =>
        {
            var target = _hovered ? 1f : 0f;
            var diff = target - _hoverT;
            if (MathF.Abs(diff) < 0.02f)
            {
                _hoverT = target;
                _animTimer.Stop();
            }
            else
            {
                _hoverT += diff * 0.25f;
            }
            Invalidate();
        };

        MouseEnter += (_, _) => { _hovered = true; if (!_animTimer.Enabled) _animTimer.Start(); };
        MouseLeave += (_, _) => { _hovered = false; if (!_animTimer.Enabled) _animTimer.Start(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new RectangleF(0, 0, Width - 1f, Height - 1f);
        var bg = ColorLerp.Lerp(NormalColor, HoverColor, _hoverT);

        using var path = VectorIcons.CreateRoundedRect(rect, CornerRadius);
        using var brush = new SolidBrush(bg);
        g.FillPath(brush, path);

        TextRenderer.DrawText(
            g,
            Text,
            Font,
            new Rectangle(0, 0, Width, Height),
            Enabled ? TextColor : Color.FromArgb(120, 125, 138),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
