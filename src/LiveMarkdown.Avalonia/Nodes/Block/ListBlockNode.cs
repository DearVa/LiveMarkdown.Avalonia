using System.Globalization;
using Avalonia.Controls;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Renders a Markdown list and its items in a two-column grid.
/// </summary>
public class ListBlockNode : BlockNode<ListBlock>
{
    /// <summary>
    /// Gets the control that displays the list.
    /// </summary>
    public override Control Control { get; }

    private readonly MarkdownListGrid grid;

    /// <summary>
    /// The proxy that manages the list's marker controls and child item nodes.
    /// </summary>
    protected readonly MarkdownRenderer.BlocksProxy proxy;

    /// <summary>
    /// Initializes a new list block node.
    /// </summary>
    public ListBlockNode()
    {
        grid = new MarkdownListGrid { Classes = { "ListBlock" } };
        proxy = new MarkdownRenderer.BlocksProxy(grid.Children);
        Control = new MarkdownList
        {
            Classes = { "ListBlock" },
            Content = grid
        };
    }

    /// <inheritdoc />
    public override IEnumerable<MarkdownTextBlock> EnumerateTextBlocks()
    {
        for (var i = 0; i < proxy.Count; i++)
        {
            foreach (var textBlock in proxy[i].EnumerateTextBlocks())
            {
                yield return textBlock;
            }
        }
    }

    /// <inheritdoc />
    protected override void ReleaseChildren() => proxy.ReleaseNodes();

    /// <inheritdoc/>
    protected override bool UpdateCore(
        DocumentNode documentNode,
        ListBlock listBlock,
        in ObservableStringBuilderChangedEventArgs change,
        CancellationToken cancellationToken)
    {
        if (listBlock.Count == 0) return false;

        var listControl = (MarkdownList)Control;
        listControl.IsOrdered = listBlock.IsOrdered;
        listControl.IsLoose = listBlock.IsLoose;

        var number = listBlock.IsOrdered &&
            int.TryParse(listBlock.OrderedStart, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedStart)
            ? parsedStart
            : 1;
        for (var i = 0; i < listBlock.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var itemBlock = listBlock[i];
            var isTaskItem = IsTaskListItem(itemBlock);
            var numberIndex = i * 2;
            
            MarkdownListMarker itemControl;
            if (proxy.Count > numberIndex && proxy[numberIndex].Control is MarkdownListMarker existingItemControl)
            {
                // existing item block node, update it
                itemControl = existingItemControl;
            }
            else
            {
                // create a new item block node
                itemControl = new MarkdownListMarker
                {
                    Classes = { listBlock.IsOrdered ? "ListBlockNumber" : "ListBlockBullet" },
                };

                if (proxy.Count > numberIndex)
                {
                    // replace the existing item block node
                    proxy.SetControlAt(numberIndex, itemControl);
                }
                else
                {
                    // add a new item block node
                    proxy.Add(itemControl);
                }
            }

            Grid.SetRow(itemControl, i);
            Grid.SetColumn(itemControl, 0);
            itemControl.IsOrdered = listBlock.IsOrdered;
            itemControl.Number = number++;
            itemControl.Level = (listBlock.Column / 2) % 4;
            itemControl.IsTaskItem = isTaskItem;
            itemControl.Classes.Set("ListBlockNumber", listBlock.IsOrdered);
            itemControl.Classes.Set("ListBlockBullet", !listBlock.IsOrdered);
            itemControl.Classes.Set("TaskListItem", isTaskItem);
            if (!listBlock.IsOrdered)
            {
                itemControl.Classes.EnsureClassName("Level", itemControl.Level);
            }

            // item part
            var itemIndex = i * 2 + 1;
            if (proxy.Count > itemIndex)
            {
                // existing item block node, update it
                var oldItemBlockNode = proxy[itemIndex];

                // if Update returned true, it means the block was updated successfully
                if (oldItemBlockNode.Update(documentNode, itemBlock, change, cancellationToken) is not false) continue;

                // else, remove the old node and create a new one
                var newItemBlockNode = CreateBlockNode(documentNode, itemBlock, change, cancellationToken);
                proxy[itemIndex] = newItemBlockNode;
                Grid.SetRow(newItemBlockNode.Control, i);
                Grid.SetColumn(newItemBlockNode.Control, 1);
            }
            else
            {
                var newItemBlockNode = CreateBlockNode(documentNode, itemBlock, change, cancellationToken);
                proxy.Add(newItemBlockNode);
                Grid.SetRow(newItemBlockNode.Control, i);
                Grid.SetColumn(newItemBlockNode.Control, 1);
            }
        }

        while (proxy.Count > listBlock.Count * 2)
        {
            cancellationToken.ThrowIfCancellationRequested();
            proxy.RemoveAt(proxy.Count - 1);
        }

        return true;
    }

    private static bool IsTaskListItem(Block itemBlock)
    {
        return itemBlock is ListItemBlock { Count: > 0 } listItem &&
            listItem[0] is ParagraphBlock { Inline.FirstChild: TaskList };
    }
}