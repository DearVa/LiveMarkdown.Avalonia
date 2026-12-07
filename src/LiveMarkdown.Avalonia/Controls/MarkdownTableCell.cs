using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// A table cell with content alignment and optional stacked-row metadata independent of its visual structure.
/// </summary>
[PseudoClasses(":stacked", ":first-column", ":first-data-row")]
[TemplatePart(HeaderLabelPartName, typeof(TextBlock), IsRequired = false)]
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter), IsRequired = false)]
public class MarkdownTableCell : MarkdownContentControl
{
    /// <summary>
    /// Gets the template part name for the stacked-row field header label.
    /// </summary>
    public const string HeaderLabelPartName = "PART_HeaderLabel";

    /// <summary>
    /// Gets the template part name for the cell content presenter.
    /// </summary>
    public new const string ContentPresenterPartName = MarkdownContentControl.ContentPresenterPartName;

    /// <summary>
    /// Defines the <see cref="IsHeader"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsHeaderProperty =
        AvaloniaProperty.Register<MarkdownTableCell, bool>(nameof(IsHeader));

    /// <summary>
    /// Gets or sets whether this cell belongs to the header.
    /// </summary>
    public bool IsHeader
    {
        get => GetValue(IsHeaderProperty);
        set => SetValue(IsHeaderProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IsLastRow"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsLastRowProperty =
        AvaloniaProperty.Register<MarkdownTableCell, bool>(nameof(IsLastRow));

    /// <summary>
    /// Gets or sets whether this cell belongs to the last row.
    /// </summary>
    public bool IsLastRow
    {
        get => GetValue(IsLastRowProperty);
        set => SetValue(IsLastRowProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IsLastColumn"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsLastColumnProperty =
        AvaloniaProperty.Register<MarkdownTableCell, bool>(nameof(IsLastColumn));

    /// <summary>
    /// Gets or sets whether this cell reaches the last column.
    /// </summary>
    public bool IsLastColumn
    {
        get => GetValue(IsLastColumnProperty);
        set => SetValue(IsLastColumnProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="HeaderText"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> HeaderTextProperty =
        AvaloniaProperty.Register<MarkdownTableCell, string?>(nameof(HeaderText));

    /// <summary>
    /// Gets or sets the plain column header text shown as a field label when the owning table uses stacked row layout.
    /// </summary>
    public string? HeaderText
    {
        get => GetValue(HeaderTextProperty);
        set => SetValue(HeaderTextProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RowIndex"/> property.
    /// </summary>
    public static readonly StyledProperty<int> RowIndexProperty =
        AvaloniaProperty.Register<MarkdownTableCell, int>(nameof(RowIndex));

    /// <summary>
    /// Gets or sets the zero-based row index of this cell.
    /// </summary>
    public int RowIndex
    {
        get => GetValue(RowIndexProperty);
        set => SetValue(RowIndexProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ColumnIndex"/> property.
    /// </summary>
    public static readonly StyledProperty<int> ColumnIndexProperty =
        AvaloniaProperty.Register<MarkdownTableCell, int>(nameof(ColumnIndex));

    /// <summary>
    /// Gets or sets the zero-based column index of this cell.
    /// </summary>
    public int ColumnIndex
    {
        get => GetValue(ColumnIndexProperty);
        set => SetValue(ColumnIndexProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IsStacked"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsStackedProperty =
        AvaloniaProperty.Register<MarkdownTableCell, bool>(nameof(IsStacked));

    /// <summary>
    /// Gets or sets whether the owning table currently renders in stacked row layout.
    /// </summary>
    public bool IsStacked
    {
        get => GetValue(IsStackedProperty);
        set => SetValue(IsStackedProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IsFirstDataRow"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsFirstDataRowProperty =
        AvaloniaProperty.Register<MarkdownTableCell, bool>(nameof(IsFirstDataRow));

    /// <summary>
    /// Gets or sets whether this cell belongs to the first non-header data row.
    /// </summary>
    public bool IsFirstDataRow
    {
        get => GetValue(IsFirstDataRowProperty);
        set => SetValue(IsFirstDataRowProperty, value);
    }

    /// <summary>
    /// Initializes a new <see cref="MarkdownTableCell"/> instance.
    /// </summary>
    public MarkdownTableCell()
    {
        PseudoClasses.Set(":first-column", ColumnIndex == 0);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IsStackedProperty)
        {
            PseudoClasses.Set(":stacked", IsStacked);
        }
        else if (change.Property == ColumnIndexProperty)
        {
            PseudoClasses.Set(":first-column", ColumnIndex == 0);
        }
        else if (change.Property == IsFirstDataRowProperty)
        {
            PseudoClasses.Set(":first-data-row", IsFirstDataRow);
        }
    }
}
