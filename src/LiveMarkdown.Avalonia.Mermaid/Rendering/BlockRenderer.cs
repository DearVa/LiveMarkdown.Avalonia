using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using ModelBlockNode = Mermaider.Models.BlockNode;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid block diagrams.
/// </summary>
public class BlockRenderer : MermaidRenderer
{
    private const double EmptyWidth = 240;
    private const double EmptyHeight = 110;
    private const double Padding = 24;

    private CacheKey _cacheKey;
    private BlockLayout? _cachedLayout;

    /// <summary>
    /// Defines the <see cref="ColumnGap"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ColumnGapProperty =
        AvaloniaProperty.Register<BlockRenderer, double>(nameof(ColumnGap), 16);

    /// <summary>
    /// Base horizontal gap between adjacent grid columns.
    /// </summary>
    public double ColumnGap
    {
        get => GetValue(ColumnGapProperty);
        set => SetValue(ColumnGapProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RowGap"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RowGapProperty =
        AvaloniaProperty.Register<BlockRenderer, double>(nameof(RowGap), 18);

    /// <summary>
    /// Base vertical gap between adjacent grid rows.
    /// </summary>
    public double RowGap
    {
        get => GetValue(RowGapProperty);
        set => SetValue(RowGapProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TitleFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleFontSizeProperty =
        AvaloniaProperty.Register<BlockRenderer, double>(nameof(TitleFontSize), 16);

    /// <summary>
    /// Font size of the optional diagram title.
    /// </summary>
    public double TitleFontSize
    {
        get => GetValue(TitleFontSizeProperty);
        set => SetValue(TitleFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="NodeFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> NodeFontSizeProperty =
        AvaloniaProperty.Register<BlockRenderer, double>(nameof(NodeFontSize), 12.5);

    /// <summary>
    /// Font size of block node labels.
    /// </summary>
    public double NodeFontSize
    {
        get => GetValue(NodeFontSizeProperty);
        set => SetValue(NodeFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BlockPalette"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidColorPalette?> BlockPaletteProperty =
        AvaloniaProperty.Register<BlockRenderer, MermaidColorPalette?>(nameof(BlockPalette));

    /// <summary>
    /// Optional color palette override applied to block diagram nodes.
    /// </summary>
    public MermaidColorPalette? BlockPalette
    {
        get => GetValue(BlockPaletteProperty);
        set => SetValue(BlockPaletteProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MinCellWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MinCellWidthProperty =
        AvaloniaProperty.Register<BlockRenderer, double>(nameof(MinCellWidth), 88);

    /// <summary>
    /// Minimum column cell width in the block grid.
    /// </summary>
    public double MinCellWidth
    {
        get => GetValue(MinCellWidthProperty);
        set => SetValue(MinCellWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MinCellHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MinCellHeightProperty =
        AvaloniaProperty.Register<BlockRenderer, double>(nameof(MinCellHeight), 46);

    /// <summary>
    /// Minimum row height in the block grid.
    /// </summary>
    public double MinCellHeight
    {
        get => GetValue(MinCellHeightProperty);
        set => SetValue(MinCellHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BlockCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BlockCornerRadiusProperty =
        AvaloniaProperty.Register<BlockRenderer, double>(nameof(BlockCornerRadius), 7);

    /// <summary>
    /// Corner radius applied to rectangular block nodes.
    /// </summary>
    public double BlockCornerRadius
    {
        get => GetValue(BlockCornerRadiusProperty);
        set => SetValue(BlockCornerRadiusProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified block diagram.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, BlockDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified block diagram to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, BlockDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        var borderColor = MermaidPaintCache.GetBrushColor(presenter.NodeStroke, Colors.Gray);
        var surfaceFill = MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter);
        var surfaceColor = MermaidPaintCache.GetBrushColor(surfaceFill, Colors.White);

        if (diagram.Title is { Length: > 0 })
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                diagram.Title,
                new Rect(Padding, 12, layout.Width - Padding * 2, layout.TitleHeight),
                layout.TitleFontSize,
                presenter.Foreground,
                FontWeight.Bold);
        }

        if (layout.Blocks.Count == 0)
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                "Empty block diagram",
                new Rect(Padding, 20, layout.Width - Padding * 2, layout.Height - 40),
                layout.NodeFontSize,
                presenter.SecondaryForeground);
            return;
        }

        // Draw edges beneath blocks so blocks act as clean terminal boundaries
        var lineColor = MermaidPaintCache.GetBrushColor(presenter.LinePen?.Brush, borderColor);
        var edgePen = MermaidPaintCache.GetPen(lineColor, 1.5, MermaidDashKind.Solid, PenLineCap.Round, PenLineJoin.Round);
        var arrowBrush = presenter.ArrowFill ?? MermaidPaintCache.GetBrush(lineColor);

        foreach (var edge in layout.Edges)
        {
            dc.DrawGeometry(null, edgePen, edge.Geometry);
            if (edge.Points.Count >= 2)
            {
                MermaidDrawingHelpers.DrawArrowHead(dc, arrowBrush, edgePen, edge.Points[^2], edge.Points[^1], 8.5, filled: true);
            }
        }

        // Draw block cells
        var palette = ResolvePalette(presenter, BlockPaletteProperty, BlockPalette);
        var defaultCorner = Math.Max(0, BlockCornerRadius);
        foreach (var block in layout.Blocks)
        {
            var radius = block.Rounded ? Math.Min(block.Bounds.Height / 2, 18) : defaultCorner;
            var accentColor = MermaidPaintCache.GetPaletteColor(palette, block.PaletteIndex);
            var fillColor = MermaidPaintCache.Blend(surfaceColor, accentColor, 0.16);
            var strokeColor = MermaidPaintCache.Blend(accentColor, borderColor, 0.3);
            dc.DrawRectangle(
                MermaidPaintCache.GetBrush(fillColor),
                MermaidPaintCache.GetPen(strokeColor, 1.3),
                block.Bounds,
                radius,
                radius);

            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                block.Label,
                block.Bounds.Deflate(new Thickness(8, 4)),
                layout.NodeFontSize,
                presenter.Foreground,
                FontWeight.SemiBold);
        }

        // Draw edge labels on top
        var labelStroke = presenter.EdgeLabelPen ?? MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x60), 0.9);
        foreach (var edge in layout.Edges)
        {
            if (edge.Label is null)
            {
                continue;
            }

            dc.DrawRectangle(surfaceFill, labelStroke, edge.LabelRect, 6, 6);
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                edge.Label,
                edge.LabelRect,
                Math.Max(10, layout.NodeFontSize - 1.5),
                presenter.Foreground,
                FontWeight.Medium);
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(ColumnGap) or nameof(RowGap) or nameof(MinCellWidth) or nameof(MinCellHeight) or
            nameof(TitleFontSize) or nameof(NodeFontSize);
    }

    private BlockLayout GetOrBuildLayout(MermaidPresenter presenter, BlockDiagram diagram)
    {
        var key = new CacheKey(
            diagram,
            presenter.FontFamily.Name,
            ColumnGap,
            RowGap,
            MinCellWidth,
            MinCellHeight,
            ResolveFontSize(presenter, TitleFontSizeProperty, TitleFontSize),
            ResolveFontSize(presenter, NodeFontSizeProperty, NodeFontSize));

        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        _cachedLayout = BuildLayout(presenter, diagram, key);
        return _cachedLayout;
    }

    private static BlockLayout BuildLayout(MermaidPresenter presenter, BlockDiagram diagram, CacheKey key)
    {
        var hasTitle = diagram.Title is { Length: > 0 };
        var titleHeight = hasTitle ? key.TitleFontSize * 1.4 + 4 : 0;
        var gridTop = hasTitle ? 12 + titleHeight + 16 : Padding;

        var visibleNodes = diagram.Nodes.Where(n => !n.IsSpace).ToList();
        if (diagram.Nodes.Count == 0 || visibleNodes.Count == 0)
        {
            return new BlockLayout(EmptyWidth, EmptyHeight, titleHeight, key.TitleFontSize, key.NodeFontSize, [], []);
        }

        var columns = Math.Max(1, diagram.Columns);
        var hasEdges = diagram.Edges.Count > 0;
        var gapX = Math.Max(hasEdges ? 34 : 12, key.ColumnGap + (hasEdges ? 18 : 0));
        var gapY = Math.Max(hasEdges ? 32 : 12, key.RowGap + (hasEdges ? 14 : 0));

        // Assign grid cells (col, row, span)
        var placements = new List<(ModelBlockNode Node, int Col, int Row, int Span)>(diagram.Nodes.Count);
        var curCol = 0;
        var curRow = 0;
        foreach (var node in diagram.Nodes)
        {
            var span = Math.Clamp(node.Span, 1, columns);
            if (curCol + span > columns)
            {
                curCol = 0;
                curRow++;
            }

            placements.Add((node, curCol, curRow, span));
            curCol += span;
            if (curCol >= columns)
            {
                curCol = 0;
                curRow++;
            }
        }

        var rowCount = placements.Max(p => p.Row) + 1;
        var cellWidth = Math.Max(48, key.MinCellWidth);
        var cellHeight = Math.Max(28, key.MinCellHeight);

        foreach (var (node, _, _, span) in placements)
        {
            if (node.IsSpace)
            {
                continue;
            }

            var labelSize = MermaidTextRenderer.MeasureText(presenter, node.Label, key.NodeFontSize, FontWeight.SemiBold, maxWidth: 220);
            var perCol = (labelSize.Width + 24 - Math.Max(0, span - 1) * gapX) / span;
            cellWidth = Math.Max(cellWidth, Math.Ceiling(perCol));
            cellHeight = Math.Max(cellHeight, Math.Ceiling(labelSize.Height + 20));
        }

        var placedBlocks = new List<PlacedBlock>(visibleNodes.Count);
        var blockById = new Dictionary<string, PlacedBlock>(StringComparer.Ordinal);
        var obstacles = new List<Rect>(visibleNodes.Count + diagram.Edges.Count);

        var paletteIdx = 0;
        foreach (var (node, col, row, span) in placements)
        {
            if (node.IsSpace)
            {
                continue;
            }

            var x = Padding + col * (cellWidth + gapX);
            var y = gridTop + row * (cellHeight + gapY);
            var w = span * cellWidth + Math.Max(0, span - 1) * gapX;
            var bounds = new Rect(x, y, w, cellHeight);
            var block = new PlacedBlock(node.Label, node.Rounded, paletteIdx++, bounds);
            placedBlocks.Add(block);
            blockById[node.Id] = block;
            obstacles.Add(bounds);
        }

        var gridWidth = columns * cellWidth + Math.Max(0, columns - 1) * gapX + Padding * 2;
        var titleW = hasTitle ? MermaidTextRenderer.MeasureText(presenter, diagram.Title!, key.TitleFontSize, FontWeight.Bold).Width + Padding * 2 : 0;
        var totalWidth = Math.Max(gridWidth, titleW);
        var totalHeight = gridTop + rowCount * cellHeight + Math.Max(0, rowCount - 1) * gapY + Padding;
        var area = new Rect(8, gridTop - 8, Math.Max(100, totalWidth - 16), Math.Max(100, totalHeight - gridTop));

        var placedEdges = new List<PlacedEdge>(diagram.Edges.Count);
        for (var i = 0; i < diagram.Edges.Count; i++)
        {
            var edge = diagram.Edges[i];
            if (!blockById.TryGetValue(edge.From, out var fromBlock) ||
                !blockById.TryGetValue(edge.To, out var toBlock))
            {
                continue;
            }

            var pts = RouteEdge(fromBlock.Bounds, toBlock.Bounds, i, cellWidth, gapX, gapY);
            if (pts.Count < 2)
            {
                continue;
            }

            var labelRect = default(Rect);
            string? label = null;
            if (edge.Label is { Length: > 0 })
            {
                label = edge.Label;
                var labelFontSize = Math.Max(10, key.NodeFontSize - 1.5);
                var labelSize = MermaidTextRenderer.MeasureText(presenter, label, labelFontSize, FontWeight.Medium, maxWidth: 160);
                var pillSize = new Size(Math.Ceiling(labelSize.Width + 14), Math.Ceiling(labelSize.Height + 6));
                labelRect = MermaidLabelPlacement.Place(pillSize, Midpoint(pts), obstacles, area);
                obstacles.Add(labelRect);
            }

            placedEdges.Add(new PlacedEdge(pts, MermaidDrawingHelpers.CreateRoundedPath(pts, 6), label, labelRect));
        }

        return new BlockLayout(
            totalWidth,
            totalHeight,
            titleHeight,
            key.TitleFontSize,
            key.NodeFontSize,
            placedBlocks,
            placedEdges);
    }

    private static List<Point> RouteEdge(Rect from, Rect to, int index, double cellWidth, double gapX, double gapY)
    {
        var laneOffset = ((index % 3) - 1) * 6.0;
        var dx = to.Center.X - from.Center.X;
        var dy = to.Center.Y - from.Center.Y;

        // Same row (horizontal neighbors or skip-across channel)
        if (Math.Abs(dy) < 1)
        {
            if (Math.Abs(Math.Abs(dx) - (from.Width / 2 + to.Width / 2 + gapX)) < cellWidth * 0.6)
            {
                var start = dx >= 0 ? new Point(from.Right, from.Center.Y + laneOffset) : new Point(from.Left, from.Center.Y + laneOffset);
                var end = dx >= 0 ? new Point(to.Left, to.Center.Y + laneOffset) : new Point(to.Right, to.Center.Y + laneOffset);
                return [start, end];
            }

            // Detour through upper horizontal gap channel
            var channelY = from.Top - gapY * 0.45 + laneOffset;
            var pStart = new Point(from.Center.X, from.Top);
            var pEnd = new Point(to.Center.X, to.Top);
            return [pStart, new Point(pStart.X, channelY), new Point(pEnd.X, channelY), pEnd];
        }

        // Same column
        if (Math.Abs(dx) < 1)
        {
            if (Math.Abs(Math.Abs(dy) - (from.Height + gapY)) < 2)
            {
                var start = dy >= 0 ? new Point(from.Center.X + laneOffset, from.Bottom) : new Point(from.Center.X + laneOffset, from.Top);
                var end = dy >= 0 ? new Point(to.Center.X + laneOffset, to.Top) : new Point(to.Center.X + laneOffset, to.Bottom);
                return [start, end];
            }

            var channelX = from.Right + gapX * 0.45 + laneOffset;
            var pStart = new Point(from.Right, from.Center.Y);
            var pEnd = new Point(to.Right, to.Center.Y);
            return [pStart, new Point(channelX, pStart.Y), new Point(channelX, pEnd.Y), pEnd];
        }

        // Cross-row & cross-column orthogonal route via horizontal gap channel
        var goDown = dy > 0;
        var s = goDown ? new Point(from.Center.X, from.Bottom) : new Point(from.Center.X, from.Top);
        var e = goDown ? new Point(to.Center.X, to.Top) : new Point(to.Center.X, to.Bottom);
        var midY = (s.Y + e.Y) / 2 + laneOffset;
        return [s, new Point(s.X, midY), new Point(e.X, midY), e];
    }

    private static Point Midpoint(IReadOnlyList<Point> pts)
    {
        var idx = pts.Count / 2;
        if (pts.Count % 2 == 1)
        {
            return pts[idx];
        }

        return new Point((pts[idx - 1].X + pts[idx].X) / 2, (pts[idx - 1].Y + pts[idx].Y) / 2);
    }

    private readonly record struct CacheKey(
        BlockDiagram Diagram,
        string FontFamily,
        double ColumnGap,
        double RowGap,
        double MinCellWidth,
        double MinCellHeight,
        double TitleFontSize,
        double NodeFontSize);

    private sealed record PlacedBlock(string Label, bool Rounded, int PaletteIndex, Rect Bounds);
    private sealed record PlacedEdge(IReadOnlyList<Point> Points, StreamGeometry Geometry, string? Label, Rect LabelRect);

    private sealed record BlockLayout(
        double Width,
        double Height,
        double TitleHeight,
        double TitleFontSize,
        double NodeFontSize,
        IReadOnlyList<PlacedBlock> Blocks,
        IReadOnlyList<PlacedEdge> Edges);
}
