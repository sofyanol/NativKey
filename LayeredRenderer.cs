using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace QuickTranslateAI;

internal static class LayeredRenderer
{
    public static void ApplyBitmap(Form form, Bitmap bitmap, byte masterAlpha = 255)
    {
        if (!form.IsHandleCreated) return;

        var screenDc = NativeMethods.GetDC(0);
        var memDc = NativeMethods.CreateCompatibleDC(screenDc);
        var hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
        var oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

        try
        {
            var size = new NativeMethods.SIZE { cx = bitmap.Width, cy = bitmap.Height };
            var pointSource = new NativeMethods.POINT { x = 0, y = 0 };
            var topPos = new NativeMethods.POINT { x = form.Left, y = form.Top };
            var blend = new NativeMethods.BLENDFUNCTION
            {
                BlendOp = NativeMethods.AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = masterAlpha,
                AlphaFormat = NativeMethods.AC_SRC_ALPHA
            };

            NativeMethods.UpdateLayeredWindow(
                form.Handle,
                screenDc,
                ref topPos,
                ref size,
                memDc,
                ref pointSource,
                0,
                ref blend,
                NativeMethods.ULW_ALPHA);
        }
        finally
        {
            NativeMethods.SelectObject(memDc, oldBitmap);
            NativeMethods.DeleteObject(hBitmap);
            NativeMethods.DeleteDC(memDc);
            NativeMethods.ReleaseDC(0, screenDc);
        }
    }

    public static void DrawSoftShadowAndSurface(
        Graphics g,
        RectangleF surfaceRect,
        float radius,
        Color surfaceColor,
        Color borderColor,
        float borderWidth = 1.2f)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        // Soft multi-layer ambient shadow (eliminates all DWM double-border artifacts)
        for (var i = 5; i >= 1; i--)
        {
            var expand = i * 2.0f;
            var shadowRect = new RectangleF(
                surfaceRect.X - expand * 0.5f,
                surfaceRect.Y + i * 1.1f,
                surfaceRect.Width + expand,
                surfaceRect.Height + expand * 0.85f);
            using var shadowPath = VectorIcons.CreateRoundedRect(shadowRect, radius + expand * 0.4f);
            using var shadowBrush = new SolidBrush(Color.FromArgb(14 - i * 2, 0, 0, 0));
            g.FillPath(shadowBrush, shadowPath);
        }

        // Main dark surface
        using var surfacePath = VectorIcons.CreateRoundedRect(surfaceRect, radius);
        using var surfaceBrush = new SolidBrush(surfaceColor);
        g.FillPath(surfaceBrush, surfacePath);

        // Crisp subtle border
        using var borderPen = new Pen(borderColor, borderWidth);
        g.DrawPath(borderPen, surfacePath);

        // Subtle top glass edge highlight
        using var sheenPen = new Pen(Color.FromArgb(24, 255, 255, 255), 1f);
        var inset = Math.Min(radius, surfaceRect.Width / 3f);
        g.DrawLine(
            sheenPen,
            surfaceRect.Left + inset,
            surfaceRect.Top + 1.2f,
            surfaceRect.Right - inset,
            surfaceRect.Top + 1.2f);
    }

    public static void DrawTextAlphaSafe(
        Graphics g,
        string text,
        Font font,
        Color color,
        RectangleF bounds,
        StringAlignment align = StringAlignment.Near,
        StringAlignment lineAlign = StringAlignment.Center)
    {
        using var brush = new SolidBrush(color);
        using var sf = new StringFormat
        {
            Alignment = align,
            LineAlignment = lineAlign,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        g.DrawString(text, font, brush, bounds, sf);
    }
}
