using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer entry point for Mermaid class diagrams.
/// </summary>
/// <remarks>
/// This type is intentionally shaped like the flowchart renderer: Mermaider owns parsing and layout,
/// while this renderer converts the positioned model to <see cref="DrawingContext"/> calls.
/// </remarks>
public class ClassRenderer : MermaidRenderer
{
    /// <summary>
    /// Defines the <see cref="RelationshipCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RelationshipCornerRadiusProperty =
        AvaloniaProperty.Register<ClassRenderer, double>(nameof(RelationshipCornerRadius), 6);

    /// <summary>
    /// Radius used when rounding class relationship connector corners.
    /// </summary>
    public double RelationshipCornerRadius
    {
        get => GetValue(RelationshipCornerRadiusProperty);
        set => SetValue(RelationshipCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MarkerSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MarkerSizeProperty =
        AvaloniaProperty.Register<ClassRenderer, double>(nameof(MarkerSize), 12);

    /// <summary>
    /// Size of relationship markers such as inheritance triangles and composition diamonds.
    /// </summary>
    public double MarkerSize
    {
        get => GetValue(MarkerSizeProperty);
        set => SetValue(MarkerSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MemberRowHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MemberRowHeightProperty =
        AvaloniaProperty.Register<ClassRenderer, double>(nameof(MemberRowHeight), 28);

    /// <summary>
    /// Vertical spacing allocated to each attribute or method row.
    /// </summary>
    public double MemberRowHeight
    {
        get => GetValue(MemberRowHeightProperty);
        set => SetValue(MemberRowHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MemberPaddingX"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MemberPaddingXProperty =
        AvaloniaProperty.Register<ClassRenderer, double>(nameof(MemberPaddingX), 8);

    /// <summary>
    /// Left padding used when drawing class attributes and methods.
    /// </summary>
    public double MemberPaddingX
    {
        get => GetValue(MemberPaddingXProperty);
        set => SetValue(MemberPaddingXProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MemberFontFamily"/> property.
    /// </summary>
    public static readonly StyledProperty<FontFamily> MemberFontFamilyProperty =
        AvaloniaProperty.Register<ClassRenderer, FontFamily>(
            nameof(MemberFontFamily),
            FontFamily.Parse("Cascadia Mono, Consolas, Menlo, monospace"));

    /// <summary>
    /// Font family used for class attributes and methods.
    /// </summary>
    public FontFamily MemberFontFamily
    {
        get => GetValue(MemberFontFamilyProperty);
        set => SetValue(MemberFontFamilyProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BoxCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BoxCornerRadiusProperty =
        AvaloniaProperty.Register<ClassRenderer, double>(nameof(BoxCornerRadius), 6);

    /// <summary>
    /// Corner radius for class boxes and their clipped header area.
    /// </summary>
    public double BoxCornerRadius
    {
        get => GetValue(BoxCornerRadiusProperty);
        set => SetValue(BoxCornerRadiusProperty, value);
    }

    private readonly record struct Style(
        double RelationshipCornerRadius,
        double MarkerSize,
        double MemberRowHeight,
        double MemberPaddingX,
        FontFamily MemberFontFamily,
        double BoxCornerRadius
    );

    private readonly record struct CacheKey(
        PositionedClassDiagram Diagram,
        FontFamily FontFamily,
        double MemberFontSize,
        double EdgeLabelFontSize,
        FontFamily MemberFontFamily,
        double RelationshipCornerRadius
    );

    private sealed class PreparedClassDiagram(
        CacheKey key,
        double[] classTypeWidths,
        StreamGeometry?[] relationshipPaths,
        Point?[] relationshipLabelCenters,
        Point?[] fromCardinalityCenters,
        Point?[] toCardinalityCenters)
    {
        public CacheKey Key { get; } = key;
        public double[] ClassTypeWidths { get; } = classTypeWidths;
        public StreamGeometry?[] RelationshipPaths { get; } = relationshipPaths;
        public Point?[] RelationshipLabelCenters { get; } = relationshipLabelCenters;
        public Point?[] FromCardinalityCenters { get; } = fromCardinalityCenters;
        public Point?[] ToCardinalityCenters { get; } = toCardinalityCenters;
    }

    private PreparedClassDiagram? _preparedCache;

    /// <summary>
    /// Draws a positioned class diagram using this renderer part's current styled values.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, PositionedClassDiagram diagram)
    {
        var style = CreateStyleSnapshot();
        var prepared = GetOrPrepare(presenter, diagram, style);

        foreach (var ns in diagram.Namespaces)
        {
            dc.DrawRectangle(
                presenter.GroupFill,
                presenter.GroupPen,
                new Rect(ns.X, ns.Y, ns.Width, ns.Height),
                style.BoxCornerRadius,
                style.BoxCornerRadius);
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                ns.Name,
                new Rect(ns.X + 8, ns.Y, Math.Max(0, ns.Width - 16), 28),
                presenter.GroupHeaderFontSize,
                presenter.Foreground,
                FontWeight.SemiBold,
                TextAlignment.Left);
        }

        for (var i = 0; i < diagram.Relationships.Count; i++)
        {
            DrawRelationship(dc, presenter, style, diagram.Relationships[i], prepared.RelationshipPaths[i]);
        }

        for (var i = 0; i < diagram.Classes.Count; i++)
        {
            var cls = diagram.Classes[i];
            if (cls.IsLollipopTarget)
            {
                var center = new Point(cls.X + cls.Width / 2, cls.Y + 8);
                dc.DrawEllipse(presenter.NodeFill, presenter.NodePen, center, 8, 8);
                MermaidTextRenderer.DrawTextInRect(
                    dc,
                    presenter,
                    cls.Label,
                    new Rect(cls.X, cls.Y + 22, cls.Width, Math.Max(0, cls.Height - 22)),
                    presenter.NodeLabelFontSize,
                    presenter.Foreground);
            }
            else
            {
                DrawClassBox(dc, presenter, style, cls, prepared.ClassTypeWidths[i]);
            }
        }

        for (var i = 0; i < diagram.Relationships.Count; i++)
        {
            DrawRelationshipLabels(
                dc,
                presenter,
                diagram.Relationships[i],
                prepared.RelationshipLabelCenters[i],
                prepared.FromCardinalityCenters[i],
                prepared.ToCardinalityCenters[i]);
        }

        foreach (var note in diagram.Notes)
        {
            DrawNote(dc, presenter, note);
        }
    }

    private PreparedClassDiagram GetOrPrepare(MermaidPresenter presenter, PositionedClassDiagram diagram, Style style)
    {
        var key = new CacheKey(
            diagram,
            presenter.FontFamily,
            presenter.MemberFontSize,
            presenter.EdgeLabelFontSize,
            style.MemberFontFamily,
            style.RelationshipCornerRadius);
        if (_preparedCache is { } cached && cached.Key == key)
        {
            return cached;
        }

        var typeWidths = new double[diagram.Classes.Count];
        for (var i = 0; i < diagram.Classes.Count; i++)
        {
            var cls = diagram.Classes[i];
            var maxW = 0.0;
            foreach (var attr in cls.Attributes)
            {
                if (!string.IsNullOrEmpty(attr.Type))
                {
                    maxW = Math.Max(
                        maxW,
                        MermaidTextRenderer.MeasureText(presenter, attr.Type, presenter.MemberFontSize, fontFamily: style.MemberFontFamily).Width);
                }
            }

            foreach (var method in cls.Methods)
            {
                if (!string.IsNullOrEmpty(method.Type))
                {
                    maxW = Math.Max(
                        maxW,
                        MermaidTextRenderer.MeasureText(presenter, method.Type, presenter.MemberFontSize, fontFamily: style.MemberFontFamily).Width);
                }
            }

            typeWidths[i] = maxW;
        }

        var paths = new StreamGeometry?[diagram.Relationships.Count];
        var labelCenters = new Point?[diagram.Relationships.Count];
        var fromCardCenters = new Point?[diagram.Relationships.Count];
        var toCardCenters = new Point?[diagram.Relationships.Count];

        var obstacles = new List<Rect>(diagram.Classes.Count + diagram.Relationships.Count * 2);
        foreach (var cls in diagram.Classes)
        {
            obstacles.Add(new Rect(cls.X, cls.Y, cls.Width, cls.Height));
        }

        for (var i = 0; i < diagram.Relationships.Count; i++)
        {
            var rel = diagram.Relationships[i];
            if (rel.Points.Count < 2)
            {
                continue;
            }

            paths[i] = MermaidDrawingHelpers.CreateRoundedPath(rel.Points, style.RelationshipCornerRadius);

            if (rel.Label is { Length: > 0 } label)
            {
                var measured = MermaidTextRenderer.MeasureText(presenter, label, presenter.EdgeLabelFontSize);
                var boxSize = new Size(measured.Width + 12, measured.Height + 6);
                var anchor = rel.LabelPosition is { } lp
                    ? new Point(lp.X, lp.Y)
                    : ToAvalonia(MermaidDrawingHelpers.Midpoint(rel.Points));
                var placed = MermaidLabelPlacement.Place(boxSize, anchor, obstacles);
                obstacles.Add(placed);
                labelCenters[i] = placed.Center;
            }

            if (rel.FromCardinality is { Length: > 0 } fromCard)
            {
                var p = rel.Points[0];
                var next = rel.Points[1];
                var offset = CardinalityOffset(p, next);
                var anchor = new Point(p.X + offset.X, p.Y + offset.Y);
                var measured = MermaidTextRenderer.MeasureText(presenter, fromCard, presenter.EdgeLabelFontSize);
                var placed = MermaidLabelPlacement.Place(measured, anchor, obstacles);
                obstacles.Add(placed);
                fromCardCenters[i] = placed.Center;
            }

            if (rel.ToCardinality is { Length: > 0 } toCard)
            {
                var p = rel.Points[^1];
                var prev = rel.Points[^2];
                var offset = CardinalityOffset(p, prev);
                var anchor = new Point(p.X + offset.X, p.Y + offset.Y);
                var measured = MermaidTextRenderer.MeasureText(presenter, toCard, presenter.EdgeLabelFontSize);
                var placed = MermaidLabelPlacement.Place(measured, anchor, obstacles);
                obstacles.Add(placed);
                toCardCenters[i] = placed.Center;
            }
        }

        var prepared = new PreparedClassDiagram(key, typeWidths, paths, labelCenters, fromCardCenters, toCardCenters);
        _preparedCache = prepared;
        return prepared;
    }

    private Style CreateStyleSnapshot() =>
        new(
            RelationshipCornerRadius,
            MarkerSize,
            MemberRowHeight,
            MemberPaddingX,
            MemberFontFamily,
            BoxCornerRadius);

    private static void DrawClassBox(DrawingContext dc, MermaidPresenter presenter, Style style, PositionedClassNode cls, double typeWidth)
    {
        var rect = new Rect(cls.X, cls.Y, cls.Width, cls.Height);
        dc.DrawRectangle(presenter.NodeFill, presenter.NodePen, rect, style.BoxCornerRadius, style.BoxCornerRadius);
        using (dc.PushClip(new RoundedRect(rect, style.BoxCornerRadius, style.BoxCornerRadius)))
        {
            var headerRect = new Rect(cls.X, cls.Y, cls.Width, cls.HeaderHeight);
            dc.DrawRectangle(presenter.GroupHeaderFill, presenter.NodePen, headerRect);
        }

        var nameY = cls.Y + cls.HeaderHeight / 2;
        if (cls.Annotation is { Length: > 0 } annotation)
        {
            var annotationText = MermaidTextRenderer.CreateFormattedText(
                presenter,
                $"<<{annotation}>>",
                presenter.AnnotationFontSize,
                presenter.SecondaryForeground,
                TextAlignment.Center,
                FontWeight.SemiBold);
            annotationText.SetFontStyle(FontStyle.Italic);
            MermaidTextRenderer.DrawFormattedText(
                dc,
                annotationText,
                cls.X + cls.Width / 2,
                cls.Y + 12,
                TextAlignment.Center,
                centerVertically: true);
            nameY += 6;
        }

        MermaidTextRenderer.DrawInlineText(
            dc,
            presenter,
            cls.Label,
            isMarkdown: false,
            cls.X + cls.Width / 2,
            nameY,
            presenter.NodeLabelFontSize,
            presenter.Foreground,
            TextAlignment.Center,
            centerVertically: true,
            FontWeight.Bold);

        if (cls.Attributes.Count == 0 && cls.Methods.Count == 0 && cls.HeaderHeight >= cls.Height - 0.5)
        {
            return;
        }

        var attrTop = cls.Y + cls.HeaderHeight;
        DrawSeparator(dc, presenter, cls.X, attrTop, cls.X + cls.Width);

        var rowHeight = cls.Attributes.Count == 0 ? 0 : Math.Min(style.MemberRowHeight, cls.AttrHeight / cls.Attributes.Count);
        for (var i = 0; i < cls.Attributes.Count; i++)
        {
            DrawMember(
                dc,
                presenter,
                style,
                cls.Attributes[i],
                new Rect(cls.X + style.MemberPaddingX, attrTop + i * rowHeight, cls.Width - style.MemberPaddingX * 2, rowHeight),
                typeWidth);
        }

        var methodTop = attrTop + cls.AttrHeight;
        DrawSeparator(dc, presenter, cls.X, methodTop, cls.X + cls.Width);

        rowHeight = cls.Methods.Count == 0 ? 0 : Math.Min(style.MemberRowHeight, cls.MethodHeight / cls.Methods.Count);
        for (var i = 0; i < cls.Methods.Count; i++)
        {
            DrawMember(
                dc,
                presenter,
                style,
                cls.Methods[i],
                new Rect(cls.X + style.MemberPaddingX, methodTop + i * rowHeight, cls.Width - style.MemberPaddingX * 2, rowHeight),
                typeWidth);
        }
    }

    private static void DrawMember(DrawingContext dc, MermaidPresenter presenter, Style style, ClassMember member, Rect cell, double typeWidth)
    {
        const double columnGap = 12;
        const double visibilityWidth = 14;
        const double minimumNameWidth = 24;

        var hasType = typeWidth > 0;
        typeWidth = Math.Min(typeWidth, Math.Max(0, cell.Width - columnGap - visibilityWidth - minimumNameWidth));
        if (hasType)
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                member.Type ?? string.Empty,
                new Rect(cell.X, cell.Y, typeWidth, cell.Height),
                presenter.MemberFontSize,
                presenter.SecondaryForeground,
                alignment: TextAlignment.Left,
                fontFamily: style.MemberFontFamily);
        }
        var nameX = cell.X + (hasType ? typeWidth + columnGap : 0);
        var nameWidth = cell.Right - nameX - visibilityWidth;
        if (nameWidth <= 0 || cell.Height <= 0)
        {
            return;
        }
        var text = member.IsMethod ? $"{member.Name}({member.Params ?? string.Empty})" : member.Name;
        var formatted = MermaidTextRenderer.CreateFormattedText(
            presenter,
            text,
            presenter.MemberFontSize,
            presenter.SecondaryForeground,
            TextAlignment.Left,
            FontWeight.Medium);

        formatted.SetFontFamily(style.MemberFontFamily);
        formatted.MaxTextWidth = nameWidth;
        formatted.MaxTextHeight = cell.Height;
        formatted.Trimming = TextTrimming.CharacterEllipsis;
        if (member.IsAbstract)
        {
            formatted.SetFontStyle(FontStyle.Italic);
        }

        if (member.IsStatic)
        {
            formatted.SetTextDecorations(TextDecorations.Underline);
        }

        using (dc.PushClip(cell))
        {
            MermaidTextRenderer.DrawFormattedText(dc, formatted, nameX, cell.Center.Y, TextAlignment.Left, centerVertically: true);
        }
        var visibility = member.Visibility switch
        {
            ClassVisibility.Public => "+",
            ClassVisibility.Private => "-",
            ClassVisibility.Protected => "#",
            ClassVisibility.Package => "~",
            _ => string.Empty
        };
        MermaidTextRenderer.DrawTextInRect(
            dc,
            presenter,
            visibility,
            new Rect(cell.Right - visibilityWidth, cell.Y, visibilityWidth, cell.Height),
            presenter.MemberFontSize,
            presenter.SecondaryForeground,
            fontFamily: style.MemberFontFamily);
    }

    private static void DrawRelationship(
        DrawingContext dc,
        MermaidPresenter presenter,
        Style style,
        PositionedClassRelationship relationship,
        StreamGeometry? path)
    {
        if (relationship.Points.Count < 2)
        {
            return;
        }

        var pen = relationship.Type is ClassRelationType.Dependency or ClassRelationType.Realization or ClassRelationType.DashedLink
            ? presenter.DottedLinePen
            : presenter.LinePen;

        if (pen is not null && path is not null)
        {
            dc.DrawGeometry(null, pen, path);
        }

        DrawRelationshipMarker(dc, presenter, style, relationship);
    }

    private static void DrawRelationshipMarker(DrawingContext dc, MermaidPresenter presenter, Style style, PositionedClassRelationship relationship)
    {
        if (relationship.Points.Count < 2)
        {
            return;
        }

        var markerAtFrom = relationship.MarkerAt == ClassMarkerAt.From;
        var endpoint = markerAtFrom ? relationship.Points[0] : relationship.Points[^1];
        var adjacent = markerAtFrom ? relationship.Points[1] : relationship.Points[^2];
        var from = new Point(adjacent.X, adjacent.Y);
        var to = new Point(endpoint.X, endpoint.Y);
        var surfaceFill = MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter);

        switch (relationship.Type)
        {
            case ClassRelationType.Inheritance:
            case ClassRelationType.Realization:
                MermaidDrawingHelpers.DrawTriangleMarker(dc, surfaceFill, presenter.LinePen, from, to, style.MarkerSize);
                break;
            case ClassRelationType.Composition:
                MermaidDrawingHelpers.DrawDiamondMarker(dc, presenter.ArrowFill, presenter.LinePen, from, to, style.MarkerSize);
                break;
            case ClassRelationType.Aggregation:
                MermaidDrawingHelpers.DrawDiamondMarker(dc, surfaceFill, presenter.LinePen, from, to, style.MarkerSize);
                break;
            case ClassRelationType.Association:
            case ClassRelationType.Dependency:
                MermaidDrawingHelpers.DrawArrowHead(dc, null, presenter.LinePen, from, to, style.MarkerSize, filled: false);
                break;
            case ClassRelationType.Link:
            case ClassRelationType.DashedLink:
            case ClassRelationType.Lollipop:
                break;
        }
    }

    private static void DrawRelationshipLabels(
        DrawingContext dc,
        MermaidPresenter presenter,
        PositionedClassRelationship relationship,
        Point? cachedLabelCenter,
        Point? cachedFromCard,
        Point? cachedToCard)
    {
        if (relationship.Points.Count < 2)
        {
            return;
        }

        if (relationship.Label is { Length: > 0 } label)
        {
            var pos = cachedLabelCenter ?? (relationship.LabelPosition is { } lp
                ? new Point(lp.X, lp.Y)
                : ToAvalonia(MermaidDrawingHelpers.Midpoint(relationship.Points)));
            MermaidTextRenderer.DrawTextWithBackground(
                dc,
                presenter,
                label,
                isMarkdown: false,
                pos.X,
                pos.Y,
                presenter.EdgeLabelFontSize,
                presenter.SecondaryForeground,
                presenter.EdgeLabelBackground,
                presenter.EdgeLabelPen,
                padding: 6,
                radius: 8);
        }

        if (relationship.FromCardinality is { Length: > 0 } fromCardinality && cachedFromCard is { } fromPos)
        {
            DrawCardinality(dc, presenter, fromCardinality, fromPos.X, fromPos.Y);
        }

        if (relationship.ToCardinality is { Length: > 0 } toCardinality && cachedToCard is { } toPos)
        {
            DrawCardinality(dc, presenter, toCardinality, toPos.X, toPos.Y);
        }
    }

    private static void DrawCardinality(DrawingContext dc, MermaidPresenter presenter, string text, double x, double y)
    {
        MermaidTextRenderer.DrawInlineText(
            dc,
            presenter,
            text,
            isMarkdown: false,
            x,
            y,
            presenter.EdgeLabelFontSize,
            presenter.SecondaryForeground,
            TextAlignment.Center,
            centerVertically: true);
    }

    private static (double X, double Y) CardinalityOffset(Mermaider.Models.Point from, Mermaider.Models.Point to)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        return Math.Abs(dx) > Math.Abs(dy) ? (dx > 0 ? 14 : -14, -10) : (-14, dy > 0 ? 14 : -14);
    }

    private static Point ToAvalonia(Mermaider.Models.Point point) => new(point.X, point.Y);

    private static void DrawNote(DrawingContext dc, MermaidPresenter presenter, PositionedGraphNote note)
    {
        if (note.LineFrom is { } from && note.LineTo is { } to && presenter.DottedLinePen is { } pen)
        {
            dc.DrawLine(pen, new Point(from.X, from.Y), new Point(to.X, to.Y));
        }
        dc.DrawRectangle(
            presenter.AccentFill,
            presenter.AccentPen,
            new Rect(note.X, note.Y, note.Width, note.Height),
            6,
            6);
        MermaidTextRenderer.DrawInlineText(
            dc,
            presenter,
            note.Text,
            isMarkdown: false,
            note.X + note.Width / 2,
            note.Y + note.Height / 2,
            presenter.EdgeLabelFontSize,
            presenter.AccentForeground,
            TextAlignment.Center,
            centerVertically: true);
    }

    private static void DrawSeparator(DrawingContext dc, MermaidPresenter presenter, double x1, double y, double x2)
    {
        if (presenter.NodePen is { } pen)
        {
            dc.DrawLine(pen, new Point(x1, y), new Point(x2, y));
        }
    }
}
