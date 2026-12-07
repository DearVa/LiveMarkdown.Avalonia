using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using Markdig;
using NUnit.Framework;

namespace LiveMarkdown.Avalonia.Tests;

[TestFixture]
[NonParallelizable]
public class MarkdownSelectionContentTests
{
    [Test]
    public Task DocumentCommands_UseDeclarationsBeforeAndAfterTemplateChanges() => Run(() =>
    {
        var renderer = Renderer("> body");
        var quote = renderer.GetLogicalDescendants().OfType<MarkdownQuote>().Single();
        var text = renderer.EnumerateTextBlocks().Single();
        quote.Template = DecoratedTemplate();
        renderer.SelectAll();
        AssertSelection(renderer, "body");

        var window = Show(renderer);
        try
        {
            var decoration = quote.GetVisualDescendants().OfType<MarkdownTextBlock>()
                .Single(block => block != text);
            renderer.ClearSelection();
            renderer.SelectAll();
            AssertSelection(renderer, "body");
            Assert.That(decoration.ActualSelectedText, Is.Empty);
            Assert.That(renderer.ApplyTextSearch("decoration"), Is.Empty);

            // A template text control can still be selected locally by the pointer. That
            // independent UI selection must not become part of document copy or clear commands.
            renderer.ClearSelection();
            var start = decoration.TranslatePoint(new Point(1, decoration.Bounds.Height / 2), window)!.Value;
            var end = decoration.TranslatePoint(new Point(decoration.Bounds.Width + 5, decoration.Bounds.Height / 2), window)!.Value;
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            window.MouseUp(end, MouseButton.Left);
            Assert.That(decoration.ActualSelectedText, Is.Not.Empty);
            AssertSelection(renderer, string.Empty);
            var localSelection = decoration.ActualSelectedText;
            renderer.ClearSelection();
            Assert.That(decoration.ActualSelectedText, Is.EqualTo(localSelection));
            var button = quote.GetVisualDescendants().OfType<Button>().Single();
            var actionPoint = button.TranslatePoint(new Point(3, 3), window)!.Value;
            window.MouseDown(actionPoint, MouseButton.Left);
            window.MouseUp(actionPoint, MouseButton.Left);
            Assert.That(decoration.ActualSelectedText, Is.Empty);

            quote.Template = null;
            window.UpdateLayout();
            renderer.SelectAll();
            AssertSelection(renderer, "body");
            renderer.ClearSelection();
            AssertSelection(renderer, string.Empty);
            quote.Template = DecoratedTemplate();
            window.UpdateLayout();
            Assert.That(text.ActualSelectedText, Is.Empty);
            renderer.SelectAll();
            AssertSelection(renderer, "body");
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task NestedSelection_OmittedTemplateKeepsCopyStateAndExcludesUndeclaredText() => Run(() =>
    {
        MarkdownNode.Edit(builder => builder.Unregister<LiteralInlineNode>().Register<DeclaredInlineNode>());
        try
        {
            var renderer = Renderer("target");
            var blocks = renderer.EnumerateTextBlocks().ToArray();
            var parent = blocks[0];
            var nested = blocks[1];
            var window = Show(renderer);
            try
            {
                var quote = renderer.GetVisualDescendants().OfType<MarkdownQuote>().Single();
                var decoration = quote.GetLogicalDescendants().OfType<MarkdownTextBlock>()
                    .Single(block => block != nested);
                nested.SelectAll();
                decoration.SelectAll();
                Assert.That(parent.SelectionStart, Is.EqualTo(parent.SelectionEnd));
                AssertSelection(renderer, "target");
                Assert.That(renderer.ApplyTextSearch("decoration"), Is.Empty);

                quote.Template = new FuncControlTemplate<MarkdownQuote>((_, _) => new Border());
                window.UpdateLayout();
                Assert.That(nested.IsAttachedToVisualTree(), Is.False);
                AssertSelection(renderer, "target");
                renderer.ClearSelection();
                AssertSelection(renderer, string.Empty);
                Assert.That(decoration.ActualSelectedText, Is.EqualTo("decoration"));
                renderer.SelectAll();
                AssertSelection(renderer, "target");

                nested.IsVisible = false;
                AssertSelection(renderer, string.Empty);
                renderer.ClearSelection();
                nested.IsVisible = true;
                quote.Template = MarkdownTemplateTests.ContentTemplate(true);
                window.UpdateLayout();
                AssertSelection(renderer, string.Empty);
                renderer.SelectAll();
                AssertSelection(renderer, "target");
                renderer.DocumentUpdate = null;
                AssertSelection(renderer, string.Empty);
                Assert.That(nested.SelectionScope, Is.Null);
            }
            finally
            {
                window.Close();
            }
        }
        finally
        {
            MarkdownNode.Edit(builder => builder.Unregister<DeclaredInlineNode>().Register<LiteralInlineNode>());
        }
    });

    [Test]
    public Task SharedScope_TraversesUnrealizedContentWrappersAndTransfersSelection() => Run(() =>
    {
        var first = Renderer("first");
        var second = Renderer("second");
        var wrapper = new MarkdownContentControl { Content = second, Template = null };
        var root = new StackPanel { Children = { first, wrapper } };
        MarkdownTextBlock.SetIsSelectionScope(root, true);
        first.SelectAll();
        AssertSelection(first, "first" + Environment.NewLine + "second");
        AssertSelection(second, first.SelectedText);
        Assert.That(second.GetVisualDescendants(), Is.Empty);
        MarkdownTextBlock.SetIsSelectionScope(root, false);
        first.ClearSelection();
        AssertSelection(first, string.Empty);
        AssertSelection(second, "second");
        MarkdownTextBlock.SetIsSelectionScope(root, true);
        first.ClearSelection();
        AssertSelection(second, string.Empty);

        var window = Show(root);
        try
        {
            first.SelectAll();
            AssertSelection(second, "first" + Environment.NewLine + "second");
            wrapper.Template = MarkdownTemplateTests.ContentTemplate(false);
            window.UpdateLayout();
            AssertSelection(second, "first" + Environment.NewLine + "second");
            wrapper.Template = null;
            window.UpdateLayout();
            AssertSelection(second, "first" + Environment.NewLine + "second");
            wrapper.Content = null;
            AssertSelection(first, "first");
            Assert.That(second.EnumerateTextBlocks().Single().SelectionScope, Is.Null);
            first.ClearSelection();
            AssertSelection(first, string.Empty);
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task NullTemplate_PreservesContentAndCanPresentTheSameSelectionAgain() => Run(() =>
    {
        var quote = new MarkdownQuote { Content = new MarkdownTextBlock { Text = "body" } };
        quote.Template = DecoratedTemplate();
        var window = Show(quote);
        try
        {
            var text = (MarkdownTextBlock)quote.Content!;
            text.SelectAll();
            for (var i = 0; i < 2; i++)
            {
                quote.Template = null;
                window.UpdateLayout();
                Assert.That(quote.GetVisualDescendants(), Is.Empty);
                Assert.That(quote.Content, Is.SameAs(text));
                Assert.That(text.ActualSelectedText, Is.EqualTo("body"));
                quote.Template = DecoratedTemplate();
                window.UpdateLayout();
                Assert.That(quote.GetVisualDescendants(), Does.Contain(text));
                Assert.That(text.ActualSelectedText, Is.EqualTo("body"));
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task SelectedContentChanges_KeepCanCopyEqualToTheCopyProjection() => Run(() =>
    {
        var renderer = Renderer("body\n\n```text\ncode\n```");
        var texts = renderer.EnumerateTextBlocks().ToArray();
        var inlines = texts[0].Inlines!;
        renderer.SelectAll();
        AssertSelection(renderer, "body" + Environment.NewLine + "code");
        inlines.Clear();
        var code = renderer.GetLogicalDescendants().OfType<CodeBlock>().Single();
        code.Inlines.Clear();
        AssertSelection(renderer, string.Empty);

        // A selected embedded-object position with no declared child text is not copyable.
        inlines.Add(new InlineUIContainer(new Border()));
        renderer.SelectAll();
        AssertSelection(renderer, string.Empty);
        inlines.Clear();
        inlines.Add(new Run("next"));
        renderer.SelectAll();
        AssertSelection(renderer, "next");
        ((Run)inlines[0]).Text = string.Empty;
        AssertSelection(renderer, string.Empty);
    });

    private sealed class DeclaredInlineNode : InlineNode<Markdig.Syntax.Inlines.LiteralInline>
    {
        private readonly MarkdownTextBlock text = new();

        public override Inline Inline { get; }

        public DeclaredInlineNode()
        {
            Inline = new InlineUIContainer(new MarkdownQuote
            {
                Content = new StackPanel
                {
                    Children = { text, new MarkdownTextBlock { Text = "decoration" } }
                }
            });
        }

        public override IEnumerable<MarkdownTextBlock> EnumerateTextBlocks()
        {
            yield return text;
        }

        protected override bool UpdateCore(DocumentNode documentNode, Markdig.Syntax.Inlines.LiteralInline inline,
            in ObservableStringBuilderChangedEventArgs change, CancellationToken cancellationToken)
        {
            text.Text = inline.Content.ToString();
            text.SourceSpan = inline.Span;
            return true;
        }
    }

    private static IControlTemplate DecoratedTemplate() =>
        new FuncControlTemplate<MarkdownQuote>((_, scope) => new StackPanel
        {
            Children =
            {
                new ContentPresenter
                {
                    Name = "PART_ContentPresenter",
                    [~ContentPresenter.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty)
                }.RegisterInNameScope(scope),
                new MarkdownTextBlock { Text = "decoration" },
                new Button
                {
                    Content = "action",
                    Template = new FuncControlTemplate<Button>((_, _) => new Border
                    {
                        Background = Brushes.Transparent,
                        Padding = new Thickness(4),
                        Child = new TextBlock { Text = "action" }
                    })
                }
            }
        });

    private static void AssertSelection(MarkdownRenderer renderer, string expected)
    {
        Assert.That(renderer.SelectedText, Is.EqualTo(expected));
        Assert.That(renderer.CanCopy, Is.EqualTo(expected.Length != 0));
    }

    private static MarkdownRenderer Renderer(string source) => new()
    {
        DocumentUpdate = new MarkdownDocumentUpdate.Full(Markdown.Parse(source, MarkdownUpdateProducer.DefaultPipeline))
    };

    private static Window Show(Control control)
    {
        var window = new Window { Width = 600, Height = 400, Content = control };
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static Task Run(Action action) => HeadlessSession.Current.Dispatch(action, CancellationToken.None);
}
