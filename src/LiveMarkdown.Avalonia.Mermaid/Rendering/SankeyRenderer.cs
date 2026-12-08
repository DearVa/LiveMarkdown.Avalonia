using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid Sankey flow diagrams.
/// </summary>
public class SankeyRenderer : MermaidRenderer
{
    private const double EmptyWidth = 320;
    private const double EmptyHeight = 120;
    private const double Padding = 24;

    private CacheKey _cacheKey;
    private SankeyLayout? _cachedLayout;

    /// <summary>
    /// Defines the <see cref="NodePalette"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidColorPalette?> NodePaletteProperty =
        AvaloniaProperty.Register<SankeyRenderer, MermaidColorPalette?>(nameof(NodePalette));

    /// <summary>
    /// Optional color palette used for Sankey node bars and flow ribbons.
    /// When unset, falls back to <see cref="MermaidPresenter.DataPalette"/>.
    /// </summary>
    public MermaidColorPalette? NodePalette
    {
        get => GetValue(NodePaletteProperty);
        set => SetValue(NodePaletteProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="NodeWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> NodeWidthProperty =
        AvaloniaProperty.Register<SankeyRenderer, double>(nameof(NodeWidth), 14);

    /// <summary>
    /// Width of each vertical node bar.
    /// </summary>
    public double NodeWidth
    {
        get => GetValue(NodeWidthProperty);
        set => SetValue(NodeWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="NodeVerticalGap"/> property.
    /// </summary>
    public static readonly StyledProperty<double> NodeVerticalGapProperty =
        AvaloniaProperty.Register<SankeyRenderer, double>(nameof(NodeVerticalGap), 14);

    /// <summary>
    /// Vertical spacing between stacked nodes within the same column.
    /// </summary>
    public double NodeVerticalGap
    {
        get => GetValue(NodeVerticalGapProperty);
        set => SetValue(NodeVerticalGapProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MinNodeHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MinNodeHeightProperty =
        AvaloniaProperty.Register<SankeyRenderer, double>(nameof(MinNodeHeight), 14);

    /// <summary>
    /// Minimum height applied to small-flow node bars.
    /// </summary>
    public double MinNodeHeight
    {
        get => GetValue(MinNodeHeightProperty);
        set => SetValue(MinNodeHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ColumnGap"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ColumnGapProperty =
        AvaloniaProperty.Register<SankeyRenderer, double>(nameof(ColumnGap), 156);

    /// <summary>
    /// Horizontal spacing between adjacent topological columns.
    /// </summary>
    public double ColumnGap
    {
        get => GetValue(ColumnGapProperty);
        set => SetValue(ColumnGapProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TargetHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TargetHeightProperty =
        AvaloniaProperty.Register<SankeyRenderer, double>(nameof(TargetHeight), 340);

    /// <summary>
    /// Target height used when scaling flow ribbons proportionally.
    /// </summary>
    public double TargetHeight
    {
        get => GetValue(TargetHeightProperty);
        set => SetValue(TargetHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LabelFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LabelFontSizeProperty =
        AvaloniaProperty.Register<SankeyRenderer, double>(nameof(LabelFontSize), 11.5);

    /// <summary>
    /// Font size of node name and flow total labels.
    /// </summary>
    public double LabelFontSize
    {
        get => GetValue(LabelFontSizeProperty);
        set => SetValue(LabelFontSizeProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified Sankey diagram.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, SankeyDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified Sankey diagram to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, SankeyDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);

        if (layout.Nodes.Count == 0)
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                "Empty sankey diagram",
                new Rect(Padding, 20, layout.Width - Padding * 2, layout.Height - 40),
                layout.LabelFontSize,
                presenter.SecondaryForeground);
            return;
        }

        var palette = ResolvePalette(presenter, NodePaletteProperty, NodePalette);

        // Draw curved flow ribbons behind node bars
        foreach (var ribbon in layout.Ribbons)
        {
            var srcColor = MermaidPaintCache.GetPaletteColor(palette, ribbon.SourceColorIndex);
            var dstColor = MermaidPaintCache.GetPaletteColor(palette, ribbon.TargetColorIndex);
            var gradient = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(MermaidPaintCache.WithAlpha(srcColor, 0x6E), 0),
                    new GradientStop(MermaidPaintCache.WithAlpha(dstColor, 0x6E), 1)
                }
            };
            var outline = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(srcColor, 0x45), 0.7);
            dc.DrawGeometry(gradient, outline, ribbon.Geometry);
        }

        // Draw node bars
        var barBorder = MermaidPaintCache.GetBrushColor(MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter), Colors.White);
        var barStroke = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(barBorder, 0xB0), 1);
        foreach (var node in layout.Nodes)
        {
            var nodeColor = MermaidPaintCache.GetPaletteColor(palette, node.ColorIndex);
            dc.DrawRectangle(MermaidPaintCache.GetBrush(nodeColor), barStroke, node.Bounds, 3, 3);
        }

        // Draw haloed node + value labels on top so labels stay legible over ribbons
        foreach (var node in layout.Nodes)
        {
            var align = node.LabelOnLeft ? TextAlignment.Right : TextAlignment.Left;
            var anchorX = node.LabelOnLeft ? node.Bounds.Left - 8 : node.Bounds.Right + 8;
            MermaidTextRenderer.DrawHaloText(
                dc,
                presenter,
                node.DisplayText,
                anchorX,
                node.Bounds.Center.Y,
                layout.LabelFontSize,
                presenter.Foreground,
                align,
                centerVertically: true,
                FontWeight.Medium);
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(ColumnGap) or nameof(TargetHeight) or nameof(LabelFontSize) or
            nameof(NodeWidth) or nameof(NodeVerticalGap) or nameof(MinNodeHeight);
    }

    private SankeyLayout GetOrBuildLayout(MermaidPresenter presenter, SankeyDiagram diagram)
    {
        var labelFontSize = ResolveFontSize(presenter, LabelFontSizeProperty, LabelFontSize);
        var nodeWidth = Math.Max(4, NodeWidth);
        var nodeVerticalGap = Math.Max(2, NodeVerticalGap);
        var minNodeHeight = Math.Max(4, MinNodeHeight);
        var key = new CacheKey(
            diagram,
            presenter.FontFamily.Name,
            ColumnGap,
            TargetHeight,
            labelFontSize,
            nodeWidth,
            nodeVerticalGap,
            minNodeHeight);
        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        _cachedLayout = BuildLayout(presenter, diagram, key);
        return _cachedLayout;
    }

    private static SankeyLayout BuildLayout(MermaidPresenter presenter, SankeyDiagram diagram, CacheKey key)
    {
        var validLinks = diagram.Links.Where(l => l.Value > 0 && l.Source != l.Target).ToList();
        if (validLinks.Count == 0)
        {
            return new SankeyLayout(EmptyWidth, EmptyHeight, key.LabelFontSize, [], []);
        }

        var nodeOrder = new List<string>();
        var nodeIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        var inSum = new Dictionary<string, double>(StringComparer.Ordinal);
        var outSum = new Dictionary<string, double>(StringComparer.Ordinal);

        void EnsureNode(string name)
        {
            if (nodeIndex.ContainsKey(name))
            {
                return;
            }

            nodeIndex[name] = nodeOrder.Count;
            nodeOrder.Add(name);
            inSum[name] = 0;
            outSum[name] = 0;
        }

        foreach (var link in validLinks)
        {
            EnsureNode(link.Source);
            EnsureNode(link.Target);
            outSum[link.Source] += link.Value;
            inSum[link.Target] += link.Value;
        }

        // Longest-path layer assignment with cycle-safe relaxation cap
        var layer = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var name in nodeOrder)
        {
            layer[name] = 0;
        }

        var maxPasses = nodeOrder.Count;
        for (var pass = 0; pass < maxPasses; pass++)
        {
            var changed = false;
            foreach (var link in validLinks)
            {
                var nextLayer = Math.Min(maxPasses, layer[link.Source] + 1);
                if (nextLayer > layer[link.Target])
                {
                    layer[link.Target] = nextLayer;
                    changed = true;
                }
            }

            if (!changed)
            {
                break;
            }
        }

        var maxLayer = layer.Values.Max();
        // Compact pure sinks without outgoing edges to final column
        foreach (var name in nodeOrder)
        {
            if (outSum[name] == 0 && inSum[name] > 0)
            {
                layer[name] = maxLayer;
            }
        }

        var columns = new List<string>[maxLayer + 1];
        for (var c = 0; c <= maxLayer; c++)
        {
            columns[c] = [];
        }

        foreach (var name in nodeOrder)
        {
            columns[layer[name]].Add(name);
        }

        // Compute global scale based on tallest column
        var maxColFlow = 1.0;
        var maxColItems = 1;
        for (var c = 0; c <= maxLayer; c++)
        {
            if (columns[c].Count == 0)
            {
                continue;
            }

            maxColItems = Math.Max(maxColItems, columns[c].Count);
            var sum = columns[c].Sum(n => Math.Max(inSum[n], outSum[n]));
            maxColFlow = Math.Max(maxColFlow, sum);
        }

        var usableH = Math.Max(180, key.TargetHeight - Padding * 2 - (maxColItems - 1) * key.NodeVerticalGap);
        var pxPerUnit = usableH / maxColFlow;

        // Measure label margins (last column labels extend to the right)
        var maxRightLabelW = 0.0;
        var maxLeftLabelW = 0.0;
        var displayByName = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var name in nodeOrder)
        {
            var total = Math.Max(inSum[name], outSum[name]);
            var text = $"{name} ({total.ToString("0.##", CultureInfo.InvariantCulture)})";
            displayByName[name] = text;
            var w = MermaidTextRenderer.MeasureText(presenter, text, key.LabelFontSize, FontWeight.Medium).Width + 16;

            if (layer[name] == maxLayer && maxLayer > 0)
            {
                maxRightLabelW = Math.Max(maxRightLabelW, w);
            }
            else if (layer[name] == 0 && maxLayer > 0)
            {
                // Label goes on the right of col 0 except if single column
            }

            if (layer[name] > 0 && layer[name] == maxLayer)
            {
                maxRightLabelW = Math.Max(maxRightLabelW, w);
            }
            else if (columns[0].Contains(name) && maxLayer == 0)
            {
                maxLeftLabelW = Math.Max(maxLeftLabelW, w);
            }
        }

        var colGap = Math.Max(90, key.ColumnGap);
        var startX = Padding + maxLeftLabelW;
        var columnX = new double[maxLayer + 1];
        for (var c = 0; c <= maxLayer; c++)
        {
            columnX[c] = startX + c * (key.NodeWidth + colGap);
        }

        // Compute total height of tallest laid-out column so smaller columns center vertically
        var colHeights = new double[maxLayer + 1];
        var canvasContentH = 0.0;
        for (var c = 0; c <= maxLayer; c++)
        {
            var list = columns[c];
            if (list.Count == 0)
            {
                continue;
            }

            var h = 0.0;
            for (var i = 0; i < list.Count; i++)
            {
                h += Math.Max(key.MinNodeHeight, Math.Max(inSum[list[i]], outSum[list[i]]) * pxPerUnit);
                if (i > 0)
                {
                    h += key.NodeVerticalGap;
                }
            }

            colHeights[c] = h;
            canvasContentH = Math.Max(canvasContentH, h);
        }

        var placedNodes = new List<PlacedNode>(nodeOrder.Count);
        var nodeMap = new Dictionary<string, PlacedNode>(StringComparer.Ordinal);
        var sourceOffset = new Dictionary<string, double>(StringComparer.Ordinal);
        var targetOffset = new Dictionary<string, double>(StringComparer.Ordinal);

        for (var c = 0; c <= maxLayer; c++)
        {
            var list = columns[c];
            var y = Padding + (canvasContentH - colHeights[c]) / 2;
            foreach (var name in list)
            {
                var nodeFlow = Math.Max(inSum[name], outSum[name]);
                var barH = Math.Max(key.MinNodeHeight, nodeFlow * pxPerUnit);
                var bounds = new Rect(columnX[c], y, key.NodeWidth, barH);
                var placed = new PlacedNode(displayByName[name], bounds, nodeIndex[name], c > 0 && c != maxLayer && outSum[name] == 0);
                placedNodes.Add(placed);
                nodeMap[name] = placed;
                sourceOffset[name] = 0;
                targetOffset[name] = 0;
                y += barH + key.NodeVerticalGap;
            }
        }

        // Build curved link ribbons sorted by target Y to minimize crossings
        var orderedLinks = validLinks
            .OrderBy(l => layer[l.Source])
            .ThenBy(l => nodeMap[l.Source].Bounds.Y)
            .ThenBy(l => nodeMap[l.Target].Bounds.Y)
            .ToList();

        var ribbons = new List<PlacedRibbon>(orderedLinks.Count);
        foreach (var link in orderedLinks)
        {
            var src = nodeMap[link.Source];
            var dst = nodeMap[link.Target];

            var srcFlow = Math.Max(1e-6, Math.Max(inSum[link.Source], outSum[link.Source]));
            var dstFlow = Math.Max(1e-6, Math.Max(inSum[link.Target], outSum[link.Target]));

            var hSrc = Math.Max(2, src.Bounds.Height * (link.Value / srcFlow));
            var hDst = Math.Max(2, dst.Bounds.Height * (link.Value / dstFlow));

            var sy0 = Math.Min(src.Bounds.Bottom - hSrc, src.Bounds.Y + sourceOffset[link.Source]);
            var sy1 = sy0 + hSrc;
            sourceOffset[link.Source] += hSrc;

            var dy0 = Math.Min(dst.Bounds.Bottom - hDst, dst.Bounds.Y + targetOffset[link.Target]);
            var dy1 = dy0 + hDst;
            targetOffset[link.Target] += hDst;

            var x0 = src.Bounds.Right;
            var x1 = dst.Bounds.Left;
            var midX = (x0 + x1) / 2;

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(x0, sy0), isFilled: true);
                ctx.CubicBezierTo(new Point(midX, sy0), new Point(midX, dy0), new Point(x1, dy0));
                ctx.LineTo(new Point(x1, dy1));
                ctx.CubicBezierTo(new Point(midX, dy1), new Point(midX, sy1), new Point(x0, sy1));
                ctx.EndFigure(isClosed: true);
            }

            ribbons.Add(new PlacedRibbon(geo, src.ColorIndex, dst.ColorIndex));
        }

        // Keep right-most labels inside canvas bounds
        var maxNodeRight = placedNodes.Max(n => n.Bounds.Right);
        var width = maxNodeRight + Math.Max(Padding, maxRightLabelW + Padding);
        var height = Math.Max(EmptyHeight, canvasContentH + Padding * 2);

        return new SankeyLayout(width, height, key.LabelFontSize, placedNodes, ribbons);
    }

    private readonly record struct CacheKey(
        SankeyDiagram Diagram,
        string FontFamily,
        double ColumnGap,
        double TargetHeight,
        double LabelFontSize,
        double NodeWidth,
        double NodeVerticalGap,
        double MinNodeHeight);

    private readonly record struct PlacedNode(
        string DisplayText,
        Rect Bounds,
        int ColorIndex,
        bool LabelOnLeft);

    private readonly record struct PlacedRibbon(
        StreamGeometry Geometry,
        int SourceColorIndex,
        int TargetColorIndex);

    private sealed record SankeyLayout(
        double Width,
        double Height,
        double LabelFontSize,
        IReadOnlyList<PlacedNode> Nodes,
        IReadOnlyList<PlacedRibbon> Ribbons);
}
