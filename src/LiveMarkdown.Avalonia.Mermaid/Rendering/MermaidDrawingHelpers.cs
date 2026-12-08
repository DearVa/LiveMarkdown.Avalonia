using Avalonia;
using Avalonia.Media;
using Mermaider.Icons;
using AvaloniaPoint = Avalonia.Point;
using MermaidPoint = Mermaider.Models.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Shared geometry helpers for Mermaid renderers that draw Mermaider layout models onto Avalonia.
/// </summary>
/// <remarks>
/// These helpers stay deliberately small: they cover repeated low-level drawing operations, but do
/// not hide diagram-specific layout choices from each renderer.
/// </remarks>
internal static class MermaidDrawingHelpers
{
    private static StreamGeometry? _unitEndArrowGeometry;
    private static StreamGeometry? _unitStartArrowGeometry;
    private static StreamGeometry? _unitTipArrowGeometry;

    /// <summary>
    /// Adds a polyline to an open <see cref="StreamGeometryContext"/>, replacing sharp intermediate
    /// corners with quadratic curves when there is enough segment length.
    /// </summary>
    /// <remarks>
    /// The first and last points remain exact. The effective radius is clamped per corner so short
    /// orthogonal segments do not overshoot or invert.
    /// </remarks>
    public static void BuildRoundedPathContext(StreamGeometryContext context, IReadOnlyList<MermaidPoint> points, double radius)
    {
        context.BeginFigure(new AvaloniaPoint(points[0].X, points[0].Y), isFilled: false);

        if (points.Count == 2)
        {
            context.LineTo(new AvaloniaPoint(points[1].X, points[1].Y));
            return;
        }

        for (var i = 1; i < points.Count - 1; i++)
        {
            var prev = points[i - 1];
            var curr = points[i];
            var next = points[i + 1];

            var dx1 = curr.X - prev.X;
            var dy1 = curr.Y - prev.Y;
            var len1 = Math.Sqrt((dx1 * dx1) + (dy1 * dy1));

            var dx2 = next.X - curr.X;
            var dy2 = next.Y - curr.Y;
            var len2 = Math.Sqrt((dx2 * dx2) + (dy2 * dy2));

            if (len1 < 0.1 || len2 < 0.1)
            {
                context.LineTo(new AvaloniaPoint(curr.X, curr.Y));
                continue;
            }

            var r = Math.Min(radius, Math.Min(len1 / 2, len2 / 2));

            var startX = curr.X - (dx1 / len1 * r);
            var startY = curr.Y - (dy1 / len1 * r);
            var endX = curr.X + (dx2 / len2 * r);
            var endY = curr.Y + (dy2 / len2 * r);

            context.LineTo(new AvaloniaPoint(startX, startY));
            context.QuadraticBezierTo(new AvaloniaPoint(curr.X, curr.Y), new AvaloniaPoint(endX, endY));
        }

        context.LineTo(new AvaloniaPoint(points[^1].X, points[^1].Y));
    }

    /// <summary>
    /// Creates a rounded polyline geometry from Mermaider layout points.
    /// </summary>
    public static StreamGeometry CreateRoundedPath(IReadOnlyList<MermaidPoint> points, double radius)
    {
        var geometry = new StreamGeometry();
        if (points.Count == 0)
        {
            return geometry;
        }

        using (var context = geometry.Open())
        {
            BuildRoundedPathContext(context, points, radius);
        }

        return geometry;
    }

    /// <summary>
    /// Creates a rounded polyline geometry from Avalonia layout points.
    /// </summary>
    public static StreamGeometry CreateRoundedPath(IReadOnlyList<AvaloniaPoint> points, double radius)
    {
        if (points.Count == 0)
        {
            return new StreamGeometry();
        }

        var buffer = new MermaidPoint[points.Count];
        for (var i = 0; i < points.Count; i++)
        {
            buffer[i] = new MermaidPoint(points[i].X, points[i].Y);
        }

        return CreateRoundedPath(buffer, radius);
    }

    /// <summary>
    /// Draws a rounded polyline path when at least two points are available.
    /// </summary>
    public static void DrawRoundedPath(DrawingContext dc, IReadOnlyList<MermaidPoint> points, IPen? pen, double radius)
    {
        if (points.Count < 2 || pen is null)
        {
            return;
        }

        dc.DrawGeometry(null, pen, CreateRoundedPath(points, radius));
    }

