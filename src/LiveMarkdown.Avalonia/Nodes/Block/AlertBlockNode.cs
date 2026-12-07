using Avalonia.Controls;
using Markdig.Extensions.Alerts;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Renders a Markdig alert block and its child blocks.
/// </summary>
public class AlertBlockNode : ContainerBlockNode<AlertBlock>
{
    /// <summary>
    /// Gets the alert control containing the persistent child blocks.
    /// </summary>
    public override Control Control { get; }

    /// <summary>
    /// Initializes an alert block node.
    /// </summary>
    public AlertBlockNode()
    {
        container.Classes.Add("AlertBlock");
        Control = new MarkdownAlert
        {
            Classes = { "AlertBlock" },
            Content = container
        };
    }

    /// <inheritdoc />
    protected override bool UpdateCore(
        DocumentNode documentNode,
        AlertBlock alertBlock,
        in ObservableStringBuilderChangedEventArgs change,
        CancellationToken cancellationToken)
    {
        ((MarkdownAlert)Control).Kind = alertBlock.Kind.ToString();
        return base.UpdateCore(documentNode, alertBlock, change, cancellationToken);
    }
}
