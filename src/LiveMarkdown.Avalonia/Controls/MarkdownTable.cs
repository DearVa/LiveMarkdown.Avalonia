using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Specifies how a <see cref="MarkdownTable"/> presents its rows and columns.
/// </summary>
public enum MarkdownTableLayoutMode
{
    /// <summary>
    /// Chooses automatically between matrix and stacked-row presentation based on available width and table structure.
    /// </summary>
    Auto,

    /// <summary>
    /// Displays the table as a classic column-and-row matrix.
    /// </summary>
    Table,

    /// <summary>
    /// Displays each data row as a vertical record with column header labels.
    /// </summary>
    Stacked
}

/// <summary>
/// A table whose scrolling, layout-mode switching, and outer decoration are supplied by its template.
/// </summary>
[PseudoClasses(":stacked", ":table", ":can-stack")]
[TemplatePart(ScrollViewerPartName, typeof(ScrollViewer), IsRequired = false)]
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter), IsRequired = false)]
[TemplatePart(TableViewButtonPartName, typeof(Button), IsRequired = false)]
[TemplatePart(StackedViewButtonPartName, typeof(Button), IsRequired = false)]
[TemplatePart(ToggleLayoutModeButtonPartName, typeof(Button), IsRequired = false)]
[TemplatePart(ExpandButtonPartName, typeof(Button), IsRequired = false)]
public class MarkdownTable : MarkdownContentControl
{
    /// <summary>
    /// Gets the template part name for the optional horizontal/vertical scroll viewer.
    /// </summary>
    public const string ScrollViewerPartName = "PART_ScrollViewer";

    /// <summary>
    /// Gets the template part name for the table content presenter.
    /// </summary>
    public new const string ContentPresenterPartName = MarkdownContentControl.ContentPresenterPartName;

    /// <summary>
    /// Gets the template part name for the matrix view selection button.
    /// </summary>
    public const string TableViewButtonPartName = "PART_TableViewButton";

    /// <summary>
    /// Gets the template part name for the stacked-row view selection button.
    /// </summary>
    public const string StackedViewButtonPartName = "PART_StackedViewButton";

    /// <summary>
    /// Gets the template part name for the layout-mode toggle button.
    /// </summary>
    public const string ToggleLayoutModeButtonPartName = "PART_ToggleLayoutModeButton";

    /// <summary>
    /// Gets the template part name for the expand action button.
    /// </summary>
    public const string ExpandButtonPartName = "PART_ExpandButton";

    private const double AutoSwitchHysteresis = 24.0;

    /// <summary>
    /// Defines the <see cref="HorizontalScrollBarVisibility"/> property.
    /// </summary>
    public static readonly StyledProperty<ScrollBarVisibility> HorizontalScrollBarVisibilityProperty =
        AvaloniaProperty.Register<MarkdownTable, ScrollBarVisibility>(nameof(HorizontalScrollBarVisibility), ScrollBarVisibility.Auto);

