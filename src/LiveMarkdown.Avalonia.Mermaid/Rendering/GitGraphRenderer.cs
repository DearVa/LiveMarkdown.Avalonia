using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Mermaider.Models;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid git graph diagrams.
/// </summary>
/// <remarks>
/// Mermaider currently simulates git graph lanes inside its SVG renderer rather than exposing a
/// positioned model. This renderer owns the same lightweight simulation and exposes only chart-local
/// spacing and palette tokens as styleable properties.
/// </remarks>
public sealed class GitGraphRenderer : MermaidRenderer
{
    private static readonly IReadOnlyList<Color> DefaultBranchPalette = MermaidPaintCache.DefaultDataPalette;

    // Mermaider's SVG renderer returns a small empty canvas when there are no commits.
    private const double EmptyFallbackWidth = 200;
    private const double EmptyFallbackHeight = 100;

    // Visual compatibility constants from Mermaider's SVG renderer; these do not drive layout.
    private const double CommitStrokeThickness = 2;
    private const double HighlightCornerRadius = 3;
    private const double BranchPillHorizontalPadding = 6;
    private const double BranchPillVerticalPadding = 4;
    private const double TagPillHorizontalPadding = 5;
    private const double TagPillHeight = 16;
    private const double TagPillCornerRadius = 8;
    private const byte SubtleFillAlpha = 0x33;

    /// <summary>
    /// Defines the <see cref="CommitSpacing"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CommitSpacingProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(CommitSpacing), 60);

