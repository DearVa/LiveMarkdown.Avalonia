using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// An alert whose kind and body are available to application templates.
/// </summary>
[PseudoClasses(":note", ":tip", ":important", ":warning", ":caution")]
public class MarkdownAlert : MarkdownContentControl
{
    /// <summary>
    /// Defines the <see cref="Kind"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> KindProperty =
        AvaloniaProperty.Register<MarkdownAlert, string?>(nameof(Kind));

    /// <summary>
    /// Gets or sets the alert kind supplied by Markdown, such as NOTE or WARNING.
    /// </summary>
    public string? Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == KindProperty)
        {
            var kind = Kind?.Trim().ToUpperInvariant();
            PseudoClasses.Set(":note", kind == "NOTE");
            PseudoClasses.Set(":tip", kind == "TIP");
            PseudoClasses.Set(":important", kind == "IMPORTANT");
            PseudoClasses.Set(":warning", kind == "WARNING");
            PseudoClasses.Set(":caution", kind == "CAUTION");
        }
    }
}
