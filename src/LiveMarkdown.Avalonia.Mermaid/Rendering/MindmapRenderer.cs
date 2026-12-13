using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid mindmap diagrams.
/// </summary>
public class MindmapRenderer : MermaidRenderer
{
    private const double Padding = 28;

    private CacheKey _cacheKey;
    private MindmapLayout? _cachedLayout;

    /// <summary>
    /// Defines the <see cref="LevelGap"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LevelGapProperty =
        AvaloniaProperty.Register<MindmapRenderer, double>(nameof(LevelGap), 44);

    /// <summary>
    /// Horizontal (or vertical when transposed) spacing between depth levels.
    /// </summary>
    public double LevelGap
    {
        get => GetValue(LevelGapProperty);
        set => SetValue(LevelGapProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="SiblingGap"/> property.
    /// </summary>
    public static readonly StyledProperty<double> SiblingGapProperty =
        AvaloniaProperty.Register<MindmapRenderer, double>(nameof(SiblingGap), 16);

    /// <summary>
    /// Minimum spacing between sibling subtrees.
    /// </summary>
    public double SiblingGap
    {
        get => GetValue(SiblingGapProperty);
        set => SetValue(SiblingGapProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MaxLabelWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MaxLabelWidthProperty =
        AvaloniaProperty.Register<MindmapRenderer, double>(nameof(MaxLabelWidth), 180);

    /// <summary>
    /// Maximum text wrapping width for a single mindmap node label.
    /// </summary>
    public double MaxLabelWidth
    {
        get => GetValue(MaxLabelWidthProperty);
        set => SetValue(MaxLabelWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RootFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RootFontSizeProperty =
        AvaloniaProperty.Register<MindmapRenderer, double>(nameof(RootFontSize), 15);

    /// <summary>
    /// Font size of the root node label.
    /// </summary>
    public double RootFontSize
    {
        get => GetValue(RootFontSizeProperty);
        set => SetValue(RootFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="NodeFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> NodeFontSizeProperty =
        AvaloniaProperty.Register<MindmapRenderer, double>(nameof(NodeFontSize), 12.5);

    /// <summary>
    /// Font size of non-root node labels.
    /// </summary>
    public double NodeFontSize
    {
        get => GetValue(NodeFontSizeProperty);
        set => SetValue(NodeFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BranchPalette"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidColorPalette?> BranchPaletteProperty =
        AvaloniaProperty.Register<MindmapRenderer, MermaidColorPalette?>(nameof(BranchPalette));

    /// <summary>
    /// Optional color palette override applied to top-level mindmap branches.
    /// </summary>
    public MermaidColorPalette? BranchPalette
    {
        get => GetValue(BranchPaletteProperty);
        set => SetValue(BranchPaletteProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RootFillBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> RootFillBrushProperty =
        AvaloniaProperty.Register<MindmapRenderer, IBrush?>(nameof(RootFillBrush));

    /// <summary>
    /// Optional fill brush override for the root mindmap node.
    /// </summary>
    public IBrush? RootFillBrush
    {
        get => GetValue(RootFillBrushProperty);
        set => SetValue(RootFillBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="NodeCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> NodeCornerRadiusProperty =
        AvaloniaProperty.Register<MindmapRenderer, double>(nameof(NodeCornerRadius), 10);

    /// <summary>
    /// Corner radius of rounded rectangle mindmap nodes.
    /// </summary>
    public double NodeCornerRadius
    {
        get => GetValue(NodeCornerRadiusProperty);
        set => SetValue(NodeCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BranchStrokeThickness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BranchStrokeThicknessProperty =
        AvaloniaProperty.Register<MindmapRenderer, double>(nameof(BranchStrokeThickness), 1.8);

    /// <summary>
    /// Stroke thickness of connector curves between parent and child nodes.
    /// </summary>
    public double BranchStrokeThickness
    {
        get => GetValue(BranchStrokeThicknessProperty);
        set => SetValue(BranchStrokeThicknessProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified mindmap diagram.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, MindmapDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified mindmap diagram to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, MindmapDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        var surface = MermaidPaintCache.GetBrushColor(MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter), Colors.White);
        var palette = ResolvePalette(presenter, BranchPaletteProperty, BranchPalette);
        var branchWidth = Math.Max(0.5, BranchStrokeThickness);
        var nodeCorner = Math.Max(0, NodeCornerRadius);
        var rootAccent = ResolveSemanticColor(RootFillBrush, null, MermaidPaintCache.GetPaletteColor(palette, 0));

        // Draw connectors behind nodes
        foreach (var edge in layout.Edges)
        {
            var branchColor = MermaidPaintCache.GetPaletteColor(palette, edge.BranchIndex);
            var pen = MermaidPaintCache.GetPen(
                MermaidPaintCache.WithAlpha(branchColor, 0xCC),
                branchWidth,
                MermaidDashKind.Solid,
                PenLineCap.Round,
                PenLineJoin.Round);
            dc.DrawGeometry(null, pen, edge.Geometry);
        }

        // Draw nodes
        foreach (var node in layout.Nodes)
        {
            IBrush fill;
            IPen stroke;
            IBrush textBrush;

            if (node.IsRoot)
            {
                fill = MermaidPaintCache.GetBrush(rootAccent);
                stroke = MermaidPaintCache.GetPen(MermaidPaintCache.Blend(rootAccent, Colors.Black, 0.2), 1.6);
                textBrush = MermaidPaintCache.GetContrastForeground(rootAccent);
            }
            else
            {
                var branchColor = MermaidPaintCache.GetPaletteColor(palette, node.BranchIndex);
                var fillColor = MermaidPaintCache.Blend(surface, branchColor, 0.16);
                fill = MermaidPaintCache.GetBrush(fillColor);
                stroke = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(branchColor, 0xD8), 1.4);
                textBrush = presenter.Foreground ?? MermaidPaintCache.GetContrastForeground(fillColor);
            }

            DrawShape(dc, node.Shape, node.Bounds, fill, stroke, nodeCorner);

            var textBounds = node.Bounds.Deflate(node.TextInset);
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                node.Label,
                textBounds,
                node.FontSize,
                textBrush,
                node.IsRoot ? FontWeight.Bold : FontWeight.Medium);
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(LevelGap) or nameof(SiblingGap) or nameof(MaxLabelWidth) or
            nameof(RootFontSize) or nameof(NodeFontSize);
    }

    private MindmapLayout GetOrBuildLayout(MermaidPresenter presenter, MindmapDiagram diagram)
    {
        var key = new CacheKey(
            diagram,
            presenter.FontFamily.Name,
            LevelGap,
            SiblingGap,
            MaxLabelWidth,
            ResolveFontSize(presenter, RootFontSizeProperty, RootFontSize),
            ResolveFontSize(presenter, NodeFontSizeProperty, NodeFontSize));

        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        _cachedLayout = BuildLayout(presenter, diagram, key);
        return _cachedLayout;
    }

    private static MindmapLayout BuildLayout(MermaidPresenter presenter, MindmapDiagram diagram, CacheKey key)
    {
        var levelGap = Math.Max(20, key.LevelGap);
        var siblingGap = Math.Max(8, key.SiblingGap);
        var maxLabelWidth = Math.Max(80, key.MaxLabelWidth);

        var rootBox = MeasureTree(presenter, diagram.Root, 0, branchIndex: 0, key, maxLabelWidth);

        // First compute bidirectional horizontal layout; transpose to vertical top-down if extremely wide
        ComputeHorizontalTreeSizes(rootBox, siblingGap);
        var nodes = new List<PlacedNode>();
        var edges = new List<PendingEdge>();
        PlaceBidirectional(rootBox, levelGap, siblingGap, nodes, edges);

        NormalizeBounds(nodes, out var flatW, out var flatH);
        if (flatW > flatH * 3.6 && GetMaxDepth(rootBox) > 1)
        {
            nodes.Clear();
            edges.Clear();
            ComputeVerticalTreeSizes(rootBox, siblingGap);
            PlaceVertical(rootBox, 0, 0, levelGap, siblingGap, nodes, edges);
            NormalizeBounds(nodes, out _, out _);
        }

        // Shift into final padded canvas coordinates
        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;

        foreach (var node in nodes)
        {
            minX = Math.Min(minX, node.Bounds.Left);
            minY = Math.Min(minY, node.Bounds.Top);
            maxX = Math.Max(maxX, node.Bounds.Right);
            maxY = Math.Max(maxY, node.Bounds.Bottom);
        }

        var dx = Padding - minX;
        var dy = Padding - minY;
        for (var i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            nodes[i] = n with { Bounds = n.Bounds.Translate(new Vector(dx, dy)) };
        }

        var builtEdges = new List<PlacedEdge>(edges.Count);
        foreach (var edge in edges)
        {
            var start = new Point(edge.Start.X + dx, edge.Start.Y + dy);
            var end = new Point(edge.End.X + dx, edge.End.Y + dy);
            var geo = CreateCurveGeometry(start, end, edge.IsVertical);
            builtEdges.Add(new PlacedEdge(start, end, edge.IsVertical, edge.BranchIndex, geo));
        }

        return new MindmapLayout(
            Math.Ceiling(maxX - minX + Padding * 2),
            Math.Ceiling(maxY - minY + Padding * 2),
            nodes,
            builtEdges);
    }

    private static MeasuredNode MeasureTree(
        MermaidPresenter presenter,
        MindmapNode node,
        int depth,
        int branchIndex,
        CacheKey key,
        double maxLabelWidth)
    {
        var fontSize = depth == 0 ? key.RootFontSize : key.NodeFontSize;
        var weight = depth == 0 ? FontWeight.Bold : FontWeight.Medium;
        var textSize = MermaidTextRenderer.MeasureText(presenter, node.Label, fontSize, weight, maxWidth: maxLabelWidth);
        var textW = Math.Clamp(Math.Ceiling(textSize.Width), 24, maxLabelWidth);
        var textH = Math.Max(fontSize * 1.3, Math.Ceiling(textSize.Height));

        double padX;
        double padY;
        switch (node.Shape)
        {
            case MindmapShape.Circle:
            {
                var d = Math.Max(textW, textH) + 22;
                padX = (d - textW) / 2;
                padY = (d - textH) / 2;
                break;
            }
            case MindmapShape.Hexagon:
                padX = 20;
                padY = 10;
                break;
            case MindmapShape.Cloud:
            case MindmapShape.Bang:
                padX = 18;
                padY = 13;
                break;
            default:
                padX = depth == 0 ? 18 : 14;
                padY = depth == 0 ? 11 : 8;
                break;
        }

        var width = textW + padX * 2;
        var height = textH + padY * 2;
        var measuredChildren = new List<MeasuredNode>(node.Children.Count);

        for (var i = 0; i < node.Children.Count; i++)
        {
            var childBranchIndex = depth == 0 ? i : branchIndex;
            measuredChildren.Add(MeasureTree(presenter, node.Children[i], depth + 1, childBranchIndex, key, maxLabelWidth));
        }

        return new MeasuredNode(
            node.Label,
            node.Shape,
            depth == 0,
            branchIndex,
            fontSize,
            width,
            height,
            new Thickness(padX - 2, padY - 2),
            measuredChildren);
    }

    private static void ComputeHorizontalTreeSizes(MeasuredNode node, double siblingGap)
    {
        if (node.Children.Count == 0)
        {
            node.SubtreeExtent = node.Height;
            return;
        }

        var sum = 0.0;
        for (var i = 0; i < node.Children.Count; i++)
        {
            ComputeHorizontalTreeSizes(node.Children[i], siblingGap);
            sum += node.Children[i].SubtreeExtent;
            if (i > 0)
            {
                sum += siblingGap;
            }
        }

        node.SubtreeExtent = Math.Max(node.Height, sum);
    }

    private static void PlaceBidirectional(
        MeasuredNode root,
        double levelGap,
        double siblingGap,
        List<PlacedNode> nodes,
        List<PendingEdge> edges)
    {
        var rightChildren = new List<MeasuredNode>();
        var leftChildren = new List<MeasuredNode>();

        if (root.Children.Count <= 2)
        {
            rightChildren.AddRange(root.Children);
        }
        else
        {
            for (var i = 0; i < root.Children.Count; i++)
            {
                if (i % 2 == 0)
                {
                    rightChildren.Add(root.Children[i]);
                }
                else
                {
                    leftChildren.Add(root.Children[i]);
                }
            }
        }

        var rightExtent = SumExtent(rightChildren, siblingGap);
        var leftExtent = SumExtent(leftChildren, siblingGap);
        var centerHeight = Math.Max(root.Height, Math.Max(rightExtent, leftExtent));

        var rootRect = new Rect(-root.Width / 2, (centerHeight - root.Height) / 2, root.Width, root.Height);
        nodes.Add(root.ToPlaced(rootRect));

        PlaceSide(rightChildren, rootRect, +1, rightExtent, centerHeight, levelGap, siblingGap, nodes, edges);
        PlaceSide(leftChildren, rootRect, -1, leftExtent, centerHeight, levelGap, siblingGap, nodes, edges);
    }

    private static void PlaceSide(
        List<MeasuredNode> children,
        Rect parentRect,
        int direction,
        double groupExtent,
        double centerHeight,
        double levelGap,
        double siblingGap,
        List<PlacedNode> nodes,
        List<PendingEdge> edges)
    {
        var y = (centerHeight - groupExtent) / 2;
        foreach (var child in children)
        {
            var childTop = y + (child.SubtreeExtent - child.Height) / 2;
            var childX = direction > 0
                ? parentRect.Right + levelGap
                : parentRect.Left - levelGap - child.Width;
            var childRect = new Rect(childX, childTop, child.Width, child.Height);
            nodes.Add(child.ToPlaced(childRect));

            var start = direction > 0
                ? new Point(parentRect.Right, parentRect.Center.Y)
                : new Point(parentRect.Left, parentRect.Center.Y);
            var end = direction > 0
                ? new Point(childRect.Left, childRect.Center.Y)
                : new Point(childRect.Right, childRect.Center.Y);
            edges.Add(new PendingEdge(start, end, false, child.BranchIndex));

            PlaceSubtreeHorizontal(child, childRect, y, direction, levelGap, siblingGap, nodes, edges);
            y += child.SubtreeExtent + siblingGap;
        }
    }

    private static void PlaceSubtreeHorizontal(
        MeasuredNode parent,
        Rect parentRect,
        double blockTop,
        int direction,
        double levelGap,
        double siblingGap,
        List<PlacedNode> nodes,
        List<PendingEdge> edges)
    {
        if (parent.Children.Count == 0)
        {
            return;
        }

        var childrenExtent = SumExtent(parent.Children, siblingGap);
        var y = blockTop + (parent.SubtreeExtent - childrenExtent) / 2;

        foreach (var child in parent.Children)
        {
            var childTop = y + (child.SubtreeExtent - child.Height) / 2;
            var childX = direction > 0
                ? parentRect.Right + levelGap
                : parentRect.Left - levelGap - child.Width;
            var childRect = new Rect(childX, childTop, child.Width, child.Height);
            nodes.Add(child.ToPlaced(childRect));

            var start = direction > 0
                ? new Point(parentRect.Right, parentRect.Center.Y)
                : new Point(parentRect.Left, parentRect.Center.Y);
            var end = direction > 0
                ? new Point(childRect.Left, childRect.Center.Y)
                : new Point(childRect.Right, childRect.Center.Y);
            edges.Add(new PendingEdge(start, end, false, child.BranchIndex));

            PlaceSubtreeHorizontal(child, childRect, y, direction, levelGap, siblingGap, nodes, edges);
            y += child.SubtreeExtent + siblingGap;
        }
    }

    private static void ComputeVerticalTreeSizes(MeasuredNode node, double siblingGap)
    {
        if (node.Children.Count == 0)
        {
            node.SubtreeExtent = node.Width;
            return;
        }

        var sum = 0.0;
        for (var i = 0; i < node.Children.Count; i++)
        {
            ComputeVerticalTreeSizes(node.Children[i], siblingGap);
            sum += node.Children[i].SubtreeExtent;
            if (i > 0)
            {
                sum += siblingGap;
            }
        }

        node.SubtreeExtent = Math.Max(node.Width, sum);
    }

    private static void PlaceVertical(
        MeasuredNode node,
        double blockLeft,
        double topY,
        double levelGap,
        double siblingGap,
        List<PlacedNode> nodes,
        List<PendingEdge> edges)
    {
        var rect = new Rect(blockLeft + (node.SubtreeExtent - node.Width) / 2, topY, node.Width, node.Height);
        nodes.Add(node.ToPlaced(rect));

        if (node.Children.Count == 0)
        {
            return;
        }

        var childrenExtent = SumExtent(node.Children, siblingGap);
        var x = blockLeft + (node.SubtreeExtent - childrenExtent) / 2;
        var childY = rect.Bottom + levelGap;

        foreach (var child in node.Children)
        {
            PlaceVertical(child, x, childY, levelGap, siblingGap, nodes, edges);
            var childRect = nodes.First(n => ReferenceEquals(n.Source, child)).Bounds;
            edges.Add(new PendingEdge(
                new Point(rect.Center.X, rect.Bottom),
                new Point(childRect.Center.X, childRect.Top),
                true,
                child.BranchIndex));
            x += child.SubtreeExtent + siblingGap;
        }
    }

    private static double SumExtent(IReadOnlyList<MeasuredNode> list, double gap)
    {
        var sum = 0.0;
        for (var i = 0; i < list.Count; i++)
        {
            sum += list[i].SubtreeExtent;
            if (i > 0)
            {
                sum += gap;
            }
        }

        return sum;
    }

    private static int GetMaxDepth(MeasuredNode node)
    {
        var max = 0;
        foreach (var child in node.Children)
        {
            max = Math.Max(max, 1 + GetMaxDepth(child));
        }

        return max;
    }

    private static void NormalizeBounds(List<PlacedNode> nodes, out double width, out double height)
    {
        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;

        foreach (var n in nodes)
        {
            minX = Math.Min(minX, n.Bounds.Left);
            minY = Math.Min(minY, n.Bounds.Top);
            maxX = Math.Max(maxX, n.Bounds.Right);
            maxY = Math.Max(maxY, n.Bounds.Bottom);
        }

        width = Math.Max(1, maxX - minX);
        height = Math.Max(1, maxY - minY);
    }

    private static StreamGeometry CreateCurveGeometry(Point start, Point end, bool isVertical)
    {
        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        ctx.BeginFigure(start, isFilled: false);
        if (isVertical)
        {
            var midY = (start.Y + end.Y) / 2;
            ctx.CubicBezierTo(new Point(start.X, midY), new Point(end.X, midY), end);
        }
        else
        {
            var midX = (start.X + end.X) / 2;
            ctx.CubicBezierTo(new Point(midX, start.Y), new Point(midX, end.Y), end);
        }

        return geo;
    }

    private static void DrawShape(DrawingContext dc, MindmapShape shape, Rect bounds, IBrush fill, IPen stroke, double nodeCornerRadius)
    {
        switch (shape)
        {
            case MindmapShape.Square:
                dc.DrawRectangle(fill, stroke, bounds, 2, 2);
                break;
            case MindmapShape.Circle:
            {
                var r = Math.Min(bounds.Width, bounds.Height) / 2;
                dc.DrawEllipse(fill, stroke, bounds.Center, r, r);
                break;
            }
            case MindmapShape.Hexagon:
            {
                var cut = Math.Min(14, bounds.Width * 0.16);
                MermaidDrawingHelpers.DrawPolygon(
                    dc,
                    fill,
                    stroke,
                    new Point(bounds.Left + cut, bounds.Top),
                    new Point(bounds.Right - cut, bounds.Top),
                    new Point(bounds.Right, bounds.Center.Y),
                    new Point(bounds.Right - cut, bounds.Bottom),
                    new Point(bounds.Left + cut, bounds.Bottom),
                    new Point(bounds.Left, bounds.Center.Y));
                break;
            }
            case MindmapShape.Bang:
            {
                var points = new List<Point>(16);
                var cx = bounds.Center.X;
                var cy = bounds.Center.Y;
                var rx = bounds.Width * 0.5;
                var ry = bounds.Height * 0.5;
                for (var i = 0; i < 16; i++)
                {
                    var angle = i * Math.PI * 2 / 16;
                    var factor = i % 2 == 0 ? 1.06 : 0.86;
                    points.Add(new Point(cx + Math.Cos(angle) * rx * factor, cy + Math.Sin(angle) * ry * factor));
                }

                MermaidDrawingHelpers.DrawPolygon(dc, fill, stroke, [.. points]);
                break;
            }
            case MindmapShape.Cloud:
            {
                var geo = new StreamGeometry();
                var x = bounds.X;
                var y = bounds.Y;
                var w = bounds.Width;
                var h = bounds.Height;
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(new Point(x + w * 0.18, y + h * 0.82), isFilled: true);
                    ctx.CubicBezierTo(new Point(x - w * 0.04, y + h * 0.78), new Point(x - w * 0.02, y + h * 0.36), new Point(x + w * 0.16, y + h * 0.32));
                    ctx.CubicBezierTo(new Point(x + w * 0.18, y + h * 0.02), new Point(x + w * 0.52, y - h * 0.02), new Point(x + w * 0.62, y + h * 0.22));
                    ctx.CubicBezierTo(new Point(x + w * 0.82, y + h * 0.08), new Point(x + w * 1.04, y + h * 0.32), new Point(x + w * 0.94, y + h * 0.54));
                    ctx.CubicBezierTo(new Point(x + w * 1.04, y + h * 0.78), new Point(x + w * 0.84, y + h * 0.96), new Point(x + w * 0.66, y + h * 0.88));
                    ctx.CubicBezierTo(new Point(x + w * 0.48, y + h * 0.98), new Point(x + w * 0.28, y + h * 0.96), new Point(x + w * 0.18, y + h * 0.82));
                    ctx.EndFigure(isClosed: true);
                }

                dc.DrawGeometry(fill, stroke, geo);
                break;
            }
            default:
            {
                var radius = shape == MindmapShape.Default ? bounds.Height / 2 : nodeCornerRadius;
                dc.DrawRectangle(fill, stroke, bounds, radius, radius);
                break;
            }
        }
    }

    private readonly record struct CacheKey(
        MindmapDiagram Diagram,
        string FontFamily,
        double LevelGap,
        double SiblingGap,
        double MaxLabelWidth,
        double RootFontSize,
        double NodeFontSize);

    private sealed class MeasuredNode(
        string label,
        MindmapShape shape,
        bool isRoot,
        int branchIndex,
        double fontSize,
        double width,
        double height,
        Thickness textInset,
        List<MeasuredNode> children)
    {
        public string Label { get; } = label;
        public MindmapShape Shape { get; } = shape;
        public bool IsRoot { get; } = isRoot;
        public int BranchIndex { get; } = branchIndex;
        public double FontSize { get; } = fontSize;
        public double Width { get; } = width;
        public double Height { get; } = height;
        public Thickness TextInset { get; } = textInset;
        public List<MeasuredNode> Children { get; } = children;
        public double SubtreeExtent { get; set; }

        public PlacedNode ToPlaced(Rect bounds) =>
            new(this, Label, Shape, IsRoot, BranchIndex, FontSize, TextInset, bounds);
    }

    private readonly record struct PlacedNode(
        MeasuredNode Source,
        string Label,
        MindmapShape Shape,
        bool IsRoot,
        int BranchIndex,
        double FontSize,
        Thickness TextInset,
        Rect Bounds);

    private readonly record struct PendingEdge(
        Point Start,
        Point End,
        bool IsVertical,
        int BranchIndex);

    private readonly record struct PlacedEdge(
        Point Start,
        Point End,
        bool IsVertical,
        int BranchIndex,
        StreamGeometry Geometry);

    private sealed record MindmapLayout(
        double Width,
        double Height,
        IReadOnlyList<PlacedNode> Nodes,
        IReadOnlyList<PlacedEdge> Edges);
}