    /// <summary>
    /// Removes duplicate and collinear points from a polyline while preserving endpoints and corners.
    /// </summary>
    public static IReadOnlyList<MermaidPoint> SimplifyOrthogonalPoints(IReadOnlyList<MermaidPoint> points)
    {
        if (points.Count <= 2)
        {
            return points;
        }

        var result = new List<MermaidPoint>(points.Count);
        foreach (var raw in points)
        {
            var p = new MermaidPoint(Math.Round(raw.X, 2), Math.Round(raw.Y, 2));
            if (result.Count > 0 && Math.Abs(result[^1].X - p.X) < 0.01 && Math.Abs(result[^1].Y - p.Y) < 0.01)
            {
                continue;
            }

            if (result.Count > 1)
            {
                var q = result[^2];
                var r = result[^1];
                var sameX = Math.Abs(q.X - r.X) < 0.01 && Math.Abs(r.X - p.X) < 0.01;
                var sameY = Math.Abs(q.Y - r.Y) < 0.01 && Math.Abs(r.Y - p.Y) < 0.01;
                if (sameX || sameY)
                {
                    result.RemoveAt(result.Count - 1);
                }
            }

            result.Add(p);
        }

        return result;
    }

    /// <summary>
    /// Draws a filled triangular arrowhead aligned with the segment from <paramref name="from"/> to
    /// <paramref name="to"/>.
    /// </summary>
    /// <remarks>
    /// <paramref name="isStart"/> mirrors the head so the same method can render both start and end
    /// markers for Mermaid edges.
    /// </remarks>
    public static void DrawArrowHead(
        DrawingContext dc,
        IBrush? brush,
        MermaidPoint from,
        MermaidPoint to,
        bool isStart,
        double arrowSize)
    {
        if (brush is null || arrowSize <= 0)
        {
            return;
        }

        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var angle = Math.Atan2(dy, dx);

        var geom = isStart ? GetUnitStartArrowGeometry() : GetUnitEndArrowGeometry();
        var transform =
            Matrix.CreateScale(arrowSize, arrowSize)
            * Matrix.CreateTranslation(isStart ? arrowSize : -arrowSize, -arrowSize / 2.0)
            * Matrix.CreateRotation(angle)
            * Matrix.CreateTranslation(to.X, to.Y);

        using (dc.PushTransform(transform))
        {
            dc.DrawGeometry(brush, null, geom);
        }
    }

    /// <summary>
    /// Draws an arrow marker at an arbitrary Avalonia endpoint.
    /// </summary>
    public static void DrawArrowHead(
        DrawingContext dc,
        IBrush? fill,
        IPen? stroke,
        AvaloniaPoint from,
        AvaloniaPoint to,
        double arrowSize,
        bool filled)
    {
        if (arrowSize <= 0 || !TryGetDirection(from, to, out var ux, out var uy))
        {
            return;
        }

        if (filled)
        {
            if (fill is null)
            {
                return;
            }

            var angle = Math.Atan2(uy, ux);
            var transform =
                Matrix.CreateScale(arrowSize, arrowSize)
                * Matrix.CreateRotation(angle)
                * Matrix.CreateTranslation(to.X, to.Y);

            using (dc.PushTransform(transform))
            {
                dc.DrawGeometry(fill, null, GetUnitTipArrowGeometry());
            }

            return;
        }

        if (stroke is not null)
        {
            var px = -uy;
            var py = ux;
            var backX = to.X - ux * arrowSize;
            var backY = to.Y - uy * arrowSize;
            var half = arrowSize / 2;

            var p1 = new AvaloniaPoint(backX + px * half, backY + py * half);
            var p3 = new AvaloniaPoint(backX - px * half, backY - py * half);
            dc.DrawLine(stroke, p1, to);
            dc.DrawLine(stroke, to, p3);
        }
    }

    /// <summary>
    /// Draws a cross (<c>x</c>) marker centered at <paramref name="center"/>.
    /// </summary>
    public static void DrawCrossMarker(DrawingContext dc, IPen? pen, AvaloniaPoint center, double halfSize)
    {
        if (pen is null || halfSize <= 0)
        {
            return;
        }

        dc.DrawLine(pen, new AvaloniaPoint(center.X - halfSize, center.Y - halfSize), new AvaloniaPoint(center.X + halfSize, center.Y + halfSize));
        dc.DrawLine(pen, new AvaloniaPoint(center.X + halfSize, center.Y - halfSize), new AvaloniaPoint(center.X - halfSize, center.Y + halfSize));
    }

    /// <summary>
    /// Draws a SysML containment (<c>⊕</c>) circle-plus marker near <paramref name="to"/> toward <paramref name="from"/>.
    /// </summary>
    public static void DrawContainmentMarker(
        DrawingContext dc,
        IBrush? fill,
        IPen? stroke,
        AvaloniaPoint from,
        AvaloniaPoint to,
        double radius)
    {
        if (stroke is null || radius <= 0 || !TryGetDirection(to, from, out var ux, out var uy))
        {
            return;
        }

        var center = new AvaloniaPoint(to.X + ux * radius, to.Y + uy * radius);
        dc.DrawEllipse(fill, stroke, center, radius, radius);
        var arm = radius * 0.58;
        dc.DrawLine(stroke, new AvaloniaPoint(center.X - arm, center.Y), new AvaloniaPoint(center.X + arm, center.Y));
        dc.DrawLine(stroke, new AvaloniaPoint(center.X, center.Y - arm), new AvaloniaPoint(center.X, center.Y + arm));
    }

