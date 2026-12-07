using System.Collections.Immutable;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

// ReSharper disable InconsistentNaming

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Base class for nodes that synchronize Markdig objects with Avalonia controls or inlines.
/// </summary>
public abstract partial class MarkdownNode
{
    /// <summary>
    /// Enumerates the content-owned text blocks in document order without realizing templates.
    /// </summary>
    /// <remarks>
    /// Override this method for nodes that own text or child nodes. Return each text block once,
    /// including explicitly declared text inside embedded inline content. Exclude decorative text,
    /// whether it belongs to a template or to an embedded control. The renderer does not discover
    /// additional text by traversing control trees; compose child nodes' declarations instead.
    /// Alternate representations should return only the text belonging to the active content state.
    /// Enumeration must not create controls, apply templates, or perform layout.
    /// </remarks>
    public virtual IEnumerable<MarkdownTextBlock> EnumerateTextBlocks()
    {
        yield break;
    }

    /// <summary>
    /// Configures the registered Markdown node factories and returns the updated builder.
    /// </summary>
    /// <param name="builder">The pipeline builder to edit.</param>
    /// <returns>The same builder instance for fluent configuration.</returns>
    public delegate MarkdownNodePipelineBuilder MarkdownNodePipelineBuilderDelegate(MarkdownNodePipelineBuilder builder);

    /// <summary>
    /// Gets or sets the factories currently used to create Markdown nodes.
    /// </summary>
    protected static ImmutableHashSet<IMarkdownNodeFactory> NodeFactories { get; private set; } = ImmutableHashSet.Create<IMarkdownNodeFactory>(
        new MarkdownNodeFactory<AutolinkInlineNode>(),
        new MarkdownNodeFactory<CodeInlineNode>(),
        new MarkdownNodeFactory<ContainerInlineNode<ContainerInline>>(),
        new MarkdownNodeFactory<DelimiterInlineNode>(),
        new MarkdownNodeFactory<EmphasisInlineNode>(),
        new MarkdownNodeFactory<HtmlEntityInlineNode>(),
        new MarkdownNodeFactory<LineBreakInlineNode>(),
        new MarkdownNodeFactory<LinkInlineNode>(),
        new MarkdownNodeFactory<LiteralInlineNode>(),
        new MarkdownNodeFactory<TaskListNode>(),
        new MarkdownNodeFactory<AlertBlockNode>(),
        new MarkdownNodeFactory<CodeBlockNode>(),
        new MarkdownNodeFactory<HeadingBlockNode>(),
        new MarkdownNodeFactory<ListBlockNode>(),
        new MarkdownNodeFactory<ListItemBlockNode>(),
        new MarkdownNodeFactory<ParagraphBlockNode>(),
        new MarkdownNodeFactory<QuoteBlockNode>(),
        new MarkdownNodeFactory<TableCellNode>(),
        new MarkdownNodeFactory<TableNode>(),
        new MarkdownNodeFactory<ThematicBreakBlockNode>()
    );

    /// <summary>
    /// Register a single node factory to the pipeline. This allows for custom node factories to be added to the pipeline, enabling support for custom Markdown syntax or behavior.
    /// </summary>
    /// <remarks>
    /// If you want to register multiple node factories, consider using the <see cref="Edit"/> method to configure the pipeline in a single call, which can be more efficient and easier to read.
    /// </remarks>
    /// <typeparam name="TNode"></typeparam>
    public static void Register<TNode>() where TNode : MarkdownNode, new()
    {
        Edit(builder => builder.Register<TNode>());
    }

    /// <summary>
    /// Edits the pipeline of node factories using the provided builder function.
    /// </summary>
    /// <example>
    /// <code>
    /// MarkdownNode.Edit(builder =&gt;
    ///     builder.Register&lt;CustomNode&gt;().Unregister&lt;HeadingBlockNode&gt;());
    /// </code>
    /// </example>
    /// <param name="builder">The function to configure the pipeline.</param>
    public static void Edit(MarkdownNodePipelineBuilderDelegate builder)
    {
        NodeFactories = [..builder(new MarkdownNodePipelineBuilder([..NodeFactories])).RegisteredNodeFactories];
    }

    /// <summary>
    /// records the source span of the block in the Markdown document.
    /// </summary>
    private SourceSpan span;

    /// <summary>
    /// Determines whether a Markdown object must be synchronized for a source change.
    /// </summary>
    /// <param name="markdownObject">The current Markdown object.</param>
    /// <param name="change">The source change being applied.</param>
    /// <returns><see langword="true"/> when the node's source span or content is affected.</returns>
    protected virtual bool IsDirty(MarkdownObject markdownObject, in ObservableStringBuilderChangedEventArgs change)
    {
        return !span.Equals(markdownObject.Span) || span.End >= change.StartIndex && change.StartIndex + change.Length > span.Start;
    }

    /// <summary>
    /// Updates this node from a Markdown object when the source change affects it.
    /// </summary>
    /// <param name="documentNode">The root document node.</param>
    /// <param name="markdownObject">The current Markdown object.</param>
    /// <param name="change">The source change being applied.</param>
    /// <param name="cancellationToken">The token used to cancel the update.</param>
    /// <returns>
    /// <see langword="null"/> when the node is unaffected; otherwise the result of the update,
    /// where <see langword="false"/> indicates that the node should be removed.
    /// </returns>
    public bool? Update(
        DocumentNode documentNode,
        MarkdownObject markdownObject,
        in ObservableStringBuilderChangedEventArgs change,
        CancellationToken cancellationToken)
    {
        if (!_isReleased && !IsDirty(markdownObject, change))
        {
            // No need to update, the change does not affect this node
            return null;
        }

        _isReleased = false;
        var result = UpdateWithHooks(documentNode, markdownObject, change, cancellationToken);
        span = markdownObject.Span;

        if (MarkdownRenderer.VerboseLogger?.IsValid is true)
        {
            MarkdownRenderer.VerboseLogger.Value.Log(
                this,
                "Updated {NodeName} {Result} {Span}",
                markdownObject.GetType().Name,
                result,
                markdownObject.Span);
        }

        return result;
    }

    /// <summary>
    /// Updates the block with the given inlines and change information.
    /// </summary>
    /// <param name="documentNode"></param>
    /// <param name="markdownObject"></param>
    /// <param name="change"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>true if the block was updated successfully, false if it needs to be removed</returns>
    protected abstract bool UpdateCore(
        DocumentNode documentNode,
        MarkdownObject markdownObject,
        in ObservableStringBuilderChangedEventArgs change,
        CancellationToken cancellationToken);
}
