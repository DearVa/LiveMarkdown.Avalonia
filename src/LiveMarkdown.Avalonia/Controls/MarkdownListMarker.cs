using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// A list marker that can be replaced with text, an icon, or another template.
/// </summary>
[TemplatePart(MarkerPartName, typeof(TextBlock), IsRequired = false)]
public class MarkdownListMarker : MarkdownContentControl
{
    /// <summary>
    /// Gets the template part name for the marker text element.
    /// </summary>
    public const string MarkerPartName = "PART_Marker";

    /// <summary>
    /// Defines the <see cref="IsOrdered"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsOrderedProperty =
        AvaloniaProperty.Register<MarkdownListMarker, bool>(nameof(IsOrdered));

    /// <summary>
    /// Gets or sets whether this marker represents an ordered item.
    /// </summary>
    public bool IsOrdered
    {
        get => GetValue(IsOrderedProperty);
        set => SetValue(IsOrderedProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="Number"/> property.
    /// </summary>
    public static readonly StyledProperty<int> NumberProperty =
        AvaloniaProperty.Register<MarkdownListMarker, int>(nameof(Number), 1);

    /// <summary>
    /// Gets or sets the ordered item number.
    /// </summary>
    public int Number
    {
        get => GetValue(NumberProperty);
        set => SetValue(NumberProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="Level"/> property.
    /// </summary>
    public static readonly StyledProperty<int> LevelProperty =
        AvaloniaProperty.Register<MarkdownListMarker, int>(nameof(Level));

    /// <summary>
    /// Gets or sets the visual nesting level of the marker.
    /// </summary>
    public int Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IsTaskItem"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsTaskItemProperty =
        AvaloniaProperty.Register<MarkdownListMarker, bool>(nameof(IsTaskItem));

    /// <summary>
    /// Gets or sets whether this list item begins with an inline task checkbox.
    /// </summary>
    public bool IsTaskItem
    {
        get => GetValue(IsTaskItemProperty);
        set => SetValue(IsTaskItemProperty, value);
    }
}
