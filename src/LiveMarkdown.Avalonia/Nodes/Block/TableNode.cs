using System.Text;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Renders a Markdown table in a horizontally scrollable or stacked-row container.
/// </summary>
public class TableNode : BlockNode<Table>
{
    /// <summary>
    /// Gets the templated control that displays the table.
    /// </summary>
    public override Control Control { get; }

    /// <summary>
    /// The proxy that manages the table's child cell nodes.
    /// </summary>
    protected readonly MarkdownRenderer.BlocksProxy proxy;

    /// <summary>
    /// Initializes a new table node.
    /// </summary>
    public TableNode()
    {
        var container = new MarkdownTableGrid();
        proxy = new MarkdownRenderer.BlocksProxy(container.Children);
        Control = new MarkdownTable
        {
            Classes = { "Table" },
            Content = container
        };
    }

    /// <inheritdoc />
    public override IEnumerable<MarkdownTextBlock> EnumerateTextBlocks()
    {
        for (var i = 0; i < proxy.Count; i++)
        {
            foreach (var textBlock in proxy[i].EnumerateTextBlocks())
            {
                yield return textBlock;
            }
        }
    }

    /// <inheritdoc />
    protected override void ReleaseChildren() => proxy.ReleaseNodes();

    /// <inheritdoc/>
    protected override bool UpdateCore(
        DocumentNode documentNode,
        Table table,
        in ObservableStringBuilderChangedEventArgs change,
        CancellationToken cancellationToken)
    {
        if (table.ColumnDefinitions.Count == 0) return false;

        var rows = table.OfType<TableRow>().ToArray();
        var lastRowIndex = rows.Length - 1;
        var columnCount = table.ColumnDefinitions.Count;
        var headerTexts = new string?[columnCount];
        var hasHeader = false;
        var hasSpans = false;
        var dataRowCount = 0;
        var nonFirstDataCells = 0;
        var numericDataCells = 0;

        if (rows.Length > 0 && rows[0].IsHeader)
        {
            hasHeader = true;
            var headerCells = rows[0].OfType<TableCell>().ToArray();
            for (var c = 0; c < headerCells.Length && c < columnCount; c++)
            {
                headerTexts[c] = ExtractPlainText(headerCells[c]);
            }
        }

        var cellIndex = 0;
        for (var rowIndex = 0; rowIndex < rows.Length; rowIndex++)
        {
            var row = rows[rowIndex];
            if (!row.IsHeader)
            {
                dataRowCount++;
            }

            var cells = row.OfType<TableCell>().ToArray();
            for (var columnIndex = 0; columnIndex < cells.Length; columnIndex++)
            {
                var cell = cells[columnIndex];
                cancellationToken.ThrowIfCancellationRequested();

                if (cell.ColumnSpan > 1 || cell.RowSpan > 1)
                {
                    hasSpans = true;
                }

                if (!row.IsHeader && columnIndex > 0)
                {
                    var cellText = ExtractPlainText(cell);
                    if (!string.IsNullOrWhiteSpace(cellText))
                    {
                        nonFirstDataCells++;
                        if (LooksLikeNumericOrMetricCell(cellText))
                        {
                            numericDataCells++;
                        }
                    }
                }

                Control cellControl;
                MarkdownNode activeCellNode;
                if (proxy.Count > cellIndex)
                {
                    var oldCellBlockNode = proxy[cellIndex];
                    var result = oldCellBlockNode.Update(documentNode, cell, change, cancellationToken);

                    switch (result)
                    {
                        case false:
                        {
                            var newCellBlockNode = CreateBlockNode(documentNode, cell, change, cancellationToken);
                            proxy[cellIndex] = newCellBlockNode;
                            activeCellNode = newCellBlockNode;
                            cellControl = newCellBlockNode.Control;
                            break;
                        }
                        default:
                        {
                            activeCellNode = oldCellBlockNode;
                            cellControl = oldCellBlockNode.Control;
                            break;
                        }
                    }
                }
                else
                {
                    var newCellBlockNode = CreateBlockNode(documentNode, cell, change, cancellationToken);
                    proxy.Add(newCellBlockNode);
                    activeCellNode = newCellBlockNode;
                    cellControl = newCellBlockNode.Control;
                }

                cellIndex++;
                Grid.SetRow(cellControl, rowIndex);
                Grid.SetColumn(cellControl, columnIndex);
                Grid.SetColumnSpan(cellControl, cell.ColumnSpan);

                var isLastColumn = columnIndex + cell.ColumnSpan >= columnCount;
                var isLastRow = rowIndex == lastRowIndex;
                var isFirstDataRow = hasHeader ? rowIndex == 1 : rowIndex == 0;

                cellControl.Classes.Set("Header", row.IsHeader);
                cellControl.Classes.Set("LastColumn", isLastColumn);
                cellControl.Classes.Set("LastRow", isLastRow);

                if (cellControl is MarkdownTableCell tableCell)
                {
                    tableCell.IsHeader = row.IsHeader;
                    tableCell.IsLastColumn = isLastColumn;
                    tableCell.IsLastRow = isLastRow;
                    tableCell.RowIndex = rowIndex;
                    tableCell.ColumnIndex = columnIndex;
                    tableCell.IsFirstDataRow = isFirstDataRow;
                    tableCell.HeaderText = columnIndex < headerTexts.Length ? headerTexts[columnIndex] : null;
                }

                if (columnIndex >= table.ColumnDefinitions.Count) continue;
                var columnDefinition = table.ColumnDefinitions[columnIndex];
                var alignment = columnDefinition.Alignment switch
                {
                    TableColumnAlign.Left => HorizontalAlignment.Left,
                    TableColumnAlign.Center => HorizontalAlignment.Center,
                    TableColumnAlign.Right => HorizontalAlignment.Right,
                    _ => HorizontalAlignment.Stretch
                };

                if (cellControl is ContentControl contentControl)
                {
                    contentControl.HorizontalContentAlignment = alignment;
                }
                else if (cellControl is Border { Child: { } child })
                {
                    // Keep custom nodes using the previous Border-based contract working.
                    child.HorizontalAlignment = alignment;
                }

                var textAlignment = columnDefinition.Alignment switch
                {
                    TableColumnAlign.Center => TextAlignment.Center,
                    TableColumnAlign.Right => TextAlignment.Right,
                    _ => TextAlignment.Left
                };
                foreach (var textBlock in activeCellNode.EnumerateTextBlocks())
                {
                    textBlock.TextAlignment = textAlignment;
                }
            }
        }

        while (proxy.Count > cellIndex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            proxy.RemoveAt(proxy.Count - 1);
        }

        if (cellIndex > 0 && Control is MarkdownTable markdownTable)
        {
            var isNumericMatrix = dataRowCount >= 2 &&
                nonFirstDataCells >= 2 &&
                numericDataCells * 10 >= nonFirstDataCells * 6;
            markdownTable.UpdateMetadata(
                columnCount,
                rows.Length,
                dataRowCount,
                hasSpans,
                isNumericMatrix,
                ExtractTableSource(table));
        }

        return cellIndex > 0;
    }

