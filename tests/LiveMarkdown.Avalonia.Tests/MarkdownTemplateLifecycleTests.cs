using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Markdig;
using NUnit.Framework;

namespace LiveMarkdown.Avalonia.Tests;

[TestFixture]
[NonParallelizable]
public class MarkdownTemplateLifecycleTests
{
    [TestCase(false)]
    [TestCase(true)]
    public Task Reattachment_PreservesContentSelectionSearchAndCopyActions(bool ancestorStyle) => Run(() =>
    {
        const string source = "> target\n\n```text\ncode target";
        var renderer = Renderer(source);
        var root = new StackPanel { Children = { renderer } };
        MarkdownTextBlock.SetIsSelectionScope(root, true);
        var window = new Window { Width = 600, Height = 400, Content = root };
        if (ancestorStyle)
        {
            window.Styles.Add(new Style(selector => selector.OfType<CodeBlock>())
            {
                Setters = { new Setter(TemplatedControl.TemplateProperty, CodeTemplate()) }
            });
            window.Styles.Add(new Style(selector => selector.OfType<MarkdownQuote>())
            {
                Setters = { new Setter(TemplatedControl.TemplateProperty, ContentTemplate()) }
            });
        }

        try
        {
            window.Show();
            window.UpdateLayout();
            var texts = renderer.EnumerateTextBlocks().ToArray();
            var code = renderer.GetVisualDescendants().OfType<CodeBlock>().Single();
            var copies = 0;
            code.CopyingToClipboard += (_, args) =>
            {
                copies++;
                args.Handled = true;
            };
            renderer.ApplyTextSearch("target");
            renderer.SelectAll();
            var selection = "target" + Environment.NewLine + "code target";

            for (var i = 0; i < 3; i++)
            {
                root.Children.Remove(renderer);
                Assert.That(renderer.GetLogicalDescendants(), Does.Contain(code));
                Assert.That(renderer.SelectedText, Is.EqualTo(selection));
                Assert.That(renderer.CanCopy, Is.True);
                Assert.That(renderer.ApplyTextSearch("target"), Has.Count.EqualTo(2));

                if (i == 0)
                {
                    renderer.DocumentUpdate = new MarkdownDocumentUpdate.Incremental(
                        renderer.DocumentUpdate!,
                        Markdown.Parse(source + " suffix", MarkdownUpdateProducer.DefaultPipeline),
                        new ObservableStringBuilderChangedEventArgs(source.Length, 7, source.Length + 7, 1));
                    Assert.That(texts[1].LayoutText, Is.EqualTo("code target suffix"));
                }

                root.Children.Add(renderer);
                window.UpdateLayout();
                Assert.That(renderer.EnumerateTextBlocks(), Is.EqualTo(texts));
                Assert.That(renderer.GetVisualDescendants().OfType<MarkdownTextBlock>(), Is.EqualTo(texts));
                Assert.That(renderer.SelectedText, Is.EqualTo(selection));
                Assert.That(renderer.CanCopy, Is.True);
                Assert.That(renderer.TextSearchMatches.Select(match => match.Range), Is.EqualTo(new[]
                {
                    new TextHighlightRange(0, 6),
                    new TextHighlightRange(5, 6)
                }));
                CopyButton(code).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.That(copies, Is.EqualTo(i + 1));
            }
        }
        finally
        {
            window.Close();
        }
    });