    /// <summary>
    /// Minimum horizontal distance between commits; wider labels increase the spacing.
    /// </summary>
    public double CommitSpacing
    {
        get => GetValue(CommitSpacingProperty);
        set => SetValue(CommitSpacingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LaneSpacing"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LaneSpacingProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(LaneSpacing), 40);

    /// <summary>
    /// Minimum vertical distance between branch lanes; text and tags reserve additional space.
    /// </summary>
    public double LaneSpacing
    {
        get => GetValue(LaneSpacingProperty);
        set => SetValue(LaneSpacingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CommitRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CommitRadiusProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(CommitRadius), 8);

    /// <summary>
    /// Radius of normal commit markers.
    /// </summary>
    public double CommitRadius
    {
        get => GetValue(CommitRadiusProperty);
        set => SetValue(CommitRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LeftPadding"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LeftPaddingProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(LeftPadding), 100);

    /// <summary>
    /// Minimum left padding before the first commit column; branch labels can widen the gutter.
    /// </summary>
    public double LeftPadding
    {
        get => GetValue(LeftPaddingProperty);
        set => SetValue(LeftPaddingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TopPadding"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TopPaddingProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(TopPadding), 40);

    /// <summary>
    /// Top padding before the first branch lane.
    /// </summary>
    public double TopPadding
    {
        get => GetValue(TopPaddingProperty);
        set => SetValue(TopPaddingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TrailingPadding"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TrailingPaddingProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(TrailingPadding), 60);

    /// <summary>
    /// Extra horizontal space after the final simulated commit.
    /// </summary>
    public double TrailingPadding
    {
        get => GetValue(TrailingPaddingProperty);
        set => SetValue(TrailingPaddingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BottomPadding"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BottomPaddingProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(BottomPadding), 60);

    /// <summary>
    /// Extra vertical space after the final branch lane.
    /// </summary>
    public double BottomPadding
    {
        get => GetValue(BottomPaddingProperty);
        set => SetValue(BottomPaddingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CommitLabelOffsetY"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CommitLabelOffsetYProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(CommitLabelOffsetY), 22);

    /// <summary>
    /// Vertical offset from a commit marker center to its label.
    /// </summary>
    public double CommitLabelOffsetY
    {
        get => GetValue(CommitLabelOffsetYProperty);
        set => SetValue(CommitLabelOffsetYProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TagOffsetY"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TagOffsetYProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(TagOffsetY), -16);

    /// <summary>
    /// Vertical offset from a commit marker center to its tag pill.
    /// </summary>
    public double TagOffsetY
    {
        get => GetValue(TagOffsetYProperty);
        set => SetValue(TagOffsetYProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LinkStrokeThickness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LinkStrokeThicknessProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(LinkStrokeThickness), 3);

    /// <summary>
    /// Stroke thickness used for commit links.
    /// </summary>
    public double LinkStrokeThickness
    {
        get => GetValue(LinkStrokeThicknessProperty);
        set => SetValue(LinkStrokeThicknessProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LabelFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LabelFontSizeProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(LabelFontSize), 14);

    /// <summary>
    /// Font size used for commit labels.
    /// </summary>
    public double LabelFontSize
    {
        get => GetValue(LabelFontSizeProperty);
        set => SetValue(LabelFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TagFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TagFontSizeProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(TagFontSize), 14);

    /// <summary>
    /// Font size used inside commit tag pills.
    /// </summary>
    public double TagFontSize
    {
        get => GetValue(TagFontSizeProperty);
        set => SetValue(TagFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BranchFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BranchFontSizeProperty =
        AvaloniaProperty.Register<GitGraphRenderer, double>(nameof(BranchFontSize), 14);

    /// <summary>
    /// Font size used for branch lane labels.
    /// </summary>
    public double BranchFontSize
    {
        get => GetValue(BranchFontSizeProperty);
        set => SetValue(BranchFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BranchPalette"/> property.
    /// </summary>
    public static readonly StyledProperty<IReadOnlyList<Color>> BranchPaletteProperty =
        AvaloniaProperty.Register<GitGraphRenderer, IReadOnlyList<Color>>(nameof(BranchPalette), DefaultBranchPalette);

    /// <summary>
    /// Repeating palette used for branch lanes, commit markers, and links.
    /// </summary>
    public IReadOnlyList<Color> BranchPalette
    {
        get => GetValue(BranchPaletteProperty);
        set => SetValue(BranchPaletteProperty, value);
    }

    private readonly record struct Style(
        double CommitSpacing,
        double LaneSpacing,
        double CommitRadius,
        double LeftPadding,
        double TopPadding,
        double TrailingPadding,
        double BottomPadding,
        double CommitLabelOffsetY,
        double TagOffsetY,
        double LinkStrokeThickness,
        double LabelFontSize,
        double TagFontSize,
        double BranchFontSize,
        IReadOnlyList<Color> BranchPalette
    );

    private readonly record struct CacheKey(GitGraph Graph, FontFamily? FontFamily, Style Style);

    private sealed class PreparedGitGraph(
        CacheKey key,
        SimulationResult simulation,
        Style fittedStyle,
        double tagPillHeight)
    {
        public CacheKey Key { get; } = key;
        public SimulationResult Simulation { get; } = simulation;
        public Style FittedStyle { get; } = fittedStyle;
        public double TagPillHeight { get; } = tagPillHeight;
        public StreamGeometry?[]? LinkPaths { get; set; }
    }

    private PreparedGitGraph? _preparedCache;

    /// <summary>
    /// Calculates the desired size for the graph using this renderer part's current styled values.
    /// </summary>
    public Size MeasureDiagram(GitGraph graph)
    {
        var prepared = GetOrPrepare(Owner, graph, CreateStyleSnapshot());
        return Measure(prepared.Simulation, prepared.FittedStyle);
    }

    /// <summary>
    /// Draws a git graph using this renderer part's current styled values.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, GitGraph graph)
    {
        var prepared = GetOrPrepare(presenter, graph, CreateStyleSnapshot());
        var simulation = prepared.Simulation;
        var style = prepared.FittedStyle;
        if (simulation.Commits.Count == 0)
        {
            return;
        }

        EnsureLinkPaths(prepared);

        foreach (var branch in simulation.Branches)
        {
            DrawBranchLabel(dc, presenter, style, branch);
        }

        for (var i = 0; i < simulation.Links.Count; i++)
        {
            DrawLink(dc, style, simulation.Links[i], simulation, prepared.LinkPaths![i]);
        }

        foreach (var commit in simulation.Commits)
        {
            DrawCommit(dc, presenter, style, commit, prepared.TagPillHeight);
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(CommitSpacing) or nameof(LaneSpacing) or nameof(CommitRadius) or
            nameof(LeftPadding) or nameof(TopPadding) or nameof(TrailingPadding) or nameof(BottomPadding) or
            nameof(CommitLabelOffsetY) or nameof(TagOffsetY) or nameof(LinkStrokeThickness) or
            nameof(LabelFontSize) or nameof(TagFontSize) or nameof(BranchFontSize);
    }

    private PreparedGitGraph GetOrPrepare(MermaidPresenter? presenter, GitGraph graph, Style style)
    {
        var key = new CacheKey(graph, presenter?.FontFamily, style);
        if (_preparedCache is { } cached && cached.Key == key)
        {
            return cached;
        }

        var simulation = Simulate(graph, style);
        var fitted = FitLabelSpacing(presenter, simulation, style, out var tagPillHeight);
        var prepared = new PreparedGitGraph(key, simulation, fitted, tagPillHeight);
        _preparedCache = prepared;
        return prepared;
    }

    private static void EnsureLinkPaths(PreparedGitGraph prepared)
    {
        if (prepared.LinkPaths is not null)
        {
            return;
        }

        var simulation = prepared.Simulation;
        var style = prepared.FittedStyle;
        var paths = new StreamGeometry?[simulation.Links.Count];
        for (var i = 0; i < simulation.Links.Count; i++)
        {
            var link = simulation.Links[i];
            var from = simulation.Commits[link.FromIndex];
            var to = simulation.Commits[link.ToIndex];
            if (from.Lane == to.Lane)
            {
                continue;
            }

            var x1 = style.LeftPadding + from.Position * style.CommitSpacing;
            var y1 = style.TopPadding + from.Lane * style.LaneSpacing;
            var x2 = style.LeftPadding + to.Position * style.CommitSpacing;
            var y2 = style.TopPadding + to.Lane * style.LaneSpacing;
            var midX = (x1 + x2) / 2;

            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(new Point(x1, y1), isFilled: false);
                ctx.CubicBezierTo(new Point(midX, y1), new Point(midX, y2), new Point(x2, y2));
            }

            paths[i] = geometry;
        }

        prepared.LinkPaths = paths;
    }

    // Commit spacing and branch-label gutters are minimums, not fixed text allocations.
    // Use the same measured dimensions in MeasureDiagram and RenderDiagram.
    private static Style FitLabelSpacing(MermaidPresenter? presenter, SimulationResult simulation, Style style, out double tagPillHeight)
    {
        tagPillHeight = TagPillHeight;
        if (simulation.Commits.Count == 0)
        {
            return style;
        }

        var commitWidth = 0.0;
        var branchWidth = 0.0;
        var labelHeight = 0.0;
        var hasTags = false;

        foreach (var commit in simulation.Commits)
        {
            var labelSize = MermaidTextRenderer.MeasureText(presenter, commit.Label ?? string.Empty, style.LabelFontSize);
            var tagSize = string.IsNullOrEmpty(commit.Tag)
                ? default
                : MermaidTextRenderer.MeasureText(presenter, commit.Tag, style.TagFontSize, FontWeight.Medium);

            if (!string.IsNullOrEmpty(commit.Tag))
            {
                hasTags = true;
                tagPillHeight = Math.Max(tagPillHeight, tagSize.Height + 4);
            }

            commitWidth = Math.Max(commitWidth, Math.Max(labelSize.Width, tagSize.Width + TagPillHorizontalPadding * 2));
            labelHeight = Math.Max(labelHeight, labelSize.Height);
        }

        foreach (var branch in simulation.Branches)
        {
            var size = MermaidTextRenderer.MeasureText(presenter, branch.Name, style.BranchFontSize, FontWeight.SemiBold);
            branchWidth = Math.Max(branchWidth, size.Width + BranchPillHorizontalPadding * 2);
        }

        var minTopPadding = hasTags
            ? Math.Max(style.TopPadding, -style.TagOffsetY + tagPillHeight / 2 + 8)
            : style.TopPadding;

        return style with
        {
            CommitSpacing = Math.Max(style.CommitSpacing, commitWidth + 20),
            LeftPadding = Math.Max(style.LeftPadding, branchWidth + commitWidth / 2 + 20),
            TopPadding = minTopPadding,
            LaneSpacing = Math.Max(style.LaneSpacing, style.CommitLabelOffsetY - style.TagOffsetY + labelHeight + tagPillHeight * 0.75)
        };
    }

    private static Size Measure(SimulationResult simulation, Style style)
    {
        if (simulation.Commits.Count == 0)
        {
            return new Size(EmptyFallbackWidth, EmptyFallbackHeight);
        }

        var maxLane = 0;
        foreach (var commit in simulation.Commits)
        {
            maxLane = Math.Max(maxLane, commit.Lane);
        }

        return new Size(
            style.LeftPadding + simulation.Commits.Count * style.CommitSpacing + style.TrailingPadding,
            style.TopPadding + (maxLane + 1) * style.LaneSpacing + style.BottomPadding);
    }

    private Style CreateStyleSnapshot() =>
        new(
            CommitSpacing,
            LaneSpacing,
            CommitRadius,
            LeftPadding,
            TopPadding,
            TrailingPadding,
            BottomPadding,
            CommitLabelOffsetY,
            TagOffsetY,
            LinkStrokeThickness,
            ResolveFontSize(Owner, LabelFontSizeProperty, LabelFontSize),
            ResolveFontSize(Owner, TagFontSizeProperty, TagFontSize),
            ResolveFontSize(Owner, BranchFontSizeProperty, BranchFontSize),
            ResolvePalette(Owner, BranchPaletteProperty, BranchPalette));

    private static void DrawBranchLabel(DrawingContext dc, MermaidPresenter presenter, Style style, BranchInfo branch)
    {
        var y = style.TopPadding + branch.Lane * style.LaneSpacing;
        var brush = MermaidPaintCache.GetBrush(branch.Color);
        var text = MermaidTextRenderer.CreateFormattedText(
            presenter,
            branch.Name,
            style.BranchFontSize,
            brush,
            TextAlignment.Left,
            FontWeight.SemiBold);
        var pillHeight = text.Height + BranchPillVerticalPadding * 2;
        var pillWidth = text.Width + BranchPillHorizontalPadding * 2;

        dc.DrawRectangle(
            MermaidPaintCache.GetBrush(branch.Color, SubtleFillAlpha),
            null,
            new Rect(6, y - pillHeight / 2, pillWidth, pillHeight),
            pillHeight / 2,
            pillHeight / 2);
        dc.DrawText(text, new Point(6 + BranchPillHorizontalPadding, y - text.Height / 2));
    }

    private static void DrawLink(
        DrawingContext dc,
        Style style,
        CommitLink link,
        SimulationResult simulation,
        StreamGeometry? curvedPath)
    {
        var from = simulation.Commits[link.FromIndex];
        var to = simulation.Commits[link.ToIndex];
        var pen = MermaidPaintCache.GetPen(link.Color, style.LinkStrokeThickness);

        if (from.Lane == to.Lane)
        {
            var x1 = style.LeftPadding + from.Position * style.CommitSpacing;
            var y1 = style.TopPadding + from.Lane * style.LaneSpacing;
            var x2 = style.LeftPadding + to.Position * style.CommitSpacing;
            dc.DrawLine(pen, new Point(x1, y1), new Point(x2, y1));
            return;
        }

        if (curvedPath is not null)
        {
            dc.DrawGeometry(null, pen, curvedPath);
        }
    }

    private static void DrawCommit(DrawingContext dc, MermaidPresenter presenter, Style style, CommitInfo commit, double tagPillHeight)
    {
        var cx = style.LeftPadding + commit.Position * style.CommitSpacing;
        var cy = style.TopPadding + commit.Lane * style.LaneSpacing;
        var brush = MermaidPaintCache.GetBrush(commit.Color);
        var bgPen = MermaidPaintCache.GetPen(presenter.BackgroundBrush ?? Brushes.Transparent, CommitStrokeThickness);

        switch (commit.Type)
        {
            case GitCommitType.Highlight:
                dc.DrawRectangle(
                    brush,
                    bgPen,
                    new Rect(cx - style.CommitRadius, cy - style.CommitRadius, style.CommitRadius * 2, style.CommitRadius * 2),
                    HighlightCornerRadius,
                    HighlightCornerRadius);
                break;
            case GitCommitType.Reverse:
            {
                var commitPen = MermaidPaintCache.GetPen(commit.Color, CommitStrokeThickness);
                dc.DrawEllipse(
                    presenter.BackgroundBrush ?? Brushes.Transparent,
                    commitPen,
                    new Point(cx, cy),
                    style.CommitRadius,
                    style.CommitRadius);
                dc.DrawLine(commitPen, new Point(cx - 5, cy - 5), new Point(cx + 5, cy + 5));
                dc.DrawLine(commitPen, new Point(cx + 5, cy - 5), new Point(cx - 5, cy + 5));
                break;
            }
            default:
                var radius = commit.IsMerge ? style.CommitRadius + 2 : style.CommitRadius;
                dc.DrawEllipse(brush, bgPen, new Point(cx, cy), radius, radius);
                if (commit.IsMerge)
                {
                    dc.DrawEllipse(brush, null, new Point(cx, cy), Math.Max(0, style.CommitRadius - 2), Math.Max(0, style.CommitRadius - 2));
                }

                break;
        }

        if (commit.Label is { Length: > 0 })
        {
            MermaidTextRenderer.DrawText(
                dc,
                presenter,
                commit.Label,
                cx,
                cy + style.CommitLabelOffsetY,
                style.LabelFontSize,
                presenter.SecondaryForeground,
                TextAlignment.Center,
                centerVertically: true);
        }

        if (commit.Tag is { Length: > 0 })
        {
            DrawTag(dc, presenter, style, commit, cx, cy, tagPillHeight);
        }
    }

    private static void DrawTag(DrawingContext dc, MermaidPresenter presenter, Style style, CommitInfo commit, double cx, double cy, double tagPillHeight)
    {
        var brush = MermaidPaintCache.GetBrush(commit.Color);
        var text = MermaidTextRenderer.CreateFormattedText(
            presenter,
            commit.Tag!,
            style.TagFontSize,
            brush,
            TextAlignment.Center,
            FontWeight.Medium);
        var tagWidth = text.Width + TagPillHorizontalPadding * 2;
        var pillHeight = Math.Max(tagPillHeight, text.Height + 4);
        var tagCenterY = cy + style.TagOffsetY;

        dc.DrawRectangle(
            MermaidPaintCache.GetBrush(commit.Color, SubtleFillAlpha),
            null,
            new Rect(cx - tagWidth / 2, tagCenterY - pillHeight / 2, tagWidth, pillHeight),
            TagPillCornerRadius,
            TagPillCornerRadius);
        dc.DrawText(text, new Point(cx - text.Width / 2, tagCenterY - text.Height / 2));
    }

    private static SimulationResult Simulate(GitGraph graph, Style style)
    {
        var commits = new List<CommitInfo>();
        var links = new List<CommitLink>();
        var branchSpecs = new List<(string Name, int DeclIndex, int? Order)>();
        var branchIndexByName = new Dictionary<string, int>(StringComparer.Ordinal);
        var branchHeads = new Dictionary<string, int>(StringComparer.Ordinal);
        var branchColors = new Dictionary<string, Color>(StringComparer.Ordinal);

        void RegisterBranch(string name, int? order)
        {
            if (branchIndexByName.ContainsKey(name))
            {
                return;
            }

            var declIndex = branchSpecs.Count;
            branchIndexByName[name] = declIndex;
            branchSpecs.Add((name, declIndex, order));
            branchColors[name] = MermaidPaintCache.GetPaletteColor(style.BranchPalette, declIndex);
        }

        RegisterBranch("main", 0);
        var currentBranch = "main";
        var commitCounter = 0;
        var position = 0;

        foreach (var action in graph.Actions)
        {
            switch (action)
            {
                case GitBranchAction branch:
                    if (!branchIndexByName.ContainsKey(branch.Name))
                    {
                        RegisterBranch(branch.Name, branch.Order);
                        if (branchHeads.TryGetValue(currentBranch, out var forkIndex))
                        {
                            branchHeads[branch.Name] = forkIndex;
                        }
                    }

                    currentBranch = branch.Name;
                    break;

                case GitCheckoutAction checkout:
                    currentBranch = checkout.Name;
                    break;

                case GitCommitAction commit:
                {
                    var declIndex = branchIndexByName.GetValueOrDefault(currentBranch, 0);
                    var color = branchColors.GetValueOrDefault(currentBranch, branchColors["main"]);
                    var label = commit.Id ?? commitCounter.ToString(CultureInfo.InvariantCulture);
                    commitCounter++;

                    var index = commits.Count;
                    commits.Add(new CommitInfo(position, declIndex, color, label, commit.Tag, commit.Type, false));
                    if (branchHeads.TryGetValue(currentBranch, out var previousIndex))
                    {
                        links.Add(new CommitLink(previousIndex, index, color));
                    }

                    branchHeads[currentBranch] = index;
                    position++;
                    break;
                }

                case GitMergeAction merge:
                {
                    var declIndex = branchIndexByName.GetValueOrDefault(currentBranch, 0);
                    var color = branchColors.GetValueOrDefault(currentBranch, branchColors["main"]);
                    commitCounter++;

                    var index = commits.Count;
                    commits.Add(new CommitInfo(position, declIndex, color, merge.Id, merge.Tag, merge.Type, true));
                    if (branchHeads.TryGetValue(currentBranch, out var previousIndex))
                    {
                        links.Add(new CommitLink(previousIndex, index, color));
                    }

                    if (branchHeads.TryGetValue(merge.Name, out var mergeFromIndex))
                    {
                        links.Add(new CommitLink(mergeFromIndex, index, branchColors.GetValueOrDefault(merge.Name, color)));
                    }

                    branchHeads[currentBranch] = index;
                    position++;
                    break;
                }

                case GitCherryPickAction cherryPick:
                {
                    var declIndex = branchIndexByName.GetValueOrDefault(currentBranch, 0);
                    var color = branchColors.GetValueOrDefault(currentBranch, branchColors["main"]);
                    commitCounter++;

                    var index = commits.Count;
                    commits.Add(new CommitInfo(position, declIndex, color, cherryPick.Id, null, GitCommitType.Normal, false));
                    if (branchHeads.TryGetValue(currentBranch, out var previousIndex))
                    {
                        links.Add(new CommitLink(previousIndex, index, color));
                    }

                    branchHeads[currentBranch] = index;
                    position++;
                    break;
                }
            }
        }

        // Map declaration index -> final lane index respecting explicit branch order when provided.
        var orderedBranches = branchSpecs
            .OrderBy(b => b.Order ?? int.MaxValue)
            .ThenBy(b => b.DeclIndex)
            .ToList();
        var laneByDeclIndex = new int[branchSpecs.Count];
        var branchList = new List<BranchInfo>(orderedBranches.Count);
        for (var lane = 0; lane < orderedBranches.Count; lane++)
        {
            var spec = orderedBranches[lane];
            laneByDeclIndex[spec.DeclIndex] = lane;
            branchList.Add(new BranchInfo(spec.Name, lane, branchColors[spec.Name]));
        }

        for (var i = 0; i < commits.Count; i++)
        {
            var c = commits[i];
            commits[i] = c with { Lane = laneByDeclIndex[c.Lane] };
        }

        return new SimulationResult(commits, links, branchList);
    }

    private sealed record CommitInfo(int Position, int Lane, Color Color, string? Label, string? Tag, GitCommitType Type, bool IsMerge);

    private sealed record CommitLink(int FromIndex, int ToIndex, Color Color);

    private sealed record BranchInfo(string Name, int Lane, Color Color);

    private sealed record SimulationResult(IReadOnlyList<CommitInfo> Commits, IReadOnlyList<CommitLink> Links, IReadOnlyList<BranchInfo> Branches);
}
