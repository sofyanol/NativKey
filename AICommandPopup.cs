using System.Drawing.Drawing2D;

namespace QuickTranslateAI;

public sealed record PopupDecision(TranslationStyle Style, string Text, bool PasteBack);

public sealed class AICommandPopup : Form
{
    private static readonly Color CardBg = Color.FromArgb(30, 31, 34);
    private static readonly Color BorderColor = Color.FromArgb(56, 58, 66);
    private static readonly Color MutedText = Color.FromArgb(156, 163, 175);
    private static readonly Color CoralAccent = Color.FromArgb(224, 122, 95);
    private static readonly Color CoralHover = Color.FromArgb(236, 138, 111);

    private readonly TaskCompletionSource<PopupDecision?> _tcs = new();
    private readonly TextBox _inputBox;
    private readonly Label _modeToggleLabel;
    private readonly Panel _sendButton;
    private readonly bool _hasTargetText;
    private TranslationStyle _selectedStyle = TranslationStyle.Casual;
    private bool _sendHovered;
    private bool _completed;
    private bool _readyForDeactivate;

    public AICommandPopup(Point cursorPos, string? capturedText, string modelName)
    {
        _hasTargetText = !string.IsNullOrWhiteSpace(capturedText);

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = CardBg;
        ForeColor = Color.FromArgb(236, 238, 242);
        Size = new Size(500, 126);
        Padding = new Padding(18, 14, 18, 12);
        KeyPreview = true;
        RightToLeft = RightToLeft.No;
        RightToLeftLayout = false;

        var screen = Screen.FromPoint(cursorPos).WorkingArea;
        var x = Math.Clamp(cursorPos.X - Width / 2, screen.Left + 12, screen.Right - Width - 12);
        var y = Math.Clamp(cursorPos.Y + 14, screen.Top + 12, screen.Bottom - Height - 12);
        Location = new Point(x, y);

        _inputBox = new TextBox
        {
            Multiline = true,
            BorderStyle = BorderStyle.None,
            BackColor = CardBg,
            ForeColor = Color.FromArgb(241, 243, 247),
            Font = new Font("Segoe UI", 10.5F),
            Dock = DockStyle.Fill,
            Text = capturedText?.Trim() ?? string.Empty,
            PlaceholderText = "Type or paste text to translate (Enter to send)..."
        };

        var bottomBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 36,
            BackColor = CardBg,
            Padding = new Padding(0, 4, 0, 0)
        };

        _sendButton = new Panel
        {
            Size = new Size(32, 32),
            Dock = DockStyle.Right,
            BackColor = CardBg,
            Cursor = Cursors.Hand
        };
        _sendButton.Paint += PaintSendCircle;
        _sendButton.MouseEnter += (_, _) => { _sendHovered = true; _sendButton.Invalidate(); };
        _sendButton.MouseLeave += (_, _) => { _sendHovered = false; _sendButton.Invalidate(); };
        _sendButton.Click += (_, _) => Submit(_selectedStyle);

        var controlsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = CardBg,
            Padding = new Padding(0, 4, 0, 0)
        };

        var modelLabel = new Label
        {
            Text = $"✦  {modelName}",
            Font = new Font("Segoe UI", 9F),
            ForeColor = MutedText,
            AutoSize = true,
            Margin = new Padding(0, 3, 14, 0)
        };

        _modeToggleLabel = new Label
        {
            Text = "Casual ⌄",
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(215, 220, 232),
            AutoSize = true,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 3, 12, 0)
        };
        _modeToggleLabel.Click += (_, _) => ToggleStyle();
        _modeToggleLabel.MouseEnter += (_, _) => _modeToggleLabel.ForeColor = Color.White;
        _modeToggleLabel.MouseLeave += (_, _) => _modeToggleLabel.ForeColor = Color.FromArgb(215, 220, 232);

        controlsFlow.Controls.Add(modelLabel);
        controlsFlow.Controls.Add(_modeToggleLabel);

        bottomBar.Controls.Add(controlsFlow);
        bottomBar.Controls.Add(_sendButton);

        Controls.Add(_inputBox);
        Controls.Add(bottomBar);

        Paint += OnCardPaint;
        SizeChanged += (_, _) => UpdateRoundedRegion();

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Complete(null);
            }
            else if (e.KeyCode == Keys.Tab)
            {
                e.SuppressKeyPress = true;
                ToggleStyle();
            }
            else if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                Submit(_selectedStyle);
            }
            else if (_hasTargetText && e.KeyCode is Keys.D1 or Keys.NumPad1)
            {
                e.SuppressKeyPress = true;
                Submit(TranslationStyle.Casual);
            }
            else if (_hasTargetText && e.KeyCode is Keys.D2 or Keys.NumPad2)
            {
                e.SuppressKeyPress = true;
                Submit(TranslationStyle.Professional);
            }
        };

        Deactivate += (_, _) =>
        {
            if (_readyForDeactivate)
            {
                Complete(null);
            }
        };
    }

    private void ToggleStyle()
    {
        _selectedStyle = _selectedStyle == TranslationStyle.Casual
            ? TranslationStyle.Professional
            : TranslationStyle.Casual;

        _modeToggleLabel.Text = _selectedStyle == TranslationStyle.Casual
            ? "Casual ⌄"
            : "Professional ⌄";
    }

    private void PaintSendCircle(object? sender, PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var circleRect = new Rectangle(1, 1, 29, 29);
        using var brush = new SolidBrush(_sendHovered ? CoralHover : CoralAccent);
        e.Graphics.FillEllipse(brush, circleRect);

        using var pen = new Pen(Color.FromArgb(24, 24, 28), 2f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        e.Graphics.DrawLine(pen, 15.5f, 21f, 15.5f, 10f);
        e.Graphics.DrawLine(pen, 10.5f, 14.5f, 15.5f, 9.5f);
        e.Graphics.DrawLine(pen, 20.5f, 14.5f, 15.5f, 9.5f);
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

    private void OnCardPaint(object? sender, PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = CreateRoundedRect(rect, 18);
        using var pen = new Pen(BorderColor, 1.2f);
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

    public async Task<PopupDecision?> PickAsync()
    {
        Show();
        Activate();
        _inputBox.Focus();
        _inputBox.SelectionStart = _inputBox.TextLength;

        await Task.Delay(150);
        _readyForDeactivate = true;
        return await _tcs.Task;
    }

    private void Submit(TranslationStyle style)
    {
        var text = _inputBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            _inputBox.Focus();
            return;
        }

        Complete(new PopupDecision(style, text, PasteBack: _hasTargetText));
    }

    private void Complete(PopupDecision? result)
    {
        if (_completed) return;
        _completed = true;
        _tcs.TrySetResult(result);
        Close();
    }
}
