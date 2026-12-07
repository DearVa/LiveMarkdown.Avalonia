using Avalonia;
using Avalonia.Controls;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// A robust, crash-free panel designed for Markdown tables supporting both matrix and stacked-row layouts.
/// Automatically infers rows, columns, and spans from children's Grid attached properties.
/// </summary>
public class MarkdownTableGrid : Panel
{
    private readonly Dictionary<int, double> _rowHeights = new();
    private readonly Dictionary<int, double> _colWidths = new();
    private readonly Dictionary<int, List<Control>> _stackedRows = new();

    /// <summary>
    /// Defines the <see cref="ColumnSpacing"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ColumnSpacingProperty =
        AvaloniaProperty.Register<MarkdownTableGrid, double>(nameof(ColumnSpacing));

    /// <summary>
    /// Gets or sets the spacing between columns.
    /// </summary>
    public double ColumnSpacing
    {
        get => GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RowSpacing"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RowSpacingProperty =
        AvaloniaProperty.Register<MarkdownTableGrid, double>(nameof(RowSpacing));

    /// <summary>
    /// Gets or sets the spacing between rows.
    /// </summary>
    public double RowSpacing
    {
        get => GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="IsStacked"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsStackedProperty =
        AvaloniaProperty.Register<MarkdownTableGrid, bool>(nameof(IsStacked));

    /// <summary>
    /// Gets or sets whether the grid arranges non-header cells as vertical stacked rows.
    /// </summary>
    public bool IsStacked
    {
        get => GetValue(IsStackedProperty);
        set => SetValue(IsStackedProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MaxColumnWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MaxColumnWidthProperty =
        AvaloniaProperty.Register<MarkdownTableGrid, double>(nameof(MaxColumnWidth), double.PositiveInfinity);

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
        AvaloniaProperty.Register<MarkdownTableGrid, bool>(nameof(StretchColumnsToFit));

    /// <summary>
    /// Gets or sets whether columns expand proportionally to fill the available viewport width when narrower than the viewport.
    /// </summary>
    public bool StretchColumnsToFit
    {
        get => GetValue(StretchColumnsToFitProperty);
        set => SetValue(StretchColumnsToFitProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RecordSpacing"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RecordSpacingProperty =
        AvaloniaProperty.Register<MarkdownTableGrid, double>(nameof(RecordSpacing));

    /// <summary>
    /// Gets or sets the vertical spacing between stacked row groups when <see cref="IsStacked"/> is enabled.
    /// </summary>
    public double RecordSpacing
    {
        get => GetValue(RecordSpacingProperty);
        set => SetValue(RecordSpacingProperty, value);
    }

    /// <summary>
    /// Gets or sets the viewport width hint used when matrix mode measures inside a horizontally unbounded scroll viewer.
    /// </summary>
    public double MatrixViewportWidth
    {
        get;
        set
        {
            if (Math.Abs(field - value) <= 0.5) return;
            field = value;
            if (!IsStacked && StretchColumnsToFit)
            {
                InvalidateMeasure();
            }
        }
    } = double.PositiveInfinity;

    static MarkdownTableGrid()
    {
        AffectsMeasure<MarkdownTableGrid>(
            ColumnSpacingProperty,
            RowSpacingProperty,
            IsStackedProperty,
            MaxColumnWidthProperty,
            StretchColumnsToFitProperty,
            RecordSpacingProperty);
    }

    /// <summary>
    /// Estimates the natural unstretched matrix width of the table using <see cref="MaxColumnWidth"/>.
    /// </summary>
    /// <returns>The estimated natural matrix width in device-independent pixels.</returns>
    public double MeasureNaturalMatrixWidth()
    {
        if (Children.Count == 0) return 0;

        var savedStacked = new List<(MarkdownTableCell Cell, bool WasStacked)>();
        foreach (var child in Children)
        {
            if (child is MarkdownTableCell { IsStacked: true } cell)
            {
                savedStacked.Add((cell, true));
                cell.IsStacked = false;
            }
        }

        try
        {
            MeasureMatrixColumns(new Dictionary<int, double>(), new Dictionary<int, double>(), out var totalWidth, out _);
            return totalWidth;
        }
        finally
        {
            foreach (var (cell, wasStacked) in savedStacked)
            {
                cell.IsStacked = wasStacked;
            }
        }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        _rowHeights.Clear();
        _colWidths.Clear();
        _stackedRows.Clear();

        if (Children.Count == 0) return new Size();

        if (IsStacked)
        {
            return MeasureStacked(availableSize);
        }

        MeasureMatrixColumns(_colWidths, _rowHeights, out var totalWidth, out var totalHeight);

        var targetWidth = double.IsFinite(availableSize.Width)
            ? availableSize.Width
            : MatrixViewportWidth;

        if (StretchColumnsToFit &&
            double.IsFinite(targetWidth) &&
            targetWidth > totalWidth &&
            totalWidth > 0 &&
            _colWidths.Count > 0)
        {
            var extra = targetWidth - totalWidth;
            var currentColsWidth = _colWidths.Values.Sum();
            if (currentColsWidth > 0)
            {
                var keys = _colWidths.Keys.ToList();
                foreach (var key in keys)
                {
                    _colWidths[key] += extra * (_colWidths[key] / currentColsWidth);
                }

                totalWidth = targetWidth;
            }
        }

        return new Size(totalWidth, totalHeight);
    }

    private void MeasureMatrixColumns(
        Dictionary<int, double> colWidths,
        Dictionary<int, double> rowHeights,
        out double totalWidth,
        out double totalHeight)
    {
        rowHeights.Clear();
        colWidths.Clear();

        var maxColWidth = MaxColumnWidth > 0 && double.IsFinite(MaxColumnWidth)
            ? MaxColumnWidth
            : double.PositiveInfinity;

        // Pass 1: Measure all children with MaxColumnWidth constraint so wide cells wrap cleanly.
        foreach (var child in Children)
        {
            if (child == null) continue;
            var colSpan = Math.Max(1, Grid.GetColumnSpan(child));
            var constraint = colSpan == 1
                ? new Size(maxColWidth, double.PositiveInfinity)
                : new Size(double.PositiveInfinity, double.PositiveInfinity);
            child.Measure(constraint);
        }

        // Pass 2: Calculate sizes for single-cell elements (Span == 1)
        foreach (var child in Children)
        {
            if (child == null) continue;

            var row = Grid.GetRow(child);
            var col = Grid.GetColumn(child);
            var rowSpan = Math.Max(1, Grid.GetRowSpan(child));
            var colSpan = Math.Max(1, Grid.GetColumnSpan(child));

            var desiredSize = child.DesiredSize;

            if (rowSpan == 1)
            {
                if (rowHeights.TryGetValue(row, out var h)) rowHeights[row] = Math.Max(h, desiredSize.Height);
                else rowHeights[row] = desiredSize.Height;
            }

            if (colSpan == 1)
            {
                if (colWidths.TryGetValue(col, out var w)) colWidths[col] = Math.Max(w, desiredSize.Width);
                else colWidths[col] = desiredSize.Width;
            }
        }

        // Pass 3: Distribute extra space required by multi-cell elements (Span > 1)
        foreach (var child in Children)
        {
            if (child == null) continue;

            var row = Grid.GetRow(child);
            var col = Grid.GetColumn(child);
            var rowSpan = Math.Max(1, Grid.GetRowSpan(child));
            var colSpan = Math.Max(1, Grid.GetColumnSpan(child));

            var desiredSize = child.DesiredSize;

            if (colSpan > 1)
            {
                var currentSpannedWidth = (colSpan - 1) * ColumnSpacing;
                for (var i = 0; i < colSpan; i++)
                {
                    var targetCol = col + i;
#if NETSTANDARD2_0
                    if (!colWidths.ContainsKey(targetCol)) colWidths[targetCol] = 0;
#else
                    colWidths.TryAdd(targetCol, 0);
#endif
                    currentSpannedWidth += colWidths[targetCol];
                }

                var extraWidth = desiredSize.Width - currentSpannedWidth;
                if (extraWidth > 0)
                {
                    var addedWidthPerCol = extraWidth / colSpan;
                    for (var i = 0; i < colSpan; i++)
                    {
                        colWidths[col + i] += addedWidthPerCol;
                    }
                }
            }

            if (rowSpan > 1)
            {
                var currentSpannedHeight = (rowSpan - 1) * RowSpacing;
                for (var i = 0; i < rowSpan; i++)
                {
                    var targetRow = row + i;
#if NETSTANDARD2_0
                    if (!rowHeights.ContainsKey(targetRow)) rowHeights[targetRow] = 0;
#else
                    rowHeights.TryAdd(targetRow, 0);
#endif
                    currentSpannedHeight += rowHeights[targetRow];
                }

                var extraHeight = desiredSize.Height - currentSpannedHeight;
                if (extraHeight > 0)
                {
                    var addedHeightPerRow = extraHeight / rowSpan;
                    for (var i = 0; i < rowSpan; i++)
                    {
                        rowHeights[row + i] += addedHeightPerRow;
                    }
                }
            }
        }

        totalWidth = colWidths.Values.Sum() + Math.Max(0, colWidths.Count - 1) * ColumnSpacing;
        totalHeight = rowHeights.Values.Sum() + Math.Max(0, rowHeights.Count - 1) * RowSpacing;
    }

    private Size MeasureStacked(Size availableSize)
    {
        var widthConstraint = double.IsFinite(availableSize.Width)
            ? availableSize.Width
            : MatrixViewportWidth;

        var totalHeight = 0d;
        var maxWidth = 0d;

        foreach (var child in Children)
        {
            if (child == null) continue;

            if (child is MarkdownTableCell { IsHeader: true })
            {
                // Header cells stay in the logical tree (IsVisible=true) so document search/copy remains invariant.
                child.Measure(default);
                continue;
            }

            var row = Grid.GetRow(child);
            if (!_stackedRows.TryGetValue(row, out var rowCells))
            {
                _stackedRows[row] = rowCells = [];
            }

            rowCells.Add(child);
        }

        var orderedRows = _stackedRows.Keys.ToList();
        orderedRows.Sort();

        for (var r = 0; r < orderedRows.Count; r++)
        {
            if (r > 0)
            {
                totalHeight += RecordSpacing;
            }

            var rowCells = _stackedRows[orderedRows[r]];
            rowCells.Sort(static (a, b) => Grid.GetColumn(a).CompareTo(Grid.GetColumn(b)));

            for (var c = 0; c < rowCells.Count; c++)
            {
                var cell = rowCells[c];
                cell.Measure(new Size(widthConstraint, double.PositiveInfinity));
                totalHeight += cell.DesiredSize.Height;
                maxWidth = Math.Max(maxWidth, cell.DesiredSize.Width);
            }
        }

        var resultWidth = double.IsFinite(availableSize.Width) ? availableSize.Width : maxWidth;
        return new Size(resultWidth, totalHeight);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count == 0) return finalSize;

        if (IsStacked)
        {
            return ArrangeStacked(finalSize);
        }

        var sortedRows = _rowHeights.Keys.ToList();
        sortedRows.Sort();

        var sortedCols = _colWidths.Keys.ToList();
        sortedCols.Sort();

        var colOffsets = new Dictionary<int, double>();
        double currentX = 0;
        foreach (var col in sortedCols)
        {
            colOffsets[col] = currentX;
            currentX += _colWidths[col] + ColumnSpacing;
        }

        var rowOffsets = new Dictionary<int, double>();
        double currentY = 0;
        foreach (var row in sortedRows)
        {
            rowOffsets[row] = currentY;
            currentY += _rowHeights[row] + RowSpacing;
        }

        foreach (var child in Children)
        {
            if (child == null) continue;

            var row = Grid.GetRow(child);
            var col = Grid.GetColumn(child);
            var rowSpan = Math.Max(1, Grid.GetRowSpan(child));
            var colSpan = Math.Max(1, Grid.GetColumnSpan(child));

#if NETSTANDARD2_0
            var x = colOffsets.TryGetValue(col, out var startX) ? startX : 0;
            var y = rowOffsets.TryGetValue(row, out var startY) ? startY : 0;
#else
            var x = colOffsets.GetValueOrDefault(col, 0);
            var y = rowOffsets.GetValueOrDefault(row, 0);
#endif

            var w = (colSpan - 1) * ColumnSpacing;
            for (var i = 0; i < colSpan; i++)
            {
                if (_colWidths.TryGetValue(col + i, out var cw)) w += cw;
            }

            var h = (rowSpan - 1) * RowSpacing;
            for (var i = 0; i < rowSpan; i++)
            {
                if (_rowHeights.TryGetValue(row + i, out var rh)) h += rh;
            }

            child.Arrange(new Rect(x, y, w, h));
        }

        return finalSize;
    }

    private Size ArrangeStacked(Size finalSize)
    {
        foreach (var child in Children)
        {
            if (child is MarkdownTableCell { IsHeader: true })
            {
                child.Arrange(default);
            }
        }

        var orderedRows = _stackedRows.Keys.ToList();
        orderedRows.Sort();

        double y = 0;
        for (var r = 0; r < orderedRows.Count; r++)
        {
            if (r > 0)
            {
                y += RecordSpacing;
            }

            var rowCells = _stackedRows[orderedRows[r]];
            for (var c = 0; c < rowCells.Count; c++)
            {
                var cell = rowCells[c];
                var height = cell.DesiredSize.Height;
                cell.Arrange(new Rect(0, y, finalSize.Width, height));
                y += height;
            }
        }

        return finalSize;
    }
}
