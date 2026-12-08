using Avalonia;
using Mermaider;
using Mermaider.Layout;
using Mermaider.Models;
using Mermaider.Parsing;
using Mermaider.Rendering;
using MermaidDiagramType = Mermaider.Models.DiagramType;
using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Represents an immutable, thread-safe parsed and positioned Mermaid diagram produced off the UI thread.
/// </summary>
public sealed class MermaidDocument
{
    /// <summary>
    /// Gets an empty Mermaid document representing blank or unparsed input.
    /// </summary>
    public static MermaidDocument Empty { get; } = new(string.Empty, null, null, null, null, default);

    /// <summary>
    /// Gets the raw Mermaid diagram source passed to <see cref="Parse"/>.
    /// </summary>
    public string Source { get; }

    /// <summary>
    /// Gets the detected Mermaid diagram kind, or <see langword="null"/> when empty or failed.
    /// </summary>
    public DiagramType? DiagramType { get; }

    /// <summary>
    /// Gets the detected Mermaid diagram type name when parsed cleanly.
    /// </summary>
    public string? DiagramTypeName => DiagramType?.ToString();

    /// <summary>
    /// Gets whether a valid diagram model is available for rendering.
    /// </summary>
    public bool HasDiagram => Diagram is not null && Error is null;

    /// <summary>
    /// Gets whether parsing or layout failed.
    /// </summary>
    public bool HasError => Error is not null;

    /// <summary>
    /// Gets the parse or layout error message, if any.
    /// </summary>
    public string? ErrorMessage => Error?.Message;

    internal object? Diagram { get; }

    internal Exception? Error { get; }

    internal MermaidInput? Input { get; }

    internal Size BaseSize { get; }

    private MermaidDocument(
        string source,
        DiagramType? diagramType,
        object? diagram,
        Exception? error,
        MermaidInput? input,
        Size baseSize)
    {
        Source = source;
        DiagramType = diagramType;
        Diagram = diagram;
        Error = error;
        Input = input;
        BaseSize = baseSize;
    }

    /// <summary>
    /// Preprocesses, parses, and computes pure model layouts for Mermaid <paramref name="text"/>.
    /// Safe to invoke from any background thread; visual measurement and renderer attachment remain deferred
    /// until assigned to a <see cref="MermaidPresenter"/>.
    /// </summary>
    /// <param name="text">The Mermaid diagram definition source.</param>
    /// <param name="options">Optional Mermaider parsing, validation, and layout options.</param>
    /// <returns>An immutable <see cref="MermaidDocument"/> capturing either the positioned model or any failure.</returns>
    public static MermaidDocument Parse(string? text, MermaidRenderOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Empty;
        }

