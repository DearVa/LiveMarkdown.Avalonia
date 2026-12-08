using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Sugiyama;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid SysML requirement diagrams.
/// </summary>
public class RequirementRenderer : MermaidRenderer
{
    private const double EmptyWidth = 240;
    private const double EmptyHeight = 110;
    private const double Margin = 24;
    private const double ContainmentRadius = 6.5;

    private CacheKey _cacheKey;
    private RequirementLayout? _cachedLayout;

    /// <summary>
    /// Defines the <see cref="LayerSpacing"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LayerSpacingProperty =
        AvaloniaProperty.Register<RequirementRenderer, double>(nameof(LayerSpacing), 76);

    /// <summary>
    /// Spacing between hierarchy layers in the requirement graph.
    /// </summary>
    public double LayerSpacing
    {
        get => GetValue(LayerSpacingProperty);
        set => SetValue(LayerSpacingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="NodeSpacing"/> property.
    /// </summary>
    public static readonly StyledProperty<double> NodeSpacingProperty =
        AvaloniaProperty.Register<RequirementRenderer, double>(nameof(NodeSpacing), 36);

    /// <summary>
    /// Spacing between sibling nodes within the same layer.
    /// </summary>
    public double NodeSpacing
    {
        get => GetValue(NodeSpacingProperty);
        set => SetValue(NodeSpacingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TitleFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleFontSizeProperty =
        AvaloniaProperty.Register<RequirementRenderer, double>(nameof(TitleFontSize), 16);

    /// <summary>
    /// Font size of the optional diagram title.
    /// </summary>
    public double TitleFontSize
    {
        get => GetValue(TitleFontSizeProperty);
        set => SetValue(TitleFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="HeadingFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> HeadingFontSizeProperty =
        AvaloniaProperty.Register<RequirementRenderer, double>(nameof(HeadingFontSize), 13);

    /// <summary>
    /// Font size of requirement and element names.
    /// </summary>
    public double HeadingFontSize
    {
        get => GetValue(HeadingFontSizeProperty);
        set => SetValue(HeadingFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BodyFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BodyFontSizeProperty =
        AvaloniaProperty.Register<RequirementRenderer, double>(nameof(BodyFontSize), 11);

    /// <summary>
    /// Font size of stereotype headers and metadata rows.
    /// </summary>
    public double BodyFontSize
    {
        get => GetValue(BodyFontSizeProperty);
        set => SetValue(BodyFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RequirementAccentBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> RequirementAccentBrushProperty =
        AvaloniaProperty.Register<RequirementRenderer, IBrush?>(nameof(RequirementAccentBrush));

    /// <summary>
    /// Optional header accent brush override for requirement boxes.
    /// </summary>
    public IBrush? RequirementAccentBrush
    {
        get => GetValue(RequirementAccentBrushProperty);
        set => SetValue(RequirementAccentBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ElementAccentBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> ElementAccentBrushProperty =
        AvaloniaProperty.Register<RequirementRenderer, IBrush?>(nameof(ElementAccentBrush));

    /// <summary>
    /// Optional header accent brush override for element boxes.
    /// </summary>
    public IBrush? ElementAccentBrush
    {
        get => GetValue(ElementAccentBrushProperty);
        set => SetValue(ElementAccentBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BoxCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BoxCornerRadiusProperty =
        AvaloniaProperty.Register<RequirementRenderer, double>(nameof(BoxCornerRadius), 6);

    /// <summary>
    /// Corner radius of requirement and element boxes.
    /// </summary>
    public double BoxCornerRadius
    {
        get => GetValue(BoxCornerRadiusProperty);
        set => SetValue(BoxCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MinBoxWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MinBoxWidthProperty =
        AvaloniaProperty.Register<RequirementRenderer, double>(nameof(MinBoxWidth), 170);

    /// <summary>
    /// Minimum width of requirement and element boxes.
    /// </summary>
    public double MinBoxWidth
    {
        get => GetValue(MinBoxWidthProperty);
        set => SetValue(MinBoxWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MaxBoxWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MaxBoxWidthProperty =
        AvaloniaProperty.Register<RequirementRenderer, double>(nameof(MaxBoxWidth), 340);

    /// <summary>
    /// Maximum width of requirement and element boxes before wrapping metadata values.
    /// </summary>
    public double MaxBoxWidth
    {
        get => GetValue(MaxBoxWidthProperty);
        set => SetValue(MaxBoxWidthProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified requirement diagram.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, RequirementDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified requirement diagram to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, RequirementDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        var borderColor = MermaidPaintCache.GetBrushColor(presenter.NodeStroke, Colors.Gray);
        var surfaceFill = MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter);

        if (diagram.Title is { Length: > 0 })
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                diagram.Title,
                new Rect(Margin, 12, layout.Width - Margin * 2, layout.TitleHeight),
                layout.TitleFontSize,
                presenter.Foreground,
                FontWeight.Bold);
        }

        if (layout.Boxes.Count == 0)
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                "Empty requirement diagram",
                new Rect(Margin, 20, layout.Width - Margin * 2, layout.Height - 40),
                layout.BodyFontSize,
                presenter.SecondaryForeground);
            return;
        }

        // Draw relation paths beneath nodes
        var lineColor = MermaidPaintCache.GetBrushColor(presenter.LinePen?.Brush, borderColor);
        foreach (var edge in layout.Edges)
        {
            var pen = MermaidPaintCache.GetPen(lineColor, 1.35, edge.DashKind, PenLineCap.Round, PenLineJoin.Round);
            dc.DrawGeometry(null, pen, edge.Geometry);

            if (edge.Type == RequirementRelationType.Contains && edge.Points.Count >= 2)
            {
                MermaidDrawingHelpers.DrawContainmentMarker(
                    dc,
                    surfaceFill,
                    pen,
                    edge.Points[1],
                    edge.Points[0],
                    ContainmentRadius);
            }
            else if (edge.Points.Count >= 2)
            {
                MermaidDrawingHelpers.DrawArrowHead(
                    dc,
                    MermaidPaintCache.GetBrush(lineColor),
                    pen,
                    edge.Points[^2],
                    edge.Points[^1],
                    9,
                    filled: true);
            }
        }

        // Draw boxes
        var separatorPen = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x55), 1);
        var boxCorner = Math.Max(0, BoxCornerRadius);
        var reqAccent = ResolveSemanticColor(RequirementAccentBrush, presenter.InfoBrush, MermaidPaintCache.InfoColor);
        var defaultElemColor = MermaidPaintCache.GetPaletteColor(presenter.DataPalette ?? MermaidPaintCache.DefaultDataPalette, 3);
        var elemAccent = ResolveSemanticColor(ElementAccentBrush, null, defaultElemColor);
        var dangerColor = ResolveSemanticColor(null, presenter.DangerBrush, MermaidPaintCache.FailureColor);
        var warningColor = ResolveSemanticColor(null, presenter.WarningBrush, MermaidPaintCache.WarningColor);
        var successColor = ResolveSemanticColor(null, presenter.SuccessBrush, MermaidPaintCache.SuccessColor);

        foreach (var box in layout.Boxes)
        {
            var accent = box.IsRequirement ? reqAccent : elemAccent;
            var headerBg = MermaidPaintCache.GetBrush(accent, 0x22);
            var stroke = MermaidPaintCache.GetPen(MermaidPaintCache.Blend(borderColor, accent, 0.45), 1.3);

            dc.DrawRectangle(presenter.NodeFill ?? surfaceFill, null, box.Bounds, boxCorner, boxCorner);

            var headerRect = new Rect(box.Bounds.X, box.Bounds.Y, box.Bounds.Width, box.HeaderHeight);
            dc.DrawRectangle(headerBg, null, headerRect, boxCorner, boxCorner);
            if (box.HeaderHeight > boxCorner && boxCorner > 0)
            {
                dc.DrawRectangle(
                    headerBg,
                    null,
                    new Rect(box.Bounds.X, box.Bounds.Y + box.HeaderHeight - boxCorner, box.Bounds.Width, boxCorner));
            }

            dc.DrawRectangle(null, stroke, box.Bounds, boxCorner, boxCorner);
            dc.DrawLine(separatorPen, new Point(box.Bounds.Left, box.Bounds.Top + box.HeaderHeight), new Point(box.Bounds.Right, box.Bounds.Top + box.HeaderHeight));

            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                box.Stereotype,
                new Rect(box.Bounds.X + 10, box.Bounds.Y + 6, box.Bounds.Width - 20, 16),
                layout.BodyFontSize - 0.5,
                presenter.SecondaryForeground);

            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                box.Name,
                new Rect(box.Bounds.X + 10, box.Bounds.Y + 23, box.Bounds.Width - 20, box.NameHeight),
                layout.HeadingFontSize,
                presenter.Foreground,
                FontWeight.SemiBold);

            foreach (var row in box.Rows)
            {
                if (row.Risk != RequirementRisk.Unspecified)
                {
                    var riskColor = row.Risk switch
                    {
                        RequirementRisk.High => dangerColor,
                        RequirementRisk.Medium => warningColor,
                        _ => successColor
                    };
                    var keyText = row.Key + ": ";
                    var keyW = MermaidTextRenderer.MeasureText(presenter, keyText, layout.BodyFontSize - 0.5, FontWeight.SemiBold).Width;
                    MermaidTextRenderer.DrawTextInRect(
                        dc,
                        presenter,
                        keyText,
                        new Rect(row.Bounds.X, row.Bounds.Y, keyW + 4, row.Bounds.Height),
                        layout.BodyFontSize - 0.5,
                        presenter.SecondaryForeground,
                        FontWeight.SemiBold,
                        TextAlignment.Left);

                    var pillRect = new Rect(row.Bounds.X + keyW + 4, row.Bounds.Y + 1, Math.Max(36, row.ValueWidth + 12), row.Bounds.Height - 2);
                    dc.DrawRectangle(MermaidPaintCache.GetBrush(riskColor, 0x30), MermaidPaintCache.GetPen(riskColor, 0.9), pillRect, 8, 8);
                    MermaidTextRenderer.DrawTextInRect(
                        dc,
                        presenter,
                        row.Value,
                        pillRect,
                        layout.BodyFontSize - 0.5,
                        presenter.Foreground,
                        FontWeight.SemiBold);
                }
                else
                {
                    MermaidTextRenderer.DrawTextInRect(
                        dc,
                        presenter,
                        $"{row.Key}: {row.Value}",
                        row.Bounds,
                        layout.BodyFontSize,
                        presenter.Foreground,
                        alignment: TextAlignment.Left);
                }
            }
        }

        // Draw relation stereotype pills above boxes and lines
        var labelStroke = presenter.EdgeLabelPen ?? MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x60), 0.9);
        foreach (var edge in layout.Edges)
        {
            dc.DrawRectangle(surfaceFill, labelStroke, edge.LabelRect, 8, 8);
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                edge.Label,
                edge.LabelRect,
                layout.BodyFontSize - 0.5,
                presenter.Foreground,
                FontWeight.Medium);
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(LayerSpacing) or nameof(NodeSpacing) or nameof(MinBoxWidth) or nameof(MaxBoxWidth) or
            nameof(TitleFontSize) or nameof(HeadingFontSize) or nameof(BodyFontSize);
    }

    private RequirementLayout GetOrBuildLayout(MermaidPresenter presenter, RequirementDiagram diagram)
    {
        var options = presenter.RenderOptions;
        var padding = options?.Padding is { } optPad && double.IsFinite(optPad) && optPad >= 0
            ? optPad
            : Margin;
        var nodeSpacing = IsSet(NodeSpacingProperty)
            ? NodeSpacing
            : options?.NodeSpacing is { } optNode && double.IsFinite(optNode) && optNode > 0
                ? optNode
                : NodeSpacing;
        var layerSpacing = IsSet(LayerSpacingProperty)
            ? LayerSpacing
            : options?.LayerSpacing is { } optLayer && double.IsFinite(optLayer) && optLayer > 0
                ? optLayer
                : LayerSpacing;

        var key = new CacheKey(
            diagram,
            presenter.FontFamily.Name,
            padding,
            layerSpacing,
            nodeSpacing,
            MinBoxWidth,
            MaxBoxWidth,
            ResolveFontSize(presenter, TitleFontSizeProperty, TitleFontSize),
            ResolveFontSize(presenter, HeadingFontSizeProperty, HeadingFontSize),
            ResolveFontSize(presenter, BodyFontSizeProperty, BodyFontSize));

        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        _cachedLayout = BuildLayout(presenter, diagram, key);
        return _cachedLayout;
    }

    private static RequirementLayout BuildLayout(MermaidPresenter presenter, RequirementDiagram diagram, CacheKey key)
    {
        var hasTitle = diagram.Title is { Length: > 0 };
        var titleHeight = hasTitle ? key.TitleFontSize * 1.4 + 4 : 0;
        var titleOffset = hasTitle ? titleHeight + 16 : 0;

        var rawBoxes = new Dictionary<string, RawBox>(StringComparer.Ordinal);
        foreach (var req in diagram.Requirements)
        {
            rawBoxes[req.Name] = MeasureBox(presenter, req.Name, FormatKind(req.Kind), isRequirement: true, BuildRequirementRows(req), key);
        }

        foreach (var elem in diagram.Elements)
        {
            rawBoxes[elem.Name] = MeasureBox(presenter, elem.Name, "<<element>>", isRequirement: false, BuildElementRows(elem), key);
        }

        if (rawBoxes.Count == 0)
        {
            return new RequirementLayout(EmptyWidth, EmptyHeight, titleHeight, key.TitleFontSize, key.HeadingFontSize, key.BodyFontSize, [], []);
        }

        var layoutNodes = rawBoxes.Values.Select(b => new LayoutNode(b.Name, b.Width, b.Height)).ToList();
        var validRelations = diagram.Relations.Where(r => rawBoxes.ContainsKey(r.Source) && rawBoxes.ContainsKey(r.Target)).ToList();
        var layoutEdges = new List<LayoutEdge>(validRelations.Count);

        foreach (var rel in validRelations)
        {
            var label = FormatRelation(rel.Type);
            var labelSize = MermaidTextRenderer.MeasureText(presenter, label, key.BodyFontSize - 0.5, FontWeight.Medium);
            layoutEdges.Add(new LayoutEdge(rel.Source, rel.Target, Math.Ceiling(labelSize.Width + 16), Math.Ceiling(labelSize.Height + 6)));
        }

        var direction = diagram.Direction switch
        {
            Direction.LR => LayoutDirection.LR,
            Direction.RL => LayoutDirection.RL,
            Direction.BT => LayoutDirection.BT,
            _ => LayoutDirection.TD
        };

        var result = HierarchicalLayout.Compute(
            new LayoutGraph(direction, layoutNodes, layoutEdges, []),
            new LayoutOptions
            {
                Padding = key.Padding,
                NodeSpacing = Math.Max(16, key.NodeSpacing),
                LayerSpacing = Math.Max(32, key.LayerSpacing),
                NaturalBackEdgeRouting = true
            });

        var placedBoxes = new List<PlacedBox>(rawBoxes.Count);
        var obstacles = new List<Rect>(rawBoxes.Count + validRelations.Count);

        foreach (var ln in result.Nodes)
        {
            var raw = rawBoxes[ln.Id];
            var bounds = new Rect(ln.X, ln.Y + titleOffset, raw.Width, raw.Height);
            obstacles.Add(bounds);

            var rows = new List<PlacedRow>(raw.Rows.Count);
            var ry = bounds.Y + raw.HeaderHeight + 8;
            foreach (var r in raw.Rows)
            {
                rows.Add(new PlacedRow(r.Key, r.Value, new Rect(bounds.X + 10, ry, bounds.Width - 20, r.Height), r.ValueWidth, r.Risk));
                ry += r.Height + 4;
            }

            placedBoxes.Add(new PlacedBox(raw.Name, raw.Stereotype, raw.IsRequirement, bounds, raw.HeaderHeight, raw.NameHeight, rows));
        }

        var titleWidth = hasTitle ? MermaidTextRenderer.MeasureText(presenter, diagram.Title!, key.TitleFontSize, FontWeight.Bold).Width + key.Padding * 2 : 0;
        var width = Math.Max(result.Width, titleWidth);
        var height = result.Height + titleOffset;
        var area = new Rect(8, titleOffset + 8, Math.Max(100, width - 16), Math.Max(100, height - titleOffset - 16));

        var placedEdges = new List<PlacedEdge>(validRelations.Count);
        foreach (var e in result.Edges)
        {
            if (e.OriginalIndex < 0 || e.OriginalIndex >= validRelations.Count)
            {
                continue;
            }

            var rel = validRelations[e.OriginalIndex];
            var pts = e.Points.Select(p => new Point(p.X, p.Y + titleOffset)).ToList();
            if (pts.Count < 2)
            {
                continue;
            }

            var label = FormatRelation(rel.Type);
            var labelMetrics = MermaidTextRenderer.MeasureText(presenter, label, key.BodyFontSize - 0.5, FontWeight.Medium);
            var pillSize = new Size(Math.Ceiling(labelMetrics.Width + 14), Math.Ceiling(labelMetrics.Height + 6));
            var anchor = e.LabelPosition is { } lp
                ? new Point(lp.X, lp.Y + titleOffset)
                : Midpoint(pts);

            var labelRect = MermaidLabelPlacement.Place(pillSize, anchor, obstacles, area);
            obstacles.Add(labelRect);

            var dash = rel.Type is RequirementRelationType.Contains or RequirementRelationType.Derives
                ? MermaidDashKind.Solid
                : MermaidDashKind.Dashed;

            placedEdges.Add(new PlacedEdge(
                rel.Type,
                pts,
                MermaidDrawingHelpers.CreateRoundedPath(pts, 5),
                label,
                labelRect,
                dash));
        }

        return new RequirementLayout(
            width,
            height,
            titleHeight,
            key.TitleFontSize,
            key.HeadingFontSize,
            key.BodyFontSize,
            placedBoxes,
            placedEdges);
    }

    private static RawBox MeasureBox(
        MermaidPresenter presenter,
        string name,
        string stereotype,
        bool isRequirement,
        List<(string Key, string Value, RequirementRisk Risk)> rowSpecs,
        CacheKey key)
    {
        const double padX = 12;
        var stereoW = MermaidTextRenderer.MeasureText(presenter, stereotype, key.BodyFontSize - 0.5).Width;
        var nameSingleW = MermaidTextRenderer.MeasureText(presenter, name, key.HeadingFontSize, FontWeight.SemiBold).Width;

        var contentW = Math.Max(stereoW, nameSingleW);
        foreach (var (rk, rv, _) in rowSpecs)
        {
            var w = MermaidTextRenderer.MeasureText(presenter, $"{rk}: {rv}", key.BodyFontSize).Width + 12;
            contentW = Math.Max(contentW, w);
        }

        var minW = Math.Max(100, key.MinBoxWidth);
        var maxW = Math.Max(minW, key.MaxBoxWidth);
        var width = Math.Clamp(Math.Ceiling(contentW + padX * 2), minW, maxW);
        var innerW = width - 20;

        var nameSize = MermaidTextRenderer.MeasureText(presenter, name, key.HeadingFontSize, FontWeight.SemiBold, maxWidth: innerW);
        var nameH = Math.Max(key.HeadingFontSize * 1.35, Math.Ceiling(nameSize.Height));
        var headerH = 26 + nameH + 6;

        var measuredRows = new List<RawRow>(rowSpecs.Count);
        var rowsTotalH = rowSpecs.Count > 0 ? 12.0 : 0.0;
        foreach (var (rk, rv, risk) in rowSpecs)
        {
            var isPill = risk != RequirementRisk.Unspecified;
            var valSize = MermaidTextRenderer.MeasureText(presenter, rv, key.BodyFontSize - 0.5, isPill ? FontWeight.SemiBold : default);
            var fullSize = MermaidTextRenderer.MeasureText(presenter, $"{rk}: {rv}", key.BodyFontSize, maxWidth: innerW);
            var rh = Math.Max(key.BodyFontSize * 1.45, Math.Ceiling(fullSize.Height + (isPill ? 4 : 0)));
            measuredRows.Add(new RawRow(rk, rv, rh, valSize.Width, risk));
            rowsTotalH += rh + 4;
        }

        var totalH = Math.Ceiling(headerH + rowsTotalH);
        return new RawBox(name, stereotype, isRequirement, width, totalH, headerH, nameH, measuredRows);
    }

    private static List<(string Key, string Value, RequirementRisk Risk)> BuildRequirementRows(RequirementNode req)
    {
        var rows = new List<(string, string, RequirementRisk)>(4);
        if (req.Id is { Length: > 0 })
        {
            rows.Add(("Id", req.Id, RequirementRisk.Unspecified));
        }
        if (req.Text is { Length: > 0 })
        {
            rows.Add(("Text", req.Text, RequirementRisk.Unspecified));
        }
        if (req.Risk != RequirementRisk.Unspecified)
        {
            rows.Add(("Risk", req.Risk.ToString(), req.Risk));
        }
        if (req.VerifyMethod != RequirementVerifyMethod.Unspecified)
        {
            rows.Add(("Verify", req.VerifyMethod.ToString(), RequirementRisk.Unspecified));
        }

        return rows;
    }

    private static List<(string Key, string Value, RequirementRisk Risk)> BuildElementRows(RequirementElement elem)
    {
        var rows = new List<(string, string, RequirementRisk)>(2);
        if (elem.Type is { Length: > 0 })
        {
            rows.Add(("Type", elem.Type, RequirementRisk.Unspecified));
        }
        if (elem.DocRef is { Length: > 0 })
        {
            rows.Add(("DocRef", elem.DocRef, RequirementRisk.Unspecified));
        }

        return rows;
    }

    private static string FormatKind(RequirementKind kind) => kind switch
    {
        RequirementKind.FunctionalRequirement => "<<functionalRequirement>>",
        RequirementKind.InterfaceRequirement => "<<interfaceRequirement>>",
        RequirementKind.PerformanceRequirement => "<<performanceRequirement>>",
        RequirementKind.PhysicalRequirement => "<<physicalRequirement>>",
        RequirementKind.DesignConstraint => "<<designConstraint>>",
        _ => "<<requirement>>"
    };

    private static string FormatRelation(RequirementRelationType type) => type switch
    {
        RequirementRelationType.Contains => "<<contains>>",
        RequirementRelationType.Copies => "<<copies>>",
        RequirementRelationType.Derives => "<<derives>>",
        RequirementRelationType.Satisfies => "<<satisfies>>",
        RequirementRelationType.Verifies => "<<verifies>>",
        RequirementRelationType.Refines => "<<refines>>",
        _ => "<<traces>>"
    };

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
        RequirementDiagram Diagram,
        string FontFamily,
        double Padding,
        double LayerSpacing,
        double NodeSpacing,
        double MinBoxWidth,
        double MaxBoxWidth,
        double TitleFontSize,
        double HeadingFontSize,
        double BodyFontSize);

    private readonly record struct RawRow(string Key, string Value, double Height, double ValueWidth, RequirementRisk Risk);
    private sealed record RawBox(string Name, string Stereotype, bool IsRequirement, double Width, double Height, double HeaderHeight, double NameHeight, List<RawRow> Rows);

    private readonly record struct PlacedRow(string Key, string Value, Rect Bounds, double ValueWidth, RequirementRisk Risk);
    private sealed record PlacedBox(string Name, string Stereotype, bool IsRequirement, Rect Bounds, double HeaderHeight, double NameHeight, IReadOnlyList<PlacedRow> Rows);

    private sealed record PlacedEdge(
        RequirementRelationType Type,
        IReadOnlyList<Point> Points,
        StreamGeometry Geometry,
        string Label,
        Rect LabelRect,
        MermaidDashKind DashKind);

    private sealed record RequirementLayout(
        double Width,
        double Height,
        double TitleHeight,
        double TitleFontSize,
        double HeadingFontSize,
        double BodyFontSize,
        IReadOnlyList<PlacedBox> Boxes,
        IReadOnlyList<PlacedEdge> Edges);
}