    private static bool LooksLikeNumericOrMetricCell(string text)
    {
        var trimmed = text.AsSpan().Trim();
        if (trimmed.IsEmpty || trimmed.Length > 24)
        {
            return false;
        }

        var hasDigit = false;
        var letterCount = 0;
        foreach (var ch in trimmed)
        {
            if (char.IsDigit(ch))
            {
                hasDigit = true;
            }
            else if (char.IsLetter(ch))
            {
                letterCount++;
            }
        }

        if (hasDigit)
        {
            return letterCount <= 8;
        }

        // Common short status/metric markers such as "-", "N/A", "Yes", "No", "OK", "✓", "×".
        return trimmed.Length <= 4 && letterCount <= 3;
    }

    private static string ExtractPlainText(ContainerBlock containerBlock)
    {
        var sb = new StringBuilder();
        AppendPlainText(containerBlock, sb);
        return sb.ToString().Trim();
    }

    private static void AppendPlainText(Block block, StringBuilder sb)
    {
        if (block is LeafBlock { Inline: { } inline })
        {
            if (sb.Length > 0) sb.Append(' ');
            AppendInlinePlainText(inline, sb);
            return;
        }

        if (block is ContainerBlock container)
        {
            foreach (var child in container)
            {
                AppendPlainText(child, sb);
            }
        }
    }

    private static void AppendInlinePlainText(Inline inline, StringBuilder sb)
    {
        switch (inline)
        {
            case LiteralInline literal:
                sb.Append(literal.Content.AsSpan());
                break;
            case Markdig.Syntax.Inlines.CodeInline code:
                sb.Append(code.Content);
                break;
            case LineBreakInline:
                sb.Append(' ');
                break;
            case HtmlEntityInline entity:
                sb.Append(entity.Transcoded.AsSpan());
                break;
            case AutolinkInline autolink:
                sb.Append(autolink.Url);
                break;
            case DelimiterInline delimiter:
                sb.Append(delimiter.ToLiteral());
                break;
            case ContainerInline container:
                foreach (var child in container)
                {
                    AppendInlinePlainText(child, sb);
                }
                break;
        }
    }

    private static string ExtractTableSource(Table table)
    {
        var sourceText = FindSourceText(table);
        if (table.Parent is MarkdownDocument &&
            !table.Span.IsEmpty &&
            sourceText is not null &&
            table.Span.Start >= 0 &&
            table.Span.Start + table.Span.Length <= sourceText.Length)
        {
            return sourceText.Substring(table.Span.Start, table.Span.Length);
        }

        return ReconstructMarkdownTable(table, sourceText);
    }

    private static string? FindSourceText(ContainerBlock block)
    {
        foreach (var child in block)
        {
            if (child is LeafBlock leaf && leaf.Lines.Count > 0 && leaf.Lines.Lines[0].Slice.Text is { } text)
            {
                return text;
            }

            if (child is ContainerBlock nested && FindSourceText(nested) is { } nestedText)
            {
                return nestedText;
            }
        }

        return null;
    }

