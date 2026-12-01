using System.Drawing.Drawing2D;

namespace QuickTranslateAI;

internal static class VectorIcons
{
    public static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(bounds);
            return path;
        }

        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void DrawFourPointStar(Graphics g, float cx, float cy, float outerRadius, Color color)
    {
        var inner = outerRadius * 0.28f;
        var pts = new PointF[8];
        for (var i = 0; i < 8; i++)
        {
            var angle = i * MathF.PI / 4f - MathF.PI / 2f;
            var r = (i % 2 == 0) ? outerRadius : inner;
            pts[i] = new PointF(cx + MathF.Cos(angle) * r, cy + MathF.Sin(angle) * r);
        }

        using var path = new GraphicsPath();
        path.AddClosedCurve(pts, 0.22f);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void DrawTwinklingStarCluster(Graphics g, float x, float y, float phase, Color primary, Color secondary)
    {
        var s1 = 6.2f + MathF.Sin(phase) * 1.1f;
        var s2 = 3.2f + MathF.Cos(phase * 1.4f) * 0.8f;
        var s3 = 2.2f + MathF.Sin(phase * 1.8f + 1.2f) * 0.6f;

        DrawFourPointStar(g, x + 7, y + 8, s1, primary);
        DrawFourPointStar(g, x + 15, y + 3.5f, s2, secondary);
        DrawFourPointStar(g, x + 16.5f, y + 12.5f, s3, Color.FromArgb(190, primary));
    }

    public static void DrawCheckmark(Graphics g, float x, float y, float size, Color color, float progress = 1f)
    {
        progress = Math.Clamp(progress, 0f, 1f);
        if (progress <= 0.01f) return;

        using var pen = new Pen(color, 2.1f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        var p0 = new PointF(x, y + size * 0.52f);
        var p1 = new PointF(x + size * 0.36f, y + size * 0.86f);
        var p2 = new PointF(x + size, y + size * 0.16f);

        if (progress < 0.42f)
        {
            var t = progress / 0.42f;
            var mid = new PointF(p0.X + (p1.X - p0.X) * t, p0.Y + (p1.Y - p0.Y) * t);
            g.DrawLine(pen, p0, mid);
        }
        else
        {
            var t = (progress - 0.42f) / 0.58f;
            var end = new PointF(p1.X + (p2.X - p1.X) * t, p1.Y + (p2.Y - p1.Y) * t);
            g.DrawLines(pen, [p0, p1, end]);
        }
    }

    public static void DrawWarningDot(Graphics g, float x, float y, float size, Color color)
    {
        using var brush = new SolidBrush(Color.FromArgb(40, color));
        g.FillEllipse(brush, x, y, size, size);
        using var pen = new Pen(color, 1.5f);
        g.DrawEllipse(pen, x, y, size, size);
        using var markPen = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var cx = x + size / 2f;
        g.DrawLine(markPen, cx, y + size * 0.27f, cx, y + size * 0.56f);
        using var dotBrush = new SolidBrush(color);
        g.FillEllipse(dotBrush, cx - 1f, y + size * 0.70f, 2f, 2f);
    }

    public static void DrawCloseCross(Graphics g, float cx, float cy, float radius, Color color)
    {
        using var pen = new Pen(color, 1.6f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawLine(pen, cx - radius, cy - radius, cx + radius, cy + radius);
        g.DrawLine(pen, cx + radius, cy - radius, cx - radius, cy + radius);
    }
}