    /// <summary>
    /// Gets or sets the horizontal scrolling policy used by the default template.
    /// </summary>
    public ScrollBarVisibility HorizontalScrollBarVisibility
    {
        get => GetValue(HorizontalScrollBarVisibilityProperty);
        set => SetValue(HorizontalScrollBarVisibilityProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="VerticalScrollBarVisibility"/> property.
    /// </summary>
    public static readonly StyledProperty<ScrollBarVisibility> VerticalScrollBarVisibilityProperty =
        AvaloniaProperty.Register<MarkdownTable, ScrollBarVisibility>(nameof(VerticalScrollBarVisibility));

    /// <summary>
    /// Gets or sets the vertical scrolling policy used by the default template.
    /// </summary>
    public ScrollBarVisibility VerticalScrollBarVisibility
    {
        get => GetValue(VerticalScrollBarVisibilityProperty);
        set => SetValue(VerticalScrollBarVisibilityProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LayoutMode"/> property.
    /// </summary>
    public static readonly StyledProperty<MarkdownTableLayoutMode> LayoutModeProperty =
        AvaloniaProperty.Register<MarkdownTable, MarkdownTableLayoutMode>(nameof(LayoutMode), MarkdownTableLayoutMode.Table);

    /// <summary>
    /// Gets or sets the requested layout mode (<see cref="MarkdownTableLayoutMode.Auto"/>, <see cref="MarkdownTableLayoutMode.Table"/>, or <see cref="MarkdownTableLayoutMode.Stacked"/>).
    /// </summary>
    public MarkdownTableLayoutMode LayoutMode
    {
        get => GetValue(LayoutModeProperty);
        set => SetValue(LayoutModeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MaxColumnWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MaxColumnWidthProperty =
        AvaloniaProperty.Register<MarkdownTable, double>(nameof(MaxColumnWidth), double.PositiveInfinity);

    /// <summary>
    /// Gets or sets the maximum width applied when measuring single-column cells in matrix mode.
    /// </summary>
    public double MaxColumnWidth
    {
        get => GetValue(MaxColumnWidthProperty);
        set => SetValue(MaxColumnWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="StretchColumnsToFit"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> StretchColumnsToFitProperty =
        AvaloniaProperty.Register<MarkdownTable, bool>(nameof(StretchColumnsToFit));

    /// <summary>
    /// Gets or sets whether matrix columns expand proportionally to fill the table viewport when narrower than the container.
    /// </summary>
    public bool StretchColumnsToFit
    {
        get => GetValue(StretchColumnsToFitProperty);
        set => SetValue(StretchColumnsToFitProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="EffectiveLayoutMode"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownTable, MarkdownTableLayoutMode> EffectiveLayoutModeProperty =
        AvaloniaProperty.RegisterDirect<MarkdownTable, MarkdownTableLayoutMode>(
            nameof(EffectiveLayoutMode),
            o => o.EffectiveLayoutMode);

    /// <summary>
    /// Gets the resolved layout mode currently displayed (<see cref="MarkdownTableLayoutMode.Table"/> or <see cref="MarkdownTableLayoutMode.Stacked"/>).
    /// </summary>
    public MarkdownTableLayoutMode EffectiveLayoutMode
    {
        get => _effectiveLayoutMode;
        private set
        {
            if (SetAndRaise(EffectiveLayoutModeProperty, ref _effectiveLayoutMode, value))
            {
                RaisePropertyChanged(EffectiveHorizontalScrollBarVisibilityProperty,
                    value == MarkdownTableLayoutMode.Stacked ? HorizontalScrollBarVisibility : ScrollBarVisibility.Disabled,
                    EffectiveHorizontalScrollBarVisibility);
                ApplyEffectiveLayoutToGrid();
            }
        }
    }

    /// <summary>
    /// Defines the <see cref="EffectiveHorizontalScrollBarVisibility"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownTable, ScrollBarVisibility> EffectiveHorizontalScrollBarVisibilityProperty =
        AvaloniaProperty.RegisterDirect<MarkdownTable, ScrollBarVisibility>(
            nameof(EffectiveHorizontalScrollBarVisibility),
            o => o.EffectiveHorizontalScrollBarVisibility);

    /// <summary>
    /// Gets the horizontal scroll bar visibility suited for the current <see cref="EffectiveLayoutMode"/>.
    /// </summary>
    public ScrollBarVisibility EffectiveHorizontalScrollBarVisibility =>
        EffectiveLayoutMode == MarkdownTableLayoutMode.Stacked
            ? ScrollBarVisibility.Disabled
            : HorizontalScrollBarVisibility;

    /// <summary>
    /// Defines the <see cref="ColumnCount"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownTable, int> ColumnCountProperty =
        AvaloniaProperty.RegisterDirect<MarkdownTable, int>(nameof(ColumnCount), o => o.ColumnCount);

    /// <summary>
    /// Gets the number of columns in the table.
    /// </summary>
    public int ColumnCount
    {
        get => _columnCount;
        private set => SetAndRaise(ColumnCountProperty, ref _columnCount, value);
    }

    /// <summary>
    /// Defines the <see cref="RowCount"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownTable, int> RowCountProperty =
        AvaloniaProperty.RegisterDirect<MarkdownTable, int>(nameof(RowCount), o => o.RowCount);

    /// <summary>
    /// Gets the total number of rows (including the header row) in the table.
    /// </summary>
    public int RowCount
    {
        get => _rowCount;
        private set => SetAndRaise(RowCountProperty, ref _rowCount, value);
    }

    /// <summary>
    /// Defines the <see cref="DataRowCount"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownTable, int> DataRowCountProperty =
        AvaloniaProperty.RegisterDirect<MarkdownTable, int>(nameof(DataRowCount), o => o.DataRowCount);

    /// <summary>
    /// Gets the number of non-header data rows in the table.
    /// </summary>
    public int DataRowCount
    {
        get => _dataRowCount;
        private set => SetAndRaise(DataRowCountProperty, ref _dataRowCount, value);
    }

    /// <summary>
    /// Defines the <see cref="CanUseStackedLayout"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownTable, bool> CanUseStackedLayoutProperty =
        AvaloniaProperty.RegisterDirect<MarkdownTable, bool>(nameof(CanUseStackedLayout), o => o.CanUseStackedLayout);

    /// <summary>
    /// Gets whether stacked-row layout is applicable to this table.
    /// </summary>
    public bool CanUseStackedLayout
    {
        get => _canUseStackedLayout;
        private set => SetAndRaise(CanUseStackedLayoutProperty, ref _canUseStackedLayout, value);
    }

    /// <summary>
    /// Defines the <see cref="IsNumericMatrix"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownTable, bool> IsNumericMatrixProperty =
        AvaloniaProperty.RegisterDirect<MarkdownTable, bool>(nameof(IsNumericMatrix), o => o.IsNumericMatrix);

    /// <summary>
    /// Gets whether the table is predominantly a numeric/metric matrix that benefits from staying in matrix layout by default.
    /// </summary>
    public bool IsNumericMatrix
    {
        get => _isNumericMatrix;
        private set => SetAndRaise(IsNumericMatrixProperty, ref _isNumericMatrix, value);
    }

    /// <summary>
    /// Defines the <see cref="Source"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownTable, string?> SourceProperty =
        AvaloniaProperty.RegisterDirect<MarkdownTable, string?>(nameof(Source), o => o.Source);

    /// <summary>
    /// Gets the Markdown source text of this table.
    /// </summary>
    public string? Source
    {
        get => _source;
        private set => SetAndRaise(SourceProperty, ref _source, value);
    }

    /// <summary>
    /// Identifies the <see cref="ExpandRequested"/> routed event.
    /// </summary>
    public static readonly RoutedEvent<RoutedEventArgs> ExpandRequestedEvent =
        RoutedEvent.Register<MarkdownTable, RoutedEventArgs>(nameof(ExpandRequested), RoutingStrategies.Bubble);

    /// <summary>
    /// Raised when a template expand button requests opening the table in a dedicated reader surface.
    /// </summary>
    public event EventHandler<RoutedEventArgs>? ExpandRequested
    {
        add => AddHandler(ExpandRequestedEvent, value);
        remove => RemoveHandler(ExpandRequestedEvent, value);
    }

    private MarkdownTableLayoutMode _effectiveLayoutMode = MarkdownTableLayoutMode.Table;
    private int _columnCount;
    private int _rowCount;
    private int _dataRowCount;
    private bool _hasSpans;
    private bool _canUseStackedLayout;
    private bool _isNumericMatrix;
    private string? _source;
    private double _lastAvailableWidth = double.PositiveInfinity;

    /// <summary>
    /// Initializes a new <see cref="MarkdownTable"/> instance.
    /// </summary>
    public MarkdownTable()
    {
        PseudoClasses.Set(":table", true);
        AddHandler(Button.ClickEvent, HandleTemplateButtonClick, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>
    /// Updates structural and source metadata computed by a table node and refreshes layout state.
    /// </summary>
    /// <param name="columnCount">The number of columns in the table.</param>
    /// <param name="rowCount">The total number of rows, including headers.</param>
    /// <param name="dataRowCount">The number of non-header data rows.</param>
    /// <param name="hasSpans">Whether any cell spans multiple rows or columns.</param>
    /// <param name="isNumericMatrix">Whether the table is predominantly a numeric/metric matrix.</param>
    /// <param name="source">The Markdown source text of the table, if available.</param>
    public void UpdateMetadata(
        int columnCount,
        int rowCount,
        int dataRowCount,
        bool hasSpans,
        bool isNumericMatrix,
        string? source)
    {
        ColumnCount = columnCount;
        RowCount = rowCount;
        DataRowCount = dataRowCount;
        _hasSpans = hasSpans;
        CanUseStackedLayout = columnCount >= 2 && dataRowCount >= 1 && !hasSpans;
        IsNumericMatrix = isNumericMatrix;
        Source = source;

        PseudoClasses.Set(":can-stack", CanUseStackedLayout);
        UpdateEffectiveLayoutMode(_lastAvailableWidth);
        ApplyGridProperties();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ContentProperty ||
            change.Property == MaxColumnWidthProperty ||
            change.Property == StretchColumnsToFitProperty)
        {
            ApplyGridProperties();
        }

        if (change.Property == LayoutModeProperty ||
            change.Property == ContentProperty ||
            change.Property == MaxColumnWidthProperty)
        {
            UpdateEffectiveLayoutMode(_lastAvailableWidth);
        }
        else if (change.Property == HorizontalScrollBarVisibilityProperty &&
                 EffectiveLayoutMode == MarkdownTableLayoutMode.Table)
        {
            var oldValue = change.GetOldValue<ScrollBarVisibility>();
            var newValue = change.GetNewValue<ScrollBarVisibility>();
            RaisePropertyChanged(EffectiveHorizontalScrollBarVisibilityProperty, oldValue, newValue);
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        _lastAvailableWidth = availableSize.Width;
        ApplyGridProperties();

        if (Content is MarkdownTableGrid grid && double.IsFinite(availableSize.Width))
        {
            var horizontalChrome = BorderThickness.Left + BorderThickness.Right + Padding.Left + Padding.Right;
            grid.MatrixViewportWidth = Math.Max(0, availableSize.Width - horizontalChrome);
        }
        else if (Content is MarkdownTableGrid unstretchedGrid)
        {
            unstretchedGrid.MatrixViewportWidth = double.PositiveInfinity;
        }

        UpdateEffectiveLayoutMode(availableSize.Width);
        return base.MeasureOverride(availableSize);
    }

    private void ApplyGridProperties()
    {
        if (Content is not MarkdownTableGrid grid) return;

        grid.MaxColumnWidth = MaxColumnWidth;
        grid.StretchColumnsToFit = StretchColumnsToFit;
        ApplyEffectiveLayoutToGrid();
    }

    private void UpdateEffectiveLayoutMode(double availableWidth)
    {
        MarkdownTableLayoutMode resolved;
        switch (LayoutMode)
        {
            case MarkdownTableLayoutMode.Table:
                resolved = MarkdownTableLayoutMode.Table;
                break;
            case MarkdownTableLayoutMode.Stacked:
                resolved = DataRowCount >= 1 && !_hasSpans
                    ? MarkdownTableLayoutMode.Stacked
                    : MarkdownTableLayoutMode.Table;
                break;
            default:
                resolved = ResolveAutoLayoutMode(availableWidth);
                break;
        }

        EffectiveLayoutMode = resolved;
    }

    /// <summary>
    /// Resolves the effective layout mode when <see cref="LayoutMode"/> is <see cref="MarkdownTableLayoutMode.Auto"/>.
    /// </summary>
    /// <param name="availableWidth">The available width passed during measure.</param>
    /// <returns>The resolved layout mode (<see cref="MarkdownTableLayoutMode.Table"/> or <see cref="MarkdownTableLayoutMode.Stacked"/>).</returns>
    protected virtual MarkdownTableLayoutMode ResolveAutoLayoutMode(double availableWidth)
    {
        if (!CanUseStackedLayout ||
            IsNumericMatrix ||
            !double.IsFinite(availableWidth) ||
            availableWidth <= 0 ||
            Content is not MarkdownTableGrid grid)
        {
            return MarkdownTableLayoutMode.Table;
        }

        var chromeWidth = BorderThickness.Left + BorderThickness.Right + Padding.Left + Padding.Right;
        var viewportWidth = Math.Max(0, availableWidth - chromeWidth);
        if (viewportWidth <= 0)
        {
            return MarkdownTableLayoutMode.Table;
        }

        var naturalWidth = grid.MeasureNaturalMatrixWidth();
        if (naturalWidth <= 0)
        {
            return MarkdownTableLayoutMode.Table;
        }

        var overflowMultiplier = ColumnCount >= 3 ? 1.05 : 1.25;
        var baseThreshold = viewportWidth * overflowMultiplier;

        if (EffectiveLayoutMode == MarkdownTableLayoutMode.Stacked)
        {
            // Require clear room before flipping back to matrix while resizing.
            return naturalWidth > baseThreshold - AutoSwitchHysteresis
                ? MarkdownTableLayoutMode.Stacked
                : MarkdownTableLayoutMode.Table;
        }

        return naturalWidth > baseThreshold + AutoSwitchHysteresis
            ? MarkdownTableLayoutMode.Stacked
            : MarkdownTableLayoutMode.Table;
    }

    private void ApplyEffectiveLayoutToGrid()
    {
        var isStacked = EffectiveLayoutMode == MarkdownTableLayoutMode.Stacked;
        PseudoClasses.Set(":stacked", isStacked);
        PseudoClasses.Set(":table", !isStacked);

        if (Content is not MarkdownTableGrid grid) return;

        grid.IsStacked = isStacked;
        foreach (var child in grid.Children)
        {
            if (child is MarkdownTableCell cell)
            {
                cell.IsStacked = isStacked;
            }
        }
    }

    private void HandleTemplateButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button button || button.TemplatedParent != this)
        {
            return;
        }

        switch (button.Name)
        {
            case TableViewButtonPartName:
                SetCurrentValue(LayoutModeProperty, MarkdownTableLayoutMode.Table);
                e.Handled = true;
                break;
            case StackedViewButtonPartName:
                SetCurrentValue(LayoutModeProperty, MarkdownTableLayoutMode.Stacked);
                e.Handled = true;
                break;
            case ToggleLayoutModeButtonPartName:
                var next = EffectiveLayoutMode == MarkdownTableLayoutMode.Stacked
                    ? MarkdownTableLayoutMode.Table
                    : MarkdownTableLayoutMode.Stacked;
                SetCurrentValue(LayoutModeProperty, next);
                e.Handled = true;
                break;
            case ExpandButtonPartName:
                RaiseEvent(new RoutedEventArgs(ExpandRequestedEvent, this));
                e.Handled = true;
                break;
        }
    }
}
