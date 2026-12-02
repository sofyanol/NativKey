using System.ComponentModel;
using System.Diagnostics;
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

/// <summary>
/// Central VSync-locked animation scheduler (DwmFlush + timeBeginPeriod(1) + coalesced UI dispatch).
/// Eliminates WinForms WM_TIMER 15.6ms quantization and keeps all animations locked to monitor refresh rate.
/// </summary>
internal static class FrameScheduler
{
    private static readonly object Gate = new();
    private static readonly List<Func<float, bool>> Subscribers = [];
    private static readonly List<Func<float, bool>> DispatchBuffer = [];
    private static SynchronizationContext? _uiContext;
    private static Thread? _thread;
    private static bool _running;
    private static int _pendingDispatch;
    private static long _lastTicks;

    public static void Subscribe(Func<float, bool> onFrame)
    {
        lock (Gate)
        {
            _uiContext ??= SynchronizationContext.Current;
            if (!Subscribers.Contains(onFrame))
            {
                Subscribers.Add(onFrame);
            }
            if (!_running && _uiContext is not null)
            {
                _running = true;
                _lastTicks = Stopwatch.GetTimestamp();
                _pendingDispatch = 0;
                _thread = new Thread(VsyncLoop)
                {
                    IsBackground = true,
                    Name = "NativKey.VSync",
                    Priority = ThreadPriority.AboveNormal
                };
                _thread.Start();
            }
        }
    }

    public static void Unsubscribe(Func<float, bool> onFrame)
    {
        lock (Gate)
        {
            Subscribers.Remove(onFrame);
        }
    }

    private static void VsyncLoop()
    {
        NativeMethods.timeBeginPeriod(1);
        try
        {
            while (true)
            {
                lock (Gate)
                {
                    if (Subscribers.Count == 0)
                    {
                        _running = false;
                        return;
                    }
                }

                var t0 = Stopwatch.GetTimestamp();
                var hr = NativeMethods.DwmFlush();
                var elapsedMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                if (hr != 0 || elapsedMs < 2.0)
                {
                    Thread.Sleep(7);
                }

                var ctx = _uiContext;
                if (ctx is null) continue;

                if (Interlocked.CompareExchange(ref _pendingDispatch, 1, 0) == 0)
                {
                    ctx.Post(static _ => DispatchFrame(), null);
                }
            }
        }
        finally
        {
            NativeMethods.timeEndPeriod(1);
        }
    }

    private static void DispatchFrame()
    {
        Interlocked.Exchange(ref _pendingDispatch, 0);

        var now = Stopwatch.GetTimestamp();
        var dt = _lastTicks == 0 ? 1f / 120f : (float)(now - _lastTicks) / Stopwatch.Frequency;
        _lastTicks = now;
        dt = Math.Clamp(dt, 0.001f, 0.05f);

        DispatchBuffer.Clear();
        lock (Gate)
        {
            DispatchBuffer.AddRange(Subscribers);
        }

        for (var i = 0; i < DispatchBuffer.Count; i++)
        {
            var cb = DispatchBuffer[i];
            bool keep;
            try
            {
                keep = cb(dt);
            }
            catch
            {
                keep = false;
            }

            if (!keep)
            {
                lock (Gate)
                {
                    Subscribers.Remove(cb);
                }
            }
        }
        DispatchBuffer.Clear();
    }
}

internal static class AnimMath
{
    public static float Damp(float current, float target, float lambda, float dt)
        => current + (target - current) * (1f - MathF.Exp(-lambda * dt));

    public static float EaseOutCubic(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return 1f - MathF.Pow(1f - t, 3f);
    }

    public static float EaseOutQuint(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return 1f - MathF.Pow(1f - t, 5f);
    }

    public static float EaseInCubic(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * t;
    }

    public static float EaseOutBack(float t, float overshoot = 1.35f)
    {
        t = Math.Clamp(t, 0f, 1f);
        var u = t - 1f;
        return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
    }
}

