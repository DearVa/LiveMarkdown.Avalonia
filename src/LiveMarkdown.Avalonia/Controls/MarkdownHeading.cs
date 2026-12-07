using Avalonia;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// A heading with template-independent inline content.
/// </summary>
public class MarkdownHeading : MarkdownContentControl
{
    /// <summary>
    /// Defines the <see cref="Level"/> property.
    /// </summary>
    public static readonly StyledProperty<int> LevelProperty =
        AvaloniaProperty.Register<MarkdownHeading, int>(nameof(Level), 1);

    /// <summary>
    /// Gets or sets the heading level, from one through six.
    /// </summary>
    public int Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }
}
