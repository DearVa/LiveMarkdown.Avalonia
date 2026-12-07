using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Presents node-owned content inside a replaceable Markdown control template.
/// </summary>
/// <remarks>
/// Content belongs to the control, not to a template part. Replacing a template therefore
/// preserves the child nodes, text selection, and the collections used by streaming updates.
/// Templates should present Content through PART_ContentPresenter.
/// Avalonia owns presenter realization, template caching, and reuse after reattachment.
/// </remarks>
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter), IsRequired = false)]
public class MarkdownContentControl : ContentControl
{
    /// <summary>
    /// Gets the template part name for the content presenter.
    /// </summary>
    public const string ContentPresenterPartName = "PART_ContentPresenter";

    static MarkdownContentControl()
    {
        HorizontalContentAlignmentProperty.OverrideDefaultValue<MarkdownContentControl>(HorizontalAlignment.Stretch);
        VerticalContentAlignmentProperty.OverrideDefaultValue<MarkdownContentControl>(VerticalAlignment.Stretch);
        TemplateProperty.OverrideDefaultValue<MarkdownContentControl>(null);
    }
}