    [TestCase(false)]
    [TestCase(true)]
    public Task RestoringSameTemplateBeforeLayout_ReusesContentAndCopyAction(bool intermediateTemplate) => Run(() =>
    {
        var template = CodeTemplate();
        var code = new CodeBlock { Code = "target", Template = template };
        var copies = 0;
        code.CopyingToClipboard += (_, args) =>
        {
            copies++;
            args.Handled = true;
        };
        var window = Show(code);
        try
        {
            var text = code.CodeTextBlock;
            var button = CopyButton(code);
            text.SelectAll();
            for (var i = 0; i < 3; i++)
            {
                code.Template = intermediateTemplate ? ContentTemplate() : null;
                code.Template = template;
                window.UpdateLayout();

                Assert.That(code.GetVisualDescendants(), Does.Contain(text));
                Assert.That(text.ActualSelectedText, Is.EqualTo("target"));
                Assert.That(CopyButton(code), Is.SameAs(button));
                // Preserve the existing handled-event behavior without adding a second
                // subscription when the framework reuses the old template instance.
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent) { Handled = true });
                Assert.That(copies, Is.EqualTo(i + 1));
                code.GetVisualDescendants().OfType<Button>().Single(part => part.Name == "OtherAction")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.That(copies, Is.EqualTo(i + 1));
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task ReplacedTemplate_IsCollectibleWhileTheContentOwnerRemainsAlive() => Run(() =>
    {
        var root = new StackPanel();
        var window = Show(root);
        try
        {
            var references = CreateAndReplaceCodeTemplate(root, window);
            AssertCollected(references);
            var code = (CodeBlock)root.Children.Single();
            Assert.That(code.GetVisualDescendants(), Does.Contain(code.CodeTextBlock));
            Assert.That(code.Code, Is.EqualTo("body"));
            GC.KeepAlive(root);
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task ReplacedButton_DoesNotRetainItsFormerOwner() => Run(() =>
    {
        var root = new StackPanel();
        var window = Show(root);
        try
        {
            var (button, references) = CreateAndRemoveCode(root, window);
            AssertCollected(references);
            // An application may retain the old button. It must neither hold a subscription
            // to the old owner nor depend on that owner remaining alive to raise an event.
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            GC.KeepAlive(button);
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task RemovedRenderer_IsCollectibleWhileItsSharedScopeRemainsAlive() => Run(() =>
    {
        var peer = Renderer("peer");
        var root = new StackPanel { Children = { peer } };
        MarkdownTextBlock.SetIsSelectionScope(root, true);
        var window = Show(root);
        try
        {
            var references = CreateAndRemoveRenderer(root, window);
            Assert.That(peer.SelectedText, Is.EqualTo("peer"));
            Assert.That(peer.CanCopy, Is.True);
            AssertCollected(references);
            peer.ClearSelection();
            Assert.That(peer.CanCopy, Is.False);
            GC.KeepAlive(root);
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task ReplacedInlines_DoNotRetainTheirFormerTextControl() => Run(() =>
    {
        var (inlines, text) = ReplaceInlines();
        AssertCollected([text]);
        inlines.Add(new Run("later edit"));
        GC.KeepAlive(inlines);
    });

    // Keep allocation and removal out of the collection assertion's stack frame. Otherwise
    // JIT-local lifetimes can make a reachable local look like an event or scope leak.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] CreateAndReplaceCodeTemplate(StackPanel root, Window window)
    {
        var code = new CodeBlock { Code = "body", Template = CodeTemplate() };
        root.Children.Add(code);
        window.UpdateLayout();
        var references = new[]
        {
            new WeakReference(code.GetVisualChildren().Single()),
            new WeakReference(code.Presenter!),
            new WeakReference(CopyButton(code))
        };
        code.Template = CodeTemplate();
        window.UpdateLayout();
        return references;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Button Button, WeakReference[] References) CreateAndRemoveCode(StackPanel root, Window window)
    {
        var code = new CodeBlock { Code = "body", Template = CodeTemplate() };
        root.Children.Add(code);
        window.UpdateLayout();
        var oldButton = CopyButton(code);
        var oldFrame = code.GetVisualChildren().Single();
        code.Template = CodeTemplate();
        window.UpdateLayout();
        var references = new[] { new WeakReference(code), new WeakReference(code.CodeTextBlock) };
        root.Children.Remove(code);
        window.UpdateLayout();
        // The caller deliberately keeps the obsolete frame alive through its button.
        Assert.That(oldButton.GetVisualAncestors(), Does.Contain(oldFrame));
        return (oldButton, references);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] CreateAndRemoveRenderer(StackPanel root, Window window)
    {
        var renderer = Renderer("moving");
        root.Children.Add(renderer);
        window.UpdateLayout();
        renderer.SelectAll();
        var text = renderer.EnumerateTextBlocks().Single();
        root.Children.Remove(renderer);
        window.UpdateLayout();
        Assert.That(text.SelectionScope, Is.Null);
        return [new WeakReference(renderer), new WeakReference(text)];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (InlineCollection Inlines, WeakReference Text) ReplaceInlines()
    {
        var text = new MarkdownTextBlock();
        var old = text.Inlines!;
        old.Add(new Run("old"));
        text.Inlines = new InlineCollection { new Run("new") };
        return (old, new WeakReference(text));
    }

    private static void AssertCollected(WeakReference[] references)
    {
        // Loaded callbacks and pending render work can temporarily root removed controls.
        // Complete those lifecycle phases before checking our event and scope references.
        Dispatcher.UIThread.RunJobs(DispatcherPriority.Loaded);
        GC.Collect();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.That(references.Select(reference => reference.IsAlive), Is.All.False);
    }

    private static IControlTemplate ContentTemplate() =>
        new FuncControlTemplate<ContentControl>((_, scope) => new ContentPresenter
        {
            Name = "PART_ContentPresenter",
            [~ContentPresenter.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty),
            [~ContentPresenter.ContentTemplateProperty] = new TemplateBinding(ContentControl.ContentTemplateProperty)
        }.RegisterInNameScope(scope));

    private static IControlTemplate CodeTemplate() =>
        new FuncControlTemplate<CodeBlock>((_, scope) => new StackPanel
        {
            Children =
            {
                new ContentPresenter
                {
                    Name = "PART_ContentPresenter",
                    [~ContentPresenter.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty)
                }.RegisterInNameScope(scope),
                new Button { Name = "PART_CopyButton", Content = "Copy" }.RegisterInNameScope(scope),
                new Button { Name = "OtherAction", Content = "Other" }.RegisterInNameScope(scope)
            }
        });

    private static Button CopyButton(CodeBlock code) =>
        code.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_CopyButton");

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
