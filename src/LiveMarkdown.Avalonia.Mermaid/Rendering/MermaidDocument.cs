using Avalonia;
using Mermaider.Layout;
using Mermaider.Models;
using Mermaider.Parsing;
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
            input = MermaidInputPreprocessor.Process(text);
            if (input.Lines.Length == 0)
            {
                return Empty;
            }

            if (options?.Strict is { } strict)
            {
                var violations = new List<StrictStylingViolation>();
                StrictStylingValidator.Validate(input.Lines, strict, violations);
                if (violations.Count > 0)
                {
                    strict.OnStripped?.Invoke(violations);
                }
            }

            var diagramType = DiagramDetector.Detect(input.CleanedText.AsSpan());
            Size baseSize = default;
            object diagram = diagramType switch
            {
                MermaidDiagramType.Sequence => LayoutSequence(input, out baseSize),
                MermaidDiagramType.Class => LayoutClass(input, options, out baseSize),
                MermaidDiagramType.Er => LayoutEr(input, options, out baseSize),
                MermaidDiagramType.Pie => PieParser.Parse(input.Lines),
                MermaidDiagramType.Quadrant => QuadrantParser.Parse(input.Lines),
                MermaidDiagramType.Timeline => TimelineParser.Parse(input.Lines),
                MermaidDiagramType.GitGraph => GitGraphParser.Parse(input.Lines),
                MermaidDiagramType.Radar => RadarParser.Parse(input.Lines),
                MermaidDiagramType.Treemap => TreemapParser.Parse(input.PreserveIndentLines),
                MermaidDiagramType.Venn => VennParser.Parse(input.Lines),
                MermaidDiagramType.Flowchart => LayoutFlowchart(input, options, out baseSize),
                MermaidDiagramType.State => LayoutState(input, options, out baseSize),
                _ => throw new NotSupportedException($"Diagram type '{diagramType}' is not supported by the native Mermaid presenter yet.")
            };

            return new MermaidDocument(text, diagramType, diagram, null, input, baseSize);
        }
        catch (Exception ex)
        {
            return new MermaidDocument(text, null, null, ex, input, default);
        }
    }

    private static PositionedSequenceDiagram LayoutSequence(MermaidInput input, out Size size)
    {
        var diagram = SequenceLayout.Layout(SequenceParser.Parse(input.Lines));
        size = new Size(diagram.Width, diagram.Height);
        return diagram;
    }

    private static PositionedClassDiagram LayoutClass(MermaidInput input, MermaidRenderOptions? options, out Size size)
    {
        var provider = options?.LayoutProvider ?? Mermaider.MermaidRenderer.LayoutProvider;
        var diagram = provider.LayoutClass(ClassParser.Parse(input.Lines));
        size = new Size(diagram.Width, diagram.Height);
        return diagram;
    }

    private static PositionedErDiagram LayoutEr(MermaidInput input, MermaidRenderOptions? options, out Size size)
    {
        var provider = options?.LayoutProvider ?? Mermaider.MermaidRenderer.LayoutProvider;
        var diagram = provider.LayoutEr(ErParser.Parse(input.Lines));
        size = new Size(diagram.Width, diagram.Height);
        return diagram;
    }

    private static PreparedPositionedGraph LayoutFlowchart(MermaidInput input, MermaidRenderOptions? options, out Size size)
    {
        var provider = options?.LayoutProvider ?? Mermaider.MermaidRenderer.LayoutProvider;
        var diagram = provider.LayoutFlowchart(FlowchartParser.Parse(input.Lines), options, options?.Strict);
        size = new Size(diagram.Width - diagram.MinX, diagram.Height);
        return PreparedPositionedGraph.Prepare(diagram);
    }

    private static PreparedPositionedGraph LayoutState(MermaidInput input, MermaidRenderOptions? options, out Size size)
    {
        var provider = options?.LayoutProvider ?? Mermaider.MermaidRenderer.LayoutProvider;
        var diagram = provider.LayoutFlowchart(StateParser.Parse(input.Lines), options, options?.Strict);
        size = new Size(diagram.Width - diagram.MinX, diagram.Height);
        return PreparedPositionedGraph.Prepare(diagram);
    }
}
