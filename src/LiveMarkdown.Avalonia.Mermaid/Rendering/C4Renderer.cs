using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid C4 diagrams (Context, Container, Component, Dynamic, and Deployment).
/// </summary>
public partial class C4Renderer : MermaidRenderer
{
    private const double EmptyWidth = 280;
    private const double EmptyHeight = 120;
    private const double Margin = 24;
    private const double BoundaryPadX = 18;
    private const double BoundaryPadBottom = 18;
    private const double BoundaryHeaderHeight = 36;

    private CacheKey _cacheKey;
    private C4Layout? _cachedLayout;

    /// <summary>
    /// Defines the <see cref="GapBetween"/> property.
    /// </summary>
    public static readonly StyledProperty<double> GapBetweenProperty =
        AvaloniaProperty.Register<C4Renderer, double>(nameof(GapBetween), 42);

    /// <summary>
    /// Spacing between sibling elements and boundaries.
    /// </summary>
    public double GapBetween
    {
        get => GetValue(GapBetweenProperty);
        set => SetValue(GapBetweenProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TitleFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleFontSizeProperty =
        AvaloniaProperty.Register<C4Renderer, double>(nameof(TitleFontSize), 16);

    /// <summary>
    /// Font size of the optional diagram title.
    /// </summary>
    public double TitleFontSize
    {
        get => GetValue(TitleFontSizeProperty);
        set => SetValue(TitleFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ElementFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ElementFontSizeProperty =
        AvaloniaProperty.Register<C4Renderer, double>(nameof(ElementFontSize), 13);

    /// <summary>
    /// Font size of element and boundary titles.
    /// </summary>
    public double ElementFontSize
    {
        get => GetValue(ElementFontSizeProperty);
        set => SetValue(ElementFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BodyFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BodyFontSizeProperty =
        AvaloniaProperty.Register<C4Renderer, double>(nameof(BodyFontSize), 11);

    /// <summary>
    /// Font size of element descriptions, technologies, and relation labels.
    /// </summary>
    public double BodyFontSize
    {
        get => GetValue(BodyFontSizeProperty);
        set => SetValue(BodyFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="PersonBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> PersonBrushProperty =
        AvaloniaProperty.Register<C4Renderer, IBrush?>(nameof(PersonBrush));

    /// <summary>
    /// Optional fill brush override for C4 <c>Person</c> elements.
    /// </summary>
    public IBrush? PersonBrush
    {
        get => GetValue(PersonBrushProperty);
        set => SetValue(PersonBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="SystemBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> SystemBrushProperty =
        AvaloniaProperty.Register<C4Renderer, IBrush?>(nameof(SystemBrush));

    /// <summary>
    /// Optional fill brush override for C4 <c>System</c> elements.
    /// </summary>
    public IBrush? SystemBrush
    {
        get => GetValue(SystemBrushProperty);
        set => SetValue(SystemBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ContainerBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> ContainerBrushProperty =
        AvaloniaProperty.Register<C4Renderer, IBrush?>(nameof(ContainerBrush));

    /// <summary>
    /// Optional fill brush override for C4 <c>Container</c> elements.
    /// </summary>
    public IBrush? ContainerBrush
    {
        get => GetValue(ContainerBrushProperty);
        set => SetValue(ContainerBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ComponentBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> ComponentBrushProperty =
        AvaloniaProperty.Register<C4Renderer, IBrush?>(nameof(ComponentBrush));

    /// <summary>
    /// Optional fill brush override for C4 <c>Component</c> elements.
    /// </summary>
    public IBrush? ComponentBrush
    {
        get => GetValue(ComponentBrushProperty);
        set => SetValue(ComponentBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ExternalBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> ExternalBrushProperty =
        AvaloniaProperty.Register<C4Renderer, IBrush?>(nameof(ExternalBrush));

    /// <summary>
    /// Optional accent brush override for external C4 systems and actors.
    /// </summary>
    public IBrush? ExternalBrush
    {
        get => GetValue(ExternalBrushProperty);
        set => SetValue(ExternalBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CardMinWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CardMinWidthProperty =
        AvaloniaProperty.Register<C4Renderer, double>(nameof(CardMinWidth), 196);

    /// <summary>
    /// Minimum width of leaf C4 element cards.
    /// </summary>
    public double CardMinWidth
    {
        get => GetValue(CardMinWidthProperty);
        set => SetValue(CardMinWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CardMaxWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CardMaxWidthProperty =
        AvaloniaProperty.Register<C4Renderer, double>(nameof(CardMaxWidth), 248);

    /// <summary>
    /// Maximum width of leaf C4 element cards before wrapping descriptions.
    /// </summary>
    public double CardMaxWidth
    {
        get => GetValue(CardMaxWidthProperty);
        set => SetValue(CardMaxWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CardCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CardCornerRadiusProperty =
        AvaloniaProperty.Register<C4Renderer, double>(nameof(CardCornerRadius), 8);

    /// <summary>
    /// Corner radius of rectangular C4 element cards.
    /// </summary>
    public double CardCornerRadius
    {
        get => GetValue(CardCornerRadiusProperty);
        set => SetValue(CardCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BoundaryCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BoundaryCornerRadiusProperty =
        AvaloniaProperty.Register<C4Renderer, double>(nameof(BoundaryCornerRadius), 8);

    /// <summary>
    /// Corner radius of boundary and deployment-node containers.
    /// </summary>
    public double BoundaryCornerRadius
    {
        get => GetValue(BoundaryCornerRadiusProperty);
        set => SetValue(BoundaryCornerRadiusProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified C4 diagram.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, C4Diagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified C4 diagram to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, C4Diagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        var borderColor = MermaidPaintCache.GetBrushColor(presenter.NodeStroke, Colors.Gray);
        var surfaceFill = MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter);
        var surfaceColor = MermaidPaintCache.GetBrushColor(surfaceFill, Colors.White);
        var cardCorner = Math.Max(0, CardCornerRadius);
        var boundaryCorner = Math.Max(0, BoundaryCornerRadius);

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

        if (layout.Boundaries.Count == 0 && layout.Elements.Count == 0)
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                "Empty C4 diagram",
                new Rect(Margin, 20, layout.Width - Margin * 2, layout.Height - 40),
                layout.BodyFontSize,
                presenter.SecondaryForeground);
            return;
        }

        // Draw boundaries back-to-front
        foreach (var b in layout.Boundaries)
        {
            var dash = b.IsDeploymentNode ? MermaidDashKind.Solid : MermaidDashKind.Dashed;
            var pen = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, b.IsDeploymentNode ? (byte)0xB0 : (byte)0x80), b.IsDeploymentNode ? 1.4 : 1.2, dash);
            var fill = MermaidPaintCache.GetBrush(surfaceColor, b.IsDeploymentNode ? (byte)0x18 : (byte)0x28);
            dc.DrawRectangle(fill, pen, b.Bounds, boundaryCorner, boundaryCorner);

            var headerText = b.Subtitle is { Length: > 0 } ? $"{b.Label} [{b.Subtitle}]" : b.Label;
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                headerText,
                new Rect(b.Bounds.X + 12, b.Bounds.Y + 8, b.Bounds.Width - 24, 22),
                layout.ElementFontSize - 0.5,
                presenter.Foreground,
                FontWeight.SemiBold,
                TextAlignment.Left);
        }

        // Draw relations behind elements
        var lineColor = MermaidPaintCache.GetBrushColor(presenter.LinePen?.Brush, borderColor);
        var edgePen = MermaidPaintCache.GetPen(lineColor, 1.4, MermaidDashKind.Solid, PenLineCap.Round, PenLineJoin.Round);
        var arrowBrush = MermaidPaintCache.GetBrush(lineColor);
        foreach (var rel in layout.Relations)
        {
            dc.DrawGeometry(null, edgePen, rel.Geometry);
            if (rel.Points.Count >= 2)
            {
                MermaidDrawingHelpers.DrawArrowHead(dc, arrowBrush, edgePen, rel.Points[^2], rel.Points[^1], 8.5, filled: true);
                if (rel.Bidirectional)
                {
                    MermaidDrawingHelpers.DrawArrowHead(dc, arrowBrush, edgePen, rel.Points[1], rel.Points[0], 8.5, filled: true);
                }
            }
        }

        // Draw leaf elements
        foreach (var elem in layout.Elements)
        {
            var baseColor = ResolveElementColor(presenter, elem.Type, elem.External);
            var fillColor = elem.External
                ? MermaidPaintCache.Blend(surfaceColor, baseColor, 0.22)
                : MermaidPaintCache.Blend(surfaceColor, baseColor, 0.85);
            var strokeColor = MermaidPaintCache.Blend(baseColor, borderColor, elem.External ? 0.3 : 0.15);
            var fillBrush = MermaidPaintCache.GetBrush(fillColor);
            var strokePen = MermaidPaintCache.GetPen(strokeColor, 1.3);
            var inkBrush = elem.External
                ? presenter.Foreground
                : MermaidPaintCache.GetContrastForeground(fillColor);
            var subInkBrush = elem.External
                ? presenter.SecondaryForeground
                : MermaidPaintCache.GetBrush(MermaidPaintCache.WithAlpha(MermaidPaintCache.GetBrushColor(inkBrush, Colors.White), 0xD8));

            switch (elem.Type)
            {
                case C4ElementType.SystemDb:
                case C4ElementType.ContainerDb:
                case C4ElementType.ComponentDb:
                    MermaidDrawingHelpers.DrawCylinder(dc, fillBrush, strokePen, elem.Bounds.X, elem.Bounds.Y, elem.Bounds.Width, elem.Bounds.Height, 10);
                    break;
                case C4ElementType.SystemQueue:
                case C4ElementType.ContainerQueue:
                case C4ElementType.ComponentQueue:
                    MermaidDrawingHelpers.DrawHorizontalCylinder(dc, fillBrush, strokePen, elem.Bounds.X, elem.Bounds.Y, elem.Bounds.Width, elem.Bounds.Height, 12);
                    break;
                default:
                    dc.DrawRectangle(fillBrush, strokePen, elem.Bounds, cardCorner, cardCorner);
                    break;
            }

            if (elem.Type == C4ElementType.Person)
            {
                var iconSlot = new Rect(elem.Bounds.Center.X - 11, elem.Bounds.Top + 10, 22, 22);
                MermaidDrawingHelpers.DrawVectorIcon(dc, "person", iconSlot, inkBrush ?? Brushes.White, fillBrush);
            }

            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                elem.Title,
                elem.TitleRect,
                layout.ElementFontSize,
                inkBrush,
                FontWeight.Bold);

            if (elem.Tech is { Length: > 0 })
            {
                MermaidTextRenderer.DrawTextInRect(
                    dc,
                    presenter,
                    elem.Tech,
                    elem.TechRect,
                    layout.BodyFontSize - 0.5,
                    subInkBrush);
            }

            if (elem.Description is { Length: > 0 })
            {
                MermaidTextRenderer.DrawTextInRect(
                    dc,
                    presenter,
                    elem.Description,
                    elem.DescRect,
                    layout.BodyFontSize,
                    subInkBrush);
            }
        }

        // Draw relation labels on top
        var labelStroke = presenter.EdgeLabelPen ?? MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x60), 0.9);
        foreach (var rel in layout.Relations)
        {
            if (rel.LabelText is null)
            {
                continue;
            }

            dc.DrawRectangle(surfaceFill, labelStroke, rel.LabelRect, 6, 6);
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                rel.LabelText,
                rel.LabelRect,
                layout.BodyFontSize - 0.5,
                presenter.Foreground,
                FontWeight.Medium);
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(GapBetween) or nameof(CardMinWidth) or nameof(CardMaxWidth) or
            nameof(TitleFontSize) or nameof(ElementFontSize) or nameof(BodyFontSize);
    }

    private C4Layout GetOrBuildLayout(MermaidPresenter presenter, C4Diagram diagram)
    {
        var key = new CacheKey(
            diagram,
            presenter.FontFamily.Name,
            GapBetween,
            CardMinWidth,
            CardMaxWidth,
            ResolveFontSize(presenter, TitleFontSizeProperty, TitleFontSize),
            ResolveFontSize(presenter, ElementFontSizeProperty, ElementFontSize),
            ResolveFontSize(presenter, BodyFontSizeProperty, BodyFontSize));

        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        _cachedLayout = BuildLayout(presenter, diagram, key);
        return _cachedLayout;
    }

    private static C4Layout BuildLayout(MermaidPresenter presenter, C4Diagram diagram, CacheKey key)
    {
        var hasTitle = diagram.Title is { Length: > 0 };
        var titleHeight = hasTitle ? key.TitleFontSize * 1.4 + 4 : 0;

        if (diagram.RootNodes.Count == 0)
        {
            return new C4Layout(EmptyWidth, EmptyHeight, titleHeight, key.TitleFontSize, key.ElementFontSize, key.BodyFontSize, [], [], []);
        }

        var gap = Math.Max(20, key.GapBetween);
        var shapeInRow = Math.Max(1, diagram.ShapeInRow);
        var boundaryInRow = Math.Max(1, diagram.BoundaryInRow);

        var rootBox = MeasureContainer(presenter, diagram.RootNodes, isRoot: true, gap, shapeInRow, boundaryInRow, key);
        var headerReserve = hasTitle ? 12 + titleHeight + 16 : Margin;
        var extraOverhead = diagram.Relations.Count > 0 ? 28.0 : 0.0;
        var topOffset = headerReserve + extraOverhead;

        var boundaries = new List<PlacedBoundary>();
        var elements = new List<PlacedElement>();
        var elementByAlias = new Dictionary<string, PlacedElement>(StringComparer.Ordinal);

        PlaceContainerChildren(rootBox, Margin, topOffset, gap, boundaries, elements, elementByAlias);

        var contentW = rootBox.Width + Margin * 2;
        var titleW = hasTitle ? MermaidTextRenderer.MeasureText(presenter, diagram.Title!, key.TitleFontSize, FontWeight.Bold).Width + Margin * 2 : 0;
        var totalW = Math.Max(contentW, titleW);
        var totalH = topOffset + rootBox.Height + Margin;

        // Build obstacle list from leaf elements and boundary header strips for label/route avoidance
        var obstacles = new List<Rect>(elements.Count + boundaries.Count + diagram.Relations.Count);
        foreach (var el in elements)
        {
            obstacles.Add(el.Bounds);
        }
        foreach (var b in boundaries)
        {
            obstacles.Add(new Rect(b.Bounds.X, b.Bounds.Y, b.Bounds.Width, BoundaryHeaderHeight));
        }

        var placedRelations = new List<PlacedRelation>(diagram.Relations.Count);
        var area = new Rect(8, headerReserve, Math.Max(100, totalW - 16), Math.Max(100, totalH - headerReserve - 8));
        var overheadLaneIndex = 0;

        foreach (var rel in diagram.Relations)
        {
            if (!elementByAlias.TryGetValue(rel.From, out var fromEl) ||
                !elementByAlias.TryGetValue(rel.To, out var toEl))
            {
                continue;
            }

            List<Point> pts;
            if (rel.From == rel.To)
            {
                var r = fromEl.Bounds;
                pts =
                [
                    new Point(r.Right, r.Center.Y - 10),
                    new Point(r.Right + 26, r.Center.Y - 10),
                    new Point(r.Right + 26, r.Center.Y + 14),
                    new Point(r.Right, r.Center.Y + 14)
                ];
            }
            else
            {
                pts = RouteBetweenElements(fromEl.Bounds, toEl.Bounds, obstacles, topOffset, ref overheadLaneIndex);
                pts = SimplifyPoints(pts);
            }

            if (pts.Count < 2)
            {
                continue;
            }

            string? labelText = null;
            var labelRect = default(Rect);
            var rawLabel = NormalizeBreaks(rel.Label);
            var rawTech = NormalizeBreaks(rel.Technology);
            if (rawLabel is { Length: > 0 } || rawTech is { Length: > 0 })
            {
                labelText = rawLabel is { Length: > 0 } && rawTech is { Length: > 0 }
                    ? $"{rawLabel}\n[{rawTech}]"
                    : rawLabel is { Length: > 0 }
                        ? rawLabel
                        : $"[{rawTech}]";
                var textSize = MermaidTextRenderer.MeasureText(presenter, labelText, key.BodyFontSize - 0.5, FontWeight.Medium, maxWidth: 160);
                var pillSize = new Size(Math.Ceiling(textSize.Width + 14), Math.Ceiling(textSize.Height + 6));
                var anchor = Midpoint(pts);
                labelRect = MermaidLabelPlacement.Place(pillSize, anchor, obstacles, area);
                obstacles.Add(labelRect);
            }

            placedRelations.Add(new PlacedRelation(
                pts,
                MermaidDrawingHelpers.CreateRoundedPath(pts, 6),
                rel.Bidirectional,
                labelText,
                labelRect));
        }

        return new C4Layout(
            totalW,
            totalH,
            titleHeight,
            key.TitleFontSize,
            key.ElementFontSize,
            key.BodyFontSize,
            boundaries,
            elements,
            placedRelations);
    }

    private static MeasuredContainer MeasureContainer(
        MermaidPresenter presenter,
        IReadOnlyList<C4Node> nodes,
        bool isRoot,
        double gap,
        int shapeInRow,
        int boundaryInRow,
        CacheKey key)
    {
        var measured = new List<MeasuredNode>(nodes.Count);
        foreach (var node in nodes)
        {
            switch (node)
            {
                case C4Element el:
                    measured.Add(MeasureElement(presenter, el, key));
                    break;
                case C4Boundary b:
                    measured.Add(MeasureBoundary(presenter, b, gap, shapeInRow, boundaryInRow, key));
                    break;
            }
        }

        if (measured.Count == 0)
        {
            return new MeasuredContainer(isRoot ? 0 : 180, isRoot ? 0 : 80, []);
        }

        var hasBoundary = measured.Any(m => m is MeasuredBoundary);
        var cols = hasBoundary ? boundaryInRow : shapeInRow;
        var rows = new List<MeasuredRow>();

        for (var i = 0; i < measured.Count; i += cols)
        {
            var chunk = measured.Skip(i).Take(cols).ToList();
            var rowW = chunk.Sum(c => c.Width) + Math.Max(0, chunk.Count - 1) * gap;
            var rowH = chunk.Max(c => c.Height);
            rows.Add(new MeasuredRow(chunk, rowW, rowH));
        }

        var totalW = rows.Max(r => r.Width);
        var totalH = rows.Sum(r => r.Height) + Math.Max(0, rows.Count - 1) * gap;
        return new MeasuredContainer(totalW, totalH, rows);
    }

    private static MeasuredBoundary MeasureBoundary(
        MermaidPresenter presenter,
        C4Boundary boundary,
        double gap,
        int shapeInRow,
        int boundaryInRow,
        CacheKey key)
    {
        var content = MeasureContainer(presenter, boundary.Children, isRoot: false, gap, shapeInRow, boundaryInRow, key);
        var subtitle = boundary.Technology is { Length: > 0 } ? boundary.Technology : boundary.TypeLabel;
        var headerText = subtitle is { Length: > 0 } ? $"{boundary.Label} [{subtitle}]" : boundary.Label;
        var headerW = MermaidTextRenderer.MeasureText(presenter, headerText, key.ElementFontSize - 0.5, FontWeight.SemiBold).Width + 28;
        var w = Math.Max(content.Width + BoundaryPadX * 2, headerW);
        var h = BoundaryHeaderHeight + content.Height + BoundaryPadBottom;
        return new MeasuredBoundary(boundary.Label, subtitle, boundary.IsDeploymentNode, w, h, content);
    }

    private static MeasuredElement MeasureElement(MermaidPresenter presenter, C4Element element, CacheKey key)
    {
        var title = NormalizeBreaks(element.Label) ?? element.Alias;
        var tech = element.Technology is { Length: > 0 } ? $"[{NormalizeBreaks(element.Technology)}]" : null;
        var desc = NormalizeBreaks(element.Description);

        var isCylinder = element.Type is C4ElementType.SystemDb or C4ElementType.ContainerDb or C4ElementType.ComponentDb;
        var isQueue = element.Type is C4ElementType.SystemQueue or C4ElementType.ContainerQueue or C4ElementType.ComponentQueue;
        var isPerson = element.Type == C4ElementType.Person;

        var minCardW = Math.Max(120, key.CardMinWidth);
        var maxCardW = Math.Max(minCardW, key.CardMaxWidth);
        var titleSingleW = MermaidTextRenderer.MeasureText(presenter, title, key.ElementFontSize, FontWeight.Bold).Width;
        var w = Math.Clamp(Math.Ceiling(Math.Max(minCardW, titleSingleW + (isQueue ? 48 : 30))), minCardW, maxCardW);
        var textMaxW = w - (isQueue ? 38 : 22);

        var titleH = Math.Max(key.ElementFontSize * 1.35, Math.Ceiling(MermaidTextRenderer.MeasureText(presenter, title, key.ElementFontSize, FontWeight.Bold, maxWidth: textMaxW).Height));
        var techH = tech is not null ? Math.Ceiling(MermaidTextRenderer.MeasureText(presenter, tech, key.BodyFontSize - 0.5, maxWidth: textMaxW).Height) : 0;
        var descH = desc is { Length: > 0 } ? Math.Ceiling(MermaidTextRenderer.MeasureText(presenter, desc, key.BodyFontSize, maxWidth: textMaxW).Height) : 0;

        var topExtra = (isPerson ? 28.0 : 0.0) + (isCylinder ? 16.0 : 0.0) + 12.0;
        var bottomExtra = (isCylinder ? 12.0 : 0.0) + 12.0;
        var gaps = (techH > 0 ? 4.0 : 0.0) + (descH > 0 ? 6.0 : 0.0);
        var h = Math.Max(92, topExtra + titleH + techH + descH + gaps + bottomExtra);

        return new MeasuredElement(element.Alias, element.Type, element.External, title, tech, desc, w, h, topExtra, titleH, techH, descH, textMaxW);
    }

    private static void PlaceContainerChildren(
        MeasuredContainer container,
        double originX,
        double originY,
        double gap,
        List<PlacedBoundary> boundaries,
        List<PlacedElement> elements,
        Dictionary<string, PlacedElement> elementByAlias)
    {
        var y = originY;
        foreach (var row in container.Rows)
        {
            var x = originX + (container.Width - row.Width) / 2;
            foreach (var item in row.Items)
            {
                var itemY = y + (row.Height - item.Height) / 2;
                switch (item)
                {
                    case MeasuredBoundary b:
                    {
                        var bounds = new Rect(x, itemY, b.Width, b.Height);
                        boundaries.Add(new PlacedBoundary(b.Label, b.Subtitle, b.IsDeploymentNode, bounds));
                        PlaceContainerChildren(b.Content, x + BoundaryPadX, itemY + BoundaryHeaderHeight, gap, boundaries, elements, elementByAlias);
                        break;
                    }
                    case MeasuredElement el:
                    {
                        var bounds = new Rect(x, itemY, el.Width, el.Height);
                        var contentCenterX = bounds.Center.X;
                        var cursorY = bounds.Y + el.TopPad;
                        var titleRect = new Rect(contentCenterX - el.TextMaxW / 2, cursorY, el.TextMaxW, el.TitleH);
                        cursorY += el.TitleH + (el.TechH > 0 ? 4 : 0);
                        var techRect = el.TechH > 0 ? new Rect(contentCenterX - el.TextMaxW / 2, cursorY, el.TextMaxW, el.TechH) : default;
                        cursorY += el.TechH + (el.DescH > 0 ? 6 : 0);
                        var descRect = el.DescH > 0 ? new Rect(contentCenterX - el.TextMaxW / 2, cursorY, el.TextMaxW, el.DescH) : default;

                        var placed = new PlacedElement(el.Type, el.External, el.Title, el.Tech, el.Description, bounds, titleRect, techRect, descRect);
                        elements.Add(placed);
                        elementByAlias[el.Alias] = placed;
                        break;
                    }
                }

                x += item.Width + gap;
            }

            y += row.Height + gap;
        }
    }

    private static List<Point> RouteBetweenElements(
        Rect from,
        Rect to,
        List<Rect> obstacles,
        double topOffset,
        ref int overheadLaneIndex)
    {
        var dx = to.Center.X - from.Center.X;
        var dy = to.Center.Y - from.Center.Y;

        Point start;
        Point end;
        if (Math.Abs(dx) >= Math.Abs(dy))
        {
            start = dx >= 0 ? new Point(from.Right, from.Center.Y) : new Point(from.Left, from.Center.Y);
            end = dx >= 0 ? new Point(to.Left, to.Center.Y) : new Point(to.Right, to.Center.Y);

            var midX = (start.X + end.X) / 2;
            var seg1 = SegmentBox(start, new Point(midX, start.Y));
            var seg2 = SegmentBox(new Point(midX, start.Y), new Point(midX, end.Y));
            var seg3 = SegmentBox(new Point(midX, end.Y), end);

            if (!HitsForeignObstacle(seg1, seg2, seg3, from, to, obstacles))
            {
                return [start, new Point(midX, start.Y), new Point(midX, end.Y), end];
            }
        }
        else
        {
            start = dy >= 0 ? new Point(from.Center.X, from.Bottom) : new Point(from.Center.X, from.Top);
            end = dy >= 0 ? new Point(to.Center.X, to.Top) : new Point(to.Center.X, to.Bottom);

            var midY = (start.Y + end.Y) / 2;
            var seg1 = SegmentBox(start, new Point(start.X, midY));
            var seg2 = SegmentBox(new Point(start.X, midY), new Point(end.X, midY));
            var seg3 = SegmentBox(new Point(end.X, midY), end);

            if (!HitsForeignObstacle(seg1, seg2, seg3, from, to, obstacles))
            {
                return [start, new Point(start.X, midY), new Point(end.X, midY), end];
            }
        }

        // Overhead lane fallback clears intermediate elements
        var laneY = Math.Max(8, topOffset - 10 - overheadLaneIndex * 10);
        overheadLaneIndex++;
        var p0 = new Point(from.Center.X, from.Top);
        var p3 = new Point(to.Center.X, to.Top);
        return [p0, new Point(p0.X, laneY), new Point(p3.X, laneY), p3];
    }

    private static bool HitsForeignObstacle(Rect s1, Rect s2, Rect s3, Rect from, Rect to, List<Rect> obstacles)
    {
        foreach (var obs in obstacles)
        {
            if (obs == from || obs == to)
            {
                continue;
            }

            if (obs.Intersects(s1) || obs.Intersects(s2) || obs.Intersects(s3))
            {
                return true;
            }
        }

        return false;
    }

    private static Rect SegmentBox(Point a, Point b) =>
        new(Math.Min(a.X, b.X) - 1, Math.Min(a.Y, b.Y) - 1, Math.Abs(b.X - a.X) + 2, Math.Abs(b.Y - a.Y) + 2);

    private static List<Point> SimplifyPoints(List<Point> points)
    {
        var result = new List<Point>(points.Count);
        foreach (var pt in points)
        {
            if (result.Count > 0 && Math.Abs(result[^1].X - pt.X) < 0.5 && Math.Abs(result[^1].Y - pt.Y) < 0.5)
            {
                continue;
            }

            result.Add(pt);
        }

        return result;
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

    private Color ResolveElementColor(MermaidPresenter presenter, C4ElementType type, bool external)
    {
        if (external)
        {
            return ExternalBrush is not null
                ? MermaidPaintCache.GetBrushColor(ExternalBrush, Color.Parse("#6B7280"))
                : presenter.IsSet(MermaidPresenter.NeutralBrushProperty)
                    ? MermaidPaintCache.GetBrushColor(presenter.NeutralBrush, Color.Parse("#6B7280"))
                    : Color.Parse("#6B7280");
        }

        return type switch
        {
            C4ElementType.Person => ResolveSemanticColor(PersonBrush, null, Color.Parse("#08427B")),
            C4ElementType.System or C4ElementType.SystemDb or C4ElementType.SystemQueue => ResolveSemanticColor(SystemBrush, null, Color.Parse("#1168BD")),
            C4ElementType.Container or C4ElementType.ContainerDb or C4ElementType.ContainerQueue => ResolveSemanticColor(ContainerBrush, null, Color.Parse("#438DD5")),
            C4ElementType.Component or C4ElementType.ComponentDb or C4ElementType.ComponentQueue => ResolveSemanticColor(ComponentBrush, null, Color.Parse("#85BBF0")),
            _ => ResolveSemanticColor(null, presenter.InfoBrush, MermaidPaintCache.InfoColor)
        };
    }

    private static string? NormalizeBreaks(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return BrRegex().Replace(text, "\n").Trim();
    }

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BrRegex();

    private readonly record struct CacheKey(
        C4Diagram Diagram,
        string FontFamily,
        double GapBetween,
        double CardMinWidth,
        double CardMaxWidth,
        double TitleFontSize,
        double ElementFontSize,
        double BodyFontSize);

    private abstract record MeasuredNode(double Width, double Height);
    private sealed record MeasuredContainer(double Width, double Height, List<MeasuredRow> Rows);
    private sealed record MeasuredRow(List<MeasuredNode> Items, double Width, double Height);

    private sealed record MeasuredBoundary(
        string Label,
        string? Subtitle,
        bool IsDeploymentNode,
        double Width,
        double Height,
        MeasuredContainer Content) : MeasuredNode(Width, Height);

    private sealed record MeasuredElement(
        string Alias,
        C4ElementType Type,
        bool External,
        string Title,
        string? Tech,
        string? Description,
        double Width,
        double Height,
        double TopPad,
        double TitleH,
        double TechH,
        double DescH,
        double TextMaxW) : MeasuredNode(Width, Height);

    private sealed record PlacedBoundary(string Label, string? Subtitle, bool IsDeploymentNode, Rect Bounds);

    private sealed record PlacedElement(
        C4ElementType Type,
        bool External,
        string Title,
        string? Tech,
        string? Description,
        Rect Bounds,
        Rect TitleRect,
        Rect TechRect,
        Rect DescRect);

    private sealed record PlacedRelation(
        IReadOnlyList<Point> Points,
        StreamGeometry Geometry,
        bool Bidirectional,
        string? LabelText,
        Rect LabelRect);

    private sealed record C4Layout(
        double Width,
        double Height,
        double TitleHeight,
        double TitleFontSize,
        double ElementFontSize,
        double BodyFontSize,
        IReadOnlyList<PlacedBoundary> Boundaries,
        IReadOnlyList<PlacedElement> Elements,
        IReadOnlyList<PlacedRelation> Relations);
}