    /// <summary>
    /// Draws a diamond marker for class composition and aggregation relationships.
    /// </summary>
    public static void DrawDiamondMarker(
        DrawingContext dc,
        IBrush? fill,
        IPen? stroke,
        AvaloniaPoint from,
        AvaloniaPoint to,
        double size)
    {
        if (!TryGetDirection(from, to, out var ux, out var uy))
        {
            return;
        }

        var px = -uy;
        var py = ux;
        var half = size / 2;
        var center = new AvaloniaPoint(to.X - ux * half, to.Y - uy * half);
        var back = new AvaloniaPoint(to.X - ux * size, to.Y - uy * size);

        DrawPolygon(
            dc,
            fill,
            stroke,
            to,
            new AvaloniaPoint(center.X + px * half, center.Y + py * half),
            back,
            new AvaloniaPoint(center.X - px * half, center.Y - py * half));
    }

    /// <summary>
    /// Draws a triangle marker pointing from <paramref name="from"/> to <paramref name="to"/>.
    /// </summary>
    public static void DrawTriangleMarker(
        DrawingContext dc,
        IBrush? fill,
        IPen? stroke,
        AvaloniaPoint from,
        AvaloniaPoint to,
        double size)
    {
        if (!TryGetDirection(from, to, out var ux, out var uy))
        {
            return;
        }

        var px = -uy;
        var py = ux;
        var backX = to.X - ux * size;
        var backY = to.Y - uy * size;
        var half = size / 2;

        DrawPolygon(
            dc,
            fill,
            stroke,
            to,
            new AvaloniaPoint(backX + px * half, backY + py * half),
            new AvaloniaPoint(backX - px * half, backY - py * half));
    }

    /// <summary>
    /// Draws a lollipop marker at an endpoint.
    /// </summary>
    public static void DrawCircleMarker(
        DrawingContext dc,
        IBrush? fill,
        IPen? stroke,
        AvaloniaPoint center,
        double radius)
    {
        dc.DrawEllipse(fill, stroke, center, radius, radius);
    }

    /// <summary>
    /// Draws a closed polygon when at least three points are available.
    /// </summary>
    public static void DrawPolygon(DrawingContext dc, IBrush? fill, IPen? stroke, params AvaloniaPoint[] points)
    {
        if (points.Length < 3)
        {
            return;
        }

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(points[0], isFilled: fill is not null);
            for (var i = 1; i < points.Length; i++)
            {
                ctx.LineTo(points[i]);
            }

            ctx.EndFigure(isClosed: true);
        }

