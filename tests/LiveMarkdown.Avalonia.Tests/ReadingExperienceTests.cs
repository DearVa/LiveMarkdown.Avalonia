using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Markdig;
using NUnit.Framework;

namespace LiveMarkdown.Avalonia.Tests;

[TestFixture]
[NonParallelizable]
public class ReadingExperienceTests
{
    private const string TinyPngDataUri =
        "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    [Test]
    public Task Table_AutoSwitchesToStackedOnNarrowAndPreservesSearchSelectionAndManualMode() => Run(() =>
    {
        const string initialMarkdown = """
            | Approach | Retrieval Latency | Storage Model | Best Use Case |
            | --- | --- | --- | --- |
            | Local Markdown | ~12ms | Plain `.md` files | Portable personal notes with full offline search |
            | Vector Index | ~45ms | SQLite embeddings | Large multi-project knowledge bases |
            """;

        var renderer = CreateRenderer(initialMarkdown);
        var window = Show(renderer, width: 340, height: 700);
        try
        {
            var table = renderer.GetVisualDescendants().OfType<MarkdownTable>().Single();
            table.LayoutMode = MarkdownTableLayoutMode.Auto;
            table.MaxColumnWidth = 240;
            window.UpdateLayout();

            Assert.That(table.CanUseStackedLayout, Is.True);
            Assert.That(table.IsNumericMatrix, Is.False);
            Assert.That(table.EffectiveLayoutMode, Is.EqualTo(MarkdownTableLayoutMode.Stacked));
            Assert.That(table.Classes, Contains.Item("Table"));

            var stackedMatches = renderer.ApplyTextSearch("Portable personal notes").Count;
            renderer.SelectAll();
            var stackedSelected = renderer.SelectedText;
            var stackedCanCopy = renderer.CanCopy;
            renderer.ClearSelection();

            // Widen window: Auto should restore matrix mode.
            window.Width = 860;
            window.UpdateLayout();
            Assert.That(table.EffectiveLayoutMode, Is.EqualTo(MarkdownTableLayoutMode.Table));

            var tableMatches = renderer.ApplyTextSearch("Portable personal notes").Count;
            renderer.SelectAll();
            var tableSelected = renderer.SelectedText;
            var tableCanCopy = renderer.CanCopy;
            renderer.ClearSelection();

            Assert.That(stackedMatches, Is.EqualTo(tableMatches));
            Assert.That(stackedCanCopy, Is.True);
            Assert.That(tableCanCopy, Is.True);
            Assert.That(stackedSelected, Is.EqualTo(tableSelected));

            // Header labels repeated in stacked UI must not enter document text or copy.
            table.LayoutMode = MarkdownTableLayoutMode.Stacked;
            window.UpdateLayout();
            var headerLabel = renderer.GetVisualDescendants()
                .OfType<TextBlock>()
                .FirstOrDefault(tb => tb.Name == "PART_HeaderLabel" && tb.IsVisible);
            Assert.That(headerLabel, Is.Not.Null);
            Assert.That(renderer.ApplyTextSearch("Best Use Case").Count, Is.EqualTo(1));

            // Manual mode selection must survive streaming row updates and window resizing.
            table.Template = CreateTableToolbarTemplate();
            window.UpdateLayout();
            var tableBtn = table.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_TableViewButton");
            tableBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();

            Assert.That(table.LayoutMode, Is.EqualTo(MarkdownTableLayoutMode.Table));
            Assert.That(table.EffectiveLayoutMode, Is.EqualTo(MarkdownTableLayoutMode.Table));

            window.Width = 320;
            window.UpdateLayout();
            Assert.That(table.EffectiveLayoutMode, Is.EqualTo(MarkdownTableLayoutMode.Table));

            const string rowAddition = "\n| Hybrid | ~25ms | Markdown + FTS5 | Fast local search with exact line anchors |";
            Append(renderer, initialMarkdown, rowAddition);
            window.UpdateLayout();
            Assert.That(table.LayoutMode, Is.EqualTo(MarkdownTableLayoutMode.Table));
            Assert.That(table.EffectiveLayoutMode, Is.EqualTo(MarkdownTableLayoutMode.Table));
            Assert.That(table.DataRowCount, Is.EqualTo(3));

            var expandRaised = false;
            table.ExpandRequested += (_, _) => expandRaised = true;
            var expandBtn = table.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_ExpandButton");
            expandBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(expandRaised, Is.True);
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task Table_NumericMatrixStaysInTableModeOnNarrowWidth() => Run(() =>
    {
        const string numericMarkdown = """
            | Model | P50 | P95 | RAM |
            | --- | ---: | ---: | ---: |
            | Alpha | 12ms | 28ms | 1.2GB |
            | Beta | 18ms | 41ms | 2.4GB |
            | Gamma | 9ms | 19ms | 0.8GB |
            """;

        var renderer = CreateRenderer(numericMarkdown);
        var window = Show(renderer, width: 320, height: 600);
        try
        {
            var table = renderer.GetVisualDescendants().OfType<MarkdownTable>().Single();
            table.LayoutMode = MarkdownTableLayoutMode.Auto;
            window.UpdateLayout();

            Assert.That(table.IsNumericMatrix, Is.True);
            Assert.That(table.EffectiveLayoutMode, Is.EqualTo(MarkdownTableLayoutMode.Table));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task Lists_HonorOrderedStartAndSuppressDuplicateBulletOnTaskItems() => Run(() =>
    {
        const string markdown = """
            10. Tenth item
            11. Eleventh item

            - [x] Done task
            - [ ] Pending task
            - Plain bullet
            """;

        var renderer = CreateRenderer(markdown);
        var window = Show(renderer, width: 600, height: 600);
        try
        {
            var markers = renderer.GetVisualDescendants().OfType<MarkdownListMarker>().ToArray();
            Assert.That(markers.Length, Is.EqualTo(5));
            Assert.That(markers[0].IsOrdered, Is.True);
            Assert.That(markers[0].Number, Is.EqualTo(10));
            Assert.That(markers[1].Number, Is.EqualTo(11));

            Assert.That(markers[2].IsTaskItem, Is.True);
            Assert.That(markers[3].IsTaskItem, Is.True);
            Assert.That(markers[4].IsTaskItem, Is.False);

            var markerText2 = markers[2].GetVisualDescendants().OfType<TextBlock>().Single(tb => tb.Name == "PART_Marker");
            var markerText4 = markers[4].GetVisualDescendants().OfType<TextBlock>().Single(tb => tb.Name == "PART_Marker");
            Assert.That(markerText2.IsVisible, Is.False);
            Assert.That(markerText4.IsVisible, Is.True);
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task Alerts_ApplyCaseInsensitiveSemanticPseudoClasses() => Run(() =>
    {
        const string markdown = """
            > [!NOTE]
            > Neutral note body.

            > [!warning]
            > Lowercase warning declaration.
            """;

        var renderer = CreateRenderer(markdown);
        var window = Show(renderer, width: 600, height: 600);
        try
        {
            var alerts = renderer.GetVisualDescendants().OfType<MarkdownAlert>().ToArray();
            Assert.That(alerts.Length, Is.EqualTo(2));
            Assert.That(alerts[0].Classes, Contains.Item(":note"));
            Assert.That(alerts[1].Classes, Contains.Item(":warning"));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task Images_TrackLoadStateExtractAltAndDoNotReplayRevealOnReattach() => Run(async () =>
    {
        const string markdown = $"""
            ![Grass field mascot]({TinyPngDataUri})

            [![Linked badge]({TinyPngDataUri})](https://example.com)
            """;

        var renderer = CreateRenderer(markdown);
        var window = Show(renderer, width: 600, height: 600);
        try
        {
            var images = renderer.GetVisualDescendants().OfType<MarkdownImage>().ToArray();
            Assert.That(images.Length, Is.EqualTo(2));
            Assert.That(images[0].AltText, Is.EqualTo("Grass field mascot"));
            Assert.That(images[0].IsLinked, Is.False);
            Assert.That(images[1].IsLinked, Is.True);

            for (var attempt = 0; attempt < 50 && images[0].LoadState == AsyncImageLoadState.Loading; attempt++)
            {
                await Task.Delay(20);
                window.UpdateLayout();
            }

            Assert.That(images[0].LoadState, Is.EqualTo(AsyncImageLoadState.Loaded));
            Assert.That(images[0].Classes, Contains.Item(":loaded"));
            Assert.That(images[0].Image.Opacity, Is.GreaterThan(0));

            // Detach, switch theme, and reattach: opacity stays 1 without restarting load.
            var loadedSource = images[0].Image.Source;
            window.Content = null;
            window.RequestedThemeVariant = ThemeVariant.Dark;
            window.Content = renderer;
            window.UpdateLayout();

            Assert.That(images[0].Image.Source, Is.SameAs(loadedSource));
            Assert.That(images[0].LoadState, Is.EqualTo(AsyncImageLoadState.Loaded));

            var expandCount = 0;
            images[0].ExpandRequested += (_, args) =>
            {
                expandCount++;
                args.Handled = true;
            };
            images[0].Template = new FuncControlTemplate<MarkdownImage>((_, scope) =>
                new StackPanel
                {
                    Children =
                    {
                        new Button { Name = MarkdownImage.ExpandButtonPartName }.RegisterInNameScope(scope),
                        new global::Avalonia.Controls.Presenters.ContentPresenter
                        {
                            Name = MarkdownContentControl.ContentPresenterPartName,
                            [~ContentControl.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty)
                        }.RegisterInNameScope(scope)
                    }
                });
            window.UpdateLayout();
            var expandBtn = images[0].GetVisualDescendants().OfType<Button>().Single(b => b.Name == MarkdownImage.ExpandButtonPartName);
            expandBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(expandCount, Is.EqualTo(1));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task Mermaid_DistinguishesOpenReadyErrorAndSourceEnumeration() => Run(() =>
    {
        var mermaid = new MarkdownMermaid();
        mermaid.Update("flowchart LR\nA-->", isOpen: true);
        Assert.That(mermaid.Classes, Contains.Item(":open"));
        Assert.That(mermaid.IsDiagramReady, Is.False);
        Assert.That(mermaid.HasError, Is.False);

        mermaid.Update("flowchart LR\nA-->B", isOpen: false);
        Assert.That(mermaid.Classes, Contains.Item(":ready"));
        Assert.That(mermaid.IsDiagramReady, Is.True);
        Assert.That(mermaid.HasError, Is.False);
        Assert.That(mermaid.DiagramTypeName, Is.EqualTo("Flowchart"));

        var node = new MermaidBlockNode();
        var nodeControl = (MarkdownMermaid)node.Control;
        nodeControl.Update("not a valid mermaid syntax ???", isOpen: false);
        Assert.That(nodeControl.HasError, Is.True);
        Assert.That(nodeControl.Classes, Contains.Item(":error"));
        Assert.That(node.EnumerateTextBlocks().Single(), Is.SameAs(nodeControl.Fallback));

        nodeControl.Update("flowchart LR\nA-->B", isOpen: false);
        Assert.That(node.EnumerateTextBlocks(), Is.Empty);
        nodeControl.IsSourceVisible = true;
        Assert.That(node.EnumerateTextBlocks().Single(), Is.SameAs(nodeControl.Fallback));
    });

    [Test]
    public Task Mermaid_OneShotRevealAnimatesOnlyAfterStreamingAndDoesNotReplay() => Run(async () =>
    {
        var mountedClosed = new MarkdownMermaid();
        mountedClosed.Update("flowchart LR\nA-->B", isOpen: false);
        var windowClosed = Show(mountedClosed, width: 400, height: 300);
        try
        {
            Assert.That(mountedClosed.Diagram.Opacity, Is.EqualTo(1));
        }
        finally
        {
            windowClosed.Close();
        }

        var streaming = new MarkdownMermaid();
        streaming.Update("flowchart LR\nA-->", isOpen: true);
        var windowStreaming = Show(streaming, width: 400, height: 300);
        try
        {
            streaming.Update("flowchart LR\nA-->B", isOpen: false);
            for (var attempt = 0; attempt < 30 && streaming.Diagram.Opacity < 0.99; attempt++)
            {
                global::Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                await Task.Delay(15);
            }

            Assert.That(streaming.Diagram.Opacity, Is.GreaterThan(0.95));

            // Toggling source or reattaching must keep opacity at 1 without replaying fade-in.
            streaming.IsSourceVisible = true;
            streaming.IsSourceVisible = false;
            windowStreaming.Content = null;
            windowStreaming.Content = streaming;
            windowStreaming.UpdateLayout();
            Assert.That(streaming.Diagram.Opacity, Is.EqualTo(1));
        }
        finally
        {
            windowStreaming.Close();
        }

        var noAnim = new MarkdownMermaid { IsRevealAnimationEnabled = false };
        noAnim.Update("flowchart LR\nA-->", isOpen: true);
        var windowNoAnim = Show(noAnim, width: 400, height: 300);
        try
        {
            noAnim.Update("flowchart LR\nA-->B", isOpen: false);
            Assert.That(noAnim.Diagram.Opacity, Is.EqualTo(1));
        }
        finally
        {
            windowNoAnim.Close();
        }
    });

    [Test]
    public Task DefaultMermaidTemplate_ErrorAndSourceToggle_ShowFallbackAndSwitchCleanly() => Run(() =>
    {
        var invalidMermaid = new MarkdownMermaid();
        invalidMermaid.Update("not a valid mermaid syntax ???", isOpen: false);
        var errorWindow = Show(invalidMermaid);
        try
        {
            Assert.That(invalidMermaid.Template, Is.Not.Null);
            Assert.That(invalidMermaid.HasError, Is.True);
            Assert.That(invalidMermaid.IsFallbackVisible, Is.True);
            Assert.That(invalidMermaid.IsRendered, Is.False);
            Assert.That(invalidMermaid.Fallback.IsAttachedToVisualTree(), Is.True);
            Assert.That(invalidMermaid.Fallback.GetVisualAncestors().All(visual => visual.IsVisible), Is.True);
        }
        finally
        {
            errorWindow.Close();
        }

        var validMermaid = new MarkdownMermaid();
        validMermaid.Update("flowchart LR\nA-->B", isOpen: false);
        validMermaid.IsSourceVisible = true;
        var toggleWindow = Show(validMermaid);
        try
        {
            Assert.That(validMermaid.Template, Is.Not.Null);
            Assert.That(validMermaid.IsDiagramReady, Is.True);
            Assert.That(validMermaid.IsFallbackVisible, Is.True);
            Assert.That(validMermaid.IsRendered, Is.False);
            Assert.That(validMermaid.Fallback.IsAttachedToVisualTree(), Is.True);
            Assert.That(validMermaid.Fallback.GetVisualAncestors().All(visual => visual.IsVisible), Is.True);

            validMermaid.IsSourceVisible = false;
            toggleWindow.UpdateLayout();
            Assert.That(validMermaid.IsFallbackVisible, Is.False);
            Assert.That(validMermaid.IsRendered, Is.True);
            Assert.That(validMermaid.Diagram.IsAttachedToVisualTree(), Is.True);
        }
        finally
        {
            toggleWindow.Close();
        }
    });

    [Test]
    public Task MarkdownMermaid_BuildRequested_SupportsAsyncLoadingAndDropsStaleResults() => Run(async () =>
    {
        var renderer = new MarkdownRenderer();
        var pending = new List<MermaidBuildRequestedEventArgs>();
        renderer.AddHandler(MarkdownMermaid.BuildRequestedEvent, (_, args) =>
        {
            args.Handled = true;
            pending.Add(args);
        });

        renderer.DocumentUpdate = new MarkdownDocumentUpdate.Full(
            Markdown.Parse("```mermaid\nflowchart LR\nA-->B\n```", MarkdownUpdateProducer.DefaultPipeline));

        var window = Show(renderer);
        try
        {
            var mermaid = renderer.GetVisualDescendants().OfType<MarkdownMermaid>().Single();
            Assert.That(pending, Has.Count.EqualTo(1));
            Assert.That(mermaid.IsLoading, Is.True);
            Assert.That(mermaid.IsDiagramReady, Is.False);
            Assert.That(mermaid.Classes, Contains.Item(":loading"));

            var firstRequest = pending[0];
            var oldDocument = await Task.Run(() => firstRequest.Build());

            // Update source to trigger a second build before completing the first request.
            mermaid.Update("flowchart TD\nC-->D", isOpen: false);
            Assert.That(pending, Has.Count.EqualTo(2));

            // Delivering the stale first build must be ignored cleanly.
            firstRequest.Complete(oldDocument);
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.That(mermaid.IsLoading, Is.True);

            var secondRequest = pending[1];
            await Task.Run(() => secondRequest.Complete(secondRequest.Build()));
            for (var attempt = 0; attempt < 50 && mermaid.IsLoading; attempt++)
            {
                global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                await Task.Delay(10);
            }

            window.UpdateLayout();
            Assert.That(mermaid.IsLoading, Is.False);
            Assert.That(mermaid.IsDiagramReady, Is.True);
            Assert.That(mermaid.Classes, Does.Not.Contain(":loading"));
            Assert.That(mermaid.Classes, Contains.Item(":ready"));
            Assert.That(mermaid.Diagram.Text, Does.Contain("C-->D"));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task ImageNestedInsideEmphasis_RetainsOuterLinkAndDecodesEntityAlt() => Run(() =>
    {
        var renderer = CreateRenderer("[**![Badge](unsupported:badge)**](https://example.com)\n\n![A &amp; B](unsupported:entity)");
        var window = Show(renderer);
        try
        {
            var images = renderer.GetVisualDescendants().OfType<MarkdownImage>().ToArray();
            Assert.That(images.Length, Is.EqualTo(2));
            Assert.That(images[0].IsLinked, Is.True);
            Assert.That(images[1].IsLinked, Is.False);
            Assert.That(images[1].AltText, Is.EqualTo("A & B"));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task StackedTableHeader_RetainsDecodedHtmlEntity() => Run(() =>
    {
        var renderer = CreateRenderer("| A &amp; B | Value |\n| --- | --- |\n| One | Two |");
        var window = Show(renderer);
        try
        {
            var table = renderer.GetVisualDescendants().OfType<MarkdownTable>().Single();
            table.LayoutMode = MarkdownTableLayoutMode.Stacked;
            window.UpdateLayout();

            var headerCell = table.GetVisualDescendants().OfType<MarkdownTableCell>()
                .Single(value => value.IsHeader && value.ColumnIndex == 0);
            var dataCell = table.GetVisualDescendants().OfType<MarkdownTableCell>()
                .Single(value => !value.IsHeader && value.ColumnIndex == 0);
            var headerText = string.Concat(headerCell.GetVisualDescendants().OfType<MarkdownTextBlock>().Select(t => t.LayoutText));
            Assert.That(headerText, Is.EqualTo("A & B"));
            Assert.That(dataCell.HeaderText, Is.EqualTo("A & B"));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task NestedTable_Source_RetainsLinkAndInlineCodeSemantics() => Run(() =>
    {
        var renderer = CreateRenderer("""
            > | Name | Value |
            > | --- | --- |
            > | [Docs](https://example.com) | `x * y` |
            """);
        var window = Show(renderer);
        try
        {
            var table = renderer.GetVisualDescendants().OfType<MarkdownTable>().Single();
            Assert.That(table.Source, Is.Not.Null);
            Assert.That(table.Source, Does.Contain("[Docs](https://example.com)"));
            Assert.That(table.Source, Does.Contain("`x * y`"));

            var reparsed = CreateRenderer(table.Source ?? string.Empty);
            var reparsedWindow = Show(reparsed);
            try
            {
                var hasExpectedLink = reparsed.GetVisualDescendants()
                    .OfType<MarkdownTextBlock>()
                    .SelectMany(t => t.Inlines ?? Enumerable.Empty<global::Avalonia.Controls.Documents.Inline>())
                    .OfType<Link>()
                    .Any(l => l.HRef?.OriginalString == "https://example.com");
                Assert.That(hasExpectedLink, Is.True);
            }
            finally
            {
                reparsedWindow.Close();
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task StandaloneMarkdownTable_UpdateMetadata_EnablesStackedLayoutAndMeasuresNaturalWidth() => Run(() =>
    {
        var grid = new MarkdownTableGrid { MaxColumnWidth = 240 };
        var header0 = new MarkdownTableCell { IsHeader = true, Content = new MarkdownTextBlock { Text = "Column A" } };
        var header1 = new MarkdownTableCell { IsHeader = true, Content = new MarkdownTextBlock { Text = "Column B" } };
        var cell0 = new MarkdownTableCell { HeaderText = "Column A", IsFirstDataRow = true, Content = new MarkdownTextBlock { Text = new string('X', 80) } };
        var cell1 = new MarkdownTableCell { HeaderText = "Column B", IsFirstDataRow = true, IsLastColumn = true, IsLastRow = true, Content = new MarkdownTextBlock { Text = new string('Y', 80) } };

        Grid.SetRow(header0, 0);
        Grid.SetColumn(header0, 0);
        Grid.SetRow(header1, 0);
        Grid.SetColumn(header1, 1);
        Grid.SetRow(cell0, 1);
        Grid.SetColumn(cell0, 0);
        Grid.SetRow(cell1, 1);
        Grid.SetColumn(cell1, 1);
        grid.Children.AddRange([header0, header1, cell0, cell1]);

        var table = new MarkdownTable
        {
            LayoutMode = MarkdownTableLayoutMode.Auto,
            Content = grid
        };
        table.UpdateMetadata(columnCount: 2, rowCount: 2, dataRowCount: 1, hasSpans: false, isNumericMatrix: false, source: "| Column A | Column B |");

        var window = Show(table, width: 220, height: 400);
        try
        {
            Assert.That(grid.MeasureNaturalMatrixWidth(), Is.GreaterThan(220));
            Assert.That(table.CanUseStackedLayout, Is.True);
            Assert.That(table.EffectiveLayoutMode, Is.EqualTo(MarkdownTableLayoutMode.Stacked));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task MarkdownMermaid_CustomSplitTemplateAndCopyingToClipboard_SupportsSideBySideAndInterception() => Run(async () =>
    {
        var mermaid = new MarkdownMermaid();
        mermaid.Update("flowchart LR\nA-->B", isOpen: false);
        mermaid.Template = new FuncControlTemplate<MarkdownMermaid>((_, scope) =>
            new StackPanel
            {
                Children =
                {
                    new Button { Name = MarkdownMermaid.CopyButtonPartName }.RegisterInNameScope(scope),
                    new global::Avalonia.Controls.Presenters.ContentPresenter
                    {
                        Name = MarkdownMermaid.ContentPresenterPartName,
                        [~ContentControl.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty)
                    }.RegisterInNameScope(scope),
                    new PanAndZoom
                    {
                        Name = MarkdownMermaid.PanAndZoomPartName,
                        [~ContentControl.ContentProperty] = new TemplateBinding(MarkdownMermaid.DiagramProperty)
                    }.RegisterInNameScope(scope)
                }
            });

        var window = Show(mermaid, width: 600, height: 500);
        try
        {
            // Custom templates can show both Fallback and Diagram simultaneously when desired.
            Assert.That(mermaid.Fallback.IsAttachedToVisualTree(), Is.True);
            Assert.That(mermaid.Fallback.IsVisible, Is.True);
            Assert.That(mermaid.Fallback.Text, Is.EqualTo("flowchart LR\nA-->B"));
            Assert.That(mermaid.Diagram.IsAttachedToVisualTree(), Is.True);
            Assert.That(mermaid.Diagram.IsVisible, Is.True);

            var clipboard = window.Clipboard ?? throw new AssertionException("Missing clipboard.");
            await clipboard.SetTextAsync("preserved");

            var copyCount = 0;
            void InterceptCopy(object? sender, RoutedEventArgs args)
            {
                copyCount++;
                args.Handled = true;
            }

            mermaid.CopyingToClipboard += InterceptCopy;
            var copyButton = mermaid.GetVisualDescendants().OfType<Button>().Single(b => b.Name == MarkdownMermaid.CopyButtonPartName);
            copyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(copyCount, Is.EqualTo(1));
            Assert.That(await clipboard.TryGetTextAsync(), Is.EqualTo("preserved"));

            mermaid.CopyingToClipboard -= InterceptCopy;
            copyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(await clipboard.TryGetTextAsync(), Is.EqualTo("flowchart LR\nA-->B"));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task MathPresenter_DefaultTemplateImplicitThemeAndToolbarActions_WorkCleanly() => Run(async () =>
    {
        var math = new MathPresenter();
        math.Update(@"\text{中文}", isOpen: false);
        Assert.That(math.HasError, Is.True);
        Assert.That(math.IsRendered, Is.False);
        Assert.That(math.Classes, Contains.Item(":error"));
        Assert.That(math.Classes, Does.Not.Contain(":ready"));

        // Verify zero-config rendering without loading any library Styles.axaml.
        var standaloneWindow = new Window { Width = 400, Height = 300, Content = math };
        try
        {
            standaloneWindow.Show();
            standaloneWindow.UpdateLayout();
            Assert.That(math.Template, Is.Not.Null);
            Assert.That(math.Fallback.IsAttachedToVisualTree(), Is.True);

            math.Update(@"x^2 + y^2 = z^2", isOpen: false);
            standaloneWindow.UpdateLayout();
            Assert.That(math.HasError, Is.False);
            Assert.That(math.IsRendered, Is.True);
            Assert.That(math.Classes, Contains.Item(":ready"));
            Assert.That(math.Formula.IsAttachedToVisualTree(), Is.True);
        }
        finally
        {
            standaloneWindow.Close();
        }

        // Verify implicit ControlTheme targeting typeof(MathPresenter), ExpandRequested, and CopyingToClipboard.
        var themedMath = new MathPresenter();
        themedMath.Update(@"\sum_{i=1}^{n} i^2", isOpen: false);
        var themeWindow = new Window
        {
            Width = 500,
            Height = 300,
            Resources =
            {
                [typeof(MathPresenter)] = new ControlTheme(typeof(MathPresenter))
                {
                    Setters = { new Setter(TemplatedControl.TemplateProperty, CreateMathToolbarTemplate()) }
                }
            },
            Content = themedMath
        };
        try
        {
            themeWindow.Show();
            themeWindow.UpdateLayout();

            var expandCount = 0;
            themedMath.ExpandRequested += (_, _) => expandCount++;
            var expandBtn = themedMath.GetVisualDescendants().OfType<Button>().Single(b => b.Name == MathPresenter.ExpandButtonPartName);
            expandBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(expandCount, Is.EqualTo(1));

            var copyBtn = themedMath.GetVisualDescendants().OfType<Button>().Single(b => b.Name == MathPresenter.CopyButtonPartName);
            var clipboard = themeWindow.Clipboard ?? throw new AssertionException("Missing clipboard.");
            await clipboard.SetTextAsync("initial");

            var copyCount = 0;
            void InterceptCopy(object? sender, RoutedEventArgs args)
            {
                copyCount++;
                args.Handled = true;
            }

            themedMath.CopyingToClipboard += InterceptCopy;
            copyBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(copyCount, Is.EqualTo(1));
            Assert.That(await clipboard.TryGetTextAsync(), Is.EqualTo("initial"));

            themedMath.CopyingToClipboard -= InterceptCopy;
            copyBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(await clipboard.TryGetTextAsync(), Is.EqualTo(@"\sum_{i=1}^{n} i^2"));
        }
        finally
        {
            themeWindow.Close();
        }
    });

    private static IControlTemplate CreateTableToolbarTemplate() =>
        new FuncControlTemplate<MarkdownTable>((_, scope) =>
            new StackPanel
            {
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Children =
                        {
                            new Button { Name = "PART_TableViewButton" }.RegisterInNameScope(scope),
                            new Button { Name = "PART_StackedViewButton" }.RegisterInNameScope(scope),
                            new Button { Name = "PART_ExpandButton" }.RegisterInNameScope(scope)
                        }
                    },
                    new ScrollViewer
                    {
                        Name = "PART_ScrollViewer",
                        [~ScrollViewer.HorizontalScrollBarVisibilityProperty] =
                            new TemplateBinding(MarkdownTable.EffectiveHorizontalScrollBarVisibilityProperty),
                        Content = new global::Avalonia.Controls.Presenters.ContentPresenter
                        {
                            Name = "PART_ContentPresenter",
                            [~ContentControl.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty)
                        }.RegisterInNameScope(scope)
                    }.RegisterInNameScope(scope)
                }
            });

    private static IControlTemplate CreateMathToolbarTemplate() =>
        new FuncControlTemplate<MathPresenter>((_, scope) =>
            new StackPanel
            {
                Children =
                {
                    new Button { Name = "PART_CopyButton" }.RegisterInNameScope(scope),
                    new Button { Name = "PART_ExpandButton" }.RegisterInNameScope(scope),
                    new global::Avalonia.Controls.Presenters.ContentPresenter
                    {
                        Name = "PART_ContentPresenter",
                        [~ContentControl.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty)
                    }.RegisterInNameScope(scope)
                }
            });

    private static MarkdownRenderer CreateRenderer(string source)
    {
        return new MarkdownRenderer
        {
            DocumentUpdate = new MarkdownDocumentUpdate.Full(Markdown.Parse(source, MarkdownUpdateProducer.DefaultPipeline))
        };
    }

    private static Window Show(Control control, double width = 700, double height = 800)
    {
        var window = new Window
        {
            Width = width,
            Height = height
        };
        window.Styles.Add(new StyleInclude(new Uri("avares://LiveMarkdown.Avalonia.Tests/"))
        {
            Source = new Uri("avares://LiveMarkdown.Avalonia.Mermaid/Styles.axaml")
        });
        window.Content = control;
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static void Append(MarkdownRenderer renderer, string source, string addition)
    {
        renderer.DocumentUpdate = new MarkdownDocumentUpdate.Incremental(
            renderer.DocumentUpdate!,
            Markdown.Parse(source + addition, MarkdownUpdateProducer.DefaultPipeline),
            new ObservableStringBuilderChangedEventArgs(source.Length, addition.Length, source.Length + addition.Length, 1));
    }

    private static Task Run(Action action) => HeadlessSession.Current.Dispatch(action, CancellationToken.None);

    private static Task Run(Func<Task> action) => HeadlessSession.Current.Dispatch(action, CancellationToken.None);
}
