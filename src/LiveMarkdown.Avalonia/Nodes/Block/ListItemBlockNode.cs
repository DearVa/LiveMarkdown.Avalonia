using Avalonia.Controls;
using Markdig.Syntax;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Renders one item in a Markdown list.
/// </summary>
public class ListItemBlockNode : ContainerBlockNode<ListItemBlock>
{
    /// <summary>
    /// Gets the templated list item containing the persistent child panel.
    /// </summary>
    public override Control Control { get; }

    /// <summary>
    /// Initializes a new list item block node.
    /// </summary>
    public ListItemBlockNode()
    {
        container.Classes.Add("ListItemBlock");
        Control = new MarkdownListItem
        {
            Classes = { "ListItemBlock" },
            Content = container
        };
    }
}
