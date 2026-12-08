using Markdig;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Syntax;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Markdig fenced code block representing a Mermaid diagram.
/// </summary>
public class MermaidCodeBlock(BlockParser parser) : FencedCodeBlock(parser);

/// <summary>
/// Markdig block parser that recognizes <c>mermaid</c> fenced code blocks.
/// </summary>
public class MermaidBlockParser : FencedBlockParserBase<MermaidCodeBlock>
{
    /// <summary>
    /// Initializes a new instance of <see cref="MermaidBlockParser"/>.
    /// </summary>
    public MermaidBlockParser()
    {
        OpeningCharacters = ['`', '~'];
        InfoPrefix = "mermaid";
    }

    /// <inheritdoc/>
    public override BlockState TryOpen(BlockProcessor processor)
    {
        if (!IsMermaidFenceOpening(processor.Line.AsSpan()))
        {
            return BlockState.None;
        }

        return base.TryOpen(processor);
    }

    /// <inheritdoc/>
    protected override MermaidCodeBlock CreateFencedBlock(BlockProcessor processor)
    {
        return new MermaidCodeBlock(this);
    }

    private static bool IsMermaidFenceOpening(ReadOnlySpan<char> line)
    {
        line = line.TrimStart();
        if (line.Length < 4 || line[0] is not ('`' or '~'))
        {
            return false;
        }

        var fence = line[0];
        var index = 0;
        while (index < line.Length && line[index] == fence)
        {
            index++;
        }

        if (index < 3)
        {
            return false;
        }

        var info = line[index..].TrimStart();
        if (info.Length == 0)
        {
            return false;
        }

        var tokenEnd = 0;
        while (tokenEnd < info.Length && !char.IsWhiteSpace(info[tokenEnd]))
        {
            tokenEnd++;
        }

        return info[..tokenEnd].Equals("mermaid", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Markdig extension registering <see cref="MermaidBlockParser"/>.
/// </summary>
public class MermaidExtension : IMarkdownExtension
{
    /// <inheritdoc/>
    public void Setup(MarkdownPipelineBuilder pipeline)
    {
        if (!pipeline.BlockParsers.Contains<MermaidBlockParser>())
        {
            pipeline.BlockParsers.Insert(0, new MermaidBlockParser());
        }
    }

    /// <inheritdoc/>
    public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer)
    {
    }
}

/// <summary>
/// Extension methods for enabling Mermaid block parsing in Markdig pipelines.
/// </summary>
public static class MermaidExtensionBuilder
{
    /// <summary>
    /// Registers the <see cref="MermaidExtension"/> on the pipeline builder if not already present.
    /// </summary>
    public static MarkdownPipelineBuilder UseMermaid(this MarkdownPipelineBuilder pipeline)
    {
        pipeline.Extensions.AddIfNotAlready<MermaidExtension>();
        return pipeline;
    }
}