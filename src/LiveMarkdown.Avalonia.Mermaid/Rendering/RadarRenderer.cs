using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid radar charts.
/// </summary>
/// <remarks>
/// Radar charts are laid out directly by Mermaider's SVG renderer, so this renderer owns the polar
/// chart metrics and exposes them as renderer-local style tokens.
/// </remarks>
public sealed class RadarRenderer : MermaidRenderer
{
    private static readonly IReadOnlyList<Color> DefaultCurvePalette = MermaidPaintCache.DefaultDataPalette;

    // Mermaider's SVG renderer returns a small empty canvas when no axes are defined.
    private const double EmptyFallbackWidth = 200;
    private const double EmptyFallbackHeight = 100;

    // Stable SVG-compatible visual constants. These tune drawing weight, not layout.
    private const byte GridAlpha = 0x80;
    private const byte CurveFillAlpha = 0x40;
    private const double GridStrokeThickness = 0.5;
    private const double CurveStrokeThickness = 2;
    private const double CurvePointRadius = 3;
    private const double LegendSwatchCornerRadius = 2;

    /// <summary>
    /// Defines the <see cref="Radius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RadiusProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(Radius), 160);

    /// <summary>
    /// Radius of the radar plotting area.
    /// </summary>
    public double Radius
    {
        get => GetValue(RadiusProperty);
        set => SetValue(RadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CenterX"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CenterXProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(CenterX), 220);

    /// <summary>
    /// X coordinate of the radar center.
    /// </summary>
    public double CenterX
    {
        get => GetValue(CenterXProperty);
        set => SetValue(CenterXProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LabelPadding"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LabelPaddingProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(LabelPadding), 20);

    /// <summary>
    /// Distance from the outer radius to axis labels.
    /// </summary>
    public double LabelPadding
    {
        get => GetValue(LabelPaddingProperty);
        set => SetValue(LabelPaddingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TitleHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleHeightProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(TitleHeight), 36);

    /// <summary>
    /// Vertical space reserved before the chart when a title is present.
    /// </summary>
    public double TitleHeight
    {
        get => GetValue(TitleHeightProperty);
        set => SetValue(TitleHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TitleY"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleYProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(TitleY), 28);

    /// <summary>
    /// Y coordinate of the title anchor inside the title area.
    /// </summary>
    public double TitleY
    {
        get => GetValue(TitleYProperty);
        set => SetValue(TitleYProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ChartTopPadding"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ChartTopPaddingProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(ChartTopPadding), 20);

    /// <summary>
    /// Top padding between the optional title area and the radar center minus radius.
    /// </summary>
    public double ChartTopPadding
    {
        get => GetValue(ChartTopPaddingProperty);
        set => SetValue(ChartTopPaddingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RightPadding"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RightPaddingProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(RightPadding), 60);

    /// <summary>
    /// Extra horizontal padding after axis labels before the optional legend.
    /// </summary>
    public double RightPadding
    {
        get => GetValue(RightPaddingProperty);
        set => SetValue(RightPaddingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BottomPadding"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BottomPaddingProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(BottomPadding), 30);

    /// <summary>
    /// Extra vertical padding below the radar axis labels.
    /// </summary>
    public double BottomPadding
    {
        get => GetValue(BottomPaddingProperty);
        set => SetValue(BottomPaddingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LegendWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LegendWidthProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(LegendWidth), 160);

    /// <summary>
    /// Width reserved for the legend when it is visible.
    /// </summary>
    public double LegendWidth
    {
        get => GetValue(LegendWidthProperty);
        set => SetValue(LegendWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LegendTopOffset"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LegendTopOffsetProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(LegendTopOffset), 30);

    /// <summary>
    /// Top offset for the first legend row after the optional title area.
    /// </summary>
    public double LegendTopOffset
    {
        get => GetValue(LegendTopOffsetProperty);
        set => SetValue(LegendTopOffsetProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LegendSwatchSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LegendSwatchSizeProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(LegendSwatchSize), 12);

    /// <summary>
    /// Size of legend color swatches.
    /// </summary>
    public double LegendSwatchSize
    {
        get => GetValue(LegendSwatchSizeProperty);
        set => SetValue(LegendSwatchSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LegendRowHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LegendRowHeightProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(LegendRowHeight), 20);

    /// <summary>
    /// Vertical distance between legend rows.
    /// </summary>
    public double LegendRowHeight
    {
        get => GetValue(LegendRowHeightProperty);
        set => SetValue(LegendRowHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LegendTextOffset"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LegendTextOffsetProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(LegendTextOffset), 18);

    /// <summary>
    /// Horizontal offset from a legend swatch to its text.
    /// </summary>
    public double LegendTextOffset
    {
        get => GetValue(LegendTextOffsetProperty);
        set => SetValue(LegendTextOffsetProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TitleFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleFontSizeProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(TitleFontSize), 18);

    /// <summary>
    /// Font size used for the optional chart title.
    /// </summary>
    public double TitleFontSize
    {
        get => GetValue(TitleFontSizeProperty);
        set => SetValue(TitleFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="AxisLabelFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> AxisLabelFontSizeProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(AxisLabelFontSize), 14);

    /// <summary>
    /// Font size used for axis labels.
    /// </summary>
    public double AxisLabelFontSize
    {
        get => GetValue(AxisLabelFontSizeProperty);
        set => SetValue(AxisLabelFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LegendFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LegendFontSizeProperty =
        AvaloniaProperty.Register<RadarRenderer, double>(nameof(LegendFontSize), 14);

    /// <summary>
    /// Font size used for legend labels.
    /// </summary>
    public double LegendFontSize
    {
        get => GetValue(LegendFontSizeProperty);
        set => SetValue(LegendFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CurvePalette"/> property.
    /// </summary>
    public static readonly StyledProperty<IReadOnlyList<Color>> CurvePaletteProperty =
        AvaloniaProperty.Register<RadarRenderer, IReadOnlyList<Color>>(nameof(CurvePalette), DefaultCurvePalette);

    /// <summary>
    /// Repeating palette used for radar curves and legend swatches.
    /// </summary>
    public IReadOnlyList<Color> CurvePalette
    {
        get => GetValue(CurvePaletteProperty);
        set => SetValue(CurvePaletteProperty, value);
    }

    private readonly record struct Style(
        double Radius,
        double CenterX,
        double LabelPadding,
        double TitleHeight,
        double TitleY,
        double ChartTopPadding,
        double RightPadding,
        double BottomPadding,
        double LegendWidth,
        double LegendTopOffset,
        double LegendSwatchSize,
        double LegendRowHeight,
        double LegendTextOffset,
        double TitleFontSize,
        double AxisLabelFontSize,
        double LegendFontSize,
        IReadOnlyList<Color> CurvePalette
    );

    private readonly record struct RadarLayoutMetrics(
        bool HasTitle,
        double CenterX,
        double CenterY,
        double LegendX,
        double LegendTop,
        double Width,
        double Height
    );

    private readonly record struct CacheKey(RadarChart Chart, FontFamily? FontFamily, Style Style);

    private sealed class PreparedRadar(CacheKey key, RadarLayoutMetrics metrics)
    {
        public CacheKey Key { get; } = key;
        public RadarLayoutMetrics Metrics { get; } = metrics;
        public StreamGeometry[]? GraticulePolygons { get; set; }
        public (StreamGeometry Geometry, Point[] Points)[]? Curves { get; set; }
    }

    private PreparedRadar? _preparedCache;

    /// <summary>
    /// Calculates the desired size for the chart using this renderer part's current styled values.
    /// </summary>
    public Size MeasureDiagram(RadarChart chart)
    {
        if (chart.Axes.Count == 0)
        {
            return new Size(EmptyFallbackWidth, EmptyFallbackHeight);
        }

        var prepared = GetOrPrepare(Owner, chart, CreateStyleSnapshot());
        return new Size(prepared.Metrics.Width, prepared.Metrics.Height);
    }

    /// <summary>
    /// Draws a radar chart using this renderer part's current styled values.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, RadarChart chart)
    {
        if (chart.Axes.Count == 0)
        {
            return;
        }

        var style = CreateStyleSnapshot();
        var prepared = GetOrPrepare(presenter, chart, style);
        var metrics = prepared.Metrics;
        EnsureGeometries(prepared);

        if (metrics.HasTitle)
        {
            MermaidTextRenderer.DrawText(
                dc,
                presenter,
                chart.Title!,
                metrics.CenterX,
                style.TitleY,
                style.TitleFontSize,
                presenter.Foreground,
                TextAlignment.Center,
                centerVertically: true,
                FontWeight.Bold);
        }

        DrawGraticule(dc, presenter, style, chart, metrics, prepared.GraticulePolygons);
        DrawAxisLines(dc, presenter, style, chart, metrics);

        if (prepared.Curves is not null)
        {
            for (var i = 0; i < prepared.Curves.Length; i++)
            {
                var color = MermaidPaintCache.GetPaletteColor(style.CurvePalette, i);
                var (geom, pts) = prepared.Curves[i];
                dc.DrawGeometry(
                    MermaidPaintCache.GetBrush(color, CurveFillAlpha),
                    MermaidPaintCache.GetPen(color, CurveStrokeThickness),
                    geom);
                var pointBrush = MermaidPaintCache.GetBrush(color);
                foreach (var pt in pts)
                {
                    dc.DrawEllipse(pointBrush, null, pt, CurvePointRadius, CurvePointRadius);
                }
            }
        }

        if (chart is { ShowLegend: true, Curves.Count: > 0 })
        {
            DrawLegend(dc, presenter, style, chart, metrics);
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(Radius) or nameof(CenterX) or nameof(LabelPadding) or nameof(TitleHeight) or
            nameof(ChartTopPadding) or nameof(RightPadding) or nameof(BottomPadding) or nameof(LegendWidth) or
            nameof(LegendTopOffset) or nameof(LegendRowHeight) or nameof(TitleY) or nameof(TitleFontSize) or nameof(AxisLabelFontSize) or
            nameof(LegendFontSize);
    }

    private PreparedRadar GetOrPrepare(MermaidPresenter? presenter, RadarChart chart, Style style)
    {
        var key = new CacheKey(chart, presenter?.FontFamily, style);
        if (_preparedCache is { } cached && cached.Key == key)
        {
            return cached;
        }

        var metrics = CreateLayoutMetrics(presenter, chart, style);
        var prepared = new PreparedRadar(key, metrics);
        _preparedCache = prepared;
        return prepared;
    }

    private static void EnsureGeometries(PreparedRadar prepared)
    {
        if (prepared.Curves is not null)
        {
            return;
        }

        var chart = prepared.Key.Chart;
        var style = prepared.Key.Style;
        var metrics = prepared.Metrics;
        var ticks = Math.Max(1, chart.Ticks);
        var axisCount = chart.Axes.Count;

        if (chart.Graticule != RadarGraticule.Circle && axisCount >= 3)
        {
            var polys = new StreamGeometry[ticks];
            for (var tick = 1; tick <= ticks; tick++)
            {
                var r = style.Radius * tick / ticks;
                polys[tick - 1] = CreatePolygonGeometry(CreateRadarPoints(metrics.CenterX, metrics.CenterY, axisCount, r));
            }

            prepared.GraticulePolygons = polys;
        }

        var range = chart.Max - chart.Min;
        if (range <= 0 || axisCount == 0)
        {
            prepared.Curves = [];
            return;
        }

        var curves = new (StreamGeometry, Point[])[chart.Curves.Count];
        for (var ci = 0; ci < chart.Curves.Count; ci++)
        {
            var curve = chart.Curves[ci];
            var pts = new Point[axisCount];
            for (var i = 0; i < axisCount; i++)
            {
                var value = i < curve.Values.Count ? curve.Values[i] : 0;
                var normalized = Math.Clamp((value - chart.Min) / range, 0, 1);
                var radius = style.Radius * normalized;
                var angle = AngleFor(i, axisCount);
                pts[i] = new Point(metrics.CenterX + radius * Math.Cos(angle), metrics.CenterY + radius * Math.Sin(angle));
            }

            curves[ci] = (CreatePolygonGeometry(pts), pts);
        }

        prepared.Curves = curves;
    }

    private static StreamGeometry CreatePolygonGeometry(Point[] points)
    {
        var geom = new StreamGeometry();
        if (points.Length < 3)
        {
            return geom;
        }

        using var ctx = geom.Open();
        ctx.BeginFigure(points[0], isFilled: true);
        for (var i = 1; i < points.Length; i++)
        {
            ctx.LineTo(points[i]);
        }

        ctx.EndFigure(isClosed: true);
        return geom;
    }

    private static RadarLayoutMetrics CreateLayoutMetrics(MermaidPresenter? presenter, RadarChart chart, Style style)
    {
        var hasTitle = chart.Title is { Length: > 0 };
        var titleBottom = style.TitleY + style.TitleFontSize / 2;
        var titleOffset = hasTitle ? Math.Max(style.TitleHeight, titleBottom + style.AxisLabelFontSize + 12) : 0;
        var centerY = titleOffset + style.ChartTopPadding + style.Radius;

        var leftOverflow = 0.0;
        var rightLabelReach = 0.0;
        var axisCount = chart.Axes.Count;
        for (var i = 0; i < axisCount; i++)
        {
            var angle = AngleFor(i, axisCount);
            var cos = Math.Cos(angle);
            var labelWidth = MermaidTextRenderer.MeasureText(presenter, chart.Axes[i].Label, style.AxisLabelFontSize).Width;
            var offsetX = (style.Radius + style.LabelPadding) * cos;
            if (Math.Abs(cos) < 0.1)
            {
                leftOverflow = Math.Max(leftOverflow, labelWidth / 2 - style.CenterX + 8);
                rightLabelReach = Math.Max(rightLabelReach, labelWidth / 2);
            }
            else if (cos < 0)
            {
                var leftEdge = style.CenterX + offsetX - labelWidth;
                if (leftEdge < 8)
                {
                    leftOverflow = Math.Max(leftOverflow, 8 - leftEdge);
                }
            }
            else
            {
                rightLabelReach = Math.Max(rightLabelReach, offsetX + labelWidth - style.Radius - style.LabelPadding);
            }
        }

        var centerX = style.CenterX + leftOverflow;
        var rightExtend = Math.Max(style.RightPadding, rightLabelReach + 24);

        var maxLegendW = 0.0;
        var hasLegend = chart is { ShowLegend: true, Curves.Count: > 0 };
        if (hasLegend)
        {
            maxLegendW = style.LegendWidth;
            foreach (var curve in chart.Curves)
            {
                var w = MermaidTextRenderer.MeasureText(presenter, curve.Label, style.LegendFontSize).Width;
                maxLegendW = Math.Max(maxLegendW, style.LegendSwatchSize + style.LegendTextOffset + w + 16);
            }
        }

        var legendX = centerX + style.Radius + style.LabelPadding + rightExtend - 10;
        var width = hasLegend
            ? legendX + maxLegendW
            : centerX + style.Radius + style.LabelPadding + rightExtend;
        var height = centerY + style.Radius + style.LabelPadding + style.BottomPadding;
        var legendTop = titleOffset + style.LegendTopOffset;
        return new RadarLayoutMetrics(hasTitle, centerX, centerY, legendX, legendTop, width, height);
    }

    private Style CreateStyleSnapshot() =>
        new(
            Radius,
            CenterX,
            LabelPadding,
            TitleHeight,
            TitleY,
            ChartTopPadding,
            RightPadding,
            BottomPadding,
            LegendWidth,
            LegendTopOffset,
            LegendSwatchSize,
            LegendRowHeight,
            LegendTextOffset,
            ResolveFontSize(Owner, TitleFontSizeProperty, TitleFontSize),
            ResolveFontSize(Owner, AxisLabelFontSizeProperty, AxisLabelFontSize),
            ResolveFontSize(Owner, LegendFontSizeProperty, LegendFontSize),
            ResolvePalette(Owner, CurvePaletteProperty, CurvePalette));

    private static void DrawGraticule(
        DrawingContext dc,
        MermaidPresenter presenter,
        Style style,
        RadarChart chart,
        RadarLayoutMetrics metrics,
        StreamGeometry[]? polygons)
    {
        var ticks = Math.Max(1, chart.Ticks);
        var pen = CreateGridPen(presenter);
        if (chart.Graticule == RadarGraticule.Circle || polygons is null)
        {
            for (var tick = 1; tick <= ticks; tick++)
            {
                var radius = style.Radius * tick / ticks;
                dc.DrawEllipse(null, pen, new Point(metrics.CenterX, metrics.CenterY), radius, radius);
            }
        }
        else
        {
            foreach (var poly in polygons)
            {
                dc.DrawGeometry(null, pen, poly);
            }
        }
    }

    private static void DrawAxisLines(
        DrawingContext dc,
        MermaidPresenter presenter,
        Style style,
        RadarChart chart,
        RadarLayoutMetrics metrics)
    {
        var pen = CreateGridPen(presenter);
        var axisCount = chart.Axes.Count;
        for (var i = 0; i < axisCount; i++)
        {
            var angle = AngleFor(i, axisCount);
            var tip = new Point(metrics.CenterX + style.Radius * Math.Cos(angle), metrics.CenterY + style.Radius * Math.Sin(angle));
            dc.DrawLine(pen, new Point(metrics.CenterX, metrics.CenterY), tip);

            var labelRadius = style.Radius + style.LabelPadding;
            var lx = metrics.CenterX + labelRadius * Math.Cos(angle);
            var ly = metrics.CenterY + labelRadius * Math.Sin(angle);
            var alignment = Math.Abs(Math.Cos(angle)) < 0.1 ? TextAlignment.Center
                : Math.Cos(angle) > 0 ? TextAlignment.Left : TextAlignment.Right;

            MermaidTextRenderer.DrawText(
                dc,
                presenter,
                chart.Axes[i].Label,
                lx,
                ly,
                style.AxisLabelFontSize,
                presenter.SecondaryForeground,
                alignment,
                centerVertically: true);
        }
    }

    private static void DrawLegend(
        DrawingContext dc,
        MermaidPresenter presenter,
        Style style,
        RadarChart chart,
        RadarLayoutMetrics metrics)
    {
        for (var i = 0; i < chart.Curves.Count; i++)
        {
            var curve = chart.Curves[i];
            var color = MermaidPaintCache.GetPaletteColor(style.CurvePalette, i);
            var y = metrics.LegendTop + i * style.LegendRowHeight;

            dc.DrawRectangle(
                MermaidPaintCache.GetBrush(color),
                null,
                new Rect(metrics.LegendX, y, style.LegendSwatchSize, style.LegendSwatchSize),
                LegendSwatchCornerRadius,
                LegendSwatchCornerRadius);

            MermaidTextRenderer.DrawText(
                dc,
                presenter,
                curve.Label,
                metrics.LegendX + style.LegendSwatchSize + style.LegendTextOffset,
                y + style.LegendSwatchSize / 2,
                style.LegendFontSize,
                presenter.Foreground,
                TextAlignment.Left,
                centerVertically: true);
        }
    }

    private static Point[] CreateRadarPoints(double centerX, double centerY, int count, double radius)
    {
        var points = new Point[count];
        for (var i = 0; i < count; i++)
        {
            var angle = AngleFor(i, count);
            points[i] = new Point(centerX + radius * Math.Cos(angle), centerY + radius * Math.Sin(angle));
        }

        return points;
    }

    private static IPen CreateGridPen(MermaidPresenter presenter) =>
        MermaidPaintCache.GetPen(
            MermaidPaintCache.WithAlpha(MermaidPaintCache.GetBrushColor(presenter.LineStroke, Colors.Gray), GridAlpha),
            GridStrokeThickness);

    private static double AngleFor(int index, int count) => (2 * Math.PI * index / count) - (Math.PI / 2);
}
