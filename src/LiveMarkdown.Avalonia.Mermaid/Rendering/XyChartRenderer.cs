using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid XY charts (bar, line, and box-and-whisker series).
/// </summary>
public class XyChartRenderer : MermaidRenderer
{
    private const double MinPlotWidth = 360;
    private const double MinPlotHeight = 220;

    private CacheKey _cacheKey;
    private XyChartLayout? _cachedLayout;

    /// <summary>
    /// Defines the <see cref="ChartWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ChartWidthProperty =
        AvaloniaProperty.Register<XyChartRenderer, double>(nameof(ChartWidth), 560);

    /// <summary>
    /// Baseline target width for XY charts before axis and legend adjustments.
    /// </summary>
    public double ChartWidth
    {
        get => GetValue(ChartWidthProperty);
        set => SetValue(ChartWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ChartHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ChartHeightProperty =
        AvaloniaProperty.Register<XyChartRenderer, double>(nameof(ChartHeight), 340);

    /// <summary>
    /// Baseline target height for XY charts before axis and title adjustments.
    /// </summary>
    public double ChartHeight
    {
        get => GetValue(ChartHeightProperty);
        set => SetValue(ChartHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TitleFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleFontSizeProperty =
        AvaloniaProperty.Register<XyChartRenderer, double>(nameof(TitleFontSize), 16);

    /// <summary>
    /// Font size of the optional chart title.
    /// </summary>
    public double TitleFontSize
    {
        get => GetValue(TitleFontSizeProperty);
        set => SetValue(TitleFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="AxisTitleFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> AxisTitleFontSizeProperty =
        AvaloniaProperty.Register<XyChartRenderer, double>(nameof(AxisTitleFontSize), 12);

    /// <summary>
    /// Font size of X and Y axis titles.
    /// </summary>
    public double AxisTitleFontSize
    {
        get => GetValue(AxisTitleFontSizeProperty);
        set => SetValue(AxisTitleFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LabelFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LabelFontSizeProperty =
        AvaloniaProperty.Register<XyChartRenderer, double>(nameof(LabelFontSize), 11);

    /// <summary>
    /// Font size of tick and legend labels.
    /// </summary>
    public double LabelFontSize
    {
        get => GetValue(LabelFontSizeProperty);
        set => SetValue(LabelFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="SeriesPalette"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidColorPalette?> SeriesPaletteProperty =
        AvaloniaProperty.Register<XyChartRenderer, MermaidColorPalette?>(nameof(SeriesPalette));

    /// <summary>
    /// Optional color palette override applied to bar, line, and box series.
    /// </summary>
    public MermaidColorPalette? SeriesPalette
    {
        get => GetValue(SeriesPaletteProperty);
        set => SetValue(SeriesPaletteProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BarCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BarCornerRadiusProperty =
        AvaloniaProperty.Register<XyChartRenderer, double>(nameof(BarCornerRadius), 3);

    /// <summary>
    /// Corner radius applied to bar chart rectangles.
    /// </summary>
    public double BarCornerRadius
    {
        get => GetValue(BarCornerRadiusProperty);
        set => SetValue(BarCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LineStrokeThickness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LineStrokeThicknessProperty =
        AvaloniaProperty.Register<XyChartRenderer, double>(nameof(LineStrokeThickness), 2.2);

    /// <summary>
    /// Stroke thickness of line series polylines.
    /// </summary>
    public double LineStrokeThickness
    {
        get => GetValue(LineStrokeThicknessProperty);
        set => SetValue(LineStrokeThicknessProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="PointRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> PointRadiusProperty =
        AvaloniaProperty.Register<XyChartRenderer, double>(nameof(PointRadius), 4);

    /// <summary>
    /// Radius of vertex markers along line series.
    /// </summary>
    public double PointRadius
    {
        get => GetValue(PointRadiusProperty);
        set => SetValue(PointRadiusProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified XY chart.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, XyChart chart)
    {
        var layout = GetOrBuildLayout(presenter, chart);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified XY chart to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, XyChart chart)
    {
        var layout = GetOrBuildLayout(presenter, chart);
        var borderColor = MermaidPaintCache.GetBrushColor(presenter.NodeStroke, Colors.Gray);
        var axisPen = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x99), 1.1);
        var gridPen = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x32), 1, MermaidDashKind.ShortDashed);
        var muted = presenter.SecondaryForeground;
        var palette = ResolvePalette(presenter, SeriesPaletteProperty, SeriesPalette);
        var barCorner = Math.Max(0, BarCornerRadius);
        var lineWidth = Math.Max(0.5, LineStrokeThickness);
        var dotRadius = Math.Max(0, PointRadius);

        if (chart.Title is { Length: > 0 })
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                chart.Title,
                new Rect(20, 10, layout.Width - 40, layout.TitleHeight),
                layout.TitleFontSize,
                presenter.Foreground,
                FontWeight.Bold);
        }

        if (layout.LegendItems.Count > 0)
        {
            var lx = (layout.Width - layout.LegendTotalWidth) / 2;
            foreach (var item in layout.LegendItems)
            {
                var color = MermaidPaintCache.GetPaletteColor(palette, item.SeriesIndex);
                dc.DrawRectangle(MermaidPaintCache.GetBrush(color), null, new Rect(lx, layout.LegendY - 5, 10, 10), 2, 2);
                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    item.Label,
                    lx + 15,
                    layout.LegendY,
                    layout.LabelFontSize,
                    presenter.Foreground,
                    TextAlignment.Left,
                    centerVertically: true);
                lx += 15 + item.TextWidth + 16;
            }
        }

        // Plot panel background
        dc.DrawRectangle(presenter.GroupFill, null, layout.PlotRect, 4, 4);

        // Numeric gridlines and tick labels
        foreach (var tick in layout.NumericTicks)
        {
            if (layout.Horizontal)
            {
                dc.DrawLine(gridPen, new Point(tick.Position, layout.PlotRect.Top), new Point(tick.Position, layout.PlotRect.Bottom));
                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    tick.Label,
                    tick.Position,
                    layout.PlotRect.Bottom + 8,
                    layout.LabelFontSize,
                    muted,
                    TextAlignment.Center,
                    centerVertically: true);
            }
            else
            {
                dc.DrawLine(gridPen, new Point(layout.PlotRect.Left, tick.Position), new Point(layout.PlotRect.Right, tick.Position));
                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    tick.Label,
                    layout.PlotRect.Left - 8,
                    tick.Position,
                    layout.LabelFontSize,
                    muted,
                    TextAlignment.Right,
                    centerVertically: true);
            }
        }

        // Category tick labels
        foreach (var cat in layout.CategoryTicks)
        {
            if (layout.Horizontal)
            {
                MermaidTextRenderer.DrawTextInRect(
                    dc,
                    presenter,
                    cat.Label,
                    new Rect(14, cat.Position - 12, layout.PlotRect.Left - 22, 24),
                    layout.LabelFontSize,
                    muted,
                    alignment: TextAlignment.Right);
            }
            else
            {
                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    cat.Label,
                    cat.Position,
                    layout.PlotRect.Bottom + 10,
                    layout.LabelFontSize,
                    muted,
                    TextAlignment.Center,
                    centerVertically: true);
            }
        }

        // Axis lines
        dc.DrawLine(axisPen, layout.PlotRect.TopLeft, layout.PlotRect.BottomLeft);
        dc.DrawLine(axisPen, layout.PlotRect.BottomLeft, layout.PlotRect.BottomRight);

        // Bars
        foreach (var bar in layout.Bars)
        {
            var color = MermaidPaintCache.GetPaletteColor(palette, bar.SeriesIndex);
            var fill = MermaidPaintCache.GetBrush(color, 0xD8);
            var stroke = MermaidPaintCache.GetPen(color, 1);
            dc.DrawRectangle(fill, stroke, bar.Rect, barCorner, barCorner);
        }

        // Box-and-whisker items
        var surfaceColor = MermaidPaintCache.GetBrushColor(MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter), Colors.White);
        foreach (var box in layout.Boxes)
        {
            var color = MermaidPaintCache.GetPaletteColor(palette, box.SeriesIndex);
            var whiskerPen = MermaidPaintCache.GetPen(color, 1.5);
            var medianPen = MermaidPaintCache.GetPen(surfaceColor, 2);
            dc.DrawLine(whiskerPen, box.WhiskerMinStart, box.WhiskerMinEnd);
            dc.DrawLine(whiskerPen, box.WhiskerMaxStart, box.WhiskerMaxEnd);
            dc.DrawLine(whiskerPen, box.MinCapStart, box.MinCapEnd);
            dc.DrawLine(whiskerPen, box.MaxCapStart, box.MaxCapEnd);
            dc.DrawRectangle(MermaidPaintCache.GetBrush(color, 0xCC), whiskerPen, box.BoxRect, 2, 2);
            dc.DrawLine(medianPen, box.MedianStart, box.MedianEnd);
        }

        // Line series
        var dotOutline = MermaidPaintCache.GetPen(surfaceColor, 1.5);
        foreach (var line in layout.Lines)
        {
            var color = MermaidPaintCache.GetPaletteColor(palette, line.SeriesIndex);
            var linePen = MermaidPaintCache.GetPen(color, lineWidth, MermaidDashKind.Solid, PenLineCap.Round, PenLineJoin.Round);
            dc.DrawGeometry(null, linePen, line.Geometry);
            if (dotRadius > 0)
            {
                var dotFill = MermaidPaintCache.GetBrush(color);
                foreach (var pt in line.Points)
                {
                    dc.DrawEllipse(dotFill, dotOutline, pt, dotRadius, dotRadius);
                }
            }
        }

        // Axis titles
        var primaryAxisTitle = layout.Horizontal ? chart.YAxisTitle : chart.XAxisTitle;
        var secondaryAxisTitle = layout.Horizontal ? chart.XAxisTitle : chart.YAxisTitle;

        if (primaryAxisTitle is { Length: > 0 })
        {
            MermaidTextRenderer.DrawText(
                dc,
                presenter,
                primaryAxisTitle,
                layout.PlotRect.Center.X,
                layout.Height - 16,
                layout.AxisTitleFontSize,
                presenter.Foreground,
                TextAlignment.Center,
                centerVertically: true,
                fontWeight: FontWeight.SemiBold);
        }

        if (secondaryAxisTitle is { Length: > 0 })
        {
            var cx = 18.0;
            var cy = layout.PlotRect.Center.Y;
            using (dc.PushTransform(Matrix.CreateTranslation(-cx, -cy) * Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(cx, cy)))
            {
                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    secondaryAxisTitle,
                    cx,
                    cy,
                    layout.AxisTitleFontSize,
                    presenter.Foreground,
                    TextAlignment.Center,
                    centerVertically: true,
                    fontWeight: FontWeight.SemiBold);
            }
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(ChartWidth) or nameof(ChartHeight) or nameof(TitleFontSize) or
            nameof(AxisTitleFontSize) or nameof(LabelFontSize);
    }

    private XyChartLayout GetOrBuildLayout(MermaidPresenter presenter, XyChart chart)
    {
        var key = new CacheKey(
            chart,
            presenter.FontFamily.Name,
            ChartWidth,
            ChartHeight,
            ResolveFontSize(presenter, TitleFontSizeProperty, TitleFontSize),
            ResolveFontSize(presenter, AxisTitleFontSizeProperty, AxisTitleFontSize),
            ResolveFontSize(presenter, LabelFontSizeProperty, LabelFontSize));

        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        _cachedLayout = BuildLayout(presenter, chart, key);
        return _cachedLayout;
    }

    private static XyChartLayout BuildLayout(MermaidPresenter presenter, XyChart chart, CacheKey key)
    {
        var categories = ResolveCategories(chart);
        var categoryCount = Math.Max(1, categories.Count);

        var valMin = double.PositiveInfinity;
        var valMax = double.NegativeInfinity;
        var hasBox = false;
        var barSeriesCount = 0;

        foreach (var s in chart.Series)
        {
            if (s.Type == XySeriesType.Bar)
            {
                barSeriesCount++;
            }
            else if (s.Type == XySeriesType.Box)
            {
                hasBox = true;
            }

            foreach (var v in s.Values)
            {
                if (!double.IsFinite(v))
                {
                    continue;
                }

                valMin = Math.Min(valMin, v);
                valMax = Math.Max(valMax, v);
            }
        }

        double? explicitMin = chart.YMin is { } ym && double.IsFinite(ym) ? ym : null;
        double? explicitMax = chart.YMax is { } yx && double.IsFinite(yx) ? yx : null;
        var hasExplicitMin = explicitMin.HasValue;
        var hasExplicitMax = explicitMax.HasValue;

        if (!double.IsFinite(valMin) || !double.IsFinite(valMax))
        {
            valMin = 0;
            valMax = 100;
        }

        if (explicitMin is { } minOverride)
        {
            valMin = minOverride;
        }
        else if (!hasBox && valMin > 0)
        {
            valMin = 0;
        }

        if (explicitMax is { } maxOverride)
        {
            valMax = maxOverride;
        }

        if (valMax <= valMin || !double.IsFinite(valMax - valMin))
        {
            var maxAbs = Math.Max(Math.Abs(valMin), Math.Abs(valMax));
            var expand = double.IsFinite(maxAbs) ? Math.Max(1.0, maxAbs * 0.05) : 1.0;
            if (hasExplicitMin && !hasExplicitMax)
            {
                valMax = double.IsFinite(valMin + expand) ? valMin + expand : valMin * 1.05;
            }
            else if (!hasExplicitMin && hasExplicitMax)
            {
                valMin = double.IsFinite(valMax - expand) ? valMax - expand : valMax * 0.95;
            }
            else
            {
                var center = double.IsFinite(valMin) ? valMin : 0;
                var low = center - expand;
                var high = center + expand;
                if (double.IsFinite(low) && double.IsFinite(high) && high > low)
                {
                    valMin = low;
                    valMax = high;
                }
                else
                {
                    valMin = -1;
                    valMax = 1;
                }
            }
        }

        var (axisMin, axisMax, tickValues, tickStep) = ComputeTicks(valMin, valMax, 5, hasExplicitMin, hasExplicitMax);
        var formattedTicks = FormatNumericTicks(tickValues, tickStep);

        // Legend (show when named series exist or >=2 non-box series)
        var legendItems = new List<LegendEntry>();
        var boxCount = 0;
        for (var i = 0; i < chart.Series.Count; i++)
        {
            var s = chart.Series[i];
            if (s.Type == XySeriesType.Box)
            {
                boxCount++;
                continue;
            }

            if (s.Name is { Length: > 0 } || chart.Series.Count - boxCount >= 2)
            {
                var label = s.Name is { Length: > 0 } ? s.Name : $"Series {i + 1}";
                var w = MermaidTextRenderer.MeasureText(presenter, label, key.LabelFontSize).Width;
                legendItems.Add(new LegendEntry(label, i, w));
            }
        }

        if (boxCount > 0 && chart.Series.Count == boxCount)
        {
            // All series are Box summaries
            legendItems.Clear();
        }

        var legendTotalWidth = 0.0;
        for (var i = 0; i < legendItems.Count; i++)
        {
            legendTotalWidth += 15 + legendItems[i].TextWidth + (i < legendItems.Count - 1 ? 16 : 0);
        }

        var hasTitle = chart.Title is { Length: > 0 };
        var titleHeight = hasTitle ? key.TitleFontSize * 1.35 + 4 : 0;
        var hasLegend = legendItems.Count > 0;
        var topGutter = (hasTitle ? 12 + titleHeight + 6 : 18) + (hasLegend ? 22 : 0);
        var legendY = (hasTitle ? 12 + titleHeight + 12 : 18);

        var secondaryTitle = chart.Horizontal ? chart.XAxisTitle : chart.YAxisTitle;
        var primaryTitle = chart.Horizontal ? chart.YAxisTitle : chart.XAxisTitle;
        var titleLeftOffset = secondaryTitle is { Length: > 0 } ? key.AxisTitleFontSize + 20 : 14;

        var leftTextLabels = chart.Horizontal ? (IEnumerable<string>)categories : formattedTicks;
        var maxLeftLabelW = 36.0;
        foreach (var label in leftTextLabels)
        {
            maxLeftLabelW = Math.Max(maxLeftLabelW, MermaidTextRenderer.MeasureText(presenter, label, key.LabelFontSize).Width);
        }

        var leftGutter = titleLeftOffset + Math.Min(160, Math.Ceiling(maxLeftLabelW)) + 14;
        var bottomGutter = 32 + (primaryTitle is { Length: > 0 } ? key.AxisTitleFontSize + 14 : 0);
        var rightGutter = Math.Max(26, chart.Horizontal ? MermaidTextRenderer.MeasureText(presenter, formattedTicks[^1], key.LabelFontSize).Width / 2 + 12 : 26);

        var catMinWidth = 0.0;
        foreach (var c in categories)
        {
            catMinWidth = Math.Max(catMinWidth, MermaidTextRenderer.MeasureText(presenter, c, key.LabelFontSize).Width + 16);
        }

        var desiredPlotW = Math.Max(MinPlotWidth, Math.Max(key.ChartWidth - leftGutter - rightGutter, chart.Horizontal ? 0 : categoryCount * Math.Max(52, catMinWidth)));
        var desiredPlotH = Math.Max(MinPlotHeight, Math.Max(key.ChartHeight - topGutter - bottomGutter, chart.Horizontal ? categoryCount * 36 : 0));

        var totalW = Math.Max(desiredPlotW + leftGutter + rightGutter, legendTotalWidth + 48);
        var plotWidth = totalW - leftGutter - rightGutter;
        var plotHeight = desiredPlotH;
        var totalH = topGutter + plotHeight + bottomGutter;
        var plotRect = new Rect(leftGutter, topGutter, plotWidth, plotHeight);

        var numericTicks = new List<TickEntry>(tickValues.Length);
        for (var i = 0; i < tickValues.Length; i++)
        {
            var t = (tickValues[i] - axisMin) / (axisMax - axisMin);
            var pos = chart.Horizontal
                ? plotRect.Left + t * plotRect.Width
                : plotRect.Bottom - t * plotRect.Height;
            numericTicks.Add(new TickEntry(pos, formattedTicks[i]));
        }

        var catTicks = new List<TickEntry>(categoryCount);
        var bandSpan = (chart.Horizontal ? plotRect.Height : plotRect.Width) / categoryCount;
        for (var i = 0; i < categoryCount; i++)
        {
            var center = (chart.Horizontal ? plotRect.Top : plotRect.Left) + (i + 0.5) * bandSpan;
            var label = i < categories.Count ? categories[i] : string.Empty;
            catTicks.Add(new TickEntry(center, label));
        }

        var baselineVal = axisMin <= 0 && axisMax >= 0 ? 0.0 : axisMin;
        var baselineT = (baselineVal - axisMin) / (axisMax - axisMin);

        var bars = new List<BarEntry>();
        var lines = new List<LineEntry>();
        var boxes = new List<BoxEntry>();

        var barIdx = 0;
        var boxIdx = 0;
        var groupWidth = Math.Min(48, bandSpan * 0.7);
        var singleBarWidth = barSeriesCount > 0 ? Math.Max(6, (groupWidth - Math.Max(0, barSeriesCount - 1) * 4) / barSeriesCount) : groupWidth;

        for (var sIdx = 0; sIdx < chart.Series.Count; sIdx++)
        {
            var series = chart.Series[sIdx];

            switch (series.Type)
            {
                case XySeriesType.Bar:
                {
                    var totalBarsW = barSeriesCount * singleBarWidth + Math.Max(0, barSeriesCount - 1) * 4;
                    var offsetInBand = -totalBarsW / 2 + barIdx * (singleBarWidth + 4);
                    for (var cIdx = 0; cIdx < Math.Min(series.Values.Count, categoryCount); cIdx++)
                    {
                        var val = series.Values[cIdx];
                        if (!double.IsFinite(val))
                        {
                            continue;
                        }

                        var t = Math.Clamp((val - axisMin) / (axisMax - axisMin), 0, 1);
                        if (chart.Horizontal)
                        {
                            var x0 = plotRect.Left + baselineT * plotRect.Width;
                            var x1 = plotRect.Left + t * plotRect.Width;
                            var y0 = catTicks[cIdx].Position + offsetInBand;
                            bars.Add(new BarEntry(new Rect(Math.Min(x0, x1), y0, Math.Max(2, Math.Abs(x1 - x0)), singleBarWidth), sIdx));
                        }
                        else
                        {
                            var y0 = plotRect.Bottom - baselineT * plotRect.Height;
                            var y1 = plotRect.Bottom - t * plotRect.Height;
                            var x0 = catTicks[cIdx].Position + offsetInBand;
                            bars.Add(new BarEntry(new Rect(x0, Math.Min(y0, y1), singleBarWidth, Math.Max(2, Math.Abs(y0 - y1))), sIdx));
                        }
                    }

                    barIdx++;
                    break;
                }
                case XySeriesType.Line:
                {
                    var pts = new List<Point>(series.Values.Count);
                    for (var cIdx = 0; cIdx < Math.Min(series.Values.Count, categoryCount); cIdx++)
                    {
                        var val = series.Values[cIdx];
                        if (!double.IsFinite(val))
                        {
                            continue;
                        }

                        var t = Math.Clamp((val - axisMin) / (axisMax - axisMin), 0, 1);
                        pts.Add(chart.Horizontal
                            ? new Point(plotRect.Left + t * plotRect.Width, catTicks[cIdx].Position)
                            : new Point(catTicks[cIdx].Position, plotRect.Bottom - t * plotRect.Height));
                    }

                    if (pts.Count > 0)
                    {
                        var geo = new StreamGeometry();
                        using (var ctx = geo.Open())
                        {
                            ctx.BeginFigure(pts[0], isFilled: false);
                            for (var p = 1; p < pts.Count; p++)
                            {
                                ctx.LineTo(pts[p]);
                            }
                        }

                        lines.Add(new LineEntry(sIdx, pts, geo));
                    }

                    break;
                }
                case XySeriesType.Box:
                {
                    if (series.Values.Count >= 5 && boxIdx < categoryCount)
                    {
                        var min = series.Values[0];
                        var q1 = series.Values[1];
                        var med = series.Values[2];
                        var q3 = series.Values[3];
                        var max = series.Values[4];

                        var center = catTicks[boxIdx].Position;
                        var halfW = Math.Min(18, bandSpan * 0.25);

                        if (chart.Horizontal)
                        {
                            var pMin = MapX(plotRect, axisMin, axisMax, min);
                            var pQ1 = MapX(plotRect, axisMin, axisMax, q1);
                            var pMed = MapX(plotRect, axisMin, axisMax, med);
                            var pQ3 = MapX(plotRect, axisMin, axisMax, q3);
                            var pMax = MapX(plotRect, axisMin, axisMax, max);
                            var boxRect = new Rect(Math.Min(pQ1, pQ3), center - halfW, Math.Max(2, Math.Abs(pQ3 - pQ1)), halfW * 2);
                            boxes.Add(new BoxEntry(
                                sIdx,
                                boxRect,
                                new Point(pMin, center), new Point(boxRect.Left, center),
                                new Point(boxRect.Right, center), new Point(pMax, center),
                                new Point(pMin, center - halfW * 0.6), new Point(pMin, center + halfW * 0.6),
                                new Point(pMax, center - halfW * 0.6), new Point(pMax, center + halfW * 0.6),
                                new Point(pMed, boxRect.Top), new Point(pMed, boxRect.Bottom)));
                        }
                        else
                        {
                            var pMin = MapY(plotRect, axisMin, axisMax, min);
                            var pQ1 = MapY(plotRect, axisMin, axisMax, q1);
                            var pMed = MapY(plotRect, axisMin, axisMax, med);
                            var pQ3 = MapY(plotRect, axisMin, axisMax, q3);
                            var pMax = MapY(plotRect, axisMin, axisMax, max);
                            var boxRect = new Rect(center - halfW, Math.Min(pQ1, pQ3), halfW * 2, Math.Max(2, Math.Abs(pQ1 - pQ3)));
                            boxes.Add(new BoxEntry(
                                sIdx,
                                boxRect,
                                new Point(center, pMin), new Point(center, boxRect.Bottom),
                                new Point(center, boxRect.Top), new Point(center, pMax),
                                new Point(center - halfW * 0.6, pMin), new Point(center + halfW * 0.6, pMin),
                                new Point(center - halfW * 0.6, pMax), new Point(center + halfW * 0.6, pMax),
                                new Point(boxRect.Left, pMed), new Point(boxRect.Right, pMed)));
                        }
                    }

                    boxIdx++;
                    break;
                }
            }
        }

        return new XyChartLayout(
            totalW,
            totalH,
            titleHeight,
            legendY,
            legendTotalWidth,
            key.TitleFontSize,
            key.AxisTitleFontSize,
            key.LabelFontSize,
            chart.Horizontal,
            plotRect,
            legendItems,
            numericTicks,
            catTicks,
            bars,
            lines,
            boxes);
    }

    private static double MapX(Rect plot, double min, double max, double v) =>
        plot.Left + Math.Clamp((v - min) / (max - min), 0, 1) * plot.Width;

    private static double MapY(Rect plot, double min, double max, double v) =>
        plot.Bottom - Math.Clamp((v - min) / (max - min), 0, 1) * plot.Height;

    private static IReadOnlyList<string> ResolveCategories(XyChart chart)
    {
        if (chart.XCategories is { Count: > 0 })
        {
            return chart.XCategories;
        }

        var count = 0;
        var boxCount = 0;
        foreach (var s in chart.Series)
        {
            if (s.Type == XySeriesType.Box)
            {
                boxCount++;
            }
            else
            {
                count = Math.Max(count, s.Values.Count);
            }
        }

        count = Math.Max(count, boxCount);
        var min = chart.XMin ?? 1;
        var max = chart.XMax ?? Math.Max(min, count);
        var step = count > 1 ? (max - min) / (count - 1) : 1;
        var absStep = Math.Abs(step) > 0 ? Math.Abs(step) : 1;
        var rawValues = new double[count];
        for (var i = 0; i < count; i++)
        {
            rawValues[i] = min + i * step;
        }

        return FormatNumericTicks(rawValues, absStep);
    }

    private static (double Min, double Max, double[] Ticks, double Step) ComputeTicks(
        double min,
        double max,
        int targetIntervals,
        bool keepMin,
        bool keepMax)
    {
        var intervals = Math.Clamp(targetIntervals, 2, 10);
        if (keepMin && keepMax)
        {
            for (var segs = intervals; segs >= 1; segs--)
            {
                var step = (max - min) / segs;
                if (!CanAdvance(min, max, step))
                {
                    continue;
                }

                var exactTicks = new double[segs + 1];
                for (var i = 0; i <= segs; i++)
                {
                    var v = i == 0 ? min : i == segs ? max : min + i * step;
                    exactTicks[i] = Math.Abs(v) < step * 1e-9 ? 0 : v;
                }

                return (min, max, exactTicks, step);
            }

            return (min, max, [min, max], Math.Max(double.Epsilon, max - min));
        }

        var span = max - min;
        var niceRange = NiceNumber(span, round: false);
        var niceStep = NiceNumber(niceRange / intervals, round: true);
        var axisMin = keepMin ? min : Math.Floor(min / niceStep) * niceStep;
        var axisMax = keepMax ? max : Math.Ceiling(max / niceStep) * niceStep;
        var rawCount = (axisMax - axisMin) / niceStep;

        if (!CanAdvance(axisMin, axisMax, niceStep) ||
            !double.IsFinite(rawCount) ||
            rawCount < 1 ||
            rawCount > 12)
        {
            for (var segs = intervals; segs >= 1; segs--)
            {
                var linearStep = (max - min) / segs;
                if (!CanAdvance(min, max, linearStep))
                {
                    continue;
                }

                var linearTicks = new double[segs + 1];
                for (var i = 0; i <= segs; i++)
                {
                    var v = i == 0 ? min : i == segs ? max : min + i * linearStep;
                    linearTicks[i] = Math.Abs(v) < linearStep * 1e-9 ? 0 : v;
                }

                return (min, max, linearTicks, linearStep);
            }

            return (min, max, [min, max], Math.Max(double.Epsilon, max - min));
        }

        var count = (int)Math.Round(rawCount);
        var ticks = new double[count + 1];
        for (var i = 0; i <= count; i++)
        {
            var v = i == 0 && keepMin
                ? min
                : i == count && keepMax
                    ? max
                    : axisMin + i * niceStep;
            ticks[i] = Math.Abs(v) < niceStep * 1e-9 ? 0 : v;
        }

        return (axisMin, axisMax, ticks, niceStep);
    }

    private static bool CanAdvance(double min, double max, double step)
    {
        return double.IsFinite(min) &&
               double.IsFinite(max) &&
               double.IsFinite(step) &&
               step > 0 &&
               min + step > min &&
               max - step < max;
    }

    private static double NiceNumber(double range, bool round)
    {
        if (!double.IsFinite(range) || range <= 0)
        {
            return 1;
        }

        var exp = Math.Floor(Math.Log10(range));
        var scale = Math.Pow(10, exp);
        if (!double.IsFinite(scale) || scale <= 0)
        {
            return 1;
        }

        var frac = range / scale;
        double niceFrac;
        if (round)
        {
            niceFrac = frac < 1.5 ? 1 : frac < 3 ? 2 : frac < 7 ? 5 : 10;
        }
        else
        {
            niceFrac = frac <= 1 ? 1 : frac <= 2 ? 2 : frac <= 5 ? 5 : 10;
        }

        return niceFrac * scale;
    }

    private static string[] FormatNumericTicks(double[] ticks, double step)
    {
        var labels = new string[ticks.Length];
        if (ticks.Length == 0)
        {
            return labels;
        }

        var maxAbs = 0.0;
        foreach (var v in ticks)
        {
            if (double.IsFinite(v))
            {
                maxAbs = Math.Max(maxAbs, Math.Abs(v));
            }
        }

        var absStep = double.IsFinite(step) && step > 0 ? Math.Abs(step) : Math.Max(maxAbs, 1.0);
        var sigRatio = maxAbs > 0 ? Math.Max(1.0, maxAbs / absStep) : 1.0;
        var neededSigDigits = Math.Clamp((int)Math.Ceiling(Math.Log10(sigRatio)) + 1, 3, 16);

        var useScientific = maxAbs >= 1e15 || (maxAbs > 0 && maxAbs < 1e-4 && absStep < 1e-4);
        var useMillions = !useScientific && maxAbs >= 1_000_000 && maxAbs < 1e12 && absStep >= 10_000 && neededSigDigits <= 5;
        var useThousands = !useScientific && !useMillions && maxAbs >= 10_000 && maxAbs < 1e9 && absStep >= 100 && neededSigDigits <= 5;

        string? decimalFormat = null;
        string? sciFormat = null;
        if (useScientific)
        {
            var sigFrac = Math.Clamp(neededSigDigits - 1, 2, 15);
            sciFormat = "0." + new string('#', sigFrac) + "e+0";
        }
        else if (!useMillions && !useThousands)
        {
            var decimals = absStep < 1
                ? Math.Clamp((int)Math.Ceiling(-Math.Log10(absStep)) + 1, 1, 12)
                : 2;
            decimalFormat = "0." + new string('#', decimals);
        }

        for (var i = 0; i < ticks.Length; i++)
        {
            var value = ticks[i];
            if (!double.IsFinite(value) || Math.Abs(value) < absStep * 1e-9 || Math.Abs(value) <= 0)
            {
                labels[i] = "0";
                continue;
            }

            if (sciFormat is not null)
            {
                labels[i] = value.ToString(sciFormat, CultureInfo.InvariantCulture);
            }
            else if (useMillions)
            {
                labels[i] = (value / 1_000_000).ToString("0.##", CultureInfo.InvariantCulture) + "M";
            }
            else if (useThousands)
            {
                labels[i] = (value / 1_000).ToString("0.##", CultureInfo.InvariantCulture) + "K";
            }
            else
            {
                labels[i] = value.ToString(decimalFormat!, CultureInfo.InvariantCulture);
            }
        }

        // Enforce the core axis invariant: distinct numeric ticks must stay visibly distinct.
        if (HasDistinctValueCollision(ticks, labels))
        {
            for (var i = 0; i < ticks.Length; i++)
            {
                var value = ticks[i];
                labels[i] = !double.IsFinite(value) || Math.Abs(value) <= 0
                    ? "0"
                    : value.ToString("G17", CultureInfo.InvariantCulture);
            }
        }

        return labels;
    }

    private static bool HasDistinctValueCollision(double[] ticks, string[] labels)
    {
        for (var i = 0; i < ticks.Length; i++)
        {
            for (var j = i + 1; j < ticks.Length; j++)
            {
                if (Math.Abs(ticks[i] - ticks[j]) > 0 &&
                    string.Equals(labels[i], labels[j], StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private readonly record struct CacheKey(
        XyChart Chart,
        string FontFamily,
        double ChartWidth,
        double ChartHeight,
        double TitleFontSize,
        double AxisTitleFontSize,
        double LabelFontSize);

    private readonly record struct LegendEntry(string Label, int SeriesIndex, double TextWidth);
    private readonly record struct TickEntry(double Position, string Label);
    private readonly record struct BarEntry(Rect Rect, int SeriesIndex);
    private readonly record struct LineEntry(int SeriesIndex, IReadOnlyList<Point> Points, StreamGeometry Geometry);
    private readonly record struct BoxEntry(
        int SeriesIndex,
        Rect BoxRect,
        Point WhiskerMinStart,
        Point WhiskerMinEnd,
        Point WhiskerMaxStart,
        Point WhiskerMaxEnd,
        Point MinCapStart,
        Point MinCapEnd,
        Point MaxCapStart,
        Point MaxCapEnd,
        Point MedianStart,
        Point MedianEnd);

    private sealed record XyChartLayout(
        double Width,
        double Height,
        double TitleHeight,
        double LegendY,
        double LegendTotalWidth,
        double TitleFontSize,
        double AxisTitleFontSize,
        double LabelFontSize,
        bool Horizontal,
        Rect PlotRect,
        IReadOnlyList<LegendEntry> LegendItems,
        IReadOnlyList<TickEntry> NumericTicks,
        IReadOnlyList<TickEntry> CategoryTicks,
        IReadOnlyList<BarEntry> Bars,
        IReadOnlyList<LineEntry> Lines,
        IReadOnlyList<BoxEntry> Boxes);
}