        MermaidInput? input = null;
        try
        {
            var limits = options?.Limits ?? ResourceLimits.Default;
            ResourceGuard.CheckInputLength(text, limits);

            input = MermaidInputPreprocessor.Process(text);
            if (input.Lines.Length == 0)
            {
                return Empty;
            }

            ResourceGuard.CheckLines(input.Lines, limits);
            ResourceGuard.CheckLineLength(input.Lines, limits);

            var diagramType = DiagramDetector.Detect(input.CleanedText.AsSpan());
            var allowedDiagrams = options?.AllowedDiagrams ?? DiagramTypes.All;
            if ((allowedDiagrams & diagramType.ToFlag()) == 0)
            {
                throw new MermaidParseException(
                    $"Diagram type '{diagramType}' is not in the allowed set. Adjust RenderOptions.AllowedDiagrams to include it.");
            }

            if (options?.Strict is { } strict)
            {
                var violations = new List<StrictStylingViolation>();

                if (input.Metadata.Theme is { Length: > 0 } || input.Metadata.ThemeVariables is not null)
                {
                    const string themeMsg =
                        "Strict mode: source-authored 'theme' / 'themeVariables' overrides are not allowed. " +
                        "Styling is controlled by the host design system; remove the %%{init}%% theme directive " +
                        "or frontmatter 'theme:' key.";

                    if (strict.Mode == StrictStylingMode.Block)
                    {
                        throw new MermaidParseException(themeMsg);
                    }

                    violations.Add(new StrictStylingViolation
                    {
                        Kind = StrictStylingViolationKind.ThemeOverride,
                        Message = themeMsg,
                        Line = 0,
                        Source = input.Metadata.Theme ?? "(themeVariables)"
                    });
                }

                StrictStylingValidator.Validate(input.Lines, strict, violations);
                if (violations.Count > 0)
                {
                    strict.OnStripped?.Invoke(violations);
                }
            }

            var strictParse = options?.ParseMode != ParseMode.Lenient;
            Size baseSize = default;
            object diagram = diagramType switch
            {
                MermaidDiagramType.Sequence => LayoutSequence(input, strictParse, limits, out baseSize),
                MermaidDiagramType.Class => LayoutClass(input, options, strictParse, limits, out baseSize),
                MermaidDiagramType.Er => LayoutEr(input, options, strictParse, limits, out baseSize),
                MermaidDiagramType.Pie => PieParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.Quadrant => QuadrantParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.Timeline => TimelineParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.GitGraph => GitGraphParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.Radar => RadarParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.Treemap => TreemapParser.Parse(input.PreserveIndentLines, strictParse),
                MermaidDiagramType.Venn => ParseVenn(input, strictParse, limits),
                MermaidDiagramType.Gantt => GanttParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.Mindmap => MindmapParser.Parse(input.PreserveIndentLines, strictParse),
                MermaidDiagramType.XyChart => XyChartParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.Kanban => KanbanParser.Parse(input.PreserveIndentLines, strictParse),
                MermaidDiagramType.Journey => JourneyParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.Requirement => RequirementParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.C4 => C4Parser.Parse(input.Lines, strictParse),
                MermaidDiagramType.Architecture => LayoutArchitecture(input, strictParse, limits, out baseSize),
                MermaidDiagramType.Block => BlockParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.Sankey => SankeyParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.Packet => PacketParser.Parse(input.Lines, strictParse),
                MermaidDiagramType.TreeView => TreeViewParser.Parse(input.PreserveIndentLines, strictParse),
                MermaidDiagramType.Flowchart => LayoutFlowchart(input, options, strictParse, limits, out baseSize),
                MermaidDiagramType.State => LayoutState(input, options, strictParse, limits, out baseSize),
                _ => throw new NotSupportedException($"Diagram type '{diagramType}' is not supported by the native Mermaid presenter yet.")
            };

            return new MermaidDocument(text, diagramType, diagram, null, input, baseSize);
        }
        catch (MermaidParseException ex)
        {
            var located = ParseDiagnostics.Locate(ex, text);
            return new MermaidDocument(text, null, null, located, input, default);
        }
        catch (Exception ex)
        {
            return new MermaidDocument(text, null, null, ex, input, default);
        }
    }

    private static VennDiagram ParseVenn(MermaidInput input, bool strictParse, ResourceLimits limits)
    {
        var diagram = VennParser.Parse(input.Lines, strictParse);
        ResourceGuard.CheckElements(diagram.Sets.Count + diagram.Unions.Count, limits);
        return diagram;
    }

    private static PositionedSequenceDiagram LayoutSequence(MermaidInput input, bool strictParse, ResourceLimits limits, out Size size)
    {
        var parsed = SequenceParser.Parse(input.Lines, strictParse);
        ResourceGuard.CheckElements(parsed.Actors.Count + parsed.Messages.Count + parsed.Notes.Count, limits);
        var diagram = SequenceLayout.Layout(parsed);
        size = new Size(diagram.Width, diagram.Height);
        return diagram;
    }

    private static PositionedClassDiagram LayoutClass(
        MermaidInput input,
        MermaidRenderOptions? options,
        bool strictParse,
        ResourceLimits limits,
        out Size size)
    {
        var parsed = ClassParser.Parse(input.Lines, strictParse);
        ResourceGuard.CheckElements(parsed.Classes.Count + parsed.Relationships.Count, limits);
        var provider = options?.LayoutProvider ?? Mermaider.MermaidRenderer.LayoutProvider;
        var diagram = provider.LayoutClass(parsed);
        size = new Size(diagram.Width, diagram.Height);
        return diagram;
    }

    private static PositionedErDiagram LayoutEr(
        MermaidInput input,
        MermaidRenderOptions? options,
        bool strictParse,
        ResourceLimits limits,
        out Size size)
    {
        var parsed = ErParser.Parse(input.Lines, strictParse);
        ResourceGuard.CheckElements(parsed.Entities.Count + parsed.Relationships.Count, limits);
        var provider = options?.LayoutProvider ?? Mermaider.MermaidRenderer.LayoutProvider;
        var diagram = provider.LayoutEr(parsed);
        size = new Size(diagram.Width, diagram.Height);
        return diagram;
    }

    private static PositionedArchitectureDiagram LayoutArchitecture(MermaidInput input, bool strictParse, ResourceLimits limits, out Size size)
    {
        var parsed = ArchitectureParser.Parse(input.Lines, strictParse);
        ResourceGuard.CheckElements(parsed.Services.Count + parsed.Groups.Count + parsed.Edges.Count + parsed.Junctions.Count, limits);
        var diagram = ArchitectureLayout.Layout(parsed);
        size = new Size(diagram.Width, diagram.Height);
        return diagram;
    }

    private static PreparedPositionedGraph LayoutFlowchart(
        MermaidInput input,
        MermaidRenderOptions? options,
        bool strictParse,
        ResourceLimits limits,
        out Size size)
    {
        var parsed = FlowchartParser.Parse(input.Lines, strictParse);
        ResourceGuard.CheckElements(parsed.Nodes.Count + parsed.Edges.Count, limits);
        var provider = options?.LayoutProvider ?? Mermaider.MermaidRenderer.LayoutProvider;
        var diagram = provider.LayoutFlowchart(parsed, options, options?.Strict);
        size = new Size(diagram.Width - diagram.MinX, diagram.Height);
        return PreparedPositionedGraph.Prepare(diagram);
    }

    private static PreparedPositionedGraph LayoutState(
        MermaidInput input,
        MermaidRenderOptions? options,
        bool strictParse,
        ResourceLimits limits,
        out Size size)
    {
        var parsed = StateParser.Parse(input.Lines, strictParse);
        ResourceGuard.CheckElements(parsed.Nodes.Count + parsed.Edges.Count, limits);
        var provider = options?.LayoutProvider ?? Mermaider.MermaidRenderer.LayoutProvider;
        var diagram = provider.LayoutFlowchart(parsed, options, options?.Strict);
        size = new Size(diagram.Width - diagram.MinX, diagram.Height);
        return PreparedPositionedGraph.Prepare(diagram);
    }
}
