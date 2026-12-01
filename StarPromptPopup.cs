using System.Drawing.Drawing2D;

namespace QuickTranslateAI;

public sealed class StarPromptPopup : Form
{
    private static readonly Color CardBg = Color.FromArgb(26, 27, 32);
    private static readonly Color ChipBg = Color.FromArgb(35, 37, 44);
    private static readonly Color BorderColor = Color.FromArgb(54, 57, 68);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 248);
    private static readonly Color TextMuted = Color.FromArgb(156, 163, 175);
    private static readonly Color StarPrimary = Color.FromArgb(236, 148, 118);
    private static readonly Color StarSecondary = Color.FromArgb(165, 180, 252);
    private static readonly Color CasualBg = Color.FromArgb(224, 122, 95);
    private static readonly Color CasualHover = Color.FromArgb(237, 138, 110);
    private static readonly Color ProBg = Color.FromArgb(39, 42, 51);
    private static readonly Color ProHover = Color.FromArgb(52, 57, 69);

    private readonly TaskCompletionSource<TranslationStyle?> _tcs = new();
    private readonly string _previewText;
    private readonly string _charLabel;
    private readonly System.Windows.Forms.Timer _animTimer;
    private NativeMethods.PopupKeyInterceptor? _keyHook;

    private readonly Rectangle _closeRect = new(310, 12, 24, 24);
    private readonly Rectangle _casualRect = new(16, 86, 150, 34);
    private readonly Rectangle _proRect = new(176, 86, 154, 34);

    private readonly int _targetY;
    private float _starPhase;
    private int _hoverTarget; // 0=none, 1=casual, 2=pro, 3=close
    private bool _closing;
    private bool _completed;
    private DateTime _animStart;
    private enum AnimState { Entering, Idle, Exiting }
    private AnimState _animState = AnimState.Entering;

    public StarPromptPopup(Point cursorPos, string selectedText)
    {
        var singleLine = string.Join(" ", selectedText
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        _previewText = singleLine.Length > 48 ? singleLine[..48] + "..." : singleLine;
        _charLabel = $"{selectedText.Length} chars";

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = CardBg;
        Size = new Size(346, 134);
        Opacity = 0;

        var screen = Screen.FromPoint(cursorPos).WorkingArea;
        var x = Math.Clamp(cursorPos.X - Width / 2, screen.Left + 14, screen.Right - Width - 14);
        var y = Math.Clamp(cursorPos.Y + 18, screen.Top + 14, screen.Bottom - Height - 14);
        _targetY = y;
        Location = new Point(x, y + 12);

        _animStart = DateTime.UtcNow;
        _animTimer = new System.Windows.Forms.Timer { Interval = 15 };
        _animTimer.Tick += OnAnimTick;

        MouseMove += OnCanvasMouseMove;
        MouseLeave += (_, _) =>
        {
            if (_hoverTarget != 0)
            {
                _hoverTarget = 0;
                Cursor = Cursors.Default;
                Invalidate();
            }
        };
        MouseUp += OnCanvasMouseUp;
        SizeChanged += (_, _) => UpdateRoundedRegion();
        Paint += OnCanvasPaint;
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
        using var path = VectorIcons.CreateRoundedRect(new RectangleF(0, 0, Width, Height), 18);
        Region = new Region(path);
    }

    private void OnAnimTick(object? sender, EventArgs e)
    {
        _starPhase += 0.11f;
        var elapsed = (DateTime.UtcNow - _animStart).TotalMilliseconds;

        if (_animState == AnimState.Entering)
        {
            var t = Math.Clamp((float)(elapsed / 190.0), 0f, 1f);
            var ease = 1f - MathF.Pow(1f - t, 3f); // EaseOutCubic
            Opacity = ease * 0.98;
            Top = _targetY + (int)MathF.Round((1f - ease) * 12f);

            if (t >= 1f)
            {
                _animState = AnimState.Idle;
                Opacity = 0.98;
                Top = _targetY;
            }
        }
        else if (_animState == AnimState.Exiting)
        {
            var t = Math.Clamp((float)(elapsed / 140.0), 0f, 1f);
            var ease = t * t * t; // EaseInCubic
            Opacity = (1f - ease) * 0.98;
            Top = _targetY + (int)MathF.Round(ease * 8f);

            if (t >= 1f)
            {
                _animTimer.Stop();
                Close();
                return;
            }
        }

        Invalidate();
    }

    private void OnCanvasMouseMove(object? sender, MouseEventArgs e)
    {
        var next = _casualRect.Contains(e.Location) ? 1
            : _proRect.Contains(e.Location) ? 2
            : _closeRect.Contains(e.Location) ? 3
            : 0;

        if (next != _hoverTarget)
        {
            _hoverTarget = next;
            Cursor = next == 0 ? Cursors.Default : Cursors.Hand;
            Invalidate();
        }
    }

    private void OnCanvasMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        if (_casualRect.Contains(e.Location))
        {
            Finish(TranslationStyle.Casual);
        }
        else if (_proRect.Contains(e.Location))
        {
            Finish(TranslationStyle.Professional);
        }
        else if (_closeRect.Contains(e.Location))
        {
            Finish(null);
        }
    }

    private void OnCanvasPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // Outer glass highlight + border
        using var borderPath = VectorIcons.CreateRoundedRect(new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f), 17.5f);
        using var borderPen = new Pen(BorderColor, 1.2f);
        g.DrawPath(borderPen, borderPath);

        using var sheenPen = new Pen(Color.FromArgb(20, 255, 255, 255), 1f);
        g.DrawLine(sheenPen, 20, 1.5f, Width - 20, 1.5f);

        // Twinkling 4-point star cluster + Title
        VectorIcons.DrawTwinklingStarCluster(g, 15, 13, _starPhase, StarPrimary, StarSecondary);

        using var titleFont = new Font("Segoe UI", 9.8F, FontStyle.Bold);
        TextRenderer.DrawText(
            g,
            "Translate selected text?",
            titleFont,
            new Rectangle(40, 12, 260, 24),
            TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        // Close button
        if (_hoverTarget == 3)
        {
            using var closeBg = VectorIcons.CreateRoundedRect(_closeRect, 6);
            using var closeBrush = new SolidBrush(Color.FromArgb(50, 54, 64));
            g.FillPath(closeBrush, closeBg);
        }
        VectorIcons.DrawCloseCross(g, _closeRect.X + 12f, _closeRect.Y + 12f, 4.2f, _hoverTarget == 3 ? TextPrimary : TextMuted);

        // Selected text preview chip (read-only)
        var chipRect = new RectangleF(16, 44, Width - 32, 32);
        using (var chipPath = VectorIcons.CreateRoundedRect(chipRect, 9))
        using (var chipBrush = new SolidBrush(ChipBg))
        using (var chipPen = new Pen(Color.FromArgb(46, 49, 58), 1f))
        {
            g.FillPath(chipBrush, chipPath);
            g.DrawPath(chipPen, chipPath);
        }

        using var chipFont = new Font("Segoe UI", 9F);
        using var countFont = new Font("Segoe UI", 7.8F);

        var countRect = new Rectangle(Width - 78, 44, 54, 32);
        TextRenderer.DrawText(g, _charLabel, countFont, countRect, TextMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

        var quoteRect = new Rectangle(26, 44, Width - 108, 32);
        TextRenderer.DrawText(
            g,
            $"\"{_previewText}\"",
            chipFont,
            quoteRect,
            Color.FromArgb(215, 220, 230),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        // Casual Button
        DrawActionButton(
            g,
            _casualRect,
            "Casual",
            "1",
            _hoverTarget == 1 ? CasualHover : CasualBg,
            Color.FromArgb(22, 22, 26),
            Color.FromArgb(35, 0, 0, 0),
            Color.FromArgb(28, 28, 32),
            drawStar: true);

        // Professional Button
        DrawActionButton(
            g,
            _proRect,
            "Professional",
            "2",
            _hoverTarget == 2 ? ProHover : ProBg,
            TextPrimary,
            Color.FromArgb(62, 66, 78),
            TextMuted,
            drawStar: false,
            borderColor: Color.FromArgb(62, 66, 78));
    }

    private void DrawActionButton(
        Graphics g,
        Rectangle rect,
        string label,
        string keyHint,
        Color bgColor,
        Color textColor,
        Color badgeBg,
        Color badgeText,
        bool drawStar,
        Color? borderColor = null)
    {
        using var path = VectorIcons.CreateRoundedRect(rect, 10);
        using var brush = new SolidBrush(bgColor);
        g.FillPath(brush, path);

        if (borderColor is not null)
        {
            using var pen = new Pen(borderColor.Value, 1f);
            g.DrawPath(pen, path);
        }

        if (drawStar)
        {
            VectorIcons.DrawFourPointStar(g, rect.X + 20f, rect.Y + rect.Height / 2f, 5.2f, textColor);
        }
        else
        {
            VectorIcons.DrawFourPointStar(g, rect.X + 20f, rect.Y + rect.Height / 2f, 4.5f, StarSecondary);
        }

        using var btnFont = new Font("Segoe UI", 9.2F, FontStyle.Bold);
        TextRenderer.DrawText(
            g,
            label,
            btnFont,
            new Rectangle(rect.X + 30, rect.Y, rect.Width - 62, rect.Height),
            textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        var badgeRect = new RectangleF(rect.Right - 28, rect.Y + 8, 19, 18);
        using var badgePath = VectorIcons.CreateRoundedRect(badgeRect, 5);
        using var badgeBrush = new SolidBrush(badgeBg);
        g.FillPath(badgeBrush, badgePath);

        using var keyFont = new Font("Segoe UI", 7.8F, FontStyle.Bold);
        TextRenderer.DrawText(
            g,
            keyHint,
            keyFont,
            Rectangle.Round(badgeRect),
            badgeText,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    public Task<TranslationStyle?> PickAsync()
    {
        _keyHook = new NativeMethods.PopupKeyInterceptor(key =>
        {
            if (key is Keys.D1 or Keys.NumPad1 or Keys.Return)
            {
                BeginInvoke(() => Finish(TranslationStyle.Casual));
                return true;
            }

            if (key is Keys.D2 or Keys.NumPad2)
            {
                BeginInvoke(() => Finish(TranslationStyle.Professional));
                return true;
            }

            if (key == Keys.Escape)
            {
                BeginInvoke(() => Finish(null));
                return true;
            }

            return false;
        });

        Show();
        _animTimer.Start();
        return _tcs.Task;
    }

    private void Finish(TranslationStyle? result)
    {
        if (_completed) return;
        _completed = true;

        _keyHook?.Dispose();
        _keyHook = null;

        _tcs.TrySetResult(result);

        if (!_closing)
        {
            _closing = true;
            _animState = AnimState.Exiting;
            _animStart = DateTime.UtcNow;
            if (!_animTimer.Enabled)
            {
                _animTimer.Start();
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _keyHook?.Dispose();
            _animTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
