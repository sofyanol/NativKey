using System.Drawing.Drawing2D;

namespace QuickTranslateAI;

public sealed class FloatingStatusForm : Form
{
    private readonly Label _label;
    private readonly System.Windows.Forms.Timer _hideTimer;
    private Color _borderColor = Color.FromArgb(56, 58, 66);

    public FloatingStatusForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(30, 31, 34);
        ForeColor = Color.FromArgb(236, 238, 242);
        Size = new Size(220, 40);
        RightToLeft = RightToLeft.No;
        RightToLeftLayout = false;

        _label = new Label
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5F),
            ForeColor = Color.FromArgb(226, 228, 234),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            Padding = new Padding(16, 0, 16, 0)
        };
        Controls.Add(_label);

        _hideTimer = new System.Windows.Forms.Timer();
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            Hide();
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
        using var path = CreateRoundedRect(new Rectangle(0, 0, Width, Height), 18);
        Region = new Region(path);
    }

    private void OnPillPaint(object? sender, PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = CreateRoundedRect(rect, 18);
        using var pen = new Pen(_borderColor, 1.2f);
        e.Graphics.DrawPath(pen, path);
    }

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void ShowStatus(string text, Color borderColor, Color? _unused = null, Point? anchor = null, int autoHideMs = 0)
    {
        _hideTimer.Stop();
        _borderColor = borderColor;
        _label.Text = text;

        var preferredWidth = Math.Clamp(TextRenderer.MeasureText(text, _label.Font).Width + 42, 175, 440);
        Size = new Size(preferredWidth, 40);

        var pos = anchor ?? Cursor.Position;
        var screen = Screen.FromPoint(pos).WorkingArea;
        var x = Math.Clamp(pos.X - Width / 2, screen.Left + 12, screen.Right - Width - 12);
        var y = Math.Clamp(pos.Y - Height - 16, screen.Top + 12, screen.Bottom - Height - 12);
        Location = new Point(x, y);

        if (!Visible)
        {
            Show();
        }

        Invalidate();

        if (autoHideMs > 0)
        {
            _hideTimer.Interval = autoHideMs;
            _hideTimer.Start();
        }
    }

    public void HideImmediate()
    {
        _hideTimer.Stop();
        if (Visible)
        {
            Hide();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hideTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
