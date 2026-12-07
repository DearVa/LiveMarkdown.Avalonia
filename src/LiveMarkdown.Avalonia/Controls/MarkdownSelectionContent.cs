using System.Text;
using Avalonia.Controls;
using Avalonia.LogicalTree;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Captures declared text and its inline ownership relationships for one selection operation.
/// </summary>
/// <remarks>
/// Logical ancestry locates already declared blocks within inline placeholders. It never discovers
/// additional text in an embedded control or a template. The snapshot is rebuilt per operation so
/// streaming updates and changes in document order do not require a second persistent document model.
/// </remarks>
internal sealed class MarkdownSelectionContent
{
    private readonly MarkdownTextBlock[] blocks;
    private readonly HashSet<MarkdownTextBlock> nestedBlocks = [];
    private readonly Dictionary<MarkdownTextBlock, List<MarkdownTextBlock>> children = [];

    internal MarkdownSelectionContent(IEnumerable<MarkdownTextBlock> declaredBlocks)
    {
        blocks = [.. declaredBlocks.Distinct()];
        var declared = new HashSet<MarkdownTextBlock>(blocks);
        foreach (var block in blocks)
        {
            foreach (var ancestor in block.GetLogicalAncestors())
            {
                if (ancestor is not MarkdownTextBlock parent || !declared.Contains(parent))
                {
                    continue;
                }

                if (!children.TryGetValue(parent, out var siblings))
                {
                    children.Add(parent, siblings = []);
                }
                siblings.Add(block);
                nestedBlocks.Add(block);
                break;
            }
        }
    }

    internal string GetSelectedText()
    {
        var result = new StringBuilder();
        foreach (var block in blocks)
        {
            if (nestedBlocks.Contains(block))
            {
                continue;
            }

            var selected = GetBlockText(block);
            if (selected.Length == 0)
            {
                continue;
            }
            if (result.Length > 0)
            {
                result.AppendLine();
            }
            result.Append(selected);
        }
        return result.ToString();
    }

    private string GetBlockText(MarkdownTextBlock block)
    {
        return block.GetSelectedText(embedded =>
        {
            if (!children.TryGetValue(block, out var nested))
            {
                return string.Empty;
            }

            var result = new StringBuilder();
            foreach (var child in nested)
            {
                if (IsOwnedBy(embedded, child))
                {
                    result.Append(GetBlockText(child));
                }
            }
            return result.ToString();
        });
    }

    private static bool IsOwnedBy(Control owner, MarkdownTextBlock block)
    {
        for (ILogical? current = block; current is not null; current = current.LogicalParent)
        {
            if (Equals(current, owner))
            {
                return true;
            }
        }
        return false;
    }
}
