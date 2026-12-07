using Avalonia.Controls;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Synchronizes a Mermaid code fence with its templated presentation control.
/// </summary>
public class MermaidBlockNode : BlockNode<MermaidCodeBlock>
{
    private readonly MarkdownMermaid _control = new()
    {
        Classes = { "MermaidBlock" }
    };

    /// <inheritdoc />
    public override Control Control => _control;

    /// <inheritdoc />
    public override IEnumerable<MarkdownTextBlock> EnumerateTextBlocks()
    {
        if (_control.IsFallbackVisible)
        {
            yield return _control.Fallback;
        }
    }

    /// <inheritdoc />
    protected override bool UpdateCore(
        DocumentNode documentNode,
        MermaidCodeBlock mermaid,
        in ObservableStringBuilderChangedEventArgs change,
        CancellationToken cancellationToken)
    {
        _control.Fallback.SourceSpan = mermaid.Span;
        _control.Update(mermaid.Lines.ToString(), mermaid.IsOpen, documentNode.Owner);
        return true;
    }
}
