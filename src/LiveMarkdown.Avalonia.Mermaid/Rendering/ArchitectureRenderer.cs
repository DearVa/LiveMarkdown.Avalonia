using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid architecture diagrams.
/// </summary>
public class ArchitectureRenderer : MermaidRenderer
{
    private const double Padding = 16;

    private CacheKey _cacheKey;
    private ArchitectureLayoutCache? _cachedLayout;

    /// <summary>
    /// Defines the <see cref="TitleFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleFontSizeProperty =
        AvaloniaProperty.Register<ArchitectureRenderer, double>(nameof(TitleFontSize), 12);

    /// <summary>
    /// Font size of service titles and group headers.
    /// </summary>
    public double TitleFontSize
    {
        get => GetValue(TitleFontSizeProperty);
        set => SetValue(TitleFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="GroupCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> GroupCornerRadiusProperty =
        AvaloniaProperty.Register<ArchitectureRenderer, double>(nameof(GroupCornerRadius), 8);

    /// <summary>
    /// Corner radius of architecture group containers.
    /// </summary>
    public double GroupCornerRadius
    {
        get => GetValue(GroupCornerRadiusProperty);
        set => SetValue(GroupCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ServiceCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ServiceCornerRadiusProperty =
        AvaloniaProperty.Register<ArchitectureRenderer, double>(nameof(ServiceCornerRadius), 6);

    /// <summary>
    /// Corner radius of individual service cards.
    /// </summary>
    public double ServiceCornerRadius
    {
        get => GetValue(ServiceCornerRadiusProperty);
        set => SetValue(ServiceCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="EdgeCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> EdgeCornerRadiusProperty =
        AvaloniaProperty.Register<ArchitectureRenderer, double>(nameof(EdgeCornerRadius), 8);

    /// <summary>
    /// Corner radius applied to orthogonal connection bends.
    /// </summary>
    public double EdgeCornerRadius
    {
        get => GetValue(EdgeCornerRadiusProperty);
        set => SetValue(EdgeCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="JunctionRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> JunctionRadiusProperty =
        AvaloniaProperty.Register<ArchitectureRenderer, double>(nameof(JunctionRadius), 4);

    /// <summary>
    /// Radius of routing junction markers.
    /// </summary>
    public double JunctionRadius
    {
        get => GetValue(JunctionRadiusProperty);
        set => SetValue(JunctionRadiusProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified positioned architecture diagram.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, PositionedArchitectureDiagram diagram)
    {
        var layout = GetOrBuildLayout(diagram);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified positioned architecture diagram to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, PositionedArchitectureDiagram diagram)
    {
        var layout = GetOrBuildLayout(diagram);
        var borderColor = MermaidPaintCache.GetBrushColor(presenter.NodeStroke, Colors.Gray);
        var surfaceFill = MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter);
        var surfaceColor = MermaidPaintCache.GetBrushColor(surfaceFill, Colors.White);
        var fontSize = Math.Max(9.5, ResolveFontSize(presenter, TitleFontSizeProperty, TitleFontSize));
        var groupCorner = Math.Max(0, GroupCornerRadius);
        var serviceCorner = Math.Max(0, ServiceCornerRadius);
        var junctionR = Math.Max(0, JunctionRadius);

        // Groups sorted from outer container to inner nested group
        foreach (var group in layout.SortedGroups)
        {
            var groupRect = new Rect(group.X, group.Y, group.Width, group.Height);
            var groupFill = MermaidPaintCache.GetBrush(surfaceColor, 0x20);
            var groupStroke = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x80), 1.2, MermaidDashKind.Dashed);
            dc.DrawRectangle(groupFill, groupStroke, groupRect, groupCorner, groupCorner);

            var titleX = group.X + 10;
            if (group.Icon is { Length: > 0 })
            {
                MermaidDrawingHelpers.DrawVectorIcon(
                    dc,
                    group.Icon,
                    new Rect(titleX, group.Y + 8, 16, 16),
                    presenter.Foreground ?? Brushes.Gray,
                    surfaceFill);
                titleX += 22;
            }

            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                group.Title,
                new Rect(titleX, group.Y + 6, Math.Max(20, group.X + group.Width - titleX - 8), 20),
                fontSize,
                presenter.Foreground,
                FontWeight.SemiBold,
                TextAlignment.Left);
        }

        // Edges
        var linePen = presenter.LinePen ?? MermaidPaintCache.GetPen(borderColor, 1.5);
        var arrowBrush = presenter.ArrowFill ?? presenter.Foreground ?? Brushes.Gray;
        foreach (var edge in layout.Edges)
        {
            dc.DrawGeometry(null, linePen, edge.Geometry);
            if (edge.Points.Length >= 2)
            {
                if (edge.SourceArrow)
                {
                    MermaidDrawingHelpers.DrawArrowHead(dc, arrowBrush, linePen, edge.Points[1], edge.Points[0], 8, filled: true);
                }
                if (edge.TargetArrow)
                {
                    MermaidDrawingHelpers.DrawArrowHead(dc, arrowBrush, linePen, edge.Points[^2], edge.Points[^1], 8, filled: true);
                }
            }
        }

        // Junction points
        if (junctionR > 0)
        {
            var junctionFill = MermaidPaintCache.GetBrush(MermaidPaintCache.GetBrushColor(linePen.Brush, borderColor));
            foreach (var j in diagram.Junctions)
            {
                dc.DrawEllipse(junctionFill, null, new Point(j.X, j.Y), junctionR, junctionR);
            }
        }

        // Service cards
        var nodeFill = presenter.NodeFill ?? surfaceFill;
        var nodeStroke = presenter.NodePen ?? MermaidPaintCache.GetPen(borderColor, 1.3);
        var ink = presenter.Foreground ?? Brushes.Black;
        var folderBand = MermaidPaintCache.GetBrush(ResolveSemanticColor(null, presenter.InfoBrush, MermaidPaintCache.InfoColor), 0x30);

        foreach (var svc in diagram.Services)
        {
            var bounds = new Rect(svc.X, svc.Y, svc.Width, svc.Height);
            dc.DrawRectangle(nodeFill, nodeStroke, bounds, serviceCorner, serviceCorner);

            var iconSize = Math.Min(28, Math.Max(18, Math.Min(svc.Width, svc.Height) * 0.42));
            var iconRect = new Rect(bounds.Center.X - iconSize / 2, bounds.Top + 8, iconSize, iconSize);
            MermaidDrawingHelpers.DrawVectorIcon(dc, svc.Icon, iconRect, ink, nodeFill, folderBand);

            var textTop = iconRect.Bottom + 4;
            var textRect = new Rect(bounds.Left + 5, textTop, Math.Max(12, bounds.Width - 10), Math.Max(14, bounds.Bottom - textTop - 4));
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                svc.Title,
                textRect,
                fontSize - 0.5,
                ink,
                FontWeight.Medium);
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property) => false;

    private ArchitectureLayoutCache GetOrBuildLayout(PositionedArchitectureDiagram diagram)
    {
        var edgeRadius = Math.Max(0, EdgeCornerRadius);
        var key = new CacheKey(diagram, edgeRadius);
        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        var groups = diagram.Groups.ToArray();
        Array.Sort(groups, (a, b) => (b.Width * b.Height).CompareTo(a.Width * a.Height));

        var maxX = diagram.Width;
        var maxY = diagram.Height;
        foreach (var g in groups)
        {
            maxX = Math.Max(maxX, g.X + g.Width + Padding);
            maxY = Math.Max(maxY, g.Y + g.Height + Padding);
        }
        foreach (var s in diagram.Services)
        {
            maxX = Math.Max(maxX, s.X + s.Width + Padding);
            maxY = Math.Max(maxY, s.Y + s.Height + Padding);
        }

        var edges = new List<CachedEdge>(diagram.Edges.Count);
        foreach (var edge in diagram.Edges)
        {
            var pts = new Point[edge.Points.Count];
            for (var i = 0; i < edge.Points.Count; i++)
            {
                var p = edge.Points[i];
                pts[i] = new Point(p.X, p.Y);
                maxX = Math.Max(maxX, p.X + Padding);
                maxY = Math.Max(maxY, p.Y + Padding);
            }

            var geo = MermaidDrawingHelpers.CreateRoundedPath(pts, edgeRadius);
            edges.Add(new CachedEdge(pts, geo, edge.SourceArrow, edge.TargetArrow));
        }

        _cachedLayout = new ArchitectureLayoutCache(Math.Max(200, maxX), Math.Max(120, maxY), groups, edges);
        return _cachedLayout;
    }

    private readonly record struct CacheKey(PositionedArchitectureDiagram Diagram, double EdgeCornerRadius);
    private sealed record CachedEdge(Point[] Points, StreamGeometry Geometry, bool SourceArrow, bool TargetArrow);
    private sealed record ArchitectureLayoutCache(
        double Width,
        double Height,
        PositionedArchitectureGroup[] SortedGroups,
        IReadOnlyList<CachedEdge> Edges);
}