/// <summary>
/// Critically/under-damped spring physics for natural, tactile UI motion.
/// </summary>
internal struct SpringFloat
{
    public float Value;
    public float Velocity;
    public float Target;
    public float Stiffness;
    public float Damping;

    public SpringFloat(float initial, float stiffness = 360f, float damping = 28f)
    {
        Value = initial;
        Target = initial;
        Velocity = 0f;
        Stiffness = stiffness;
        Damping = damping;
    }

    public void Snap(float value)
    {
        Value = value;
        Target = value;
        Velocity = 0f;
    }

    public bool Step(float dt, float epsilon = 0.002f)
    {
        var force = (Target - Value) * Stiffness;
        Velocity = (Velocity + force * dt) * MathF.Exp(-Damping * dt);
        Value += Velocity * dt;

        if (MathF.Abs(Target - Value) < epsilon && MathF.Abs(Velocity) < epsilon * 10f)
        {
            Value = Target;
            Velocity = 0f;
            return false;
        }
        return true;
    }
}

public sealed class ModernToggle : Control
{
    private static readonly Color TrackOff = Color.FromArgb(50, 54, 72);
    private static readonly Color TrackOffHover = Color.FromArgb(62, 67, 90);
    private static readonly Color TrackOn = Color.FromArgb(99, 102, 241);
    private static readonly Color TrackOnHover = Color.FromArgb(118, 122, 250);
    private static readonly Color TextNormal = Color.FromArgb(228, 231, 242);
    private static readonly Color TextHover = Color.White;

    private readonly Func<float, bool> _frameCb;
    private SpringFloat _thumbSpring;
    private float _hoverT;
    private float _pressT;
    private bool _checked;
    private bool _hovered;
    private bool _pressed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            _thumbSpring.Target = _checked ? 1f : 0f;
            if (!IsHandleCreated)
            {
                _thumbSpring.Snap(_thumbSpring.Target);
            }
            else
            {
                FrameScheduler.Subscribe(_frameCb);
            }
            Invalidate();
        }
    }

    public ModernToggle(string text, bool initialChecked, Color? backColor = null)
    {
        Text = text;
        _checked = initialChecked;
        _thumbSpring = new SpringFloat(initialChecked ? 1f : 0f, stiffness: 420f, damping: 38f);

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint |
            ControlStyles.Selectable,
            true);

        TabStop = true;
        Cursor = Cursors.Hand;
        Size = new Size(544, 28);
        BackColor = backColor ?? Color.FromArgb(26, 28, 40);
        Font = new Font("Segoe UI", 9.2F);

        _frameCb = OnFrame;

        Click += (_, _) => Checked = !Checked;
        MouseEnter += (_, _) => { _hovered = true; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        MouseLeave += (_, _) => { _hovered = false; _pressed = false; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { _pressed = true; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); } };
        MouseUp += (_, _) => { _pressed = false; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        GotFocus += (_, _) => Invalidate();
        LostFocus += (_, _) => Invalidate();
        KeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Space or Keys.Enter)
            {
                Checked = !Checked;
                e.Handled = true;
            }
        };
    }

    private bool OnFrame(float dt)
    {
        if (IsDisposed || !IsHandleCreated) return false;

        var moving = _thumbSpring.Step(dt, 0.002f);
        var hoverTarget = _hovered ? 1f : 0f;
        var pressTarget = _pressed ? 1f : 0f;
        _hoverT = AnimMath.Damp(_hoverT, hoverTarget, 18f, dt);
        _pressT = AnimMath.Damp(_pressT, pressTarget, 24f, dt);

        var keepGoing = moving || MathF.Abs(hoverTarget - _hoverT) >= 0.005f || MathF.Abs(pressTarget - _pressT) >= 0.005f;
        if (!keepGoing)
        {
            _hoverT = hoverTarget;
            _pressT = pressTarget;
        }
        Invalidate();
        return keepGoing;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var textRect = new Rectangle(0, 0, Width - 54, Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            ColorLerp.Lerp(TextNormal, TextHover, _hoverT),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        const float trackW = 40f;
        const float trackH = 21f;
        var trackX = Width - trackW - 2f;
        var trackY = (Height - trackH) / 2f;
        var trackRect = new RectangleF(trackX, trackY, trackW, trackH);

        var t = Math.Clamp(_thumbSpring.Value, 0f, 1f);

        if (Focused || (_hoverT > 0.02f && t > 0.05f))
        {
            var haloAlpha = Focused ? 75 : (int)(_hoverT * t * 55f);
            var haloRect = new RectangleF(trackX - 2f, trackY - 2f, trackW + 4f, trackH + 4f);
            using var haloPath = VectorIcons.CreateRoundedRect(haloRect, (trackH + 4f) / 2f);
            using var haloPen = new Pen(Color.FromArgb(haloAlpha, 129, 140, 248), 1.6f);
            g.DrawPath(haloPen, haloPath);
        }

        var offCol = ColorLerp.Lerp(TrackOff, TrackOffHover, _hoverT);
        var onCol = ColorLerp.Lerp(TrackOn, TrackOnHover, _hoverT);
        var trackColor = ColorLerp.Lerp(offCol, onCol, t);

        using (var path = VectorIcons.CreateRoundedRect(trackRect, trackH / 2f))
        using (var brush = new SolidBrush(trackColor))
        {
            g.FillPath(brush, path);
        }

        var stretch = Math.Clamp(MathF.Abs(_thumbSpring.Velocity) * 0.55f + _pressT * 3.2f, 0f, 4.5f);
        var knobH = 15f + _hoverT * 0.6f - _pressT * 0.5f;
        var knobW = knobH + stretch;
        var travel = trackW - knobW - 6f;
        var knobX = trackX + 3f + Math.Clamp(_thumbSpring.Value, -0.06f, 1.06f) * travel;
        var knobY = trackY + (trackH - knobH) / 2f;

        using var knobPath = VectorIcons.CreateRoundedRect(new RectangleF(knobX, knobY, knobW, knobH), knobH / 2f);
        using var knobBrush = new SolidBrush(Color.White);
        g.FillPath(knobBrush, knobPath);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) FrameScheduler.Unsubscribe(_frameCb);
        base.Dispose(disposing);
    }
}

