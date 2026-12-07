using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Interactivity;
using Markdig.Syntax;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Markdig;
using NUnit.Framework;

namespace LiveMarkdown.Avalonia.Tests;

[TestFixture]
[NonParallelizable]
public class MarkdownTemplateTests
{
    [TestCase(false)]
    [TestCase(true)]
    public Task CodeInlines_StringAddClearAndReplacementShareOneSource(bool mounted) => Run(() =>
    {
        var code = new CodeBlock { Language = "csharp" };
        var window = mounted ? Show(code) : null;
        try
        {
            code.Inlines.Add("public class Example {}");
            Assert.That(code.Code, Is.EqualTo("public class Example {}"));
            Assert.That(code.Inlines, Is.Not.Empty);
            Assert.That(code.CodeTextBlock.LayoutText, Is.EqualTo(code.Code));
            var highlighted = (global::Avalonia.Controls.Documents.Span)code.Inlines.Single();
            Assert.That(highlighted.Inlines.OfType<global::Avalonia.Controls.Documents.Run>()
                .Any(run => run.Foreground is not null), Is.True);

            code.Code = "replacement";
            Assert.That(code.CodeTextBlock.ActualText, Is.EqualTo("replacement"));
            Assert.That(code.CodeTextBlock.LayoutText, Is.EqualTo("replacement"));
            code.Inlines.Clear();
            Assert.That(code.CodeTextBlock.ActualText, Is.Empty);
            code.Inlines.Add("next");
            code.Inlines.Add(" value");
            Assert.That(code.Code, Is.EqualTo("next value"));
            code.CodeTextBlock.SelectAll();
            Assert.That(code.CodeTextBlock.ActualSelectedText, Is.EqualTo("next value"));
            code.Code = null;
            Assert.That(code.CodeTextBlock.LayoutText, Is.Empty);
            window?.UpdateLayout();
            Assert.That(code.CodeTextBlock.TextLayout.Width, Is.Zero);

            code.Inlines.Add("restored");
            code.Template = ContentTemplate(true);
            window?.UpdateLayout();
            Assert.That(code.CodeTextBlock.ActualText, Is.EqualTo("restored"));
        }
        finally
        {
            window?.Close();
        }
    });

