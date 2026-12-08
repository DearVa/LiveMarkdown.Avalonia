using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Mermaider.Models;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Native Avalonia renderer for Mermaid packet bit-field diagrams.
/// </summary>
public class PacketRenderer : MermaidRenderer
{
    private const int BitsPerRow = 32;
    private const double EmptyWidth = 360;
    private const double EmptyHeight = 100;
    private const double PaddingX = 24;
    private const double PaddingBottom = 20;
    private const double BitHeaderHeight = 18;

    private CacheKey _cacheKey;
    private PacketLayout? _cachedLayout;

    /// <summary>
    /// Defines the <see cref="FieldPalette"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidColorPalette?> FieldPaletteProperty =
        AvaloniaProperty.Register<PacketRenderer, MermaidColorPalette?>(nameof(FieldPalette));

    /// <summary>
    /// Optional color palette used to tint packet bit-field cells.
    /// When unset, falls back to <see cref="MermaidPresenter.DataPalette"/>.
    /// </summary>
    public MermaidColorPalette? FieldPalette
    {
        get => GetValue(FieldPaletteProperty);
        set => SetValue(FieldPaletteProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="CellCornerRadius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CellCornerRadiusProperty =
        AvaloniaProperty.Register<PacketRenderer, double>(nameof(CellCornerRadius), 3);

    /// <summary>
    /// Corner radius applied to packet field cells.
    /// </summary>
    public double CellCornerRadius
    {
        get => GetValue(CellCornerRadiusProperty);
        set => SetValue(CellCornerRadiusProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BitWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> BitWidthProperty =
        AvaloniaProperty.Register<PacketRenderer, double>(nameof(BitWidth), 22);

    /// <summary>
    /// Width allocated to each bit slot in a 32-bit row.
    /// </summary>
    public double BitWidth
    {
        get => GetValue(BitWidthProperty);
        set => SetValue(BitWidthProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RowHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RowHeightProperty =
        AvaloniaProperty.Register<PacketRenderer, double>(nameof(RowHeight), 36);

    /// <summary>
    /// Height of each packet bit-field row.
    /// </summary>
    public double RowHeight
    {
        get => GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RowGap"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RowGapProperty =
        AvaloniaProperty.Register<PacketRenderer, double>(nameof(RowGap), 16);

    /// <summary>
    /// Vertical gap between consecutive 32-bit rows.
    /// </summary>
    public double RowGap
    {
        get => GetValue(RowGapProperty);
        set => SetValue(RowGapProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="TitleFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleFontSizeProperty =
        AvaloniaProperty.Register<PacketRenderer, double>(nameof(TitleFontSize), 16);

    /// <summary>
    /// Font size of the optional packet diagram title.
    /// </summary>
    public double TitleFontSize
    {
        get => GetValue(TitleFontSizeProperty);
        set => SetValue(TitleFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="FieldFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> FieldFontSizeProperty =
        AvaloniaProperty.Register<PacketRenderer, double>(nameof(FieldFontSize), 11.5);

    /// <summary>
    /// Font size of field labels inside packet cells.
    /// </summary>
    public double FieldFontSize
    {
        get => GetValue(FieldFontSizeProperty);
        set => SetValue(FieldFontSizeProperty, value);
    }

    /// <summary>
    /// Measures the desired size for the specified packet diagram.
    /// </summary>
    public Size MeasureDiagram(MermaidPresenter presenter, PacketDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Renders the specified packet diagram to the drawing context.
    /// </summary>
    public void RenderDiagram(DrawingContext dc, MermaidPresenter presenter, PacketDiagram diagram)
    {
        var layout = GetOrBuildLayout(presenter, diagram);
        var borderColor = MermaidPaintCache.GetBrushColor(presenter.NodeStroke, Colors.Gray);
        var surfaceColor = MermaidPaintCache.GetBrushColor(MermaidPaintCache.ResolveOpaqueSurfaceBrush(presenter), Colors.White);
        var cellStroke = MermaidPaintCache.GetPen(MermaidPaintCache.WithAlpha(borderColor, 0x99), 1.1);

        if (diagram.Title is { Length: > 0 })
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                diagram.Title,
                new Rect(PaddingX, 12, layout.Width - PaddingX * 2, layout.TitleHeight),
                layout.TitleFontSize,
                presenter.Foreground,
                FontWeight.Bold);
        }

        if (layout.Cells.Count == 0)
        {
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                "Empty packet diagram",
                new Rect(PaddingX, 20, layout.Width - PaddingX * 2, layout.Height - 40),
                layout.FieldFontSize,
                presenter.SecondaryForeground);
            return;
        }

        var palette = ResolvePalette(presenter, FieldPaletteProperty, FieldPalette);
        var cornerRadius = Math.Max(0, CellCornerRadius);
        var bitFontSize = Math.Max(8, layout.FieldFontSize - 1.5);

        foreach (var cell in layout.Cells)
        {
            var accentColor = MermaidPaintCache.GetPaletteColor(palette, cell.FieldIndex);
            var fillColor = MermaidPaintCache.Blend(surfaceColor, accentColor, 0.22);
            dc.DrawRectangle(MermaidPaintCache.GetBrush(fillColor), cellStroke, cell.Bounds, cornerRadius, cornerRadius);

            var labelFontSize = cell.BitSpan <= 2 ? Math.Max(9, layout.FieldFontSize - 2) : layout.FieldFontSize;
            MermaidTextRenderer.DrawTextInRect(
                dc,
                presenter,
                cell.Label,
                cell.Bounds.Deflate(new Thickness(3, 2)),
                labelFontSize,
                presenter.Foreground,
                FontWeight.Medium);

            var headerY = cell.Bounds.Top - 5;
            if (cell.StartBit == cell.EndBit)
            {
                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    cell.StartBit.ToString(CultureInfo.InvariantCulture),
                    cell.Bounds.Center.X,
                    headerY,
                    bitFontSize,
                    presenter.SecondaryForeground,
                    TextAlignment.Center,
                    centerVertically: false);
            }
            else
            {
                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    cell.StartBit.ToString(CultureInfo.InvariantCulture),
                    cell.Bounds.Left + 3,
                    headerY,
                    bitFontSize,
                    presenter.SecondaryForeground,
                    TextAlignment.Left,
                    centerVertically: false);
                MermaidTextRenderer.DrawText(
                    dc,
                    presenter,
                    cell.EndBit.ToString(CultureInfo.InvariantCulture),
                    cell.Bounds.Right - 3,
                    headerY,
                    bitFontSize,
                    presenter.SecondaryForeground,
                    TextAlignment.Right,
                    centerVertically: false);
            }
        }
    }

    /// <inheritdoc/>
    protected override bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property)
    {
        return property.Name is nameof(BitWidth) or nameof(RowHeight) or nameof(RowGap) or
            nameof(TitleFontSize) or nameof(FieldFontSize);
    }

    private PacketLayout GetOrBuildLayout(MermaidPresenter presenter, PacketDiagram diagram)
    {
        var titleFontSize = ResolveFontSize(presenter, TitleFontSizeProperty, TitleFontSize);
        var fieldFontSize = ResolveFontSize(presenter, FieldFontSizeProperty, FieldFontSize);
        var key = new CacheKey(diagram, BitWidth, RowHeight, RowGap, titleFontSize, fieldFontSize);
        if (_cachedLayout is not null && _cacheKey == key)
        {
            return _cachedLayout;
        }

        _cacheKey = key;
        _cachedLayout = BuildLayout(diagram, key);
        return _cachedLayout;
    }

    private static PacketLayout BuildLayout(PacketDiagram diagram, CacheKey key)
    {
        var hasTitle = diagram.Title is { Length: > 0 };
        var titleHeight = hasTitle ? key.TitleFontSize * 1.4 + 4 : 0;
        var gridTop = hasTitle ? 12 + titleHeight + 12 : 20;

        if (diagram.Fields.Count == 0)
        {
            return new PacketLayout(EmptyWidth, EmptyHeight, titleHeight, key.TitleFontSize, key.FieldFontSize, []);
        }

        var bitW = Math.Max(14, key.BitWidth);
        var rowH = Math.Max(Math.Max(26, key.RowHeight), Math.Ceiling(key.FieldFontSize * 1.5 + 8));
        var rowGap = Math.Max(8, key.RowGap);

        var cells = new List<PacketCell>(diagram.Fields.Count);
        var maxRow = 0;

        for (var fIdx = 0; fIdx < diagram.Fields.Count; fIdx++)
        {
            var field = diagram.Fields[fIdx];
            var start = Math.Clamp(Math.Min(field.Start, field.End), 0, PacketDiagram.MaxBitIndex);
            var end = Math.Clamp(Math.Max(field.Start, field.End), start, PacketDiagram.MaxBitIndex);

            var cursor = start;
            while (cursor <= end)
            {
                var row = cursor / BitsPerRow;
                maxRow = Math.Max(maxRow, row);

                var rowEndBit = Math.Min(end, (row + 1) * BitsPerRow - 1);
                var colStart = cursor % BitsPerRow;
                var span = rowEndBit - cursor + 1;

                var x = PaddingX + colStart * bitW;
                var y = gridTop + row * (BitHeaderHeight + rowH + rowGap) + BitHeaderHeight;
                var w = span * bitW;

                cells.Add(new PacketCell(
                    field.Label,
                    cursor,
                    rowEndBit,
                    span,
                    new Rect(x, y, w, rowH),
                    fIdx));

                cursor = rowEndBit + 1;
            }
        }

        var width = PaddingX * 2 + BitsPerRow * bitW;
        var rowCount = maxRow + 1;
        var height = gridTop + rowCount * (BitHeaderHeight + rowH) + Math.Max(0, rowCount - 1) * rowGap + PaddingBottom;

        return new PacketLayout(width, height, titleHeight, key.TitleFontSize, key.FieldFontSize, cells);
    }

    private readonly record struct CacheKey(
        PacketDiagram Diagram,
        double BitWidth,
        double RowHeight,
        double RowGap,
        double TitleFontSize,
        double FieldFontSize);

    private readonly record struct PacketCell(
        string Label,
        int StartBit,
        int EndBit,
        int BitSpan,
        Rect Bounds,
        int FieldIndex);

    private sealed record PacketLayout(
        double Width,
        double Height,
        double TitleHeight,
        double TitleFontSize,
        double FieldFontSize,
        IReadOnlyList<PacketCell> Cells);
}