public sealed class SmoothButton : Control
{
    private readonly Func<float, bool> _frameCb;
    private float _hoverT;
    private float _pressT;
    private float _rippleT;
    private bool _rippleActive;
    private PointF _rippleOrigin;
    private bool _hovered;
    private bool _pressed;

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
            ControlStyles.UserPaint |
            ControlStyles.Selectable,
            true);

        TabStop = true;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 9.2F);

        _frameCb = OnFrame;

        MouseEnter += (_, _) => { _hovered = true; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        MouseLeave += (_, _) => { _hovered = false; _pressed = false; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _pressed = true;
                _rippleOrigin = e.Location;
                _rippleT = 0f;
                _rippleActive = true;
                if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb);
            }
        };
        MouseUp += (_, _) => { _pressed = false; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        GotFocus += (_, _) => Invalidate();
        LostFocus += (_, _) => Invalidate();
        KeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Space or Keys.Enter && Enabled)
            {
                _rippleOrigin = new PointF(Width / 2f, Height / 2f);
                _rippleT = 0f;
                _rippleActive = true;
                if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb);
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
        };
    }

    private bool OnFrame(float dt)
    {
        if (IsDisposed || !IsHandleCreated) return false;

        var hTarget = _hovered && Enabled ? 1f : 0f;
        var pTarget = _pressed && Enabled ? 1f : 0f;
        _hoverT = AnimMath.Damp(_hoverT, hTarget, 18f, dt);
        _pressT = AnimMath.Damp(_pressT, pTarget, 28f, dt);

        if (_rippleActive)
        {
            _rippleT += dt * 2.6f;
            if (_rippleT >= 1f)
            {
                _rippleActive = false;
                _rippleT = 0f;
            }
        }

        var keepGoing = _rippleActive || MathF.Abs(hTarget - _hoverT) >= 0.005f || MathF.Abs(pTarget - _pressT) >= 0.005f;
        if (!keepGoing)
        {
            _hoverT = hTarget;
            _pressT = pTarget;
        }
        Invalidate();
        return keepGoing;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var inset = _pressT * 1.2f;
        var rect = new RectangleF(inset, inset, Math.Max(1f, Width - 1f - inset * 2f), Math.Max(1f, Height - 1f - inset * 2f));
        var bg = ColorLerp.Lerp(NormalColor, HoverColor, _hoverT);
        if (_pressT > 0.01f)
        {
            bg = ColorLerp.Lerp(bg, Color.FromArgb(bg.A, Math.Max(0, bg.R - 14), Math.Max(0, bg.G - 14), Math.Max(0, bg.B - 14)), _pressT);
        }

        using var path = VectorIcons.CreateRoundedRect(rect, Math.Max(2f, CornerRadius - inset * 0.5f));
        using (var brush = new SolidBrush(bg))
        {
            g.FillPath(brush, path);
        }

        if (_rippleActive)
        {
            var prevClip = g.Clip;
            g.SetClip(path);
            var maxR = MathF.Sqrt(Width * Width + Height * Height) * 0.75f;
            var r = maxR * AnimMath.EaseOutCubic(_rippleT);
            var alpha = (int)((1f - _rippleT) * 52f);
            if (alpha > 0 && r > 0.5f)
            {
                using var ripBrush = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255));
                g.FillEllipse(ripBrush, _rippleOrigin.X - r, _rippleOrigin.Y - r, r * 2f, r * 2f);
            }
            g.Clip = prevClip;
        }

        var borderAlpha = Focused ? 140 : (int)(22 + _hoverT * 46);
        using (var borderPen = new Pen(Color.FromArgb(borderAlpha, 255, 255, 255), 1f))
        {
            g.DrawPath(borderPen, path);
        }

        TextRenderer.DrawText(
            g,
            Text,
            Font,
            new Rectangle(0, (int)MathF.Round(_pressT * 0.6f), Width, Height),
            Enabled ? TextColor : Color.FromArgb(120, 125, 138),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) FrameScheduler.Unsubscribe(_frameCb);
        base.Dispose(disposing);
    }
}

