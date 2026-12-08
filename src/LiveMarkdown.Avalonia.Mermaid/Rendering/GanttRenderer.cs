using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid Gantt diagrams.
/// </summary>
public class GanttRenderer : MermaidRenderer
{
    private const double EmptyFallbackWidth = 400;
    private const double EmptyPlotHeight = 88;
    private const double LegendBoxSize = 10;

    private static readonly int[] TickStepCandidates = [1, 2, 3, 5, 7, 14, 30, 60, 90, 180, 365];

    private CacheKey _cacheKey;
    private GanttLayout? _cachedLayout;

    private enum GanttStateKind
    {
        Planned,
        Done,
        Active,
        Critical,
        Milestone
    }

    /// <summary>
    /// Defines the <see cref="RowHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RowHeightProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(RowHeight), 30);

    /// <summary>
    /// Height allocated to each task or section header row.
    /// </summary>
    public double RowHeight
    {
        get => GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BarHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BarHeightProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(BarHeight), 18);

    /// <summary>
    /// Height of each task bar inside its row.
    /// </summary>
    public double BarHeight
    {
        get => GetValue(BarHeightProperty);
        set => SetValue(BarHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="PlotMinWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> PlotMinWidthProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(PlotMinWidth), 500);

    /// <summary>
    /// Minimum width of the timeline plot area.
    /// </summary>
    public double PlotMinWidth
    {
        get => GetValue(PlotMinWidthProperty);
        set => SetValue(PlotMinWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="AxisHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> AxisHeightProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(AxisHeight), 26);

    /// <summary>
    /// Height of the date tick header above the task rows.
    /// </summary>
    public double AxisHeight
    {
        get => GetValue(AxisHeightProperty);
        set => SetValue(AxisHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TitleFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleFontSizeProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(TitleFontSize), 16);

    /// <summary>
    /// Font size of the optional chart title.
    /// </summary>
    public double TitleFontSize
    {
        get => GetValue(TitleFontSizeProperty);
        set => SetValue(TitleFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="SectionFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> SectionFontSizeProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(SectionFontSize), 12);

    /// <summary>
    /// Font size of section header labels.
    /// </summary>
    public double SectionFontSize
    {
        get => GetValue(SectionFontSizeProperty);
        set => SetValue(SectionFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TaskFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TaskFontSizeProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(TaskFontSize), 11.5);

    /// <summary>
    /// Font size of task labels in the left column and inside bars.
    /// </summary>
    public double TaskFontSize
    {
        get => GetValue(TaskFontSizeProperty);
        set => SetValue(TaskFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="AxisFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> AxisFontSizeProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(AxisFontSize), 10.5);

    /// <summary>
    /// Font size of date tick and state legend labels.
    /// </summary>
    public double AxisFontSize
    {
        get => GetValue(AxisFontSizeProperty);
        set => SetValue(AxisFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="PlotCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> PlotCornerRadiusProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(PlotCornerRadius), 6);

    /// <summary>
    /// Corner radius of the plot container panel.
    /// </summary>
    public double PlotCornerRadius
    {
        get => GetValue(PlotCornerRadiusProperty);
        set => SetValue(PlotCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BarCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BarCornerRadiusProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(BarCornerRadius), 4);

    /// <summary>
    /// Corner radius of individual task bars.
    /// </summary>
    public double BarCornerRadius
    {
        get => GetValue(BarCornerRadiusProperty);
        set => SetValue(BarCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MinLabelWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MinLabelWidthProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(MinLabelWidth), 120);

    /// <summary>
    /// Minimum width of the left section and task label column.
    /// </summary>
    public double MinLabelWidth
    {
        get => GetValue(MinLabelWidthProperty);
        set => SetValue(MinLabelWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MaxLabelWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MaxLabelWidthProperty =
        AvaloniaProperty.Register<GanttRenderer, double>(nameof(MaxLabelWidth), 260);

    /// <summary>
    /// Maximum width of the left section and task label column.
    /// </summary>
    public double MaxLabelWidth
    {
        get => GetValue(MaxLabelWidthProperty);
        set => SetValue(MaxLabelWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DoneBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> DoneBrushProperty =
        AvaloniaProperty.Register<GanttRenderer, IBrush?>(nameof(DoneBrush));

    /// <summary>
    /// Optional brush override for tasks tagged <c>done</c>.
    /// </summary>
    public IBrush? DoneBrush
    {
        get => GetValue(DoneBrushProperty);
        set => SetValue(DoneBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ActiveBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> ActiveBrushProperty =
        AvaloniaProperty.Register<GanttRenderer, IBrush?>(nameof(ActiveBrush));

    /// <summary>
    /// Optional brush override for tasks tagged <c>active</c>.
    /// </summary>
    public IBrush? ActiveBrush
    {
        get => GetValue(ActiveBrushProperty);
        set => SetValue(ActiveBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CriticalBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> CriticalBrushProperty =
        AvaloniaProperty.Register<GanttRenderer, IBrush?>(nameof(CriticalBrush));

    /// <summary>
    /// Optional brush override for tasks tagged <c>crit</c>.
    /// </summary>
    public IBrush? CriticalBrush
    {
        get => GetValue(CriticalBrushProperty);
        set => SetValue(CriticalBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="PlannedBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> PlannedBrushProperty =
        AvaloniaProperty.Register<GanttRenderer, IBrush?>(nameof(PlannedBrush));

    /// <summary>
    /// Optional brush override for standard planned tasks.
    /// </summary>
    public IBrush? PlannedBrush
    {
        get => GetValue(PlannedBrushProperty);
        set => SetValue(PlannedBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MilestoneBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> MilestoneBrushProperty =
        AvaloniaProperty.Register<GanttRenderer, IBrush?>(nameof(MilestoneBrush));

    /// <summary>
    /// Optional brush override for milestone diamonds.
    /// </summary>
    public IBrush? MilestoneBrush
    {
        get => GetValue(MilestoneBrushProperty);
        set => SetValue(MilestoneBrushProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified Gantt diagram.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, GanttDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified Gantt diagram to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, GanttDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        var surfaceColor = MermaidPaintCache.GetBrushColor(MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter), Colors.White);
        var borderColor = MermaidPaintCache.GetBrushColor(presenter.NodeStroke, Colors.Gray);
        var mutedText = presenter.SecondaryForeground;
        var plotCorner = Math.Max(0, PlotCornerRadius);
        var barCorner = Math.Max(0, BarCornerRadius);

        var infoColor = ResolveSemanticColor(null, presenter.InfoBrush, MermaidPaintCache.InfoColor);
        var neutralColor = ResolveSemanticColor(null, presenter.NeutralBrush, MermaidPaintCache.NeutralColor);
        var doneColor = DoneBrush is not null
            ? ResolveSemanticColor(DoneBrush, null, neutralColor)
            : MermaidPaintCache.Blend(neutralColor, infoColor, 0.35);
        var activeColor = ResolveSemanticColor(ActiveBrush, presenter.InfoBrush, MermaidPaintCache.InfoColor);
        var critColor = ResolveSemanticColor(CriticalBrush, presenter.DangerBrush, MermaidPaintCache.FailureColor);
        var plannedColor = ResolveSemanticColor(PlannedBrush, presenter.SuccessBrush, MermaidPaintCache.SuccessColor);
        var milestoneColor = ResolveSemanticColor(MilestoneBrush, presenter.WarningBrush, MermaidPaintCache.WarningColor);

        Color ResolveStateColor(GanttStateKind state) => state switch
        {
            GanttStateKind.Done => doneColor,
            GanttStateKind.Active => activeColor,
            GanttStateKind.Critical => critColor,
            GanttStateKind.Milestone => milestoneColor,
            _ => plannedColor
        };

        if (diagram.Title is { Length: > 0 })
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                diagram.Title,
                new Rect(layout.PaddingX, 12, layout.Width - layout.PaddingX * 2, layout.TitleHeight),
                layout.TitleFontSize,
                presenter.Foreground,
                FontWeight.Bold);
        }

        if (layout.Rows.Count == 0)
        {
            var emptyPlot = new Rect(
                layout.PaddingX,
                layout.HeaderHeight,
                layout.Width - layout.PaddingX * 2,
                EmptyPlotHeight);
            dc.DrawRectangle(
                presenter.GroupFill,
                MermaidPaintCache.GetPen(borderColor, 1),
                emptyPlot,
                plotCorner,
                plotCorner);
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                "Empty gantt",
                emptyPlot,
                layout.TaskFontSize,
                mutedText);
            return;
        }

        if (layout.LegendItems.Count >= 2)
        {
            var legendX = layout.Width - layout.PaddingX;
            for (var i = layout.LegendItems.Count - 1; i >= 0; i--)
            {
                var item = layout.LegendItems[i];
                var textX = legendX - item.TextWidth;
                var boxX = textX - 5 - LegendBoxSize;
                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    item.Label,
                    textX,
                    layout.LegendY,
                    layout.AxisFontSize,
                    mutedText,
                    TextAlignment.Left,
                    centerVertically: true);
                dc.DrawRectangle(
                    MermaidPaintCache.GetBrush(ResolveStateColor(item.State)),
                    null,
                    new Rect(boxX, layout.LegendY - LegendBoxSize / 2, LegendBoxSize, LegendBoxSize),
                    2.5,
                    2.5);
                legendX = boxX - 14;
            }
        }

        var plotTop = layout.HeaderHeight + layout.AxisHeight;
        var plotBottom = layout.HeaderHeight + layout.AxisHeight + layout.Rows.Count * layout.RowHeight;
        var plotRect = new Rect(layout.PlotLeft, plotTop, layout.PlotWidth, layout.Rows.Count * layout.RowHeight);

        dc.DrawRectangle(presenter.GroupFill, null, plotRect, plotCorner, plotCorner);

        // Zebra row shading
        var zebraColor = MermaidPaintCache.WithAlpha(borderColor, 0x16);
        var zebraBrush = MermaidPaintCache.GetBrush(zebraColor);
        for (var i = 0; i < layout.Rows.Count; i++)
        {
            if (i % 2 == 1)
            {
                dc.DrawRectangle(zebraBrush, null, new Rect(layout.PaddingX, layout.Rows[i].Y, layout.Width - layout.PaddingX * 2, layout.RowHeight));
            }
        }

        // Plot border and axis line
        var subtleBorderPen = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x55), 1);
        var gridPen = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x35), 1, MermaidDashKind.ShortDashed);
        dc.DrawRectangle(null, subtleBorderPen, plotRect, plotCorner, plotCorner);
        dc.DrawLine(subtleBorderPen, new Point(layout.PlotLeft, plotTop), new Point(layout.PlotRight, plotTop));

        foreach (var tick in layout.Ticks)
        {
            dc.DrawLine(gridPen, new Point(tick.X, plotTop), new Point(tick.X, plotBottom));
            MermaidTextRenderer.DrawText(
                dc,
                presenter,
                tick.Label,
                tick.X,
                plotTop - 7,
                layout.AxisFontSize,
                mutedText,
                TextAlignment.Center,
                centerVertically: false);
        }

        var sectionRulePen = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x38), 1);
        var milestoneOutline = MermaidPaintCache.GetPen(surfaceColor, 1.5);

        foreach (var row in layout.Rows)
        {
            if (row.IsSectionHeader)
            {
                MermaidTextRenderer.DrawTextInRect(
                    dc,
                    presenter,
                    row.Label,
                    new Rect(layout.PaddingX, row.Y, layout.LabelWidth - 8, layout.RowHeight),
                    layout.SectionFontSize,
                    presenter.Foreground,
                    FontWeight.SemiBold,
                    TextAlignment.Left);
                dc.DrawLine(sectionRulePen, new Point(layout.PlotLeft, row.Y + layout.RowHeight - 1), new Point(layout.PlotRight, row.Y + layout.RowHeight - 1));
                continue;
            }

            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                row.Label,
                new Rect(layout.PaddingX + row.Indent, row.Y, Math.Max(20, layout.LabelWidth - row.Indent - 10), layout.RowHeight),
                layout.TaskFontSize,
                presenter.Foreground,
                alignment: TextAlignment.Left);

            var rowColor = ResolveStateColor(row.State);

            if (row.IsMilestone)
            {
                var r = layout.BarHeight * 0.48;
                var cy = row.BarRect.Center.Y;
                var cx = row.BarRect.X;
                var fill = MermaidPaintCache.GetBrush(rowColor);
                MermaidDrawingHelpers.DrawPolygon(
                    dc,
                    fill,
                    milestoneOutline,
                    new Point(cx, cy - r),
                    new Point(cx + r, cy),
                    new Point(cx, cy + r),
                    new Point(cx - r, cy));

                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    row.Label,
                    cx + r + 7,
                    cy,
                    layout.AxisFontSize,
                    mutedText,
                    TextAlignment.Left,
                    centerVertically: true);
                continue;
            }

            var barBrush = MermaidPaintCache.GetBrush(rowColor);
            var barStroke = row.Tags.HasFlag(GanttTaskTags.Crit)
                ? MermaidPaintCache.GetPen(critColor, 1.4)
                : MermaidPaintCache.GetPen(MermaidPaintCache.Blend(rowColor, borderColor, 0.25), 0.9);
            dc.DrawRectangle(barBrush, barStroke, row.BarRect, barCorner, barCorner);

            if (row.InsideBarLabel)
            {
                MermaidTextRenderer.DrawTextInRect(
                    dc,
                    presenter,
                    row.Label,
                    row.BarRect.Deflate(new Thickness(6, 1)),
                    layout.AxisFontSize,
                    MermaidPaintCache.GetContrastForeground(rowColor),
                    FontWeight.Medium);
            }
            else
            {
                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    row.Label,
                    row.BarRect.Right + 6,
                    row.BarRect.Center.Y,
                    layout.AxisFontSize,
                    mutedText,
                    TextAlignment.Left,
                    centerVertically: true);
            }
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(RowHeight) or nameof(BarHeight) or nameof(PlotMinWidth) or nameof(AxisHeight) or
            nameof(MinLabelWidth) or nameof(MaxLabelWidth) or
            nameof(TitleFontSize) or nameof(SectionFontSize) or nameof(TaskFontSize) or nameof(AxisFontSize);
    }

    private GanttLayout GetOrBuildLayout(MermaidPresenter presenter, GanttDiagram diagram)
    {
        var key = new CacheKey(
            diagram,
            presenter.FontFamily.Name,
            RowHeight,
            BarHeight,
            PlotMinWidth,
            AxisHeight,
            MinLabelWidth,
            MaxLabelWidth,
            ResolveFontSize(presenter, TitleFontSizeProperty, TitleFontSize),
            ResolveFontSize(presenter, SectionFontSizeProperty, SectionFontSize),
            ResolveFontSize(presenter, TaskFontSizeProperty, TaskFontSize),
            ResolveFontSize(presenter, AxisFontSizeProperty, AxisFontSize));

        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        _cachedLayout = BuildLayout(presenter, diagram, key);
        return _cachedLayout;
    }

    private static GanttLayout BuildLayout(MermaidPresenter presenter, GanttDiagram diagram, CacheKey key)
    {
        const double paddingX = 24;
        const double paddingBottom = 20;
        var rowHeight = Math.Max(22, key.RowHeight);
        var barHeight = Math.Clamp(key.BarHeight, 10, rowHeight - 4);
        var plotMinWidth = Math.Max(280, key.PlotMinWidth);
        var axisHeight = Math.Max(20, key.AxisHeight);

        var hasTitle = diagram.Title is { Length: > 0 };
        var titleHeight = hasTitle ? key.TitleFontSize * 1.4 + 4 : 0;

        var totalTasks = 0;
        var minDate = DateTime.MaxValue;
        var maxDate = DateTime.MinValue;
        var hasSections = false;
        var maxLabelWidth = 100.0;
        var maxTextHeight = 0.0;

        var seenDone = false;
        var seenActive = false;
        var seenCrit = false;
        var seenPlanned = false;

        foreach (var section in diagram.Sections)
        {
            if (section.Tasks.Count == 0)
            {
                continue;
            }

            if (section.Name is { Length: > 0 })
            {
                hasSections = true;
                var secSize = MermaidTextRenderer.MeasureText(presenter, section.Name, key.SectionFontSize, FontWeight.SemiBold);
                maxLabelWidth = Math.Max(maxLabelWidth, secSize.Width + 12);
                maxTextHeight = Math.Max(maxTextHeight, secSize.Height);
            }

            foreach (var task in section.Tasks)
            {
                totalTasks++;
                var taskSize = MermaidTextRenderer.MeasureText(presenter, task.Name, key.TaskFontSize);
                maxLabelWidth = Math.Max(maxLabelWidth, taskSize.Width + (section.Name is { Length: > 0 } ? 24 : 12));
                maxTextHeight = Math.Max(maxTextHeight, taskSize.Height);

                if (task.Start < minDate)
                {
                    minDate = task.Start;
                }

                var effectiveEnd = task.End > task.Start ? task.End : task.Start.AddDays(1);
                if (effectiveEnd > maxDate)
                {
                    maxDate = effectiveEnd;
                }

                if (task.Tags.HasFlag(GanttTaskTags.Crit))
                {
                    seenCrit = true;
                }
                else if (task.Tags.HasFlag(GanttTaskTags.Active))
                {
                    seenActive = true;
                }
                else if (task.Tags.HasFlag(GanttTaskTags.Done))
                {
                    seenDone = true;
                }
                else if (!task.Tags.HasFlag(GanttTaskTags.Milestone))
                {
                    seenPlanned = true;
                }
            }
        }

        if (totalTasks == 0)
        {
            var emptyHeader = hasTitle ? 16 + titleHeight + 10 : 20;
            return new GanttLayout(
                EmptyFallbackWidth,
                emptyHeader + EmptyPlotHeight + paddingBottom,
                paddingX,
                titleHeight,
                emptyHeader,
                axisHeight,
                rowHeight,
                barHeight,
                paddingX,
                EmptyFallbackWidth - paddingX * 2,
                paddingX,
                0,
                0,
                key.TitleFontSize,
                key.SectionFontSize,
                key.TaskFontSize,
                key.AxisFontSize,
                [],
                [],
                []);
        }

        rowHeight = Math.Max(rowHeight, Math.Ceiling(maxTextHeight + 8));
        barHeight = Math.Clamp(key.BarHeight, 10, rowHeight - 4);

        var legendItems = new List<LegendEntry>();
        if (seenDone)
        {
            legendItems.Add(new LegendEntry("Done", GanttStateKind.Done, MermaidTextRenderer.MeasureText(presenter, "Done", key.AxisFontSize).Width));
        }
        if (seenActive)
        {
            legendItems.Add(new LegendEntry("Active", GanttStateKind.Active, MermaidTextRenderer.MeasureText(presenter, "Active", key.AxisFontSize).Width));
        }
        if (seenCrit)
        {
            legendItems.Add(new LegendEntry("Critical", GanttStateKind.Critical, MermaidTextRenderer.MeasureText(presenter, "Critical", key.AxisFontSize).Width));
        }
        if (seenPlanned)
        {
            legendItems.Add(new LegendEntry("Planned", GanttStateKind.Planned, MermaidTextRenderer.MeasureText(presenter, "Planned", key.AxisFontSize).Width));
        }

        var showLegend = legendItems.Count >= 2;
        var legendHeight = showLegend ? 20.0 : 0.0;
        var headerHeight = (hasTitle ? 12 + titleHeight + 6 : 16) + legendHeight + (showLegend ? 8 : 0);
        var legendY = hasTitle ? 12 + titleHeight + 12 : 18;

        var minLabelW = Math.Max(60, key.MinLabelWidth);
        var maxLabelW = Math.Max(minLabelW, key.MaxLabelWidth);
        var labelWidth = Math.Clamp(Math.Ceiling(maxLabelWidth + 10), minLabelW, maxLabelW);
        var plotLeft = paddingX + labelWidth;
        var totalDays = Math.Max(1.0, (maxDate - minDate).TotalDays);
        var plotWidth = Math.Max(plotMinWidth, Math.Min(920, totalDays * 14));
        var plotRight = plotLeft + plotWidth;

        // Pick smart tick step so adjacent ticks have comfortable horizontal clearance
        var stepDays = TickStepCandidates[^1];
        foreach (var candidate in TickStepCandidates)
        {
            var pxPerStep = candidate / totalDays * plotWidth;
            if (pxPerStep >= 72)
            {
                stepDays = candidate;
                break;
            }
        }

        var sameYear = minDate.Year == maxDate.Year;
        var ticks = new List<GanttTick>();
        for (var day = 0.0; day <= totalDays + 0.001; day += stepDays)
        {
            var tickDate = minDate.AddDays(day);
            var x = plotLeft + Math.Min(1.0, day / totalDays) * plotWidth;
            var label = stepDays >= 60
                ? tickDate.ToString("MMM yyyy", CultureInfo.InvariantCulture)
                : sameYear
                    ? tickDate.ToString("MM-dd", CultureInfo.InvariantCulture)
                    : tickDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (ticks.Count > 0 && x - ticks[^1].X < 58)
            {
                continue;
            }

            ticks.Add(new GanttTick(x, label));
        }

        var rows = new List<GanttRow>();
        var currentY = headerHeight + axisHeight;
        var maxRightEdge = plotRight;

        foreach (var section in diagram.Sections)
        {
            if (section.Tasks.Count == 0)
            {
                continue;
            }

            if (section.Name is { Length: > 0 })
            {
                rows.Add(new GanttRow(
                    true,
                    false,
                    section.Name,
                    0,
                    currentY,
                    default,
                    GanttStateKind.Planned,
                    GanttTaskTags.None,
                    false));
                currentY += rowHeight;
            }

            foreach (var task in section.Tasks)
            {
                var isMilestone = task.Tags.HasFlag(GanttTaskTags.Milestone);
                var startOffset = Math.Max(0, (task.Start - minDate).TotalDays) / totalDays;
                var endDays = task.End > task.Start ? (task.End - minDate).TotalDays : (task.Start - minDate).TotalDays + 1;
                var endOffset = Math.Min(1.0, Math.Max(startOffset, endDays / totalDays));

                var barX = plotLeft + startOffset * plotWidth;
                var barW = isMilestone ? barHeight : Math.Max(8, (endOffset - startOffset) * plotWidth);
                var barY = currentY + (rowHeight - barHeight) / 2;
                var barRect = new Rect(barX, barY, barW, barHeight);

                var state = task.Tags.HasFlag(GanttTaskTags.Crit) ? GanttStateKind.Critical :
                    task.Tags.HasFlag(GanttTaskTags.Active) ? GanttStateKind.Active :
                    task.Tags.HasFlag(GanttTaskTags.Done) ? GanttStateKind.Done :
                    isMilestone ? GanttStateKind.Milestone :
                    GanttStateKind.Planned;

                var textSize = MermaidTextRenderer.MeasureText(presenter, task.Name, key.AxisFontSize, FontWeight.Medium);
                var insideBar = !isMilestone && textSize.Width + 14 <= barW;
                if (!insideBar)
                {
                    var labelEnd = (isMilestone ? barX + barHeight * 0.48 + 7 : barRect.Right + 6) + textSize.Width;
                    maxRightEdge = Math.Max(maxRightEdge, labelEnd);
                }

                rows.Add(new GanttRow(
                    false,
                    isMilestone,
                    task.Name,
                    hasSections && section.Name is { Length: > 0 } ? 12 : 0,
                    currentY,
                    barRect,
                    state,
                    task.Tags,
                    insideBar));

                currentY += rowHeight;
            }
        }

        var extraRight = Math.Max(0, Math.Ceiling(maxRightEdge - plotRight));
        var width = plotRight + Math.Max(paddingX, extraRight + paddingX);
        var height = currentY + paddingBottom;

        return new GanttLayout(
            width,
            height,
            paddingX,
            titleHeight,
            headerHeight,
            axisHeight,
            rowHeight,
            barHeight,
            plotLeft,
            plotWidth,
            plotRight,
            labelWidth,
            legendY,
            key.TitleFontSize,
            key.SectionFontSize,
            key.TaskFontSize,
            key.AxisFontSize,
            legendItems,
            ticks,
            rows);
    }

    private readonly record struct CacheKey(
        GanttDiagram Diagram,
        string FontFamily,
        double RowHeight,
        double BarHeight,
        double PlotMinWidth,
        double AxisHeight,
        double MinLabelWidth,
        double MaxLabelWidth,
        double TitleFontSize,
        double SectionFontSize,
        double TaskFontSize,
        double AxisFontSize);

    private readonly record struct LegendEntry(string Label, GanttStateKind State, double TextWidth);

    private readonly record struct GanttTick(double X, string Label);

    private readonly record struct GanttRow(
        bool IsSectionHeader,
        bool IsMilestone,
        string Label,
        double Indent,
        double Y,
        Rect BarRect,
        GanttStateKind State,
        GanttTaskTags Tags,
        bool InsideBarLabel);

    private sealed record GanttLayout(
        double Width,
        double Height,
        double PaddingX,
        double TitleHeight,
        double HeaderHeight,
        double AxisHeight,
        double RowHeight,
        double BarHeight,
        double PlotLeft,
        double PlotWidth,
        double PlotRight,
        double LabelWidth,
        double LegendY,
        double TitleFontSize,
        double SectionFontSize,
        double TaskFontSize,
        double AxisFontSize,
        IReadOnlyList<LegendEntry> LegendItems,
        IReadOnlyList<GanttTick> Ticks,
        IReadOnlyList<GanttRow> Rows);
}
