using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace LiveMarkdown.Avalonia;

/// <summary>Owns shared selection state; visual order is captured per operation.</summary>
internal sealed class MarkdownSelectionScope(Visual root)
{
    private static readonly AttachedProperty<MarkdownSelectionScope?> StateProperty =
        AvaloniaProperty.RegisterAttached<MarkdownRenderer, Visual, MarkdownSelectionScope?>("SelectionState");

    private readonly HashSet<MarkdownRenderer> renderers = [];
    private readonly HashSet<MarkdownTextBlock> registeredBlocks = [];
    private MarkdownRenderer? interactionOwner;
    private Dictionary<MarkdownTextBlock, int>? blockIndices;
    private int updateDepth;
    private bool canCopy;

    internal MarkdownTextBlock[]? ActiveBlocks { get; private set; }
    internal (MarkdownTextBlock Block, int Offset)? Anchor { get; set; }

    static MarkdownSelectionScope()
    {
        MarkdownTextBlock.IsSelectionScopeProperty.Changed.AddClassHandler<Visual>((visual, _) =>
        {
            foreach (var descendant in visual.GetSelfAndLogicalDescendants())
            {
                switch (descendant)
                {
                    case MarkdownRenderer renderer:
                        renderer.RefreshSelectionScope();
                        // A renderer can own selected text before any template exists, or
                        // while a replacement template temporarily omits its presenter.
                        foreach (var contentBlock in renderer.EnumerateTextBlocks())
                        {
                            contentBlock.RefreshSelectionScope();
                        }
                        break;
                    case MarkdownTextBlock block:
                        block.RefreshSelectionScope();
                        break;
                }
            }
        });
        Visual.IsVisibleProperty.Changed.AddClassHandler<Visual>((visual, _) =>
        {
            var blocks = EnumerateCommandBlocks(visual, visibleOnly: false).ToHashSet();
            if (visual.FindLogicalAncestorOfType<MarkdownRenderer>() is { } owner)
            {
                blocks.UnionWith(owner.EnumerateTextBlocks());
            }
            foreach (var block in blocks)
            {
                if (block.SelectionScope?.blockIndices?.ContainsKey(block) == true)
                {
                    block.SelectionScope.interactionOwner?.CancelSelectionInteraction();
                }
                block.SelectionScope?.UpdateSelection(block);
            }
        });
        StyledElement.ParentProperty.Changed.AddClassHandler<StyledElement>((element, change) =>
        {
            foreach (var descendant in element.GetSelfAndLogicalDescendants())
            {
                if (descendant is MarkdownRenderer renderer)
                {
                    renderer.ReleaseSelectionScopeIfOutsideRoot();
                    if (change.NewValue is not null)
                    {
                        renderer.RefreshSelectionScope();
                        foreach (var block in renderer.EnumerateTextBlocks())
                        {
                            block.RefreshSelectionScope();
                        }
                    }
                }
                else if (descendant is MarkdownTextBlock text)
                {
                    if (change.NewValue is not null)
                    {
                        text.RefreshSelectionScope();
                    }
                    else if (text.SelectionScope is { } scope && !scope.ContainsContent(text))
                    {
                        text.ReleaseSelectionScope();
                    }
                }
            }
        });
        Visual.VisualParentProperty.Changed.AddClassHandler<Visual>((visual, change) =>
        {
            // Unrooted trees have no detach callbacks, but commands are usable before attachment.
            if (change.OldValue is not Visual) return;

            foreach (var descendant in visual.GetSelfAndLogicalDescendants())
            {
                switch (descendant)
                {
                    case MarkdownRenderer renderer:
                        renderer.ReleaseSelectionScopeIfOutsideRoot();
                        break;
                    case MarkdownTextBlock { SelectionScope: { } scope } block when !scope.Contains(block):
                        block.ReleaseSelectionScope();
                        break;
                }
            }
        });
    }

    internal static MarkdownSelectionScope Get(Visual root)
    {
        if (root.GetValue(StateProperty) is { } scope) return scope;
        scope = new MarkdownSelectionScope(root);
        root.SetValue(StateProperty, scope);
        return scope;
    }

    internal bool Contains(Visual visual)
    {
        for (ILogical? current = visual; current is not null; current = current.LogicalParent)
        {
            if (Equals(current, root))
            {
                return true;
            }
        }
        return false;
    }

    internal bool ContainsContent(MarkdownTextBlock block) =>
        EnumerateCommandBlocks(root, visibleOnly: false).Contains(block);

    internal void Add(MarkdownRenderer renderer)
    {
        renderers.Add(renderer);
        Publish();
        renderer.SetCanCopy(canCopy);
    }

    internal void Remove(MarkdownRenderer renderer)
    {
        EndInteractionFor(renderer);
        renderers.Remove(renderer);
        foreach (var block in renderer.EnumerateTextBlocks())
        {
            if (block.SelectionScope == this && !ContainsContent(block))
            {
                block.ReleaseSelectionScope();
            }
        }
        renderer.SetCanCopy(false);
    }