public sealed class ModernInputBox : Control
{
    private static readonly Color Bg = Color.FromArgb(34, 37, 52);
    private static readonly Color BorderIdle = Color.FromArgb(52, 56, 78);
    private static readonly Color BorderHover = Color.FromArgb(74, 80, 110);
    private static readonly Color BorderFocus = Color.FromArgb(99, 102, 241);

    private readonly TextBox _inner;
    private readonly Func<float, bool> _frameCb;
    private float _focusT;
    private float _hoverT;
    private bool _focused;
    private bool _hovered;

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

        _frameCb = OnFrame;

        _inner.GotFocus += (_, _) => { _focused = true; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        _inner.LostFocus += (_, _) => { _focused = false; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        _inner.MouseEnter += (_, _) => { _hovered = true; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        _inner.MouseLeave += (_, _) => { _hovered = false; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        MouseEnter += (_, _) => { _hovered = true; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        MouseLeave += (_, _) => { _hovered = false; if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb); };
        Click += (_, _) => _inner.Focus();

        Controls.Add(_inner);
    }

    private bool OnFrame(float dt)
    {
        if (IsDisposed || !IsHandleCreated) return false;

        var fTarget = _focused ? 1f : 0f;
        var hTarget = _hovered ? 1f : 0f;
        _focusT = AnimMath.Damp(_focusT, fTarget, 18f, dt);
        _hoverT = AnimMath.Damp(_hoverT, hTarget, 18f, dt);

        var keepGoing = MathF.Abs(fTarget - _focusT) >= 0.005f || MathF.Abs(hTarget - _hoverT) >= 0.005f;
        if (!keepGoing)
        {
            _focusT = fTarget;
            _hoverT = hTarget;
        }
        Invalidate();
        return keepGoing;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(1.5f, 1.5f, Width - 4f, Height - 4f);
        using var path = VectorIcons.CreateRoundedRect(rect, 8.5f);
        using var bgBrush = new SolidBrush(Bg);
        g.FillPath(bgBrush, path);

        if (_focusT > 0.02f)
        {
            var glowRect = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
            using var glowPath = VectorIcons.CreateRoundedRect(glowRect, 9.5f);
            using var glowPen = new Pen(Color.FromArgb((int)(_focusT * 75f), 129, 140, 248), 2.2f);
            g.DrawPath(glowPen, glowPath);
        }

        var baseBorder = ColorLerp.Lerp(BorderIdle, BorderHover, _hoverT);
        var border = ColorLerp.Lerp(baseBorder, BorderFocus, _focusT);
        using var pen = new Pen(border, 1.25f + _focusT * 0.45f);
        g.DrawPath(pen, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) FrameScheduler.Unsubscribe(_frameCb);
        base.Dispose(disposing);
    }
}

public sealed class ModernPillGroup : Control
{
    private static readonly Color PillNormal = Color.FromArgb(35, 38, 54);
    private static readonly Color PillHover = Color.FromArgb(48, 53, 74);
    private static readonly Color PillSelected = Color.FromArgb(99, 102, 241);
    private static readonly Color PillSelectedGlow = Color.FromArgb(124, 127, 252);
    private static readonly Color PillBorder = Color.FromArgb(54, 59, 82);
    private static readonly Color PillSelectedBorder = Color.FromArgb(165, 175, 255);

    private readonly string[] _items;
    private readonly int _columns;
    private readonly int _pillHeight;
    private readonly int _gap;
    private readonly Rectangle[] _rects;
    private readonly float[] _hoverT;
    private readonly Func<float, bool> _frameCb;
    private SpringFloat _selX = new(0f, 380f, 36f);
    private SpringFloat _selY = new(0f, 380f, 36f);
    private bool _selInitialized;
    private int _selectedIndex;
    private int _hoverIndex = -1;
    private int _pressIndex = -1;
    private float _pressT;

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
                if (_selInitialized && _rects[value].Width > 0)
                {
                    _selX.Target = _rects[value].X;
                    _selY.Target = _rects[value].Y;
                    if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb);
                }
                Invalidate();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public string SelectedItem => _items[_selectedIndex];

    public ModernPillGroup(string[] items, int initialIndex, int columns, int pillHeight = 29, int gap = 7)
    {
        _items = items;
        _columns = columns;
        _pillHeight = pillHeight;
        _gap = gap;
        _selectedIndex = Math.Clamp(initialIndex, 0, items.Length - 1);
        _rects = new Rectangle[items.Length];
        _hoverT = new float[items.Length];

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint |
            ControlStyles.Selectable,
            true);

        TabStop = true;
        Cursor = Cursors.Hand;
        BackColor = Color.FromArgb(26, 28, 40);
        Font = new Font("Segoe UI", 8.8F, FontStyle.Bold);

        var rows = (int)Math.Ceiling(items.Length / (double)columns);
        Height = rows * pillHeight + (rows - 1) * gap;

        _frameCb = OnFrame;

        void LayoutPills()
        {
            var colW = (Width - (columns - 1) * gap) / columns;
            for (var i = 0; i < _items.Length; i++)
            {
                var r = i / columns;
                var c = i % columns;
                _rects[i] = new Rectangle(c * (colW + gap), r * (pillHeight + gap), colW, pillHeight);
            }

            if (_rects[_selectedIndex].Width > 0)
            {
                _selX.Snap(_rects[_selectedIndex].X);
                _selY.Snap(_rects[_selectedIndex].Y);
                _selInitialized = true;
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
                if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb);
            }
        };
        MouseLeave += (_, _) =>
        {
            _hoverIndex = -1;
            _pressIndex = -1;
            if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb);
        };
        MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            Focus();
            for (var i = 0; i < _rects.Length; i++)
            {
                if (_rects[i].Contains(e.Location))
                {
                    _pressIndex = i;
                    if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb);
                    break;
                }
            }
        };
        MouseUp += (_, e) =>
        {
            _pressIndex = -1;
            if (IsHandleCreated) FrameScheduler.Subscribe(_frameCb);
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
        KeyDown += (_, e) =>
        {
            var next = e.KeyCode switch
            {
                Keys.Right => Math.Min(_items.Length - 1, _selectedIndex + 1),
                Keys.Left => Math.Max(0, _selectedIndex - 1),
                Keys.Down => Math.Min(_items.Length - 1, _selectedIndex + _columns),
                Keys.Up => Math.Max(0, _selectedIndex - _columns),
                _ => _selectedIndex
            };
            if (next != _selectedIndex)
            {
                SelectedIndex = next;
                e.Handled = true;
            }
        };
    }

    private bool OnFrame(float dt)
    {
        if (IsDisposed || !IsHandleCreated) return false;

        var anyActive = _selX.Step(dt, 0.25f) | _selY.Step(dt, 0.25f);

        var pTarget = _pressIndex >= 0 ? 1f : 0f;
        _pressT = AnimMath.Damp(_pressT, pTarget, 26f, dt);
        if (MathF.Abs(pTarget - _pressT) > 0.008f) anyActive = true;
        else _pressT = pTarget;

        for (var i = 0; i < _hoverT.Length; i++)
        {
            var target = i == _hoverIndex ? 1f : 0f;
            var next = AnimMath.Damp(_hoverT[i], target, 18f, dt);
            if (MathF.Abs(target - next) > 0.008f)
            {
                _hoverT[i] = next;
                anyActive = true;
            }
            else
            {
                _hoverT[i] = target;
            }
        }

        Invalidate();
        return anyActive;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        for (var i = 0; i < _items.Length; i++)
        {
            var r = _rects[i];
            if (r.Width <= 0) continue;

            var pressInset = (i == _pressIndex) ? _pressT * 1.1f : 0f;
            var rectF = new RectangleF(r.X + pressInset, r.Y + pressInset, r.Width - pressInset * 2f, r.Height - pressInset * 2f);

            var bg = ColorLerp.Lerp(PillNormal, PillHover, _hoverT[i]);
            var border = ColorLerp.Lerp(PillBorder, Color.FromArgb(95, 102, 138), _hoverT[i]);

            using var path = VectorIcons.CreateRoundedRect(rectF, 8f);
            using var brush = new SolidBrush(bg);
            using var pen = new Pen(border, 1f);
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }

        if (_selInitialized && _rects[_selectedIndex].Width > 0)
        {
            var colW = _rects[_selectedIndex].Width;
            var pressInset = (_selectedIndex == _pressIndex) ? _pressT * 1.1f : 0f;
            var activeRect = new RectangleF(
                _selX.Value + pressInset,
                _selY.Value + pressInset,
                colW - pressInset * 2f,
                _pillHeight - pressInset * 2f);

            using var activePath = VectorIcons.CreateRoundedRect(activeRect, 8f);
            using var grad = new LinearGradientBrush(activeRect, PillSelectedGlow, PillSelected, LinearGradientMode.Vertical);
            using var borderPen = new Pen(PillSelectedBorder, 1.1f);
            g.FillPath(grad, activePath);
            g.DrawPath(borderPen, activePath);
        }

        for (var i = 0; i < _items.Length; i++)
        {
            var r = _rects[i];
            if (r.Width <= 0) continue;

            var isSel = i == _selectedIndex;
            var fg = isSel
                ? Color.White
                : ColorLerp.Lerp(Color.FromArgb(206, 210, 226), Color.White, _hoverT[i] * 0.7f);

            TextRenderer.DrawText(
                g,
                _items[i],
                Font,
                r,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) FrameScheduler.Unsubscribe(_frameCb);
        base.Dispose(disposing);
    }
}
