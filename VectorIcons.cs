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

    /// <summary>
    /// Creates a graceful 4-point AI sparkle path using smooth cubic Bezier curves.
    /// </summary>
    public static GraphicsPath CreateSparklePath(float cx, float cy, float radius)
    {
        var path = new GraphicsPath();
        var r = Math.Max(1f, radius);
        var c = r * 0.17f;

        var top = new PointF(cx, cy - r);
        var right = new PointF(cx + r, cy);
        var bottom = new PointF(cx, cy + r);
        var left = new PointF(cx - r, cy);

        path.AddBezier(top, new PointF(cx + c, cy - c), new PointF(cx + c, cy - c), right);
        path.AddBezier(right, new PointF(cx + c, cy + c), new PointF(cx + c, cy + c), bottom);
        path.AddBezier(bottom, new PointF(cx - c, cy + c), new PointF(cx - c, cy + c), left);
        path.AddBezier(left, new PointF(cx - c, cy - c), new PointF(cx - c, cy - c), top);
        path.CloseFigure();
        return path;
    }

    public static void DrawFourPointStar(Graphics g, float cx, float cy, float outerRadius, Color color)
    {
        if (color.A <= 2 || outerRadius <= 0.4f) return;

        // Soft ambient radial aura behind larger stars
        if (outerRadius >= 4f)
        {
            var auraR = outerRadius * 1.65f;
            using var auraPath = new GraphicsPath();
            auraPath.AddEllipse(cx - auraR, cy - auraR, auraR * 2f, auraR * 2f);
            using var auraBrush = new PathGradientBrush(auraPath)
            {
                CenterColor = Color.FromArgb((int)(color.A * 0.28f), color),
                SurroundColors = [Color.FromArgb(0, color)]
            };
            g.FillPath(auraBrush, auraPath);
        }

        // Smooth pearlescent radial gradient from bright white-tinted core to rich tip color
        using var path = CreateSparklePath(cx, cy, outerRadius);
        var coreColor = Color.FromArgb(
            color.A,
            Math.Min(255, color.R + 125),
            Math.Min(255, color.G + 125),
            Math.Min(255, color.B + 125));

        using var pgb = new PathGradientBrush(path)
        {
            CenterPoint = new PointF(cx, cy),
            CenterColor = coreColor,
            SurroundColors = [color]
        };
        g.FillPath(pgb, path);
    }

    public static void DrawOrbitingStarCluster(Graphics g, float cx, float cy, float phase, Color primary, Color secondary, Color tertiary, float scale = 1f)
    {
        var centerR = (6.6f + MathF.Sin(phase * 1.4f) * 0.65f) * scale;
        DrawFourPointStar(g, cx, cy, centerR, primary);

        var orbitR = 11.2f * scale;
        for (var i = 0; i < 3; i++)
        {
            var a = phase + i * (MathF.PI * 2f / 3f);
            var sx = cx + MathF.Cos(a) * orbitR;
            var sy = cy + MathF.Sin(a) * orbitR;
            var twinkle = 0.78f + 0.22f * MathF.Sin(phase * 1.8f + i * 2.1f);
            var smallR = 2.9f * twinkle * scale;
            var baseCol = i switch
            {
                0 => secondary,
                1 => tertiary,
                _ => primary
            };
            var col = Color.FromArgb((int)(baseCol.A * (0.65f + 0.35f * twinkle)), baseCol);
            DrawFourPointStar(g, sx, sy, smallR, col);
        }
    }

    public static void DrawTwinklingStarCluster(Graphics g, float x, float y, float phase, Color primary, Color secondary)
    {
        var s1 = 6.8f + MathF.Sin(phase) * 0.8f;
        var s2 = 3.6f + MathF.Cos(phase * 1.4f) * 0.65f;
        var s3 = 2.5f + MathF.Sin(phase * 1.8f + 1.2f) * 0.45f;

        DrawFourPointStar(g, x + 7, y + 8, s1, primary);
        DrawFourPointStar(g, x + 15.5f, y + 3.2f, s2, secondary);
        DrawFourPointStar(g, x + 17f, y + 12.8f, s3, Color.FromArgb(210, primary));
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

    public static void DrawGearIcon(Graphics g, float cx, float cy, float radius, Color color)
    {
        if (color.A <= 2 || radius <= 1f) return;

        using var pen = new Pen(color, 1.45f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        // 6 gear teeth
        var innerR = radius * 0.66f;
        var outerR = radius;
        for (var i = 0; i < 6; i++)
        {
            var angle = i * (MathF.PI / 3f);
            var cos = MathF.Cos(angle);
            var sin = MathF.Sin(angle);
            g.DrawLine(pen, cx + cos * innerR, cy + sin * innerR, cx + cos * outerR, cy + sin * outerR);
        }

        // Outer ring & center hole
        var ringR = radius * 0.62f;
        g.DrawEllipse(pen, cx - ringR, cy - ringR, ringR * 2f, ringR * 2f);
        var dotR = radius * 0.22f;
        using var dotBrush = new SolidBrush(color);
        g.FillEllipse(dotBrush, cx - dotR, cy - dotR, dotR * 2f, dotR * 2f);
    }
}
