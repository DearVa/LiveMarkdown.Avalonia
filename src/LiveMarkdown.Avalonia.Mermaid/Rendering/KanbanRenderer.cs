using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid Kanban boards.
/// </summary>
public class KanbanRenderer : MermaidRenderer
{
    private const double EmptyWidth = 280;
    private const double EmptyHeight = 120;

    private CacheKey _cacheKey;
    private KanbanLayout? _cachedLayout;

    private enum PriorityKind
    {
        None,
        Critical,
        High,
        Low,
        Normal
    }

    /// <summary>
    /// Defines the <see cref="ColumnGap"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ColumnGapProperty =
        AvaloniaProperty.Register<KanbanRenderer, double>(nameof(ColumnGap), 16);

    /// <summary>
    /// Horizontal gap between Kanban columns.
    /// </summary>
    public double ColumnGap
    {
        get => GetValue(ColumnGapProperty);
        set => SetValue(ColumnGapProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CardGap"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CardGapProperty =
        AvaloniaProperty.Register<KanbanRenderer, double>(nameof(CardGap), 10);

    /// <summary>
    /// Vertical gap between task cards inside a column.
    /// </summary>
    public double CardGap
    {
        get => GetValue(CardGapProperty);
        set => SetValue(CardGapProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TitleFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleFontSizeProperty =
        AvaloniaProperty.Register<KanbanRenderer, double>(nameof(TitleFontSize), 16);

    /// <summary>
    /// Font size of the optional board title.
    /// </summary>
    public double TitleFontSize
    {
        get => GetValue(TitleFontSizeProperty);
        set => SetValue(TitleFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ColumnFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ColumnFontSizeProperty =
        AvaloniaProperty.Register<KanbanRenderer, double>(nameof(ColumnFontSize), 13);

    /// <summary>
    /// Font size of column header titles.
    /// </summary>
    public double ColumnFontSize
    {
        get => GetValue(ColumnFontSizeProperty);
        set => SetValue(ColumnFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CardFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CardFontSizeProperty =
        AvaloniaProperty.Register<KanbanRenderer, double>(nameof(CardFontSize), 12);

    /// <summary>
    /// Font size of task card titles.
    /// </summary>
    public double CardFontSize
    {
        get => GetValue(CardFontSizeProperty);
        set => SetValue(CardFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ColumnPalette"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidColorPalette?> ColumnPaletteProperty =
        AvaloniaProperty.Register<KanbanRenderer, MermaidColorPalette?>(nameof(ColumnPalette));

    /// <summary>
    /// Optional color palette override applied to Kanban column headers and count badges.
    /// </summary>
    public MermaidColorPalette? ColumnPalette
    {
        get => GetValue(ColumnPaletteProperty);
        set => SetValue(ColumnPaletteProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ColumnCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ColumnCornerRadiusProperty =
        AvaloniaProperty.Register<KanbanRenderer, double>(nameof(ColumnCornerRadius), 8);

    /// <summary>
    /// Corner radius of Kanban column containers.
    /// </summary>
    public double ColumnCornerRadius
    {
        get => GetValue(ColumnCornerRadiusProperty);
        set => SetValue(ColumnCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CardCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CardCornerRadiusProperty =
        AvaloniaProperty.Register<KanbanRenderer, double>(nameof(CardCornerRadius), 6);

    /// <summary>
    /// Corner radius of individual task cards.
    /// </summary>
    public double CardCornerRadius
    {
        get => GetValue(CardCornerRadiusProperty);
        set => SetValue(CardCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MinColumnWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MinColumnWidthProperty =
        AvaloniaProperty.Register<KanbanRenderer, double>(nameof(MinColumnWidth), 176);

    /// <summary>
    /// Minimum width of each Kanban column.
    /// </summary>
    public double MinColumnWidth
    {
        get => GetValue(MinColumnWidthProperty);
        set => SetValue(MinColumnWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MaxColumnWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MaxColumnWidthProperty =
        AvaloniaProperty.Register<KanbanRenderer, double>(nameof(MaxColumnWidth), 280);

    /// <summary>
    /// Maximum width of each Kanban column before card titles wrap.
    /// </summary>
    public double MaxColumnWidth
    {
        get => GetValue(MaxColumnWidthProperty);
        set => SetValue(MaxColumnWidthProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified Kanban board.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, KanbanDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified Kanban board to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, KanbanDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        var borderColor = MermaidPaintCache.GetBrushColor(presenter.NodeStroke, Colors.Gray);
        var columnStroke = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x55), 1);
        var cardFill = MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter);
        var cardStroke = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x70), 1);
        var palette = ResolvePalette(presenter, ColumnPaletteProperty, ColumnPalette);
        var colRadius = Math.Max(0, ColumnCornerRadius);
        var cardRadius = Math.Max(0, CardCornerRadius);
        var dangerColor = ResolveSemanticColor(null, presenter.DangerBrush, MermaidPaintCache.FailureColor);
        var warningColor = ResolveSemanticColor(null, presenter.WarningBrush, MermaidPaintCache.WarningColor);
        var infoColor = ResolveSemanticColor(null, presenter.InfoBrush, MermaidPaintCache.InfoColor);
        var neutralColor = ResolveSemanticColor(null, presenter.NeutralBrush, MermaidPaintCache.NeutralColor);

        if (diagram.Title is { Length: > 0 })
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                diagram.Title,
                new Rect(20, 12, layout.Width - 40, layout.TitleHeight),
                layout.TitleFontSize,
                presenter.Foreground,
                FontWeight.Bold);
        }

        if (layout.Columns.Count == 0)
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                "Empty kanban",
                new Rect(20, 20, layout.Width - 40, layout.Height - 40),
                layout.CardFontSize,
                presenter.SecondaryForeground);
            return;
        }

        foreach (var col in layout.Columns)
        {
            var accentColor = MermaidPaintCache.GetPaletteColor(palette, col.ColumnIndex);
            dc.DrawRectangle(presenter.GroupFill, columnStroke, col.Bounds, colRadius, colRadius);

            // Column header accent dot + title + count badge
            var dotCenter = new Point(col.Bounds.Left + 16, col.Bounds.Top + 20);
            dc.DrawEllipse(MermaidPaintCache.GetBrush(accentColor), null, dotCenter, 4.5, 4.5);

            var badgeRect = new Rect(col.Bounds.Right - 36, col.Bounds.Top + 11, 24, 18);
            var badgeBg = MermaidPaintCache.GetBrush(MermaidPaintCache.WithAlpha(accentColor, 0x26));
            dc.DrawRectangle(badgeBg, null, badgeRect, 9, 9);
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                col.CountText,
                badgeRect,
                10.5,
                presenter.Foreground,
                FontWeight.SemiBold);

            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                col.Title,
                new Rect(col.Bounds.Left + 26, col.Bounds.Top + 8, col.Bounds.Width - 68, 24),
                layout.ColumnFontSize,
                presenter.Foreground,
                FontWeight.SemiBold,
                TextAlignment.Left);

            foreach (var card in col.Cards)
            {
                dc.DrawRectangle(cardFill, cardStroke, card.Bounds, cardRadius, cardRadius);

                MermaidTextRenderer.DrawTextInRect(
                    dc,
                    presenter,
                    card.Title,
                    card.TitleRect,
                    layout.CardFontSize,
                    presenter.Foreground,
                    FontWeight.Medium,
                    TextAlignment.Left);

                if (card.MetaText is { Length: > 0 })
                {
                    var textLeft = card.MetaRect.Left;
                    Color? prioColor = card.Priority switch
                    {
                        PriorityKind.Critical => dangerColor,
                        PriorityKind.High => warningColor,
                        PriorityKind.Low => infoColor,
                        PriorityKind.Normal => neutralColor,
                        _ => null
                    };

                    if (prioColor is { } pc)
                    {
                        var py = card.MetaRect.Center.Y;
                        dc.DrawEllipse(MermaidPaintCache.GetBrush(pc), null, new Point(textLeft + 4, py), 3.5, 3.5);
                        textLeft += 12;
                    }

                    MermaidTextRenderer.DrawTextInRect(
                        dc,
                        presenter,
                        card.MetaText,
                        new Rect(textLeft, card.MetaRect.Y, Math.Max(10, card.MetaRect.Right - textLeft), card.MetaRect.Height),
                        10.5,
                        presenter.SecondaryForeground,
                        alignment: TextAlignment.Left);
                }
            }
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(ColumnGap) or nameof(CardGap) or nameof(MinColumnWidth) or nameof(MaxColumnWidth) or
            nameof(TitleFontSize) or nameof(ColumnFontSize) or nameof(CardFontSize);
    }

    private KanbanLayout GetOrBuildLayout(MermaidPresenter presenter, KanbanDiagram diagram)
    {
        var key = new CacheKey(
            diagram,
            presenter.FontFamily.Name,
            ColumnGap,
            CardGap,
            MinColumnWidth,
            MaxColumnWidth,
            ResolveFontSize(presenter, TitleFontSizeProperty, TitleFontSize),
            ResolveFontSize(presenter, ColumnFontSizeProperty, ColumnFontSize),
            ResolveFontSize(presenter, CardFontSizeProperty, CardFontSize));

        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        _cachedLayout = BuildLayout(presenter, diagram, key);
        return _cachedLayout;
    }

    private static KanbanLayout BuildLayout(MermaidPresenter presenter, KanbanDiagram diagram, CacheKey key)
    {
        const double paddingX = 20;
        const double paddingBottom = 20;
        const double colPadX = 12;
        const double colHeaderH = 40;
        const double cardPadX = 12;
        const double cardPadY = 9;
        const double metaHeight = 16;

        var hasTitle = diagram.Title is { Length: > 0 };
        var titleHeight = hasTitle ? key.TitleFontSize * 1.4 + 4 : 0;
        var boardTop = hasTitle ? 12 + titleHeight + 12 : 20;

        if (diagram.Columns.Count == 0)
        {
            return new KanbanLayout(EmptyWidth, EmptyHeight, titleHeight, key.TitleFontSize, key.ColumnFontSize, key.CardFontSize, []);
        }

        var colGap = Math.Max(8, key.ColumnGap);
        var cardGap = Math.Max(6, key.CardGap);

        var colWidths = new double[diagram.Columns.Count];
        var maxColHeight = colHeaderH + 16;

        var minColW = Math.Max(100, key.MinColumnWidth);
        var maxColW = Math.Max(minColW, key.MaxColumnWidth);

        for (var c = 0; c < diagram.Columns.Count; c++)
        {
            var col = diagram.Columns[c];
            var headerSize = MermaidTextRenderer.MeasureText(presenter, col.Title, key.ColumnFontSize, FontWeight.SemiBold);
            var desiredW = Math.Max(minColW, headerSize.Width + 78);

            foreach (var task in col.Tasks)
            {
                var tSize = MermaidTextRenderer.MeasureText(presenter, task.Title, key.CardFontSize, FontWeight.Medium);
                desiredW = Math.Max(desiredW, Math.Min(maxColW, tSize.Width + colPadX * 2 + cardPadX * 2));
            }

            colWidths[c] = Math.Clamp(Math.Ceiling(desiredW), minColW, maxColW);
        }

        var x = paddingX;
        var placedColumns = new List<PlacedColumn>(diagram.Columns.Count);

        for (var c = 0; c < diagram.Columns.Count; c++)
        {
            var col = diagram.Columns[c];
            var colW = colWidths[c];
            var cardW = colW - colPadX * 2;
            var textMaxW = cardW - cardPadX * 2;
            var cardY = boardTop + colHeaderH;
            var cards = new List<PlacedCard>(col.Tasks.Count);

            for (var t = 0; t < col.Tasks.Count; t++)
            {
                var task = col.Tasks[t];
                var titleMetrics = MermaidTextRenderer.MeasureText(presenter, task.Title, key.CardFontSize, FontWeight.Medium, maxWidth: textMaxW);
                var titleBoxH = Math.Max(key.CardFontSize * 1.35, Math.Ceiling(titleMetrics.Height));
                var metaText = BuildMetaText(task);
                var hasMeta = metaText is { Length: > 0 };
                var cardH = cardPadY * 2 + titleBoxH + (hasMeta ? 6 + metaHeight : 0);

                var cardRect = new Rect(x + colPadX, cardY, cardW, cardH);
                var titleRect = new Rect(cardRect.X + cardPadX, cardRect.Y + cardPadY, textMaxW, titleBoxH);
                var metaRect = hasMeta
                    ? new Rect(cardRect.X + cardPadX, titleRect.Bottom + 6, textMaxW, metaHeight)
                    : default;

                cards.Add(new PlacedCard(cardRect, task.Title, titleRect, metaText, metaRect, ClassifyPriority(task.Priority)));
                cardY += cardH + cardGap;
            }

            var contentHeight = col.Tasks.Count > 0 ? cardY - boardTop - cardGap + 12 : colHeaderH + 28;
            maxColHeight = Math.Max(maxColHeight, contentHeight);

            placedColumns.Add(new PlacedColumn(
                new Rect(x, boardTop, colW, contentHeight),
                col.Title,
                col.Tasks.Count.ToString(CultureInfo.InvariantCulture),
                c,
                cards));

            x += colW + colGap;
        }

        // Equalize all column panel heights
        for (var i = 0; i < placedColumns.Count; i++)
        {
            var col = placedColumns[i];
            placedColumns[i] = col with { Bounds = col.Bounds.WithHeight(maxColHeight) };
        }

        var totalW = x - colGap + paddingX;
        var totalH = boardTop + maxColHeight + paddingBottom;
        return new KanbanLayout(totalW, totalH, titleHeight, key.TitleFontSize, key.ColumnFontSize, key.CardFontSize, placedColumns);
    }

    private static string? BuildMetaText(KanbanTask task)
    {
        var parts = new List<string>(3);
        if (task.Ticket is { Length: > 0 })
        {
            parts.Add(task.Ticket);
        }
        if (task.Assigned is { Length: > 0 })
        {
            parts.Add("@" + task.Assigned);
        }
        if (task.Priority is { Length: > 0 })
        {
            parts.Add(task.Priority);
        }

        return parts.Count > 0 ? string.Join(" · ", parts) : null;
    }

    private static PriorityKind ClassifyPriority(string? priority)
    {
        if (string.IsNullOrWhiteSpace(priority))
        {
            return PriorityKind.None;
        }

        if (priority.Contains("very high", StringComparison.OrdinalIgnoreCase) ||
            priority.Contains("critical", StringComparison.OrdinalIgnoreCase) ||
            priority.Contains("urgent", StringComparison.OrdinalIgnoreCase))
        {
            return PriorityKind.Critical;
        }

        if (priority.Contains("high", StringComparison.OrdinalIgnoreCase))
        {
            return PriorityKind.High;
        }

        if (priority.Contains("low", StringComparison.OrdinalIgnoreCase))
        {
            return PriorityKind.Low;
        }

        return PriorityKind.Normal;
    }

    private readonly record struct CacheKey(
        KanbanDiagram Diagram,
        string FontFamily,
        double ColumnGap,
        double CardGap,
        double MinColumnWidth,
        double MaxColumnWidth,
        double TitleFontSize,
        double ColumnFontSize,
        double CardFontSize);

    private readonly record struct PlacedCard(
        Rect Bounds,
        string Title,
        Rect TitleRect,
        string? MetaText,
        Rect MetaRect,
        PriorityKind Priority);

    private readonly record struct PlacedColumn(
        Rect Bounds,
        string Title,
        string CountText,
        int ColumnIndex,
        IReadOnlyList<PlacedCard> Cards);

    private sealed record KanbanLayout(
        double Width,
        double Height,
        double TitleHeight,
        double TitleFontSize,
        double ColumnFontSize,
        double CardFontSize,
        IReadOnlyList<PlacedColumn> Columns);
}