        dc.DrawGeometry(fill, stroke, geom);
    }

    /// <summary>
    /// Draws a vertical cylinder (database shape) without an unwanted full ellipse seam at the bottom.
    /// </summary>
    public static void DrawCylinder(
        DrawingContext dc,
        IBrush? fill,
        IPen? stroke,
        double x,
        double y,
        double w,
        double h,
        double capRy)
    {
        if (w <= 0 || h <= 0)
        {
            return;
        }

        var ry = Math.Min(capRy, h / 3);
        var rx = w / 2;
        var topY = y + ry;
        var bottomY = y + h - ry;

        var bodyGeom = new StreamGeometry();
        using (var ctx = bodyGeom.Open())
        {
            ctx.BeginFigure(new AvaloniaPoint(x, topY), isFilled: fill is not null);
            ctx.ArcTo(new AvaloniaPoint(x + w, topY), new Size(rx, ry), 0, isLargeArc: false, SweepDirection.Clockwise);
            ctx.LineTo(new AvaloniaPoint(x + w, bottomY));
            ctx.ArcTo(new AvaloniaPoint(x, bottomY), new Size(rx, ry), 0, isLargeArc: false, SweepDirection.Clockwise);
            ctx.EndFigure(isClosed: true);
        }

        dc.DrawGeometry(fill, stroke, bodyGeom);

        if (stroke is not null)
        {
            var seamGeom = new StreamGeometry();
            using (var ctx = seamGeom.Open())
            {
                ctx.BeginFigure(new AvaloniaPoint(x, topY), isFilled: false);
                ctx.ArcTo(new AvaloniaPoint(x + w, topY), new Size(rx, ry), 0, isLargeArc: false, SweepDirection.CounterClockwise);
                ctx.EndFigure(isClosed: false);
            }

            dc.DrawGeometry(null, stroke, seamGeom);
        }
    }

    /// <summary>
    /// Draws a horizontal cylinder (queue shape) with rounded end caps.
    /// </summary>
    public static void DrawHorizontalCylinder(
        DrawingContext dc,
        IBrush? fill,
        IPen? stroke,
        double x,
        double y,
        double w,
        double h,
        double capRx)
    {
        if (w <= 0 || h <= 0)
        {
            return;
        }

        var rx = Math.Min(capRx, w / 3);
        var ry = h / 2;
        var leftX = x + rx;
        var rightX = x + w - rx;

        var bodyGeom = new StreamGeometry();
        using (var ctx = bodyGeom.Open())
        {
            ctx.BeginFigure(new AvaloniaPoint(leftX, y), isFilled: fill is not null);
            ctx.LineTo(new AvaloniaPoint(rightX, y));
            ctx.ArcTo(new AvaloniaPoint(rightX, y + h), new Size(rx, ry), 0, isLargeArc: false, SweepDirection.Clockwise);
            ctx.LineTo(new AvaloniaPoint(leftX, y + h));
            ctx.ArcTo(new AvaloniaPoint(leftX, y), new Size(rx, ry), 0, isLargeArc: false, SweepDirection.Clockwise);
            ctx.EndFigure(isClosed: true);
        }

        dc.DrawGeometry(fill, stroke, bodyGeom);

        if (stroke is not null)
        {
            var seamGeom = new StreamGeometry();
            using (var ctx = seamGeom.Open())
            {
                ctx.BeginFigure(new AvaloniaPoint(rightX, y), isFilled: false);
                ctx.ArcTo(new AvaloniaPoint(rightX, y + h), new Size(rx, ry), 0, isLargeArc: false, SweepDirection.CounterClockwise);
                ctx.EndFigure(isClosed: false);
            }

            dc.DrawGeometry(null, stroke, seamGeom);
        }
    }

    /// <summary>
    /// Draws a pure-Avalonia vector pictogram or vendor gradient badge inside <paramref name="slot"/>.
    /// </summary>
    public static void DrawVectorIcon(
        DrawingContext dc,
        string? iconName,
        Rect slot,
        IBrush? ink,
        IBrush? surfaceFill,
        IBrush? folderBandFill = null)
    {
        if (slot.Width <= 0 || slot.Height <= 0 || ink is null)
        {
            return;
        }

        var name = string.IsNullOrWhiteSpace(iconName) ? "generic" : iconName.Trim().ToLowerInvariant();
        var cx = slot.Center.X;
        var cy = slot.Center.Y;
        var size = Math.Min(slot.Width, slot.Height);
        var scale = size / 24.0;

        // Vendor/ext icons render on a rounded gradient badge with a crisp white glyph inside.
        if (BuiltInIcons.BadgeGradients.TryGetValue(name, out var gradient))
        {
            var bgBrush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse(gradient.Light), 0),
                    new GradientStop(Color.Parse(gradient.Dark), 1)
                }
            };
            var corner = size / 4.0;
            dc.DrawRectangle(bgBrush, null, slot, corner, corner);
            var glyphSlot = slot.Deflate(size * 0.16);
            DrawVendorCategoryGlyph(dc, name, glyphSlot, Brushes.White);
            return;
        }

        var pen = MermaidPaintCache.GetPen(ink, 1.5, MermaidDashKind.Solid, PenLineCap.Round, PenLineJoin.Round);
        var thinPen = MermaidPaintCache.GetPen(ink, 1.15, MermaidDashKind.Solid, PenLineCap.Round, PenLineJoin.Round);
        if (pen is null || thinPen is null)
        {
            return;
        }
        var s = size / 22.0;

        switch (name)
        {
            case "person":
            {
                dc.DrawEllipse(null, pen, new AvaloniaPoint(cx, cy - 4.5 * s), 3.6 * s, 3.6 * s);
                var arc = new StreamGeometry();
                using (var ctx = arc.Open())
                {
                    ctx.BeginFigure(new AvaloniaPoint(cx - 7 * s, cy + 8 * s), isFilled: false);
                    ctx.CubicBezierTo(
                        new AvaloniaPoint(cx - 7 * s, cy + 1.5 * s),
                        new AvaloniaPoint(cx + 7 * s, cy + 1.5 * s),
                        new AvaloniaPoint(cx + 7 * s, cy + 8 * s));
                }

                dc.DrawGeometry(null, pen, arc);
                break;
            }
            case "cloud":
            {
                var cloud = new StreamGeometry();
                using (var ctx = cloud.Open())
                {
                    ctx.BeginFigure(new AvaloniaPoint(cx - 7 * s, cy + 4.5 * s), isFilled: false);
                    ctx.CubicBezierTo(
                        new AvaloniaPoint(cx - 11 * s, cy + 4.5 * s),
                        new AvaloniaPoint(cx - 11 * s, cy - 1.5 * s),
                        new AvaloniaPoint(cx - 6 * s, cy - 1.5 * s));
                    ctx.CubicBezierTo(
                        new AvaloniaPoint(cx - 6 * s, cy - 6.5 * s),
                        new AvaloniaPoint(cx + 3 * s, cy - 7.5 * s),
                        new AvaloniaPoint(cx + 4 * s, cy - 1.5 * s));
                    ctx.CubicBezierTo(
                        new AvaloniaPoint(cx + 10 * s, cy - 2.5 * s),
                        new AvaloniaPoint(cx + 11 * s, cy + 4.5 * s),
                        new AvaloniaPoint(cx + 6 * s, cy + 4.5 * s));
                    ctx.EndFigure(isClosed: true);
                }

                dc.DrawGeometry(surfaceFill, pen, cloud);
                break;
            }
            case "database":
            {
                DrawCylinder(dc, surfaceFill, pen, cx - 9 * s, cy - 10 * s, 18 * s, 20 * s, 3.5 * s);
                var mid = new StreamGeometry();
                using (var ctx = mid.Open())
                {
                    ctx.BeginFigure(new AvaloniaPoint(cx - 9 * s, cy), isFilled: false);
                    ctx.CubicBezierTo(
                        new AvaloniaPoint(cx - 4 * s, cy + 2.6 * s),
                        new AvaloniaPoint(cx + 4 * s, cy + 2.6 * s),
                        new AvaloniaPoint(cx + 9 * s, cy));
                }

                dc.DrawGeometry(null, pen, mid);
                break;
            }
            case "disk":
            {
                DrawPolygon(
                    dc,
                    surfaceFill,
                    pen,
                    new AvaloniaPoint(cx - 9 * s, cy - 7 * s),
                    new AvaloniaPoint(cx + 9 * s, cy - 7 * s),
                    new AvaloniaPoint(cx + 7 * s, cy + 9 * s),
                    new AvaloniaPoint(cx - 7 * s, cy + 9 * s));
                var topCap = new StreamGeometry();
                using (var ctx = topCap.Open())
                {
                    ctx.BeginFigure(new AvaloniaPoint(cx - 9 * s, cy - 7 * s), isFilled: false);
                    ctx.CubicBezierTo(
                        new AvaloniaPoint(cx - 9 * s, cy - 10.5 * s),
                        new AvaloniaPoint(cx + 9 * s, cy - 10.5 * s),
                        new AvaloniaPoint(cx + 9 * s, cy - 7 * s));
                }

                dc.DrawGeometry(null, pen, topCap);
                break;
            }
            case "server":
            {
                dc.DrawRectangle(surfaceFill, pen, new Rect(cx - 10 * s, cy - 9 * s, 20 * s, 7 * s), 2 * s, 2 * s);
                dc.DrawRectangle(surfaceFill, pen, new Rect(cx - 10 * s, cy + 2 * s, 20 * s, 7 * s), 2 * s, 2 * s);
                dc.DrawLine(pen, new AvaloniaPoint(cx - 5.5 * s, cy - 5.5 * s), new AvaloniaPoint(cx - 3.5 * s, cy - 5.5 * s));
                dc.DrawLine(pen, new AvaloniaPoint(cx - 5.5 * s, cy + 5.5 * s), new AvaloniaPoint(cx - 3.5 * s, cy + 5.5 * s));
                break;
            }
            case "internet":
            {
                dc.DrawEllipse(surfaceFill, pen, new AvaloniaPoint(cx, cy), 9 * s, 9 * s);
                dc.DrawLine(pen, new AvaloniaPoint(cx - 9 * s, cy), new AvaloniaPoint(cx + 9 * s, cy));
                dc.DrawEllipse(null, pen, new AvaloniaPoint(cx, cy), 4 * s, 9 * s);
                break;
            }
            case "folder":
            {
                var x0 = slot.X;
                var y0 = slot.Y;
                DrawPolygon(
                    dc,
                    folderBandFill ?? surfaceFill,
                    thinPen,
                    new AvaloniaPoint(x0 + 1 * scale, y0 + 4 * scale),
                    new AvaloniaPoint(x0 + 8.5 * scale, y0 + 4 * scale),
                    new AvaloniaPoint(x0 + 11 * scale, y0 + 6.5 * scale),
                    new AvaloniaPoint(x0 + 22 * scale, y0 + 6.5 * scale),
                    new AvaloniaPoint(x0 + 22 * scale, y0 + 20 * scale),
                    new AvaloniaPoint(x0 + 1 * scale, y0 + 20 * scale));
                break;
            }
            case "folder-open":
            {
                var x0 = slot.X;
                var y0 = slot.Y;
                DrawPolygon(
                    dc,
                    folderBandFill ?? surfaceFill,
                    thinPen,
                    new AvaloniaPoint(x0 + 1 * scale, y0 + 4 * scale),
                    new AvaloniaPoint(x0 + 8.5 * scale, y0 + 4 * scale),
                    new AvaloniaPoint(x0 + 11 * scale, y0 + 6.5 * scale),
                    new AvaloniaPoint(x0 + 21 * scale, y0 + 6.5 * scale),
                    new AvaloniaPoint(x0 + 21 * scale, y0 + 10 * scale),
                    new AvaloniaPoint(x0 + 1 * scale, y0 + 10 * scale));
                DrawPolygon(
                    dc,
                    folderBandFill ?? surfaceFill,
                    thinPen,
                    new AvaloniaPoint(x0 + 1 * scale, y0 + 10 * scale),
                    new AvaloniaPoint(x0 + 23 * scale, y0 + 10 * scale),
                    new AvaloniaPoint(x0 + 20.5 * scale, y0 + 20 * scale),
                    new AvaloniaPoint(x0 + 3 * scale, y0 + 20 * scale));
                break;
            }
            case "file":
            case "file:code":
            case "file:image":
            case "file:document":
            case "file:config":
            case "file:data":
            {
                var x0 = slot.X;
                var y0 = slot.Y;
                DrawPolygon(
                    dc,
                    surfaceFill,
                    thinPen,
                    new AvaloniaPoint(x0 + 4 * scale, y0 + 2 * scale),
                    new AvaloniaPoint(x0 + 14.5 * scale, y0 + 2 * scale),
                    new AvaloniaPoint(x0 + 20 * scale, y0 + 7.5 * scale),
                    new AvaloniaPoint(x0 + 20 * scale, y0 + 22 * scale),
                    new AvaloniaPoint(x0 + 4 * scale, y0 + 22 * scale));
                dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 14.5 * scale, y0 + 2 * scale), new AvaloniaPoint(x0 + 14.5 * scale, y0 + 7.5 * scale));
                dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 14.5 * scale, y0 + 7.5 * scale), new AvaloniaPoint(x0 + 20 * scale, y0 + 7.5 * scale));

                if (name == "file:code")
                {
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 10 * scale, y0 + 12.5 * scale), new AvaloniaPoint(x0 + 7.5 * scale, y0 + 15 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 7.5 * scale, y0 + 15 * scale), new AvaloniaPoint(x0 + 10 * scale, y0 + 17.5 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 14 * scale, y0 + 12.5 * scale), new AvaloniaPoint(x0 + 16.5 * scale, y0 + 15 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 16.5 * scale, y0 + 15 * scale), new AvaloniaPoint(x0 + 14 * scale, y0 + 17.5 * scale));
                }
                else if (name == "file:image")
                {
                    dc.DrawEllipse(ink, null, new AvaloniaPoint(x0 + 9.5 * scale, y0 + 12.5 * scale), 1.5 * scale, 1.5 * scale);
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 6.5 * scale, y0 + 18.5 * scale), new AvaloniaPoint(x0 + 10 * scale, y0 + 15 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 10 * scale, y0 + 15 * scale), new AvaloniaPoint(x0 + 12.5 * scale, y0 + 17 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 12.5 * scale, y0 + 17 * scale), new AvaloniaPoint(x0 + 15.5 * scale, y0 + 14 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 15.5 * scale, y0 + 14 * scale), new AvaloniaPoint(x0 + 17.5 * scale, y0 + 18.5 * scale));
                }
                else if (name == "file:document")
                {
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 7.5 * scale, y0 + 13 * scale), new AvaloniaPoint(x0 + 16.5 * scale, y0 + 13 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 7.5 * scale, y0 + 16.5 * scale), new AvaloniaPoint(x0 + 14 * scale, y0 + 16.5 * scale));
                }
                else if (name == "file:config")
                {
                    dc.DrawEllipse(null, thinPen, new AvaloniaPoint(x0 + 12 * scale, y0 + 15 * scale), 2.5 * scale, 2.5 * scale);
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 12 * scale, y0 + 11 * scale), new AvaloniaPoint(x0 + 12 * scale, y0 + 12.5 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 12 * scale, y0 + 17.5 * scale), new AvaloniaPoint(x0 + 12 * scale, y0 + 19 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 8.5 * scale, y0 + 15 * scale), new AvaloniaPoint(x0 + 9.5 * scale, y0 + 15 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 14.5 * scale, y0 + 15 * scale), new AvaloniaPoint(x0 + 15.5 * scale, y0 + 15 * scale));
                }
                else if (name == "file:data")
                {
                    dc.DrawRectangle(null, thinPen, new Rect(x0 + 7.5 * scale, y0 + 11.5 * scale, 9 * scale, 7 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 7.5 * scale, y0 + 15 * scale), new AvaloniaPoint(x0 + 16.5 * scale, y0 + 15 * scale));
                    dc.DrawLine(thinPen, new AvaloniaPoint(x0 + 12 * scale, y0 + 11.5 * scale), new AvaloniaPoint(x0 + 12 * scale, y0 + 18.5 * scale));
                }

                break;
            }
            default:
            {
                dc.DrawRectangle(surfaceFill, pen, new Rect(cx - 8 * s, cy - 8 * s, 16 * s, 16 * s), 3 * s, 3 * s);
                dc.DrawEllipse(ink, null, new AvaloniaPoint(cx, cy), 1.6 * s, 1.6 * s);
                break;
            }
        }
    }

    private static void DrawVendorCategoryGlyph(DrawingContext dc, string name, Rect slot, IBrush ink)
    {
        var pen = MermaidPaintCache.GetPen(ink, 1.6, MermaidDashKind.Solid, PenLineCap.Round, PenLineJoin.Round);
        if (pen is null)
        {
            return;
        }
        var cx = slot.Center.X;
        var cy = slot.Center.Y;
        var s = Math.Min(slot.Width, slot.Height) / 20.0;

        if (name.Contains("database", StringComparison.Ordinal) || name.EndsWith("elasticsearch", StringComparison.Ordinal))
        {
            DrawCylinder(dc, null, pen, cx - 6.5 * s, cy - 7.5 * s, 13 * s, 15 * s, 2.6 * s);
        }
        else if (name.Contains("storage", StringComparison.Ordinal) || name.EndsWith("beats", StringComparison.Ordinal))
        {
            dc.DrawRectangle(ink, null, new Rect(cx - 6.5 * s, cy - 6 * s, 13 * s, 2.2 * s), 1 * s, 1 * s);
            DrawPolygon(
                dc,
                ink,
                null,
                new AvaloniaPoint(cx - 6 * s, cy - 3.5 * s),
                new AvaloniaPoint(cx + 6 * s, cy - 3.5 * s),
                new AvaloniaPoint(cx + 4.5 * s, cy + 7.5 * s),
                new AvaloniaPoint(cx - 4.5 * s, cy + 7.5 * s));
        }
        else if (name.Contains("compute", StringComparison.Ordinal))
        {
            dc.DrawRectangle(ink, null, new Rect(cx - 5 * s, cy - 5 * s, 10 * s, 10 * s), 1.8 * s, 1.8 * s);
            dc.DrawLine(pen, new AvaloniaPoint(cx, cy - 8.5 * s), new AvaloniaPoint(cx, cy + 8.5 * s));
            dc.DrawLine(pen, new AvaloniaPoint(cx - 8.5 * s, cy), new AvaloniaPoint(cx + 8.5 * s, cy));
        }
        else if (name.Contains("queue", StringComparison.Ordinal))
        {
            dc.DrawRectangle(ink, null, new Rect(cx - 7 * s, cy - 3 * s, 3.2 * s, 6 * s), 0.8 * s, 0.8 * s);
            dc.DrawRectangle(ink, null, new Rect(cx - 1.6 * s, cy - 3 * s, 3.2 * s, 6 * s), 0.8 * s, 0.8 * s);
            dc.DrawRectangle(ink, null, new Rect(cx + 3.8 * s, cy - 3 * s, 3.2 * s, 6 * s), 0.8 * s, 0.8 * s);
        }
        else if (name.Contains("cache", StringComparison.Ordinal))
        {
            DrawPolygon(
                dc,
                ink,
                null,
                new AvaloniaPoint(cx + 1.5 * s, cy - 7 * s),
                new AvaloniaPoint(cx - 4.5 * s, cy + 1 * s),
                new AvaloniaPoint(cx, cy + 1 * s),
                new AvaloniaPoint(cx - 1.5 * s, cy + 7 * s),
                new AvaloniaPoint(cx + 4.5 * s, cy - 1 * s),
                new AvaloniaPoint(cx, cy - 1 * s));
        }
        else if (name.Contains("waf", StringComparison.Ordinal) || name.Contains("security", StringComparison.Ordinal))
        {
            DrawPolygon(
                dc,
                null,
                pen,
                new AvaloniaPoint(cx, cy - 7.5 * s),
                new AvaloniaPoint(cx + 6.5 * s, cy - 4.5 * s),
                new AvaloniaPoint(cx + 5 * s, cy + 2.5 * s),
                new AvaloniaPoint(cx, cy + 7.5 * s),
                new AvaloniaPoint(cx - 5 * s, cy + 2.5 * s),
                new AvaloniaPoint(cx - 6.5 * s, cy - 4.5 * s));
        }
        else if (name.Contains("load-balancer", StringComparison.Ordinal) || name.Contains("network", StringComparison.Ordinal))
        {
            dc.DrawEllipse(ink, null, new AvaloniaPoint(cx, cy - 5.5 * s), 2 * s, 2 * s);
            dc.DrawEllipse(ink, null, new AvaloniaPoint(cx - 5.5 * s, cy + 5.5 * s), 2 * s, 2 * s);
            dc.DrawEllipse(ink, null, new AvaloniaPoint(cx + 5.5 * s, cy + 5.5 * s), 2 * s, 2 * s);
            dc.DrawLine(pen, new AvaloniaPoint(cx, cy - 3.5 * s), new AvaloniaPoint(cx - 5.5 * s, cy + 3.5 * s));
            dc.DrawLine(pen, new AvaloniaPoint(cx, cy - 3.5 * s), new AvaloniaPoint(cx + 5.5 * s, cy + 3.5 * s));
        }
        else if (name.Contains("k8s", StringComparison.Ordinal))
        {
            dc.DrawEllipse(null, pen, new AvaloniaPoint(cx, cy), 6.5 * s, 6.5 * s);
            dc.DrawEllipse(ink, null, new AvaloniaPoint(cx, cy), 2.2 * s, 2.2 * s);
        }
        else
        {
            dc.DrawRectangle(null, pen, new Rect(cx - 6.5 * s, cy - 6.5 * s, 13 * s, 13 * s), 2.5 * s, 2.5 * s);
            dc.DrawEllipse(ink, null, new AvaloniaPoint(cx, cy), 1.8 * s, 1.8 * s);
        }
    }

    /// <summary>
    /// Finds the visual midpoint along a polyline by length, not by averaging all vertices.
    /// </summary>
    /// <remarks>
    /// Edge labels look more stable when centered by travelled path distance. For example, a long
    /// horizontal segment followed by a tiny vertical tail will place the label on the long segment
    /// instead of near the arithmetic center of the vertices.
    /// </remarks>
    public static MermaidPoint Midpoint(IReadOnlyList<MermaidPoint> points)
    {
        switch (points.Count)
        {
            case 0: return new MermaidPoint(0, 0);
            case 1: return points[0];
        }

        var totalLength = 0.0;
        for (var i = 1; i < points.Count; i++)
        {
            totalLength += Distance(points[i - 1], points[i]);
        }

        if (totalLength <= 0.001)
        {
            return points[0];
        }

        var remaining = totalLength / 2;
        for (var i = 1; i < points.Count; i++)
        {
            var segLen = Distance(points[i - 1], points[i]);
            if (segLen > 0 && remaining <= segLen)
            {
                var t = remaining / segLen;
                return new MermaidPoint(
                    points[i - 1].X + t * (points[i].X - points[i - 1].X),
                    points[i - 1].Y + t * (points[i].Y - points[i - 1].Y));
            }

            remaining -= segLen;
        }

        return points[^1];
    }

    private static StreamGeometry GetUnitEndArrowGeometry()
    {
        if (_unitEndArrowGeometry is not null)
        {
            return _unitEndArrowGeometry;
        }

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new AvaloniaPoint(0, 0), isFilled: true);
            ctx.LineTo(new AvaloniaPoint(1, 0.5));
            ctx.LineTo(new AvaloniaPoint(0, 1));
            ctx.EndFigure(true);
        }

        _unitEndArrowGeometry = geom;
        return geom;
    }

    private static StreamGeometry GetUnitStartArrowGeometry()
    {
        if (_unitStartArrowGeometry is not null)
        {
            return _unitStartArrowGeometry;
        }

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new AvaloniaPoint(1, 0), isFilled: true);
            ctx.LineTo(new AvaloniaPoint(0, 0.5));
            ctx.LineTo(new AvaloniaPoint(1, 1));
            ctx.EndFigure(true);
        }

        _unitStartArrowGeometry = geom;
        return geom;
    }

    private static StreamGeometry GetUnitTipArrowGeometry()
    {
        if (_unitTipArrowGeometry is not null)
        {
            return _unitTipArrowGeometry;
        }

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new AvaloniaPoint(-1, -0.5), isFilled: true);
            ctx.LineTo(new AvaloniaPoint(0, 0));
            ctx.LineTo(new AvaloniaPoint(-1, 0.5));
            ctx.EndFigure(true);
        }

        _unitTipArrowGeometry = geom;
        return geom;
    }

    private static double Distance(MermaidPoint a, MermaidPoint b) =>
        Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));

    private static bool TryGetDirection(AvaloniaPoint from, AvaloniaPoint to, out double ux, out double uy)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length <= 0.001)
        {
            ux = 0;
            uy = 0;
            return false;
        }

        ux = dx / length;
        uy = dy / length;
        return true;
    }
}