    internal void UpdateSelection(MarkdownTextBlock block)
    {
        registeredBlocks.Add(block);
        if (canCopy || block.SelectionStart != block.SelectionEnd)
        {
            Publish();
        }
    }

    internal void Remove(MarkdownTextBlock block)
    {
        if (blockIndices?.ContainsKey(block) == true)
        {
            interactionOwner?.CancelSelectionInteraction();
        }
        registeredBlocks.Remove(block);
        Publish();
    }

    internal string GetSelectedText() =>
        new MarkdownSelectionContent(EnumerateCommandBlocks(root)).GetSelectedText();

    private static bool IsContentVisible(ILogical logical)
    {
        // Template parts are not content ancestors. Hiding a content wrapper still excludes
        // its text, but omitting a presenter does not change the document command boundary.
        for (var current = logical; current is not null; current = current.LogicalParent)
        {
            if (current is Visual { IsVisible: false })
            {
                return false;
            }
        }
        return true;
    }

    internal void ReleaseRemovedContent()
    {
        // Unrealized text has no visual detach event when its owning node is removed.
        using var update = BeginUpdate();
        foreach (var block in registeredBlocks.ToArray())
        {
            if (!ContainsContent(block))
            {
                block.ReleaseSelectionScope();
            }
        }
    }

    private static IEnumerable<MarkdownTextBlock> EnumerateCommandBlocks(ILogical logical, bool visibleOnly = true)
    {
        if (visibleOnly && !IsContentVisible(logical))
        {
            yield break;
        }

        if (logical is MarkdownRenderer renderer)
        {
            // A renderer is an explicit boundary. Never descend into its content or template
            // looking for extra text; custom nodes and renderers declare their document text.
            foreach (var block in renderer.EnumerateTextBlocks().Distinct())
            {
                if (!visibleOnly || IsContentVisible(block))
                {
                    yield return block;
                }
            }
            yield break;
        }

        // Preserve standalone text controls in an explicitly marked shared scope. Traversal
        // outside renderers follows content ownership, so unrealized wrappers are transparent.
        if (logical is MarkdownTextBlock textBlock)
        {
            yield return textBlock;
        }
        foreach (var child in logical.LogicalChildren)
        {
            foreach (var block in EnumerateCommandBlocks(child, visibleOnly))
            {
                yield return block;
            }
        }
    }

    private MarkdownTextBlock[] GetCommandBlocks()
    {
        MarkdownTextBlock[] blocks = [.. EnumerateCommandBlocks(root).Distinct()];
        foreach (var block in blocks)
        {
            block.RefreshSelectionScope();
        }
        return blocks;
    }

    private MarkdownTextBlock[] GetVisibleBlocks()
    {
        MarkdownTextBlock[] blocks = [.. MarkdownRenderer.GetVisibleMarkdownTextBlockDescendants(root)];
        // Pointer interaction keeps realized visual order; document commands use declarations.
        foreach (var block in blocks)
        {
            if (block.SelectionScope != this) block.RefreshSelectionScope();
        }
        return blocks;
    }

    internal void BeginInteraction(MarkdownRenderer owner)
    {
        interactionOwner?.CancelSelectionInteraction();
        ActiveBlocks = GetVisibleBlocks();
        blockIndices = new Dictionary<MarkdownTextBlock, int>(ActiveBlocks.Length);
        for (var i = 0; i < ActiveBlocks.Length; i++) blockIndices.Add(ActiveBlocks[i], i);
        interactionOwner = owner;
    }

    internal void EndInteractionFor(MarkdownRenderer owner)
    {
        if (interactionOwner != owner) return;
        interactionOwner = null;
        ActiveBlocks = null;
        blockIndices = null;
        Anchor = null;
    }

    // -----------------------------------------------------------------------
    // Core Logic: Selection Range Calculation
    // -----------------------------------------------------------------------

    internal void UpdateRange((MarkdownTextBlock Block, int Offset) anchor, (MarkdownTextBlock Block, int Offset) focus)
    {
        if (ActiveBlocks == null) return;
        using var update = BeginUpdate();

        var (startNode, endNode) = OrderPositions(anchor, focus);

        foreach (var block in ActiveBlocks)
        {
            var selectionStart = GetEffectiveStart(block, startNode);
            var selectionEnd = GetEffectiveEnd(block, endNode);

            if (selectionStart < selectionEnd)
            {
                block.SetCurrentValue(SelectableTextBlock.SelectionStartProperty, selectionStart);
                block.SetCurrentValue(SelectableTextBlock.SelectionEndProperty, selectionEnd);
            }
            else
            {
                block.ClearSelection();
            }
        }
    }