    private static string ReconstructMarkdownTable(Table table, string? sourceText)
    {
        var sb = new StringBuilder();
        var colCount = table.ColumnDefinitions.Count;
        var rows = table.OfType<TableRow>().ToArray();
        if (rows.Length == 0 || colCount == 0) return string.Empty;

        for (var r = 0; r < rows.Length; r++)
        {
            var row = rows[r];
            var cells = row.OfType<TableCell>().ToArray();
            sb.Append('|');
            for (var c = 0; c < colCount; c++)
            {
                var cellText = c < cells.Length ? ExtractCellMarkdown(cells[c], sourceText) : string.Empty;
                sb.Append(' ').Append(cellText).Append(" |");
            }
            sb.AppendLine();

            if (r == 0)
            {
                sb.Append('|');
                for (var c = 0; c < colCount; c++)
                {
                    var align = table.ColumnDefinitions[c].Alignment;
                    var sep = align switch
                    {
                        TableColumnAlign.Left => " :--- |",
                        TableColumnAlign.Center => " :---: |",
                        TableColumnAlign.Right => " ---: |",
                        _ => " --- |"
                    };
                    sb.Append(sep);
                }
                sb.AppendLine();
            }
        }

        return sb.ToString().TrimEnd();
    }

    private static string ExtractCellMarkdown(ContainerBlock cell, string? sourceText)
    {
        var sb = new StringBuilder();
        AppendBlockMarkdown(cell, sourceText, sb);
        return sb.ToString().Trim();
    }

    private static void AppendBlockMarkdown(Block block, string? sourceText, StringBuilder sb)
    {
        if (block is LeafBlock leaf)
        {
            if (sb.Length > 0) sb.Append("<br>");

            if (leaf.Lines.Count > 0)
            {
                var wroteLine = false;
                for (var i = 0; i < leaf.Lines.Count; i++)
                {
                    var lineText = leaf.Lines.Lines[i].Slice.ToString().Trim();
                    if (lineText.Length == 0) continue;
                    if (wroteLine) sb.Append("<br>");
                    sb.Append(lineText);
                    wroteLine = true;
                }
                if (wroteLine) return;
            }

            if (sourceText is not null &&
                !leaf.Span.IsEmpty &&
                leaf.Span.Start >= 0 &&
                leaf.Span.Start + leaf.Span.Length <= sourceText.Length)
            {
                var raw = sourceText.Substring(leaf.Span.Start, leaf.Span.Length).Trim();
                if (raw.Length > 0)
                {
                    sb.Append(raw.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "<br>", StringComparison.Ordinal));
                    return;
                }
            }

            if (leaf.Inline is not null)
            {
                AppendInlineMarkdown(leaf.Inline, sb);
            }
            return;
        }

        if (block is ContainerBlock container)
        {
            foreach (var child in container)
            {
                AppendBlockMarkdown(child, sourceText, sb);
            }
        }
    }

    private static void AppendInlineMarkdown(Inline inline, StringBuilder sb)
    {
        switch (inline)
        {
            case LiteralInline literal:
                foreach (var ch in literal.Content.AsSpan())
                {
                    if (ch == '|') sb.Append("\\|");
                    else sb.Append(ch);
                }
                break;
            case Markdig.Syntax.Inlines.CodeInline code:
                var fence = GetMinimumBacktickFence(code.Content);
                sb.Append(fence);
                if (code.Content.StartsWith('`') || code.Content.EndsWith('`')) sb.Append(' ');
                sb.Append(code.Content);
                if (code.Content.StartsWith('`') || code.Content.EndsWith('`')) sb.Append(' ');
                sb.Append(fence);
                break;
            case LinkInline link:
                if (link.IsImage) sb.Append('!');
                sb.Append('[');
                foreach (var child in link) AppendInlineMarkdown(child, sb);
                sb.Append("](").Append(link.Url).Append(')');
                break;
            case EmphasisInline emphasis:
                var marker = new string(emphasis.DelimiterChar, emphasis.DelimiterCount);
                sb.Append(marker);
                foreach (var child in emphasis) AppendInlineMarkdown(child, sb);
                sb.Append(marker);
                break;
            case HtmlEntityInline entity:
                sb.Append(entity.Original.IsEmpty ? entity.Transcoded.AsSpan() : entity.Original.AsSpan());
                break;
            case AutolinkInline autolink:
                sb.Append(autolink.Url);
                break;
            case DelimiterInline delimiter:
                sb.Append(delimiter.ToLiteral());
                break;
            case LineBreakInline:
                sb.Append("<br>");
                break;
            case ContainerInline container:
                foreach (var child in container) AppendInlineMarkdown(child, sb);
                break;
        }
    }

    private static string GetMinimumBacktickFence(string content)
    {
        var maxRun = 0;
        var currentRun = 0;
        foreach (var ch in content)
        {
            if (ch == '`')
            {
                currentRun++;
                if (currentRun > maxRun) maxRun = currentRun;
            }
            else
            {
                currentRun = 0;
            }
        }

        return new string('`', maxRun + 1);
    }
}
