using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid hierarchical tree-view diagrams.
/// </summary>
public class TreeViewRenderer : MermaidRenderer
{
    private const double EmptyWidth = 240;
    private const double EmptyHeight = 100;
    private const double Padding = 20;

    private CacheKey _cacheKey;
    private TreeViewLayout? _cachedLayout;

    /// <summary>
    /// Defines the <see cref="BranchPalette"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidColorPalette?> BranchPaletteProperty =
        AvaloniaProperty.Register<TreeViewRenderer, MermaidColorPalette?>(nameof(BranchPalette));

    /// <summary>
    /// Optional color palette used for top-level branches, folder icons, and highlight pills.
    /// When unset, falls back to <see cref="MermaidPresenter.DataPalette"/>.
    /// </summary>
    public MermaidColorPalette? BranchPalette
    {
        get => GetValue(BranchPaletteProperty);
        set => SetValue(BranchPaletteProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IconSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> IconSizeProperty =
        AvaloniaProperty.Register<TreeViewRenderer, double>(nameof(IconSize), 18);

    /// <summary>
    /// Size of folder and file icons drawn next to tree labels.
    /// </summary>
    public double IconSize
    {
        get => GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ConnectorCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ConnectorCornerRadiusProperty =
        AvaloniaProperty.Register<TreeViewRenderer, double>(nameof(ConnectorCornerRadius), 5);

    /// <summary>
    /// Corner radius applied to tree connector bends and highlighted row pills.
    /// </summary>
    public double ConnectorCornerRadius
    {
        get => GetValue(ConnectorCornerRadiusProperty);
        set => SetValue(ConnectorCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RowHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RowHeightProperty =
        AvaloniaProperty.Register<TreeViewRenderer, double>(nameof(RowHeight), 28);

    /// <summary>
    /// Height allocated to each node row.
    /// </summary>
    public double RowHeight
    {
        get => GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IndentWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> IndentWidthProperty =
        AvaloniaProperty.Register<TreeViewRenderer, double>(nameof(IndentWidth), 22);

    /// <summary>
    /// Horizontal indentation per tree depth level.
    /// </summary>
    public double IndentWidth
    {
        get => GetValue(IndentWidthProperty);
        set => SetValue(IndentWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LabelFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LabelFontSizeProperty =
        AvaloniaProperty.Register<TreeViewRenderer, double>(nameof(LabelFontSize), 12.5);

    /// <summary>
    /// Font size of node labels and optional descriptions.
    /// </summary>
    public double LabelFontSize
    {
        get => GetValue(LabelFontSizeProperty);
        set => SetValue(LabelFontSizeProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified tree-view diagram.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, TreeViewDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified tree-view diagram to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, TreeViewDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);

        if (layout.Rows.Count == 0)
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                "Empty treeView",
                new Rect(Padding, 16, layout.Width - Padding * 2, layout.Height - 32),
                layout.LabelFontSize,
                presenter.SecondaryForeground);
            return;
        }

        var palette = ResolvePalette(presenter, BranchPaletteProperty, BranchPalette);
        var borderColor = MermaidPaintCache.GetBrushColor(presenter.NodeStroke, Colors.Gray);
        var surfaceFill = MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter);
        var ink = presenter.Foreground ?? Brushes.Gray;
        var infoColor = MermaidPaintCache.GetBrushColor(presenter.InfoBrush, MermaidPaintCache.InfoColor);
        var folderBand = MermaidPaintCache.GetBrush(infoColor, 0x35);
        var pillRadius = Math.Max(0, ConnectorCornerRadius);

        // Highlight pills first
        foreach (var row in layout.Rows)
        {
            if (row.IsHighlighted)
            {
                var branchColor = MermaidPaintCache.GetPaletteColor(palette, row.BranchIndex);
                var highlightColor = MermaidPaintCache.WithAlpha(branchColor, 0x26);
                var highlightStroke = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(branchColor, 0x70), 1);
                dc.DrawRectangle(
                    MermaidPaintCache.GetBrush(highlightColor),
                    highlightStroke,
                    new Rect(row.HighlightX, row.Y + 2, layout.Width - Padding - row.HighlightX, layout.RowHeight - 4),
                    pillRadius,
                    pillRadius);
            }
        }

        // Rounded L-connectors behind icons & text
        foreach (var conn in layout.Connectors)
        {
            var branchColor = MermaidPaintCache.GetPaletteColor(palette, conn.BranchIndex);
            var pen = MermaidPaintCache.GetPen(
                MermaidPaintCache.Blend(borderColor, branchColor, 0.35),
                1.2,
                MermaidDashKind.Solid,
                PenLineCap.Round,
                PenLineJoin.Round);
            dc.DrawGeometry(null, pen, conn.Geometry);
        }

        // Icons, labels, and aligned descriptions
        foreach (var row in layout.Rows)
        {
            if (row.IconName is not null)
            {
                var iconSlot = new Rect(row.IconX, row.Y + (layout.RowHeight - layout.IconSize) / 2, layout.IconSize, layout.IconSize);
                var branchColor = MermaidPaintCache.GetPaletteColor(palette, row.BranchIndex);
                var iconInk = row.IsDirectory ? MermaidPaintCache.GetBrush(branchColor) : ink;
                MermaidDrawingHelpers.DrawVectorIcon(dc, row.IconName, iconSlot, iconInk, surfaceFill, folderBand);
            }

            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                row.Label,
                new Rect(row.LabelX, row.Y, Math.Max(40, Math.Ceiling(row.LabelWidth) + 4), layout.RowHeight),
                layout.LabelFontSize,
                presenter.Foreground,
                row.IsDirectory ? FontWeight.SemiBold : FontWeight.Normal,
                TextAlignment.Left);

            if (row.Description is { Length: > 0 })
            {
                MermaidTextRenderer.DrawTextInRect(
                    dc,
                    presenter,
                    row.Description,
                    new Rect(layout.DescriptionColumnX, row.Y, Math.Max(40, layout.Width - Padding - layout.DescriptionColumnX), layout.RowHeight),
                    Math.Max(8, layout.LabelFontSize - 0.5),
                    presenter.SecondaryForeground,
                    alignment: TextAlignment.Left);
            }
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(RowHeight) or nameof(IndentWidth) or nameof(LabelFontSize) or nameof(IconSize);
    }

    private TreeViewLayout GetOrBuildLayout(MermaidPresenter presenter, TreeViewDiagram diagram)
    {
        var labelFontSize = ResolveFontSize(presenter, LabelFontSizeProperty, LabelFontSize);
        var iconSize = Math.Clamp(IconSize, 10, 32);
        var connectorCornerRadius = Math.Max(0, ConnectorCornerRadius);
        var key = new CacheKey(
            diagram,
            presenter.FontFamily.Name,
            RowHeight,
            IndentWidth,
            labelFontSize,
            iconSize,
            connectorCornerRadius);
        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        _cachedLayout = BuildLayout(presenter, diagram, key);
        return _cachedLayout;
    }

    private static TreeViewLayout BuildLayout(MermaidPresenter presenter, TreeViewDiagram diagram, CacheKey key)
    {
        if (diagram.Roots.Count == 0)
        {
            return new TreeViewLayout(EmptyWidth, EmptyHeight, key.RowHeight, key.IconSize, key.LabelFontSize, 0, [], []);
        }

        var indent = Math.Max(14, key.IndentWidth);
        var flatNodes = new List<FlatNode>();
        var maxTextHeight = 0.0;

        void Flatten(TreeViewNode node, int depth, int parentRowIndex, int branchIndex)
        {
            var myIndex = flatNodes.Count;
            var iconName = node.Icon == string.Empty
                ? null
                : node.Icon ?? (node.IsDirectory ? (node.Children.Count > 0 ? "folder-open" : "folder") : "file");

            var isHighlighted = node.CssClass is { Length: > 0 } cls &&
                                cls.Contains("highlight", StringComparison.OrdinalIgnoreCase);

            var labelSize = MermaidTextRenderer.MeasureText(
                presenter,
                node.Label,
                key.LabelFontSize,
                node.IsDirectory ? FontWeight.SemiBold : FontWeight.Normal);
            maxTextHeight = Math.Max(maxTextHeight, labelSize.Height);

            var descW = 0.0;
            if (node.Description is { Length: > 0 })
            {
                var descSize = MermaidTextRenderer.MeasureText(
                    presenter,
                    node.Description,
                    Math.Max(8, key.LabelFontSize - 0.5));
                descW = descSize.Width;
                maxTextHeight = Math.Max(maxTextHeight, descSize.Height);
            }

            flatNodes.Add(new FlatNode(
                myIndex,
                parentRowIndex,
                depth,
                node.Label,
                node.IsDirectory,
                node.Description,
                iconName,
                isHighlighted,
                branchIndex,
                labelSize.Width,
                descW));

            for (var i = 0; i < node.Children.Count; i++)
            {
                var childBranchIndex = depth == 0 && diagram.Roots.Count == 1
                    ? i
                    : branchIndex;
                Flatten(node.Children[i], depth + 1, myIndex, childBranchIndex);
            }
        }

        for (var r = 0; r < diagram.Roots.Count; r++)
        {
            Flatten(diagram.Roots[r], 0, -1, r);
        }

        var rowH = Math.Max(
            Math.Max(22, key.RowHeight),
            Math.Ceiling(Math.Max(key.IconSize + 4, maxTextHeight + 6)));

        var maxLabelEnd = 0.0;
        var maxDescW = 0.0;
        var rows = new List<PlacedRow>(flatNodes.Count);
        var connectors = new List<PlacedConnector>(flatNodes.Count);

        foreach (var n in flatNodes)
        {
            var y = Padding + n.Index * rowH;
            var baseX = Padding + n.Depth * indent;
            var hasIcon = n.IconName is not null;
            var iconX = baseX;
            var labelX = hasIcon ? iconX + key.IconSize + 7 : baseX;
            var highlightX = Math.Max(Padding - 4, baseX - 6);

            maxLabelEnd = Math.Max(maxLabelEnd, labelX + n.LabelWidth);
            maxDescW = Math.Max(maxDescW, n.DescriptionWidth);

            rows.Add(new PlacedRow(
                n.Label,
                n.Description,
                n.IsDirectory,
                n.IsHighlighted,
                n.IconName,
                n.BranchIndex,
                y,
                highlightX,
                iconX,
                labelX,
                n.LabelWidth));
        }

        // Build vertical trunk lines per parent (merging trunk segment down to last child)
        var lastChildByParent = new Dictionary<int, int>();
        foreach (var n in flatNodes)
        {
            if (n.ParentIndex >= 0)
            {
                lastChildByParent[n.ParentIndex] = n.Index;
            }
        }

        foreach (var n in flatNodes)
        {
            if (n.ParentIndex < 0)
            {
                continue;
            }

            var parent = flatNodes[n.ParentIndex];
            var trunkX = Padding + parent.Depth * indent + key.IconSize / 2;
            var childY = Padding + n.Index * rowH + rowH / 2;
            var childTargetX = Padding + n.Depth * indent - 3;

            if (lastChildByParent[n.ParentIndex] == n.Index)
            {
                // Draw continuous vertical trunk from parent bottom down to last child + L-bend
                var parentStartY = Padding + parent.Index * rowH + rowH - 3;
                var pts = new Point[]
                {
                    new(trunkX, parentStartY),
                    new(trunkX, childY),
                    new(childTargetX, childY)
                };
                connectors.Add(new PlacedConnector(
                    MermaidDrawingHelpers.CreateRoundedPath(pts, key.ConnectorCornerRadius),
                    n.BranchIndex));
            }
            else
            {
                // Horizontal branch tick for intermediate sibling
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(new Point(trunkX, childY), isFilled: false);
                    ctx.LineTo(new Point(childTargetX, childY));
                }

                connectors.Add(new PlacedConnector(geo, n.BranchIndex));
            }
        }

        var descriptionColumnX = maxLabelEnd + 24;
        var width = maxDescW > 0
            ? Math.Max(EmptyWidth, descriptionColumnX + maxDescW + Padding)
            : Math.Max(EmptyWidth, maxLabelEnd + Padding);
        var height = Math.Max(EmptyHeight, Padding * 2 + flatNodes.Count * rowH);

        return new TreeViewLayout(width, height, rowH, key.IconSize, key.LabelFontSize, descriptionColumnX, rows, connectors);
    }

    private readonly record struct CacheKey(
        TreeViewDiagram Diagram,
        string FontFamily,
        double RowHeight,
        double IndentWidth,
        double LabelFontSize,
        double IconSize,
        double ConnectorCornerRadius);

    private readonly record struct FlatNode(
        int Index,
        int ParentIndex,
        int Depth,
        string Label,
        bool IsDirectory,
        string? Description,
        string? IconName,
        bool IsHighlighted,
        int BranchIndex,
        double LabelWidth,
        double DescriptionWidth);

    private readonly record struct PlacedRow(
        string Label,
        string? Description,
        bool IsDirectory,
        bool IsHighlighted,
        string? IconName,
        int BranchIndex,
        double Y,
        double HighlightX,
        double IconX,
        double LabelX,
        double LabelWidth);

    private readonly record struct PlacedConnector(StreamGeometry Geometry, int BranchIndex);

    private sealed record TreeViewLayout(
        double Width,
        double Height,
        double RowHeight,
        double IconSize,
        double LabelFontSize,
        double DescriptionColumnX,
        IReadOnlyList<PlacedRow> Rows,
        IReadOnlyList<PlacedConnector> Connectors);
}