    [Test]
    public Task CodeContent_AttachingDeferredPresenterRevealsOnlyAppendedText() => Run(() =>
    {
        const string source = "```text\nprefix";
        var renderer = CreateRenderer(source);
        renderer.StreamingRevealMode = MarkdownStreamingRevealMode.Character;
        renderer.StreamingRevealDuration = TimeSpan.FromMinutes(1);
        var window = Show(renderer);
        try
        {
            var code = renderer.GetVisualDescendants().OfType<CodeBlock>().Single();
            var gate = new Border();
            ContentPresenter? presenter = null;
            code.Template = new FuncControlTemplate<CodeBlock>((owner, scope) =>
            {
                presenter = new ContentPresenter
                {
                    Name = "PART_ContentPresenter",
                    [!ContentPresenter.ContentProperty] = owner[!ContentControl.ContentProperty]
                }.RegisterInNameScope(scope);
                return gate;
            });
            window.UpdateLayout();
            Assert.That(code.CodeTextBlock.TemplatedParent, Is.Null);
            Assert.That(code.CodeTextBlock.IsAttachedToVisualTree(), Is.False);
            Append(renderer, source, " delta");
            // Realize the existing presenter without reapplying the CodeBlock template.
            gate.Child = presenter;
            window.UpdateLayout();
            Assert.That(code.CodeTextBlock.IsAttachedToVisualTree(), Is.True);
            Assert.That(code.CodeTextBlock.ActiveRevealSpans.Select(span => (span.Start, span.Length)),
                Is.EqualTo(new[] { (6, 6) }));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task CodeContent_CoalescedRunEditsKeepSearchAndLayoutCurrent() => Run(() =>
    {
        const string source = "```text\nfirst";
        var renderer = CreateRenderer(source);
        var window = Show(renderer);
        try
        {
            var code = renderer.GetVisualDescendants().OfType<CodeBlock>().Single();
            var text = code.CodeTextBlock;
            renderer.ApplyTextSearch("target");
            Assert.That(text.LayoutText, Is.EqualTo("first"));
            Append(renderer, source, " target");
            Assert.That(text.LayoutText, Is.EqualTo("first target"));
            Append(renderer, source + " target", " target");
            Assert.That(text.LayoutText, Is.EqualTo("first target target"));
            Assert.That(renderer.TextSearchMatches.Select(match => match.Range), Is.EqualTo(new[]
            {
                new TextHighlightRange(6, 6),
                new TextHighlightRange(13, 6)
            }));
            renderer.SelectAll();
            Assert.That(renderer.SelectedText, Is.EqualTo("first target target"));
            window.UpdateLayout();
            var renderedText = string.Concat(text.TextLayout.TextLines
                .SelectMany(line => line.TextRuns)
                .OfType<global::Avalonia.Media.TextFormatting.ShapedTextRun>()
                .Select(run => run.Text.ToString()));
            Assert.That(renderedText, Is.EqualTo("first target target"));
            Assert.That(renderer.RenderedTextProjection!.Buffers.Single().Text.ToString(),
                Is.EqualTo("first target target"));
        }
        finally
        {
            window.Close();
        }
    });

    [TestCase(false)]
    [TestCase(true)]
    public Task ClearSelection_WhileContentIsOmittedDoesNotRestoreOldRanges(bool replaceRenderer) => Run(() =>
    {
        var renderer = CreateRenderer("> target");
        var text = renderer.EnumerateTextBlocks().Single();
        var window = Show(renderer);
        try
        {
            MarkdownContentControl owner = replaceRenderer ? renderer :
                renderer.GetVisualDescendants().OfType<MarkdownQuote>().Single();
            for (var i = 0; i < 2; i++)
            {
                renderer.SelectAll();
                Assert.That(renderer.SelectedText, Is.EqualTo("target"));
                owner.Template = new FuncControlTemplate<MarkdownContentControl>((_, _) => new Border());
                window.UpdateLayout();
                Assert.That(text.IsAttachedToVisualTree(), Is.False);
                renderer.ClearSelection();
                owner.Template = ContentTemplate(i == 0);
                window.UpdateLayout();
                Assert.That(text.SelectionStart, Is.EqualTo(text.SelectionEnd));
                Assert.That(renderer.SelectedText, Is.Empty);
                Assert.That(renderer.CanCopy, Is.False);
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task UnrealizedScopeChanges_TransferSelectedContentWithoutLosingCanCopy() => Run(() =>
    {
        var first = CreateRenderer("first");
        var second = CreateRenderer("second");
        var root = new StackPanel { Children = { first, second } };
        MarkdownTextBlock.SetIsSelectionScope(root, true);
        first.SelectAll();
        Assert.That(second.SelectedText, Is.EqualTo("first" + Environment.NewLine + "second"));
        MarkdownTextBlock.SetIsSelectionScope(root, false);
        first.ClearSelection();
        Assert.That(first.SelectedText, Is.Empty);
        Assert.That(first.CanCopy, Is.False);
        Assert.That(second.SelectedText, Is.EqualTo("second"));
        Assert.That(second.CanCopy, Is.True);
        MarkdownTextBlock.SetIsSelectionScope(root, true);
        Assert.That(first.CanCopy, Is.True);
        first.ClearSelection();
        Assert.That(second.SelectedText, Is.Empty);
        Assert.That(second.CanCopy, Is.False);
    });

    [Test]
    public Task ExtensionTypography_FollowsOwnerAcrossContentAndTemplateChanges() => Run(() =>
    {
        var math = new MathPresenter { FontSize = 37, Foreground = Brushes.Magenta };
        math.Update("x+y", true);
        var mermaid = new MarkdownMermaid { FontSize = 37, Foreground = Brushes.Magenta };
        mermaid.Update("graph TD\nA-->B", true);
        var window = Show(new StackPanel { Children = { math, mermaid } });
        try
        {
            Assert.That(math.Fallback.FontSize, Is.EqualTo(37));
            Assert.That(math.Fallback.Foreground, Is.EqualTo(Brushes.Magenta));
            Assert.That(mermaid.Fallback.FontSize, Is.EqualTo(37));
            Assert.That(mermaid.Fallback.Foreground, Is.EqualTo(Brushes.Magenta));
            math.Update("x+y", false);
            mermaid.Update("graph TD\nA-->B", false);
            Assert.That(math.Formula.FontSize, Is.EqualTo(37));
            Assert.That(mermaid.Diagram.FontSize, Is.EqualTo(37));
            Assert.That(mermaid.Diagram.Foreground, Is.EqualTo(Brushes.Magenta));

            // Specialized diagram label sizing is independent of the base font size.
            mermaid.Diagram.NodeLabelFontSize = 23;
            math.Template = ContentTemplate(true);
            mermaid.Template = ContentTemplate(false);
            math.FontSize = 29;
            mermaid.FontSize = 29;
            math.Foreground = Brushes.Teal;
            mermaid.Foreground = Brushes.Teal;
            math.Update("x+", true);
            mermaid.Update("graph TD\nA-->", true);
            window.UpdateLayout();
            Assert.That(math.Fallback.FontSize, Is.EqualTo(29));
            Assert.That(math.Fallback.Foreground, Is.EqualTo(Brushes.Teal));
            Assert.That(math.Formula.FontSize, Is.EqualTo(29));
            Assert.That(mermaid.Fallback.FontSize, Is.EqualTo(29));
            Assert.That(mermaid.Fallback.Foreground, Is.EqualTo(Brushes.Teal));
            Assert.That(mermaid.Diagram.FontSize, Is.EqualTo(29));
            Assert.That(mermaid.Diagram.Foreground, Is.EqualTo(Brushes.Teal));
            Assert.That(mermaid.Diagram.NodeLabelFontSize, Is.EqualTo(23));
        }
        finally
        {
            window.Close();
        }
    });

    [TestCase(false)]
    [TestCase(true)]
    public Task TemplateWithoutContent_CanBeReplacedWhileStreamingContinues(bool replaceRenderer) => Run(() =>
    {
        const string source = "> Quote";
        var renderer = CreateRenderer(source);
        var window = Show(renderer);

        try
        {
            MarkdownContentControl target = replaceRenderer ? renderer :
                renderer.GetVisualDescendants().OfType<MarkdownQuote>().Single();
            var content = target.Content;
            target.Template = new FuncControlTemplate<MarkdownContentControl>((_, _) => new Border());
            window.UpdateLayout();
            Assert.That(TextBlocks(renderer), Is.Empty);

            Append(renderer, source, " continued");
            target.Template = ContentTemplate(true);
            window.UpdateLayout();
            Assert.That(target.Content, Is.SameAs(content));
            Assert.That(TextBlocks(renderer).Single().ActualText, Is.EqualTo("Quote continued"));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task ListMarkerAndAlert_ExposeSemanticStateToTemplates() => Run(() =>
    {
        const string source = "1. First\n2. Second\n\n> [!WARNING]\n> Be careful";
        var renderer = new MarkdownRenderer
        {
            DocumentUpdate = new MarkdownDocumentUpdate.Full(
                Markdown.Parse(source, new MarkdownPipelineBuilder().UseAlertBlocks().Build()))
        };
        var window = Show(renderer);

        try
        {
            var markers = renderer.GetVisualDescendants().OfType<MarkdownListMarker>().ToArray();
            var alert = renderer.GetVisualDescendants().OfType<MarkdownAlert>().Single();
            Assert.Multiple(() =>
            {
                Assert.That(markers.Select(marker => marker.Number), Is.EqualTo(new[] { 1, 2 }));
                Assert.That(markers.SelectMany(marker => marker.GetVisualDescendants().OfType<TextBlock>())
                    .Select(text => text.Text), Is.EqualTo(new[] { "1.", "2." }));
                Assert.That(alert.Kind, Is.EqualTo("WARNING"));
            });

            markers[0].Template = new FuncControlTemplate<MarkdownListMarker>((_, _) =>
                new Border { Width = 12, Height = 12, Background = Brushes.Teal });
            alert.Template = ContentTemplate(true);
            window.UpdateLayout();
            Assert.That(markers[0].GetVisualDescendants().OfType<TextBlock>(), Is.Empty);
            Assert.That(TextBlocks(renderer).Last().ActualText, Is.EqualTo("Be careful"));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task TableScrollingPolicy_CanBeOverriddenByStyles() => Run(() =>
    {
        var renderer = CreateRenderer("| A |\n| --- |\n| Cell |");
        var style = new Style(selector => selector.OfType<MarkdownTable>());
        style.Setters.Add(new Setter(MarkdownTable.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled));
        style.Setters.Add(new Setter(MarkdownTable.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto));
        renderer.Styles.Add(style);
        var window = Show(renderer);

        try
        {
            var viewer = renderer.GetVisualDescendants().OfType<ScrollViewer>().Single();
            Assert.That(viewer.HorizontalScrollBarVisibility, Is.EqualTo(ScrollBarVisibility.Disabled));
            Assert.That(viewer.VerticalScrollBarVisibility, Is.EqualTo(ScrollBarVisibility.Auto));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task CodeBlockTemplateReplacement_TransfersContentAndContinuesStreaming() => Run(() =>
    {
        const string source = "```text\ncode";
        var renderer = CreateRenderer(source);
        var window = Show(renderer);

        try
        {
            var code = renderer.GetVisualDescendants().OfType<CodeBlock>().Single();
            renderer.ApplyTextSearch("code");
            code.CodeTextBlock!.SelectAll();
            var selected = code.CodeTextBlock.ActualSelectedText;

            for (var pass = 0; pass < 2; pass++)
            {
                var text = code.CodeTextBlock;
                code.Template = ContentTemplate(pass == 0);
                window.UpdateLayout();
                Assert.That(code.CodeTextBlock, Is.SameAs(text));
                Assert.That(code.CodeTextBlock.ActualText, Is.EqualTo("code"));
                Assert.That(code.CodeTextBlock.ActualSelectedText, Is.EqualTo(selected));
                Assert.That(renderer.SelectedText, Is.EqualTo(selected));
                Assert.That(renderer.TextSearchMatches, Has.Count.EqualTo(1));
            }

            renderer.ClearSelection();
            Append(renderer, source, " continued");
            window.UpdateLayout();
            Assert.That(code.CodeTextBlock!.ActualText, Is.EqualTo("code continued"));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task NestedBlocks_ReplaceTemplatesWithoutLosingContentSelectionOrSearch() => Run(() =>
    {
        const string source = "# Heading\n\n> Quote\n\n- First\n- Second\n\n---\n\n| A | B |\n| :-- | --: |\n| Left | Right |";
        var renderer = CreateRenderer(source);
        var window = Show(renderer);

        try
        {
            var controls = renderer.GetSelfAndVisualDescendants().OfType<MarkdownContentControl>().ToArray();
            var content = controls.Select(control => control.Content).ToArray();
            var texts = TextBlocks(renderer);
            renderer.SelectAll();
            var selection = renderer.SelectedText;
            renderer.ApplyTextSearch("Right");

            for (var pass = 0; pass < 3; pass++)
            {
                foreach (var control in controls)
                {
                    if (pass == 2)
                    {
                        control.ClearValue(TemplatedControl.TemplateProperty);
                    }
                    else
                    {
                        control.Template = ContentTemplate(pass == 0);
                    }
                }

                window.UpdateLayout();

                Assert.Multiple(() =>
                {
                    Assert.That(controls.Select(control => control.Content), Is.EqualTo(content));
                    Assert.That(TextBlocks(renderer), Is.EqualTo(texts));
                    Assert.That(renderer.SelectedText, Is.EqualTo(selection));
                    Assert.That(renderer.CanCopy, Is.True);
                    Assert.That(renderer.TextSearchMatches, Has.Count.EqualTo(1));
                    Assert.That(texts, Has.All.Matches<MarkdownTextBlock>(text => text is not null && text.Bounds.Height > 0));
                });
            }

            renderer.ClearSelection();
            Append(renderer, source, "\n| New | Last |");
            window.UpdateLayout();
            Assert.That(TextBlocks(renderer).Select(text => text.ActualText), Does.Contain("Last"));
            Assert.That(renderer.GetVisualDescendants().OfType<MarkdownTableCell>(), Has.Exactly(6).Items);
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task CustomTableAndCellStyles_WorkBeforeFirstLayoutAndAfterReplacement() => Run(() =>
    {
        var renderer = CreateRenderer("| A | B |\n| :-- | --: |\n| Left | Right |");
        var tableStyle = new Style(selector => selector.OfType<MarkdownTable>());
        tableStyle.Setters.Add(new Setter(TemplatedControl.TemplateProperty, ContentTemplate(false)));
        renderer.Styles.Add(tableStyle);
        var cellStyle = new Style(selector => selector.OfType<MarkdownTableCell>());
        cellStyle.Setters.Add(new Setter(TemplatedControl.TemplateProperty, ContentTemplate(true)));
        renderer.Styles.Add(cellStyle);
        var window = Show(renderer);

        try
        {
            var table = renderer.GetVisualDescendants().OfType<MarkdownTable>().Single();
            var cells = renderer.GetVisualDescendants().OfType<MarkdownTableCell>().ToArray();
            Assert.Multiple(() =>
            {
                Assert.That(table.GetVisualDescendants().OfType<ScrollViewer>(), Is.Empty);
                Assert.That(cells.Count(cell => cell.IsHeader), Is.EqualTo(2));
                Assert.That(cells.Count(cell => cell.IsLastRow), Is.EqualTo(2));
                Assert.That(cells.Count(cell => cell.IsLastColumn), Is.EqualTo(2));
                Assert.That(cells[1].HorizontalContentAlignment, Is.EqualTo(HorizontalAlignment.Right));
                Assert.That(cells[1].Presenter!.HorizontalContentAlignment, Is.EqualTo(HorizontalAlignment.Right));
            });

            table.Template = ContentTemplate(true);
            window.UpdateLayout();
            Assert.That(renderer.GetVisualDescendants().OfType<MarkdownTableCell>(), Is.EqualTo(cells));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task DefaultContentTemplate_ForwardsDecorationAndAlignment() => Run(() =>
    {
        var content = new MarkdownTextBlock { Text = "Content" };
        var control = new MarkdownQuote
        {
            Content = content,
            Background = Brushes.DarkBlue,
            BorderBrush = Brushes.Orange,
            BorderThickness = new Thickness(3),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(7),
            HorizontalContentAlignment = HorizontalAlignment.Right,
            VerticalContentAlignment = VerticalAlignment.Bottom
        };
        var window = Show(control);

        try
        {
            var presenter = control.Presenter!;
            Assert.Multiple(() =>
            {
                Assert.That(presenter.Background, Is.SameAs(control.Background));
                Assert.That(presenter.BorderBrush, Is.SameAs(control.BorderBrush));
                Assert.That(presenter.BorderThickness, Is.EqualTo(control.BorderThickness));
                Assert.That(presenter.CornerRadius, Is.EqualTo(control.CornerRadius));
                Assert.That(presenter.Padding, Is.EqualTo(control.Padding));
                Assert.That(presenter.HorizontalContentAlignment, Is.EqualTo(HorizontalAlignment.Right));
                Assert.That(presenter.VerticalContentAlignment, Is.EqualTo(VerticalAlignment.Bottom));
            });

            control.Padding = new Thickness(13);
            window.UpdateLayout();
            Assert.That(presenter.Padding, Is.EqualTo(control.Padding));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task TypographyAndCodeDecoration_FollowThePublicControlProperties() => Run(() =>
    {
        var renderer = CreateRenderer("# Heading\n\n> Quote\n\n```text\nCode\n```");
        var window = Show(renderer);

        try
        {
            var heading = renderer.GetVisualDescendants().OfType<MarkdownHeading>().Single();
            var quote = renderer.GetVisualDescendants().OfType<MarkdownQuote>().Single();
            var code = renderer.GetVisualDescendants().OfType<CodeBlock>().Single();
            heading.FontSize = 31;
            quote.FontSize = 23;
            code.FontSize = 19;
            code.Background = Brushes.Navy;
            code.BorderBrush = Brushes.Gold;
            code.BorderThickness = new Thickness(3);
            code.CornerRadius = new CornerRadius(12);
            code.Padding = new Thickness(11);
            window.UpdateLayout();

            var frame = code.GetVisualChildren().OfType<Border>().Single();
            Assert.Multiple(() =>
            {
                Assert.That(heading.GetVisualDescendants().OfType<MarkdownTextBlock>().Single().FontSize, Is.EqualTo(31));
                Assert.That(quote.GetVisualDescendants().OfType<MarkdownTextBlock>().Single().FontSize, Is.EqualTo(23));
                Assert.That(code.CodeTextBlock!.FontSize, Is.EqualTo(19));
                Assert.That(frame.Background, Is.SameAs(code.Background));
                Assert.That(frame.BorderBrush, Is.SameAs(code.BorderBrush));
                Assert.That(frame.BorderThickness, Is.EqualTo(code.BorderThickness));
                Assert.That(frame.CornerRadius, Is.EqualTo(code.CornerRadius));
                Assert.That(code.GetVisualDescendants().OfType<Border>().Any(border => border.Padding == code.Padding), Is.True);
            });
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task ImageTemplateReplacement_PreservesLoadedImageAndLegacyLinkAccess() => Run(() =>
    {
        var image = new MarkdownImage();
        var source = new DrawingImage
        {
            Drawing = new GeometryDrawing
            {
                Brush = Brushes.Teal,
                Geometry = new RectangleGeometry(new Rect(0, 0, 24, 24))
            }
        };
        image.Image.Source = source;
        var link = new Link { ImageContent = image };
        var window = Show(image);

        try
        {
            var persistentImage = image.Image;
            image.Template = ContentTemplate(true);
            window.UpdateLayout();

            Assert.Multiple(() =>
            {
                Assert.That(link.Image, Is.SameAs(persistentImage));
                Assert.That(image.GetVisualDescendants().OfType<Image>().Single(), Is.SameAs(persistentImage));
                Assert.That(link.Inlines, Has.Count.EqualTo(1));
                Assert.That(persistentImage.Source, Is.SameAs(source));
            });

            link.Image = persistentImage;
            Assert.That(link.ImageContent, Is.SameAs(image));

            link.Image = new Image();
            Assert.That(link.Inlines, Has.Count.EqualTo(1));
            link.Image = null;
            Assert.That(link.Inlines, Is.Empty);
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task ImageNodeUpdate_PreservesAnImageSuppliedThroughTheLegacyProperty() => Run(() =>
    {
        var node = new LinkInlineNode();
        var owner = new DocumentNode(new MarkdownRenderer());
        var source = new Markdig.Syntax.Inlines.LinkInline("relative.png", string.Empty)
        {
            IsImage = true
        };
        var change = new ObservableStringBuilderChangedEventArgs(0, int.MaxValue, 0, 1);
        node.Update(owner, source, change, CancellationToken.None);
        var link = (Link)node.Inline;
        var suppliedImage = new Image();
        link.Image = suppliedImage;

        source.Url = "updated.png";
        node.Update(owner, source, change, CancellationToken.None);

        Assert.That(link.Image, Is.SameAs(suppliedImage));
        Assert.That(link.ImageContent, Is.SameAs(suppliedImage));
        Assert.That(link.Inlines, Has.Count.EqualTo(1));
    });

    [Test]
    public Task MathTemplateReplacement_PreservesFormulaAndSupportsFallbackRecovery() => Run(() =>
    {
        var math = new MathPresenter { Source = "x+y" };
        var window = Show(math);

        try
        {
            var formula = math.Formula;
            var displayList = formula.DisplayList;
            math.Template = ContentTemplate(true);
            window.UpdateLayout();
            Assert.That(math.Formula, Is.SameAs(formula));
            Assert.That(formula.DisplayList, Is.SameAs(displayList));
            Assert.That(TextBlock.GetBaselineOffset(math),
                Is.EqualTo(formula.Baseline + formula.TranslatePoint(default, math)!.Value.Y));

            math.Update("x+y+", true);
            window.UpdateLayout();
            Assert.That(math.Content, Is.SameAs(math.Fallback));
            Assert.That(math.Fallback.ActualText, Is.EqualTo("x+y+"));

            math.Template = ContentTemplate(false);
            math.Update("x+y+z");
            window.UpdateLayout();
            Assert.That(math.Content, Is.SameAs(formula));
            Assert.That(formula.Bounds.Height, Is.GreaterThan(0));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task MermaidTemplateReplacement_AllowsRemovingPanAndZoomAndContinuedUpdates() => Run(() =>
    {
        var mermaid = new MarkdownMermaid();
        mermaid.Update("graph TD\nA-->B", false);
        var window = Show(mermaid);

        try
        {
            var diagram = mermaid.Diagram;
            for (var pass = 0; pass < 2; pass++)
            {
                mermaid.Template = new FuncControlTemplate<MarkdownMermaid>((_, scope) =>
                    new ContentPresenter
                    {
                        Name = "DiagramPresenter",
                        [~ContentPresenter.ContentProperty] = new TemplateBinding(MarkdownMermaid.DiagramProperty)
                    }.RegisterInNameScope(scope));
                window.UpdateLayout();
                Assert.That(mermaid.GetVisualDescendants().OfType<MermaidPresenter>().Single(), Is.SameAs(diagram));
                Assert.That(mermaid.GetVisualDescendants().OfType<PanAndZoom>(), Is.Empty);
                Assert.That(diagram.RenderTransform, Is.Null);
            }

            mermaid.Update("graph TD\nA-->B\nB-->C", false);
            window.UpdateLayout();
            Assert.That(diagram.Text, Does.Contain("B-->C"));
            Assert.That(diagram.Bounds.Height, Is.GreaterThan(0));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task UnrealizedDocument_SearchSelectionAndStreamingUsePersistentContent() => Run(() =>
    {
        const string source = "# target heading\n\n> target quote\n\n- target item\n\n| target header |\n| --- |\n| target cell |\n\n```text\ntarget code";
        var renderer = CreateRenderer(source);
        var texts = renderer.EnumerateTextBlocks().ToArray();
        var projection = new MarkdownTextProjector().Project(new ObservableStringBuilderSnapshot(source, 0));
        var pattern = new TextSearchPattern("target");
        var matches = renderer.ApplyTextSearch(pattern);

        Assert.Multiple(() =>
        {
            Assert.That(renderer.Template, Is.Null);
            Assert.That(renderer.GetVisualDescendants(), Is.Empty);
            Assert.That(texts, Has.Length.EqualTo(6));
            Assert.That(matches.Select(match => match.Block), Is.EqualTo(texts));
            Assert.That(projection.Buffers.Select(buffer => buffer.Text.ToString()),
                Is.EqualTo(texts.Select(text => text.LayoutText)));
            Assert.That(renderer.RenderedTextProjection, Is.Null);
        });

        renderer.SelectAll();
        var selection = renderer.SelectedText;
        Assert.That(selection, Does.Contain("target code"));
        Assert.That(renderer.CanCopy, Is.True);
        renderer.ClearSelection();
        Assert.That(renderer.CanCopy, Is.False);

        Append(renderer, source, " target");
        Assert.That(renderer.TextSearchMatches, Has.Count.EqualTo(7));
        Assert.That(renderer.EnumerateTextBlocks(), Is.EqualTo(texts));
        Assert.That(texts.Last().LayoutText, Is.EqualTo("target code target"));
        Assert.That(renderer.GetVisualDescendants(), Is.Empty);

        Append(renderer, source + " target", " target");
        Assert.That(renderer.TextSearchMatches, Has.Count.EqualTo(8));
        Assert.That(texts.Last().LayoutText, Is.EqualTo("target code target target"));
        renderer.SelectAll();
        selection = renderer.SelectedText;
        var window = Show(renderer);
        try
        {
            Assert.That(TextBlocks(renderer), Is.EqualTo(texts));
            Assert.That(renderer.SelectedText, Is.EqualTo(selection));
            Assert.That(renderer.TextSearchMatches, Has.Count.EqualTo(8));
            Assert.That(renderer.RenderedTextProjection!.Buffers.Select(buffer => buffer.Text.ToString()),
                Is.EqualTo(texts.Select(text => text.LayoutText)));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task ImplicitAndRuntimeControlThemes_ReplaceDefaultsWithoutReplacingContent() => Run(() =>
    {
        var renderer = CreateRenderer("| target |\n| --- |\n| body |");
        var first = new ControlTheme(typeof(MarkdownTable));
        first.Setters.Add(new Setter(TemplatedControl.TemplateProperty, ContentTemplate(true)));
        first.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(17)));
        renderer.Resources[typeof(MarkdownTable)] = first;
        var texts = renderer.EnumerateTextBlocks().ToArray();
        renderer.ApplyTextSearch("target");
        var window = Show(renderer);
        try
        {
            var table = renderer.GetVisualDescendants().OfType<MarkdownTable>().Single();
            Assert.That(table.Padding, Is.EqualTo(new Thickness(17)));
            Assert.That(table.GetVisualDescendants().OfType<ScrollViewer>(), Is.Empty);
            renderer.SelectAll();
            var selected = renderer.SelectedText;

            var second = new ControlTheme(typeof(MarkdownTable));
            second.Setters.Add(new Setter(TemplatedControl.TemplateProperty, ContentTemplate(false)));
            table.Theme = second;
            window.UpdateLayout();
            Assert.That(table.Padding, Is.EqualTo(default(Thickness)));
            Assert.That(TextBlocks(renderer), Is.EqualTo(texts));
            Assert.That(renderer.SelectedText, Is.EqualTo(selected));
            Assert.That(renderer.TextSearchMatches, Has.Count.EqualTo(1));

            table.ClearValue(StyledElement.ThemeProperty);
            window.UpdateLayout();
            Assert.That(table.Padding, Is.EqualTo(new Thickness(17)));
            Assert.That(TextBlocks(renderer), Is.EqualTo(texts));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task OmittedContent_RemainsSearchableButIsAbsentFromRenderedProjection() => Run(() =>
    {
        const string source = "> target";
        var renderer = CreateRenderer(source);
        var text = renderer.EnumerateTextBlocks().Single();
        renderer.ApplyTextSearch("target");
        var window = Show(renderer);
        try
        {
            var quote = renderer.GetVisualDescendants().OfType<MarkdownQuote>().Single();
            text.SelectAll();
            var theme = new ControlTheme(typeof(MarkdownQuote));
            theme.Setters.Add(new Setter(TemplatedControl.TemplateProperty,
                new FuncControlTemplate<MarkdownQuote>((_, _) => new Border())));
            quote.Theme = theme;
            window.UpdateLayout();
            Assert.That(renderer.RenderedTextProjection!.Buffers, Is.Empty);
            Assert.That(renderer.TextSearchMatches.Single().Block, Is.SameAs(text));

            Append(renderer, source, " target");
            Assert.That(renderer.TextSearchMatches, Has.Count.EqualTo(2));
            window.UpdateLayout();
            Assert.That(renderer.RenderedTextProjection!.Buffers, Is.Empty);

            quote.ClearValue(StyledElement.ThemeProperty);
            window.UpdateLayout();
            Assert.That(TextBlocks(renderer).Single(), Is.SameAs(text));
            Assert.That(text.ActualSelectedText, Is.EqualTo("target"));
            Assert.That(renderer.SelectedText, Is.EqualTo("target"));
            Assert.That(renderer.TextSearchMatches, Has.Count.EqualTo(2));
            Assert.That(renderer.RenderedTextProjection!.Buffers.Single().Text.ToString(), Is.EqualTo("target target"));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task CodeThemeReplacement_RemovesOldButtonRouteAndKeepsText() => Run(() =>
    {
        Assert.That(CodeBlock.CopyingToClipboardEvent.OwnerType, Is.EqualTo(typeof(CodeBlock)));
        var code = new CodeBlock { Code = "target", Language = "text" };
        var text = code.CodeTextBlock;
        Assert.That(text.LayoutText, Is.EqualTo("target"));
        Assert.That(code.Template, Is.Null);
        var copies = 0;
        code.CopyingToClipboard += (_, args) =>
        {
            copies++;
            args.Handled = true;
        };
        var window = Show(code);
        try
        {
            var oldButton = code.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_CopyButton");
            oldButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(copies, Is.EqualTo(1));
            code.Template = null;
            window.UpdateLayout();
            oldButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(copies, Is.EqualTo(1));
            code.ClearValue(TemplatedControl.TemplateProperty);
            code.Theme = new ControlTheme(typeof(CodeBlock))
            {
                Setters = { new Setter(TemplatedControl.TemplateProperty, ContentTemplate(true)) }
            };
            window.UpdateLayout();
            oldButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(copies, Is.EqualTo(1));
            Assert.That(code.CodeTextBlock, Is.SameAs(text));

            code.ClearValue(StyledElement.ThemeProperty);
            window.UpdateLayout();
            var newButton = code.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_CopyButton");
            newButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(copies, Is.EqualTo(2));
            Assert.That(code.CodeTextBlock, Is.SameAs(text));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task CustomNodeEnumeration_SearchesOwnedTextAndExcludesTemplateLabels() => Run(() =>
    {
        MarkdownNode.Edit(builder => builder.Unregister<ParagraphBlockNode>().Register<SearchableParagraphNode>());
        try
        {
            var renderer = CreateRenderer("target");
            var owned = renderer.EnumerateTextBlocks().Single();
            Assert.That(renderer.ApplyTextSearch("target").Single().Block, Is.SameAs(owned));
            var theme = new ControlTheme(typeof(MarkdownQuote));
            theme.Setters.Add(new Setter(TemplatedControl.TemplateProperty,
                new FuncControlTemplate<MarkdownQuote>((_, _) => new MarkdownTextBlock { Text = "decoration" })));
            renderer.Resources[typeof(MarkdownQuote)] = theme;
            var window = Show(renderer);
            try
            {
                Assert.That(renderer.ApplyTextSearch("decoration"), Is.Empty);
                Assert.That(renderer.ApplyTextSearch("target").Single().Block, Is.SameAs(owned));
                Assert.That(renderer.RenderedTextProjection!.Buffers.Single().Text.ToString(), Is.EqualTo("decoration"));
            }
            finally
            {
                window.Close();
            }
        }
        finally
        {
            MarkdownNode.Edit(builder => builder.Unregister<SearchableParagraphNode>().Register<ParagraphBlockNode>());
        }
    });

    [Test]
    public Task UnrealizedSelection_RespectsContentAncestorVisibility() => Run(() =>
    {
        var renderer = CreateRenderer("> target");
        var quote = renderer.GetLogicalDescendants().OfType<MarkdownQuote>().Single();
        renderer.SelectAll();
        Assert.That(renderer.CanCopy, Is.True);
        quote.IsVisible = false;
        Assert.That(renderer.CanCopy, Is.False);
        Assert.That(renderer.SelectedText, Is.Empty);
        renderer.SelectAll();
        Assert.That(renderer.CanCopy, Is.False);
        quote.IsVisible = true;
        Assert.That(renderer.SelectedText, Is.EqualTo("target"));
        Assert.That(renderer.CanCopy, Is.True);
    });

    [Test]
    public Task UnrealizedSelection_RemovesReleasedTextWhenDocumentIsCleared() => Run(() =>
    {
        var renderer = CreateRenderer("# target");
        var text = renderer.EnumerateTextBlocks().Single();
        renderer.SelectAll();
        Assert.That(renderer.CanCopy, Is.True);
        renderer.DocumentUpdate = null;
        Assert.That(renderer.SelectedText, Is.Empty);
        Assert.That(renderer.CanCopy, Is.False);
        Assert.That(text.SelectionScope, Is.Null);
    });

    [Test]
    public Task InlineNodeEnumeration_IncludesNestedOwnedTextBeforeTemplates() => Run(() =>
    {
        MarkdownNode.Edit(builder => builder.Unregister<LiteralInlineNode>().Register<SearchableInlineNode>());
        try
        {
            const string source = "**nested target**";
            var renderer = CreateRenderer(source);
            var texts = renderer.EnumerateTextBlocks().ToArray();
            Assert.That(texts, Has.Length.EqualTo(2));
            Assert.That(texts[0].LayoutText, Is.EqualTo("\uFFFC"));
            Assert.That(texts[1].LayoutText, Is.EqualTo("nested target"));
            Assert.That(renderer.ApplyTextSearch("target").Single().Block, Is.SameAs(texts[1]));
            Assert.That(renderer.TextSearchMatches.Single().Range, Is.EqualTo(new TextHighlightRange(7, 6)));
            renderer.SelectAll();
            Assert.That(renderer.SelectedText, Is.EqualTo("nested target"));

            var window = Show(renderer);
            try
            {
                Assert.That(renderer.SelectedText, Is.EqualTo("nested target"));
                Assert.That(renderer.ApplyTextSearch("target").Single().Block, Is.SameAs(texts[1]));
                var quote = renderer.GetVisualDescendants().OfType<MarkdownQuote>().Single();
                for (var i = 0; i < 2; i++)
                {
                    quote.Template = ContentTemplate(i == 0);
                    window.UpdateLayout();
                    renderer.SelectAll();
                    Assert.That(renderer.SelectedText, Is.EqualTo("nested target"));
                    Assert.That(renderer.EnumerateTextBlocks(), Is.EqualTo(texts));
                    Assert.That(renderer.TextSearchMatches.Single().Range, Is.EqualTo(new TextHighlightRange(7, 6)));
                }

                quote.Template = new FuncControlTemplate<MarkdownQuote>((_, _) =>
                    new MarkdownTextBlock { Text = "decoration" });
                window.UpdateLayout();
                Assert.That(renderer.ApplyTextSearch("decoration"), Is.Empty);
                Assert.That(renderer.ApplyTextSearch("target").Single().Block, Is.SameAs(texts[1]));
                renderer.ClearSelection();
                Append(renderer, source, " suffix");
                quote.Template = ContentTemplate(true);
                window.UpdateLayout();
                Assert.That(texts[1].ActualSelectedText, Is.Empty);
                Assert.That(renderer.EnumerateTextBlocks().Take(2), Is.EqualTo(texts));
                renderer.SelectAll();
                Assert.That(renderer.SelectedText, Is.EqualTo("nested target suffix"));
                Assert.That(renderer.TextSearchMatches.Single().Range, Is.EqualTo(new TextHighlightRange(7, 6)));
            }
            finally
            {
                window.Close();
            }
        }
        finally
        {
            MarkdownNode.Edit(builder => builder.Unregister<SearchableInlineNode>().Register<LiteralInlineNode>());
        }
    });

    [Test]
    public Task UndeclaredInlineText_IsNotDiscoveredBySearchingControlTrees() => Run(() =>
    {
        var renderer = CreateRenderer("body");
        var parent = renderer.EnumerateTextBlocks().Single();
        var decoration = new MarkdownTextBlock { Text = "decoration" };
        parent.Inlines!.Add(new global::Avalonia.Controls.Documents.InlineUIContainer(
            new MarkdownQuote { Content = decoration }));
        Assert.That(renderer.EnumerateTextBlocks(), Is.EqualTo(new[] { parent }));
        Assert.That(renderer.ApplyTextSearch("decoration"), Is.Empty);

        var window = Show(renderer);
        try
        {
            Assert.That(TextBlocks(renderer), Does.Contain(decoration));
            Assert.That(renderer.ApplyTextSearch("decoration"), Is.Empty);
            var quote = renderer.GetVisualDescendants().OfType<MarkdownQuote>().Single();
            quote.Template = ContentTemplate(true);
            window.UpdateLayout();
            Assert.That(renderer.ApplyTextSearch("decoration"), Is.Empty);
            Assert.That(renderer.ApplyTextSearch("body").Single().Range, Is.EqualTo(new TextHighlightRange(0, 4)));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task ExtensionNodes_EnumerateOnlyTheirActiveFallbackWithoutTemplates() => Run(() =>
    {
        var owner = new DocumentNode(new MarkdownRenderer());
        var math = new MathBlockNode();
        var change = new ObservableStringBuilderChangedEventArgs(0, int.MaxValue, 0, 1);
        var pipeline = new MarkdownPipelineBuilder().UseMathematics().Build();
        var open = Markdown.Parse("$$\nx+", pipeline).OfType<Markdig.Extensions.Mathematics.MathBlock>().Single();
        math.Update(owner, open, change, CancellationToken.None);
        var fallback = math.EnumerateTextBlocks().Single();
        Assert.That(fallback.LayoutText, Is.EqualTo("x+"));
        Assert.That(fallback.SourceSpan, Is.EqualTo(open.Span));
        Assert.That(((MathPresenter)math.Control).Presenter, Is.Null);
        var closed = Markdown.Parse("$$\nx+y\n$$", pipeline).OfType<Markdig.Extensions.Mathematics.MathBlock>().Single();
        math.Update(owner, closed, change, CancellationToken.None);
        Assert.That(math.EnumerateTextBlocks(), Is.Empty);

        var mermaid = new MermaidBlockNode();
        var presenter = (MarkdownMermaid)mermaid.Control;
        presenter.Update("graph TD\nA-->", true);
        var source = mermaid.EnumerateTextBlocks().Single();
        Assert.That(source, Is.SameAs(presenter.Fallback));
        Assert.That(presenter.Presenter, Is.Null);
        presenter.Update("graph TD\nA-->B", false);
        Assert.That(mermaid.EnumerateTextBlocks(), Is.Empty);
        presenter.Update("graph TD\nA-->B\nB-->", true);
        Assert.That(mermaid.EnumerateTextBlocks().Single(), Is.SameAs(source));
        Assert.That(source.LayoutText, Does.Contain("B-->"));
    });

    private sealed class SearchableInlineNode : InlineNode<Markdig.Syntax.Inlines.LiteralInline>
    {
        private readonly MarkdownTextBlock text = new();

        public override global::Avalonia.Controls.Documents.Inline Inline { get; }

        public SearchableInlineNode()
        {
            Inline = new global::Avalonia.Controls.Documents.InlineUIContainer
            {
                Child = new MarkdownQuote { Content = text }
            };
        }

        public override IEnumerable<MarkdownTextBlock> EnumerateTextBlocks()
        {
            yield return text;
        }

        protected override bool UpdateCore(
            DocumentNode documentNode,
            Markdig.Syntax.Inlines.LiteralInline inline,
            in ObservableStringBuilderChangedEventArgs change,
            CancellationToken cancellationToken)
        {
            text.Text = inline.Content.ToString();
            text.SourceSpan = inline.Span;
            return true;
        }
    }

    private sealed class SearchableParagraphNode : BlockNode<ParagraphBlock>
    {
        private readonly MarkdownTextBlock text = new();

        public override Control Control { get; }

        public SearchableParagraphNode()
        {
            Control = new MarkdownQuote { Content = text };
        }

        public override IEnumerable<MarkdownTextBlock> EnumerateTextBlocks()
        {
            yield return text;
        }

        protected override bool UpdateCore(
            DocumentNode documentNode,
            ParagraphBlock block,
            in ObservableStringBuilderChangedEventArgs change,
            CancellationToken cancellationToken)
        {
            text.Text = ((Markdig.Syntax.Inlines.LiteralInline)block.Inline!.FirstChild!).Content.ToString();
            text.SourceSpan = block.Span;
            return true;
        }
    }

    internal static IControlTemplate ContentTemplate(bool decorated)
    {
        return new FuncControlTemplate<MarkdownContentControl>((_, scope) =>
        {
            var presenter = new ContentPresenter
            {
                Name = "PART_ContentPresenter",
                [~ContentPresenter.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty),
                [~ContentPresenter.HorizontalContentAlignmentProperty] =
                    new TemplateBinding(ContentControl.HorizontalContentAlignmentProperty),
                [~ContentPresenter.VerticalContentAlignmentProperty] =
                    new TemplateBinding(ContentControl.VerticalContentAlignmentProperty)
            }.RegisterInNameScope(scope);

            if (!decorated)
            {
                return presenter;
            }

            return new Border
            {
                Padding = new Thickness(3),
                BorderBrush = Brushes.Teal,
                BorderThickness = new Thickness(1),
                Child = presenter
            };
        });
    }

    private static MarkdownRenderer CreateRenderer(string source)
    {
        return new MarkdownRenderer
        {
            DocumentUpdate = new MarkdownDocumentUpdate.Full(Markdown.Parse(source, MarkdownUpdateProducer.DefaultPipeline))
        };
    }

    private static Window Show(Control control)
    {
        var window = new Window
        {
            Width = 700,
            Height = 800,
            Content = control
        };
        window.Styles.Add(new StyleInclude(new Uri("avares://LiveMarkdown.Avalonia.Tests/"))
        {
            Source = new Uri("avares://LiveMarkdown.Avalonia.Mermaid/Styles.axaml")
        });
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static MarkdownTextBlock[] TextBlocks(MarkdownRenderer renderer)
    {
        return renderer.GetVisualDescendants().OfType<MarkdownTextBlock>().ToArray();
    }

    private static void Append(MarkdownRenderer renderer, string source, string addition)
    {
        renderer.DocumentUpdate = new MarkdownDocumentUpdate.Incremental(
            renderer.DocumentUpdate!,
            Markdown.Parse(source + addition, MarkdownUpdateProducer.DefaultPipeline),
            new ObservableStringBuilderChangedEventArgs(source.Length, addition.Length, source.Length + addition.Length, 1));
    }

    private static Task Run(Action action)
    {
        return HeadlessSession.Current.Dispatch(action, CancellationToken.None);
    }
}
