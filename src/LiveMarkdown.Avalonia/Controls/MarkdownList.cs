using Avalonia;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// A Markdown list with a persistent layout panel and a replaceable outer template.
/// </summary>
public class MarkdownList : MarkdownContentControl
{
    /// <summary>
    /// Defines the <see cref="IsOrdered"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsOrderedProperty =
        AvaloniaProperty.Register<MarkdownList, bool>(nameof(IsOrdered));

    /// <summary>
    /// Gets or sets whether the list uses ordered markers.
    /// </summary>
    public bool IsOrdered
    {
        get => GetValue(IsOrderedProperty);
        set => SetValue(IsOrderedProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IsLoose"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsLooseProperty =
        AvaloniaProperty.Register<MarkdownList, bool>(nameof(IsLoose));

    /// <summary>
    /// Gets or sets whether the list is loose (items separated by blank lines or containing multiple blocks).
    /// </summary>
    public bool IsLoose
    {
        get => GetValue(IsLooseProperty);
        set => SetValue(IsLooseProperty, value);
    }
}
