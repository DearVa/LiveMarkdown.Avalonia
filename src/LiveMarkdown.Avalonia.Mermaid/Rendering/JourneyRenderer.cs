using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid user journey diagrams.
/// </summary>
public class JourneyRenderer : MermaidRenderer
{
    private const double EmptyWidth = 320;
    private const double EmptyHeight = 140;

    private CacheKey _cacheKey;
    private JourneyLayout? _cachedLayout;

    /// <summary>
    /// Defines the <see cref="TaskWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TaskWidthProperty =
        AvaloniaProperty.Register<JourneyRenderer, double>(nameof(TaskWidth), 136);

    /// <summary>
    /// Base width of each journey task card.
    /// </summary>
    public double TaskWidth
    {
        get => GetValue(TaskWidthProperty);
        set => SetValue(TaskWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TaskGap"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TaskGapProperty =
        AvaloniaProperty.Register<JourneyRenderer, double>(nameof(TaskGap), 16);

    /// <summary>
    /// Horizontal gap between consecutive task cards.
    /// </summary>
    public double TaskGap
    {
        get => GetValue(TaskGapProperty);
        set => SetValue(TaskGapProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TitleFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleFontSizeProperty =
        AvaloniaProperty.Register<JourneyRenderer, double>(nameof(TitleFontSize), 16);

    /// <summary>
    /// Font size of the optional journey title.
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
        AvaloniaProperty.Register<JourneyRenderer, double>(nameof(SectionFontSize), 12);

    /// <summary>
    /// Font size of section band headers.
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
        AvaloniaProperty.Register<JourneyRenderer, double>(nameof(TaskFontSize), 11.5);

    /// <summary>
    /// Font size of task labels.
    /// </summary>
    public double TaskFontSize
    {
        get => GetValue(TaskFontSizeProperty);
        set => SetValue(TaskFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="SectionPalette"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidColorPalette?> SectionPaletteProperty =
        AvaloniaProperty.Register<JourneyRenderer, MermaidColorPalette?>(nameof(SectionPalette));

    /// <summary>
    /// Optional color palette override applied to journey section bands.
    /// </summary>
    public MermaidColorPalette? SectionPalette
    {
        get => GetValue(SectionPaletteProperty);
        set => SetValue(SectionPaletteProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ActorPalette"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidColorPalette?> ActorPaletteProperty =
        AvaloniaProperty.Register<JourneyRenderer, MermaidColorPalette?>(nameof(ActorPalette));

    /// <summary>
    /// Optional color palette override applied to actor dots in cards and the legend.
    /// </summary>
    public MermaidColorPalette? ActorPalette
    {
        get => GetValue(ActorPaletteProperty);
        set => SetValue(ActorPaletteProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ScoreLaneHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ScoreLaneHeightProperty =
        AvaloniaProperty.Register<JourneyRenderer, double>(nameof(ScoreLaneHeight), 136);

    /// <summary>
    /// Vertical height allocated to the satisfaction score curve lane.
    /// </summary>
    public double ScoreLaneHeight
    {
        get => GetValue(ScoreLaneHeightProperty);
        set => SetValue(ScoreLaneHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="SectionCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> SectionCornerRadiusProperty =
        AvaloniaProperty.Register<JourneyRenderer, double>(nameof(SectionCornerRadius), 8);

    /// <summary>
    /// Corner radius of section background bands.
    /// </summary>
    public double SectionCornerRadius
    {
        get => GetValue(SectionCornerRadiusProperty);
        set => SetValue(SectionCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CardCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CardCornerRadiusProperty =
        AvaloniaProperty.Register<JourneyRenderer, double>(nameof(CardCornerRadius), 6);

    /// <summary>
    /// Corner radius of individual journey task cards.
    /// </summary>
    public double CardCornerRadius
    {
        get => GetValue(CardCornerRadiusProperty);
        set => SetValue(CardCornerRadiusProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified user journey diagram.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, JourneyDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified user journey diagram to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, JourneyDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        var borderColor = MermaidPaintCache.GetBrushColor(presenter.NodeStroke, Colors.Gray);
        var surfaceColor = MermaidPaintCache.GetBrushColor(MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter), Colors.White);
        var secPalette = ResolvePalette(presenter, SectionPaletteProperty, SectionPalette);
        var actorPalette = ResolvePalette(presenter, ActorPaletteProperty, ActorPalette);
        var secRadius = Math.Max(0, SectionCornerRadius);
        var cardRadius = Math.Max(0, CardCornerRadius);
        var positiveColor = ResolveSemanticColor(null, presenter.SuccessBrush, MermaidPaintCache.SuccessColor);
        var neutralColor = ResolveSemanticColor(null, presenter.WarningBrush, MermaidPaintCache.WarningColor);
        var negativeColor = ResolveSemanticColor(null, presenter.DangerBrush, MermaidPaintCache.FailureColor);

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

        if (layout.Tasks.Count == 0)
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                "Empty journey",
                new Rect(20, 20, layout.Width - 40, layout.Height - 40),
                layout.TaskFontSize,
                presenter.SecondaryForeground);
            return;
        }

        // Actor legend
        foreach (var actor in layout.ActorLegend)
        {
            var color = MermaidPaintCache.GetPaletteColor(actorPalette, actor.ColorIndex);
            dc.DrawEllipse(MermaidPaintCache.GetBrush(color), null, new Point(actor.X + 5, actor.Y), 4.5, 4.5);
            MermaidTextRenderer.DrawText(
                dc,
                presenter,
                actor.Name,
                actor.X + 14,
                actor.Y,
                11,
                presenter.Foreground,
                TextAlignment.Left,
                centerVertically: true);
        }

        // Section containers
        foreach (var sec in layout.Sections)
        {
            var secColor = MermaidPaintCache.GetPaletteColor(secPalette, sec.ColorIndex);
            dc.DrawRectangle(
                MermaidPaintCache.GetBrush(secColor, 0x1A),
                MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(secColor, 0x70), 1),
                sec.Bounds,
                secRadius,
                secRadius);
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                sec.Name,
                new Rect(sec.Bounds.X + 10, sec.Bounds.Y + 6, sec.Bounds.Width - 20, 20),
                layout.SectionFontSize,
                MermaidPaintCache.GetBrush(secColor),
                FontWeight.SemiBold);
        }

        // Score lane horizontal guide lines
        var guidePen = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x34), 1, MermaidDashKind.Dotted);
        for (var score = 1; score <= 5; score++)
        {
            var y = layout.ScoreToY(score);
            dc.DrawLine(guidePen, new Point(layout.LaneLeft, y), new Point(layout.LaneRight, y));
            if (score is 1 or 3 or 5)
            {
                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    score.ToString(),
                    layout.LaneLeft - 10,
                    y,
                    10.5,
                    presenter.SecondaryForeground,
                    TextAlignment.Right,
                    centerVertically: true);
            }
        }

        // Sentiment curve connecting scores
        if (layout.CurveGeometry is not null)
        {
            var curvePen = MermaidPaintCache.GetPen(
                MermaidPaintCache.WithAlpha(borderColor, 0xA8),
                2,
                MermaidDashKind.Solid,
                PenLineCap.Round,
                PenLineJoin.Round);
            dc.DrawGeometry(null, curvePen, layout.CurveGeometry);
        }

        // Task cards + vertical drop-lines + sentiment face markers
        var dropPen = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x55), 1.1, MermaidDashKind.ShortDashed);
        var cardBg = MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter);
        var faceOutline = MermaidPaintCache.GetPen(surfaceColor, 1.5);

        foreach (var task in layout.Tasks)
        {
            var secColor = MermaidPaintCache.GetPaletteColor(secPalette, task.SectionIndex);
            dc.DrawRectangle(
                cardBg,
                MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(secColor, 0x99), 1.2),
                task.CardRect,
                cardRadius,
                cardRadius);

            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                task.Name,
                task.TextRect,
                layout.TaskFontSize,
                presenter.Foreground,
                FontWeight.Medium);

            if (task.ActorIndices.Count > 0)
            {
                var totalDotsW = task.ActorIndices.Count * 10 - 3;
                var dotX = task.CardRect.Center.X - totalDotsW / 2.0 + 3.5;
                var dotY = task.CardRect.Bottom - 9;
                foreach (var idx in task.ActorIndices)
                {
                    var ac = MermaidPaintCache.GetPaletteColor(actorPalette, idx);
                    dc.DrawEllipse(MermaidPaintCache.GetBrush(ac), null, new Point(dotX, dotY), 3.5, 3.5);
                    dotX += 10;
                }
            }

            dc.DrawLine(dropPen, new Point(task.ScoreCenter.X, task.CardRect.Bottom), task.ScoreCenter);
            var faceColor = task.Score >= 4 ? positiveColor : task.Score == 3 ? neutralColor : negativeColor;
            DrawSentimentFace(dc, task.ScoreCenter, task.Score, faceColor, faceOutline);
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(TaskWidth) or nameof(TaskGap) or nameof(ScoreLaneHeight) or
            nameof(TitleFontSize) or nameof(SectionFontSize) or nameof(TaskFontSize);
    }

    private JourneyLayout GetOrBuildLayout(MermaidPresenter presenter, JourneyDiagram diagram)
    {
        var key = new CacheKey(
            diagram,
            presenter.FontFamily.Name,
            TaskWidth,
            TaskGap,
            ScoreLaneHeight,
            ResolveFontSize(presenter, TitleFontSizeProperty, TitleFontSize),
            ResolveFontSize(presenter, SectionFontSizeProperty, SectionFontSize),
            ResolveFontSize(presenter, TaskFontSizeProperty, TaskFontSize));

        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        _cachedLayout = BuildLayout(presenter, diagram, key);
        return _cachedLayout;
    }

    private static JourneyLayout BuildLayout(MermaidPresenter presenter, JourneyDiagram diagram, CacheKey key)
    {
        const double paddingX = 28;
        const double paddingBottom = 22;

        var hasTitle = diagram.Title is { Length: > 0 };
        var titleHeight = hasTitle ? key.TitleFontSize * 1.4 + 4 : 0;

        var totalTasks = diagram.Sections.Sum(s => s.Tasks.Count);
        if (totalTasks == 0)
        {
            return new JourneyLayout(
                EmptyWidth,
                EmptyHeight,
                titleHeight,
                key.TitleFontSize,
                key.SectionFontSize,
                key.TaskFontSize,
                0,
                0,
                0,
                0,
                [],
                [],
                [],
                null);
        }

        // Collect unique actors in order
        var actorIndices = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var section in diagram.Sections)
        {
            foreach (var task in section.Tasks)
            {
                foreach (var actor in task.Actors)
                {
                    actorIndices.TryAdd(actor, actorIndices.Count + 2);
                }
            }
        }

        var taskW = Math.Max(96, key.TaskWidth);
        var taskGap = Math.Max(8, key.TaskGap);
        var laneLeft = paddingX + 14;
        var rawWidth = laneLeft + totalTasks * taskW + Math.Max(0, totalTasks - 1) * taskGap + paddingX;
        var width = Math.Max(340, rawWidth);

        // Wrap actor legend across rows if needed
        var legendY = hasTitle ? 12 + titleHeight + 12 : 18;
        var legendX = paddingX;
        var actorLegend = new List<ActorEntry>(actorIndices.Count);
        foreach (var (name, colorIndex) in actorIndices)
        {
            var w = 14 + MermaidTextRenderer.MeasureText(presenter, name, 11).Width + 16;
            if (legendX + w > width - paddingX && legendX > paddingX)
            {
                legendX = paddingX;
                legendY += 20;
            }

            actorLegend.Add(new ActorEntry(name, colorIndex, legendX, legendY));
            legendX += w;
        }

        var sectionTop = (actorLegend.Count > 0 ? legendY + 20 : (hasTitle ? 12 + titleHeight + 10 : 18));
        var cardsTop = sectionTop + 30;
        var textWidth = taskW - 14;
        var maxTextH = key.TaskFontSize * 2.2;
        foreach (var section in diagram.Sections)
        {
            foreach (var task in section.Tasks)
            {
                var size = MermaidTextRenderer.MeasureText(presenter, task.Name, key.TaskFontSize, FontWeight.Medium, maxWidth: textWidth);
                maxTextH = Math.Max(maxTextH, Math.Ceiling(size.Height));
            }
        }

        var anyActors = actorIndices.Count > 0;
        var cardHeight = maxTextH + 14 + (anyActors ? 14 : 0);
        var sectionHeight = 30 + cardHeight + 10;
        var scoreTop = sectionTop + sectionHeight + 22;
        var scoreBottom = scoreTop + Math.Max(80, key.ScoreLaneHeight) - 24;

        var sections = new List<SectionEntry>(diagram.Sections.Count);
        var tasks = new List<TaskEntry>(totalTasks);
        var x = laneLeft;

        for (var sIdx = 0; sIdx < diagram.Sections.Count; sIdx++)
        {
            var sec = diagram.Sections[sIdx];
            if (sec.Tasks.Count == 0)
            {
                continue;
            }

            var secStartX = x - 6;

            foreach (var task in sec.Tasks)
            {
                var clampedScore = Math.Clamp(task.Score, 1, 5);
                var cardRect = new Rect(x, cardsTop, taskW, cardHeight);
                var textRect = new Rect(x + 7, cardsTop + 7, textWidth, maxTextH);
                var taskActorIndices = task.Actors.Select(a => actorIndices[a]).ToArray();
                var scoreY = MapScoreToY(clampedScore, scoreTop, scoreBottom);
                var scoreCenter = new Point(cardRect.Center.X, scoreY);

                tasks.Add(new TaskEntry(task.Name, clampedScore, cardRect, textRect, sIdx, taskActorIndices, scoreCenter));
                x += taskW + taskGap;
            }

            var secEndX = x - taskGap + 6;
            if (sec.Name is { Length: > 0 })
            {
                sections.Add(new SectionEntry(sec.Name, sIdx, new Rect(secStartX, sectionTop, secEndX - secStartX, sectionHeight)));
            }
        }

        StreamGeometry? curveGeo = null;
        if (tasks.Count >= 2)
        {
            curveGeo = new StreamGeometry();
            using var ctx = curveGeo.Open();
            ctx.BeginFigure(tasks[0].ScoreCenter, isFilled: false);
            for (var i = 1; i < tasks.Count; i++)
            {
                var p0 = tasks[i - 1].ScoreCenter;
                var p1 = tasks[i].ScoreCenter;
                var midX = (p0.X + p1.X) / 2;
                ctx.CubicBezierTo(new Point(midX, p0.Y), new Point(midX, p1.Y), p1);
            }
        }

        var finalWidth = Math.Max(width, x - taskGap + paddingX);
        var finalHeight = scoreBottom + paddingBottom + 10;

        return new JourneyLayout(
            finalWidth,
            finalHeight,
            titleHeight,
            key.TitleFontSize,
            key.SectionFontSize,
            key.TaskFontSize,
            laneLeft,
            x - taskGap,
            scoreTop,
            scoreBottom,
            actorLegend,
            sections,
            tasks,
            curveGeo);
    }

    private static double MapScoreToY(int score, double scoreTop, double scoreBottom)
    {
        var t = (score - 1) / 4.0;
        return scoreBottom - t * (scoreBottom - scoreTop);
    }

    private static void DrawSentimentFace(DrawingContext dc, Point center, int score, Color color, IPen outlinePen)
    {
        const double r = 10;
        var fill = MermaidPaintCache.GetBrush(color);
        var ink = MermaidPaintCache.GetContrastForeground(color);
        var featurePen = MermaidPaintCache.GetPen(
            MermaidPaintCache.GetBrushColor(ink, Colors.White),
            1.5,
            MermaidDashKind.Solid,
            PenLineCap.Round,
            PenLineJoin.Round);

        dc.DrawEllipse(fill, outlinePen, center, r, r);

        // Eyes
        dc.DrawEllipse(ink, null, new Point(center.X - 3.2, center.Y - 2.2), 1.15, 1.15);
        dc.DrawEllipse(ink, null, new Point(center.X + 3.2, center.Y - 2.2), 1.15, 1.15);

        // Mouth
        if (score >= 4)
        {
            var smile = new StreamGeometry();
            using (var ctx = smile.Open())
            {
                ctx.BeginFigure(new Point(center.X - 4, center.Y + 1.8), isFilled: false);
                ctx.CubicBezierTo(
                    new Point(center.X - 2, center.Y + 5.2),
                    new Point(center.X + 2, center.Y + 5.2),
                    new Point(center.X + 4, center.Y + 1.8));
            }

            dc.DrawGeometry(null, featurePen, smile);
        }
        else if (score == 3)
        {
            dc.DrawLine(featurePen, new Point(center.X - 3.5, center.Y + 3), new Point(center.X + 3.5, center.Y + 3));
        }
        else
        {
            var frown = new StreamGeometry();
            using (var ctx = frown.Open())
            {
                ctx.BeginFigure(new Point(center.X - 4, center.Y + 4.4), isFilled: false);
                ctx.CubicBezierTo(
                    new Point(center.X - 2, center.Y + 1.2),
                    new Point(center.X + 2, center.Y + 1.2),
                    new Point(center.X + 4, center.Y + 4.4));
            }

            dc.DrawGeometry(null, featurePen, frown);
        }
    }

    private readonly record struct CacheKey(
        JourneyDiagram Diagram,
        string FontFamily,
        double TaskWidth,
        double TaskGap,
        double ScoreLaneHeight,
        double TitleFontSize,
        double SectionFontSize,
        double TaskFontSize);

    private readonly record struct ActorEntry(string Name, int ColorIndex, double X, double Y);
    private readonly record struct SectionEntry(string Name, int ColorIndex, Rect Bounds);
    private readonly record struct TaskEntry(
        string Name,
        int Score,
        Rect CardRect,
        Rect TextRect,
        int SectionIndex,
        IReadOnlyList<int> ActorIndices,
        Point ScoreCenter);

    private sealed record JourneyLayout(
        double Width,
        double Height,
        double TitleHeight,
        double TitleFontSize,
        double SectionFontSize,
        double TaskFontSize,
        double LaneLeft,
        double LaneRight,
        double ScoreTop,
        double ScoreBottom,
        IReadOnlyList<ActorEntry> ActorLegend,
        IReadOnlyList<SectionEntry> Sections,
        IReadOnlyList<TaskEntry> Tasks,
        StreamGeometry? CurveGeometry)
    {
        public double ScoreToY(int score) => MapScoreToY(score, ScoreTop, ScoreBottom);
    }
}
