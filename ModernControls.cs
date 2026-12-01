using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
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
    private static readonly Color TrackOff = Color.FromArgb(50, 54, 72);
    private static readonly Color TrackOn = Color.FromArgb(99, 102, 241);
    private static readonly Color TextNormal = Color.FromArgb(228, 231, 242);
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
        Size = new Size(544, 28);
        BackColor = backColor ?? Color.FromArgb(26, 28, 40);
        Font = new Font("Segoe UI", 9.2F);

        _animTimer = new System.Windows.Forms.Timer { Interval = 8 }; // 120fps
        _animTimer.Tick += (_, _) =>
        {
            var target = _checked ? 1f : 0f;
            var diff = target - _thumbT;
            if (MathF.Abs(diff) < 0.015f)
            {
                _thumbT = target;
                _animTimer.Stop();
            }
            else
            {
                _thumbT += diff * 0.16f;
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

        var textRect = new Rectangle(0, 0, Width - 52, Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            _hovered ? TextHover : TextNormal,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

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
        if (disposing) _animTimer.Dispose();
        base.Dispose(disposing);
    }
}

public sealed class SmoothButton : Control
{
    private readonly System.Windows.Forms.Timer _animTimer;
    private float _hoverT;
    private bool _hovered;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color NormalColor { get; set; } = Color.FromArgb(38, 41, 56);
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverColor { get; set; } = Color.FromArgb(54, 58, 78);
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

        _animTimer = new System.Windows.Forms.Timer { Interval = 8 }; // 120fps
        _animTimer.Tick += (_, _) =>
        {
            var target = _hovered ? 1f : 0f;
            var diff = target - _hoverT;
            if (MathF.Abs(diff) < 0.015f)
            {
                _hoverT = target;
                _animTimer.Stop();
            }
            else
            {
                _hoverT += diff * 0.16f;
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
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _animTimer.Dispose();
        base.Dispose(disposing);
    }
}

public sealed class ModernInputBox : Control
{
    private static readonly Color Bg = Color.FromArgb(34, 37, 52);
    private static readonly Color BorderIdle = Color.FromArgb(52, 56, 78);
    private static readonly Color BorderFocus = Color.FromArgb(99, 102, 241);

    private readonly TextBox _inner;
    private readonly System.Windows.Forms.Timer _animTimer;
    private float _focusT;
    private bool _focused;

    public TextBox InnerTextBox => _inner;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    [AllowNull]
    public override string Text
    {
        get => _inner.Text;
        set => _inner.Text = value ?? string.Empty;
    }

    public ModernInputBox(string initialText = "", bool isPassword = false, bool readOnly = false, bool centerText = false)
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);

        BackColor = Color.FromArgb(26, 28, 40);
        Padding = new Padding(10, 7, 10, 6);
        Height = 32;

        _inner = new TextBox
        {
            Text = initialText,
            BorderStyle = BorderStyle.None,
            BackColor = Bg,
            ForeColor = Color.FromArgb(243, 244, 250),
            Font = new Font("Segoe UI", 9.5F),
            Dock = DockStyle.Fill,
            UseSystemPasswordChar = isPassword,
            ReadOnly = readOnly,
            TextAlign = centerText ? HorizontalAlignment.Center : HorizontalAlignment.Left
        };

        _animTimer = new System.Windows.Forms.Timer { Interval = 8 }; // 120fps
        _animTimer.Tick += (_, _) =>
        {
            var target = _focused ? 1f : 0f;
            var diff = target - _focusT;
            if (MathF.Abs(diff) < 0.02f)
            {
                _focusT = target;
                _animTimer.Stop();
            }
            else
            {
                _focusT += diff * 0.18f;
            }
            Invalidate();
        };

        _inner.GotFocus += (_, _) => { _focused = true; if (!_animTimer.Enabled) _animTimer.Start(); };
        _inner.LostFocus += (_, _) => { _focused = false; if (!_animTimer.Enabled) _animTimer.Start(); };
        Click += (_, _) => _inner.Focus();

        Controls.Add(_inner);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
        using var path = VectorIcons.CreateRoundedRect(rect, 9f);
        using var bgBrush = new SolidBrush(Bg);
        g.FillPath(bgBrush, path);

        var border = ColorLerp.Lerp(BorderIdle, BorderFocus, _focusT);
        using var pen = new Pen(border, 1.25f);
        g.DrawPath(pen, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _animTimer.Dispose();
        base.Dispose(disposing);
    }
}

public sealed class ModernPillGroup : Control
{
    private static readonly Color PillNormal = Color.FromArgb(35, 38, 54);
    private static readonly Color PillHover = Color.FromArgb(48, 53, 74);
    private static readonly Color PillSelected = Color.FromArgb(99, 102, 241);
    private static readonly Color PillBorder = Color.FromArgb(54, 59, 82);
    private static readonly Color PillSelectedBorder = Color.FromArgb(147, 155, 255);

    private readonly string[] _items;
    private readonly Rectangle[] _rects;
    private readonly float[] _hoverT;
    private readonly System.Windows.Forms.Timer _animTimer;
    private int _selectedIndex;
    private int _hoverIndex = -1;

    public event EventHandler? SelectionChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (value >= 0 && value < _items.Length && _selectedIndex != value)
            {
                _selectedIndex = value;
                Invalidate();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public string SelectedItem => _items[_selectedIndex];

    public ModernPillGroup(string[] items, int initialIndex, int columns, int pillHeight = 29, int gap = 7)
    {
        _items = items;
        _selectedIndex = Math.Clamp(initialIndex, 0, items.Length - 1);
        _rects = new Rectangle[items.Length];
        _hoverT = new float[items.Length];

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);

        Cursor = Cursors.Hand;
        BackColor = Color.FromArgb(26, 28, 40);
        Font = new Font("Segoe UI", 8.8F, FontStyle.Bold);

        var rows = (int)Math.Ceiling(items.Length / (double)columns);
        Height = rows * pillHeight + (rows - 1) * gap;

        _animTimer = new System.Windows.Forms.Timer { Interval = 8 }; // 120fps
        _animTimer.Tick += (_, _) =>
        {
            var anyActive = false;
            for (var i = 0; i < _hoverT.Length; i++)
            {
                var target = i == _hoverIndex ? 1f : 0f;
                var diff = target - _hoverT[i];
                if (MathF.Abs(diff) > 0.015f)
                {
                    _hoverT[i] += diff * 0.18f;
                    anyActive = true;
                }
                else
                {
                    _hoverT[i] = target;
                }
            }
            Invalidate();
            if (!anyActive) _animTimer.Stop();
        };

        void LayoutPills()
        {
            var colW = (Width - (columns - 1) * gap) / columns;
            for (var i = 0; i < _items.Length; i++)
            {
                var r = i / columns;
                var c = i % columns;
                _rects[i] = new Rectangle(c * (colW + gap), r * (pillHeight + gap), colW, pillHeight);
            }
        }

        SizeChanged += (_, _) => LayoutPills();
        MouseMove += (_, e) =>
        {
            var hit = -1;
            for (var i = 0; i < _rects.Length; i++)
            {
                if (_rects[i].Contains(e.Location)) { hit = i; break; }
            }
            if (hit != _hoverIndex)
            {
                _hoverIndex = hit;
                Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
                if (!_animTimer.Enabled) _animTimer.Start();
            }
        };
        MouseLeave += (_, _) =>
        {
            _hoverIndex = -1;
            if (!_animTimer.Enabled) _animTimer.Start();
        };
        MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            for (var i = 0; i < _rects.Length; i++)
            {
                if (_rects[i].Contains(e.Location))
                {
                    SelectedIndex = i;
                    break;
                }
            }
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        for (var i = 0; i < _items.Length; i++)
        {
            var rect = _rects[i];
            if (rect.Width <= 0) continue;

            var isSel = i == _selectedIndex;
            var bg = isSel ? PillSelected : ColorLerp.Lerp(PillNormal, PillHover, _hoverT[i]);
            var border = isSel ? PillSelectedBorder : ColorLerp.Lerp(PillBorder, Color.FromArgb(90, 96, 130), _hoverT[i]);
            var fg = isSel ? Color.White : Color.FromArgb(214, 218, 232);

            using var path = VectorIcons.CreateRoundedRect(rect, 8f);
            using var brush = new SolidBrush(bg);
            using var pen = new Pen(border, 1f);
            g.FillPath(brush, path);
            g.DrawPath(pen, path);

            TextRenderer.DrawText(
                g,
                _items[i],
                Font,
                rect,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _animTimer.Dispose();
        base.Dispose(disposing);
    }
}
