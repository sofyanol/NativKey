using System.Drawing.Drawing2D;

namespace QuickTranslateAI;

public sealed class GuideForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(17, 18, 26);
    private static readonly Color HeaderBg = Color.FromArgb(22, 23, 34);
    private static readonly Color CardBg = Color.FromArgb(26, 28, 40);
    private static readonly Color CardBorder = Color.FromArgb(46, 50, 72);
    private static readonly Color InputBg = Color.FromArgb(38, 41, 56);
    private static readonly Color InputHover = Color.FromArgb(54, 58, 78);
    private static readonly Color AccentPrimary = Color.FromArgb(99, 102, 241);
    private static readonly Color AccentHover = Color.FromArgb(124, 127, 252);
    private static readonly Color AuroraCyan = Color.FromArgb(56, 189, 248);
    private static readonly Color ProGold = Color.FromArgb(245, 180, 66);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 250);
    private static readonly Color TextMuted = Color.FromArgb(164, 171, 194);

    private readonly Panel _scrollHost;
    private readonly SmoothButton _langToggleBtn;
    private readonly Label _headerTitle;
    private readonly Label _headerSub;
    private readonly SmoothButton _closeBtn;
    private readonly Func<float, bool> _frameCb;
    private bool _isArabic = true;
    private float _starPhase;

    public GuideForm(string hotkey)
    {
        Text = "NativKey — Guide";
        AutoScaleMode = AutoScaleMode.Dpi;
        var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(640, Math.Min(650, workArea.Height - 60));
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        DoubleBuffered = true;
        BackColor = BgDark;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5F);
        Opacity = 0;

        try
        {
            if (Environment.ProcessPath is { } exe)
            {
                Icon = Icon.ExtractAssociatedIcon(exe);
            }
        }
        catch { }

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 68,
            BackColor = HeaderBg,
            Padding = new Padding(54, 12, 18, 10)
        };
        header.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            VectorIcons.DrawTwinklingStarCluster(e.Graphics, 20, 18, _starPhase, AuroraCyan, ProGold);
            using var pen = new Pen(CardBorder, 1);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        _langToggleBtn = new SmoothButton("English")
        {
            Dock = DockStyle.Right,
            Width = 86,
            NormalColor = InputBg,
            HoverColor = InputHover,
            TextColor = AuroraCyan,
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            Margin = new Padding(8, 6, 0, 6)
        };
        _langToggleBtn.Click += (_, _) =>
        {
            _isArabic = !_isArabic;
            RebuildContent(hotkey);
        };

        var titleStack = new Panel { Dock = DockStyle.Fill, BackColor = HeaderBg };
        _headerTitle = new Label
        {
            Dock = DockStyle.Top,
            Height = 26,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold),
            ForeColor = TextPrimary,
            UseMnemonic = false
        };
        _headerSub = new Label
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 8.6F),
            ForeColor = TextMuted,
            UseMnemonic = false
        };
        titleStack.Controls.Add(_headerSub);
        titleStack.Controls.Add(_headerTitle);

        var langBtnHost = new Panel { Dock = DockStyle.Right, Width = 92, Padding = new Padding(4, 7, 0, 7), BackColor = HeaderBg };
        langBtnHost.Controls.Add(_langToggleBtn);
        header.Controls.Add(titleStack);
        header.Controls.Add(langBtnHost);

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            BackColor = HeaderBg,
            Padding = new Padding(18, 10, 18, 10)
        };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(CardBorder, 1);
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };

        _closeBtn = new SmoothButton("حسناً")
        {
            Dock = DockStyle.Right,
            Width = 116,
            NormalColor = AccentPrimary,
            HoverColor = AccentHover,
            TextColor = Color.White,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
        };
        _closeBtn.Click += (_, _) => Close();
        footer.Controls.Add(_closeBtn);

        _scrollHost = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = BgDark,
            Padding = new Padding(18, 14, 18, 14)
        };

        Controls.Add(_scrollHost);
        Controls.Add(footer);
        Controls.Add(header);

        _frameCb = dt =>
        {
            if (IsDisposed || !IsHandleCreated) return false;
            if (Opacity < 1.0) Opacity = Math.Min(1.0, Opacity + dt * 8.0);
            _starPhase += dt * 4.2f;
            header.Invalidate(new Rectangle(12, 12, 36, 36));
            return true;
        };
        Shown += (_, _) => FrameScheduler.Subscribe(_frameCb);

        RebuildContent(hotkey);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.EnableDarkTitleBar(Handle);
        NativeMethods.EnableRoundedCorners(Handle);
    }

    private void RebuildContent(string hotkey)
    {
        var hk = string.IsNullOrWhiteSpace(hotkey) ? "Ctrl+Alt+T" : hotkey;
        _scrollHost.SuspendLayout();
        _scrollHost.Controls.Clear();

        if (_isArabic)
        {
            _headerTitle.Text = "دليل استخدام NativKey";
            _headerSub.Text = "كل ميزات الأداة واختصاراتها في مكان واحد";
            _langToggleBtn.Text = "English";
            _closeBtn.Text = "فهمت";

            var cards = new (string Title, string Body, Color Accent)[]
            {
                ("1. الاختصار الذكي الواحد (" + hk + ")",
                 "• أثناء الكتابة بلغتك الأم (في واتساب، ديسكورد، المتصفح، إلخ): اضغط الاختصار ليتم ترجمة النص واستبداله مباشرة في مكانه.\n" +
                 "• أثناء القراءة بلغة أجنبية: ظلل أي كلمة أو فقرة واضغط نفس الاختصار ليفتح لك Smart Reader العائم بالترجمة الفورية (Streaming).",
                 AuroraCyan),

                ("2. معرفة نبرة الترجمة (عامية ✦ Casual مقابل احترافية ✦ Pro)",
                 "• اللون الأزرق السماوي (✦ Casual) = ترجمة طبيعية عامية وسلسة للمحادثات اليومية.\n" +
                 "• اللون الذهبي (✦ Pro) = ترجمة احترافية رسمية للإيميلات والعمل.\n" +
                 "• تظهر النبرة بوضوح داخل بطاقة القارئ وفي شريط التحميل العائم، ويمكنك التبديل بينها بضغطة واحدة داخل القارئ.",
                 ProGold),

                ("3. أزرار التحكم داخل القارئ العائم (Smart Reader)",
                 "• مرّر الماوس على بطاقة الترجمة ليظهر شريط التحكم:\n" +
                 "  - ✦ Casual / ✦ Pro: يعيد الترجمة فوراً بالنبرة الأخرى.\n" +
                 "  - Copy (أو Ctrl+C): ينسخ الترجمة مع تأكيد أخضر.\n" +
                 "  - Pin: يثبّت البطاقة فوق النوافذ حتى لا تختفي عند النقر خارجها.\n" +
                 "  - ⚙: يفتح الإعدادات مباشرة.\n" +
                 "• يمكنك سحب البطاقة بزر الماوس الأيسر أو الأيمن، وإغلاقها بـ Esc.",
                 AccentPrimary),

                ("4. السرعة، الكاش الذكي، وسجل الترجمات",
                 "• الكاش الفوري (0ms): أي نص ترجمته مسبقاً يظهر فوراً بدون انتظار أو استهلاك API.\n" +
                 "• سجل الترجمات (Recent Translations): كليك يمين على أيقونة البرنامج بجانب الساعة لنسخ آخر 15 ترجمة أو تبديل اللغات (Swap) بضغطة واحدة.",
                 Color.FromArgb(52, 211, 153))
            };

            AddGuideCards(cards, rtl: true);
        }
        else
        {
            _headerTitle.Text = "NativKey — Quick Guide";
            _headerSub.Text = "Everything you can do with NativKey in seconds";
            _langToggleBtn.Text = "العربية";
            _closeBtn.Text = "Got it";

            var cards = new (string Title, string Body, Color Accent)[]
            {
                ($"1. Single Smart Shortcut ({hk})",
                 "• Writing in your Native language: press the shortcut in any text field (WhatsApp, Discord, Browser, etc.) to translate and replace in-place.\n" +
                 "• Reading a foreign language: highlight any word or paragraph and press the same shortcut to open the live-streaming Smart Reader.",
                 AuroraCyan),

                ("2. Casual (✦ Casual) vs Professional (✦ Pro) Tone",
                 "• Cyan Glow (✦ Casual) = Natural, everyday phrasing.\n" +
                 "• Gold Glow (✦ Pro) = Polished, formal business writing.\n" +
                 "• Your active tone is always visible on the Reader card and loading capsule, and you can switch tones live with one click.",
                 ProGold),

                ("3. Floating Smart Reader Controls",
                 "• Hover the Reader card to expand the mini action pill:\n" +
                 "  - ✦ Casual / ✦ Pro: Re-translate instantly in the other tone.\n" +
                 "  - Copy (or Ctrl+C): Copy translation with instant feedback.\n" +
                 "  - Pin: Keep the card floating on top even when clicking outside.\n" +
                 "  - ⚙: Jump straight into Settings.\n" +
                 "• Drag the card with left or right mouse button; press Esc to close.",
                 AccentPrimary),

                ("4. Instant Cache & Tray History",
                 "• 0ms Repeat Cache: Previously translated phrases open instantaneously without using API quota.\n" +
                 "• Right-click the tray icon for Recent Translations (last 15) and 1-click Language Swap.",
                 Color.FromArgb(52, 211, 153))
            };

            AddGuideCards(cards, rtl: false);
        }

        _scrollHost.ResumeLayout(true);
    }

    private void AddGuideCards((string Title, string Body, Color Accent)[] cards, bool rtl)
    {
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = cards.Length,
            BackColor = BgDark
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var titleFont = new Font(rtl ? "Segoe UI" : "Segoe UI", 10F, FontStyle.Bold);
        var bodyFont = new Font(rtl ? "Segoe UI" : "Segoe UI", 9.2F);

        for (var i = 0; i < cards.Length; i++)
        {
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var (title, body, accent) = cards[i];

            var card = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = CardBg,
                Padding = new Padding(15, 11, 15, 11),
                Margin = new Padding(0, 0, 0, 10),
                RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No
            };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            card.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = VectorIcons.CreateRoundedRect(new RectangleF(0.5f, 0.5f, card.Width - 2f, card.Height - 2f), 11f);
                using var pen = new Pen(CardBorder, 1f);
                e.Graphics.DrawPath(pen, path);

                // Accent bar on leading edge
                var barX = rtl ? card.Width - 4.5f : 1.5f;
                using var barBrush = new SolidBrush(accent);
                e.Graphics.FillRectangle(barBrush, barX, 10f, 3f, Math.Max(12f, card.Height - 20f));
            };

            var tLbl = new Label
            {
                Text = title,
                Font = titleFont,
                ForeColor = accent,
                AutoSize = true,
                Dock = DockStyle.Fill,
                UseMnemonic = false,
                Margin = new Padding(0, 0, 0, 5)
            };
            var bLbl = new Label
            {
                Text = body,
                Font = bodyFont,
                ForeColor = TextPrimary,
                AutoSize = true,
                MaximumSize = new Size(550, 0),
                Dock = DockStyle.Fill,
                UseMnemonic = false,
                Margin = new Padding(0)
            };

            card.Controls.Add(tLbl, 0, 0);
            card.Controls.Add(bLbl, 0, 1);
            stack.Controls.Add(card, 0, i);
        }

        _scrollHost.Controls.Add(stack);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) FrameScheduler.Unsubscribe(_frameCb);
        base.Dispose(disposing);
    }
}