    private int GetEffectiveStart(MarkdownTextBlock block, (MarkdownTextBlock Block, int Offset) startNode)
    {
        if (block == startNode.Block) return startNode.Offset;

        // If block contains startNode (Parent of Start)
        var pIndex = GetPlaceholderIndex(block, startNode.Block);
        if (pIndex != -1) return pIndex + 1;

        // If startNode contains block (Child of Start)
        var parentIndex = GetPlaceholderIndex(startNode.Block, block);
        if (parentIndex != -1)
        {
            // If start is before the placeholder for this block, then this block is fully after start.
            if (startNode.Offset <= parentIndex) return 0;

            // If start is after the placeholder, this block is fully before start.
            return block.EscapedTextLength;
        }

        // Unrelated
        return ComparePositions(block, 0, startNode.Block, startNode.Offset) >= 0
            ? 0
            : block.EscapedTextLength;
    }

    private int GetEffectiveEnd(MarkdownTextBlock block, (MarkdownTextBlock Block, int Offset) endNode)
    {
        if (block == endNode.Block) return endNode.Offset;

        // If block contains endNode (Parent of End)
        var pIndex = GetPlaceholderIndex(block, endNode.Block);
        if (pIndex != -1) return pIndex;

        // If endNode contains block (Child of End)
        var parentIndex = GetPlaceholderIndex(endNode.Block, block);
        if (parentIndex != -1)
        {
            // If end is after the placeholder, this block is fully before end.
            return endNode.Offset > parentIndex
                ? block.EscapedTextLength
                // If end is before the placeholder, this block is fully after end.
                : 0;
        }

        // Unrelated
        var textLength = block.EscapedTextLength;
        return ComparePositions(block, textLength, endNode.Block, endNode.Offset) <= 0 ? textLength : 0;
    }

    private ((MarkdownTextBlock Block, int Offset) Start, (MarkdownTextBlock Block, int Offset) End) OrderPositions(
        (MarkdownTextBlock Block, int Offset) a,
        (MarkdownTextBlock Block, int Offset) b)
        => ComparePositions(a.Block, a.Offset, b.Block, b.Offset) <= 0 ? (a, b) : (b, a);

    private int ComparePositions(MarkdownTextBlock blockA, int offsetA, MarkdownTextBlock blockB, int offsetB)
    {
        if (blockA == blockB) return offsetA.CompareTo(offsetB);

        // Check hierarchy
        // If A contains B
        var placeholderInA = GetPlaceholderIndex(blockA, blockB);
        if (placeholderInA != -1)
        {
            return offsetA <= placeholderInA ? -1 : 1;
        }

        // If B contains A
        var placeholderInB = GetPlaceholderIndex(blockB, blockA);
        if (placeholderInB != -1)
        {
            return offsetB <= placeholderInB ? 1 : -1;
        }

        // Fallback to list index
        var idxA = blockIndices![blockA];
        var idxB = blockIndices![blockB];
        return idxA.CompareTo(idxB);
    }

    private static int GetPlaceholderIndex(MarkdownTextBlock parent, MarkdownTextBlock child)
    {
        if (parent.Inlines == null) return -1;

        var currentOffset = 0;
        if (parent.Inlines.Any(ProcessInlineOffset))
        {
            return currentOffset;
        }

        return -1;

        // Helper to process inlines recursively
        // returns true if child found
        bool ProcessInlineOffset(Inline inline)
        {
            switch (inline)
            {
                case InlineUIContainer { Child: Visual childVisual } when IsVisualAncestor(childVisual, child):
                    return true;
                case InlineUIContainer:
                    currentOffset++;
                    break;
                case Run run:
                    currentOffset += run.Text?.Length ?? 0;
                    break;
                case LineBreak:
                    currentOffset += Environment.NewLine.Length;
                    break;
                case Span span:
                {
                    if (span.Inlines.Any(ProcessInlineOffset)) return true;
                    break;
                }
            }

            return false;
        }
    }

    private static bool IsVisualAncestor(Visual? ancestor, Visual? target)
    {
        while (target != null)
        {
            if (target == ancestor) return true;
            target = target.GetVisualParent();
        }
        return false;
    }

    internal void SelectAll()
    {
        using var update = BeginUpdate();
        foreach (var block in GetCommandBlocks()) block.SelectAll();
    }

    internal void ClearSelection()
    {
        using var update = BeginUpdate();
        // Clear declared content even when hidden or not presented. Decorations can retain
        // their independent local selection; they are not part of a document command.
        var blocks = EnumerateCommandBlocks(root, visibleOnly: false).Distinct().ToArray();
        foreach (var block in blocks)
        {
            block.ClearSelection();
        }
    }

    internal Update BeginUpdate()
    {
        updateDepth++;
        return new Update(this);
    }

    private void Publish()
    {
        if (updateDepth != 0) return;
        // Use the same projection as SelectedText, including nested de-duplication and the
        // possibility that a selected placeholder has no declared textual representation.
        var value = GetSelectedText().Length != 0;
        if (canCopy == value) return;
        canCopy = value;
        foreach (var renderer in renderers) renderer.SetCanCopy(value);
    }

    internal readonly struct Update(MarkdownSelectionScope scope) : IDisposable
    {
        public void Dispose()
        {
            scope.updateDepth--;
            scope.Publish();
        }
    }
}
