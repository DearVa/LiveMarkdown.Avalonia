using Avalonia.Controls.Documents;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using NUnit.Framework;
using TextMateSharp.Grammars;
using TextMateSharp.Themes;

namespace LiveMarkdown.Avalonia.Tests;

[TestFixture]
[NonParallelizable]
public class SyntaxHighlightingTests
{
    [Test]
    public void ColorTheme_RemainsTheFallbackWhenCustomThemeNameIsNotSet()
    {
        var customTheme = new TestRawTheme("#123456");
        const string themeName = "LiveMarkdown.Tests.Fallback";

        try
        {
            SyntaxHighlighting.RegisterCustomTheme(themeName, customTheme);

            var codeBlock = CreateCodeBlock(null);

            Assert.That(GetForeground(codeBlock, "public"), Is.Not.EqualTo(Color.Parse("#123456")));
        }
        finally
        {
            SyntaxHighlighting.UnregisterCustomTheme(themeName);
        }
    }

    [Test]
    public void CustomThemeName_UsesRegisteredThemeAndRehighlightsWhenChanged()
    {
        const string firstThemeName = "LiveMarkdown.Tests.First";
        const string secondThemeName = "LiveMarkdown.Tests.Second";

        try
        {
            SyntaxHighlighting.RegisterCustomTheme(firstThemeName, new TestRawTheme("#123456"));
            SyntaxHighlighting.RegisterCustomTheme(secondThemeName, new TestRawTheme("#654321"));

            var codeBlock = CreateCodeBlock(firstThemeName);
            Assert.That(GetForeground(codeBlock, "public"), Is.EqualTo(Color.Parse("#123456")));

            codeBlock.CustomColorTheme = secondThemeName;

            Assert.That(GetForeground(codeBlock, "public"), Is.EqualTo(Color.Parse("#654321")));
        }
        finally
        {
            SyntaxHighlighting.UnregisterCustomTheme(firstThemeName);
            SyntaxHighlighting.UnregisterCustomTheme(secondThemeName);
        }
    }

    [Test]
    public void MissingCustomThemeName_FallsBackToColorTheme()
    {
        var customTheme = new TestRawTheme("#123456");
        const string themeName = "LiveMarkdown.Tests.Missing";

        try
        {
            SyntaxHighlighting.RegisterCustomTheme(themeName, customTheme);

            var codeBlock = CreateCodeBlock("LiveMarkdown.Tests.NotRegistered");

            Assert.That(GetForeground(codeBlock, "public"), Is.Not.EqualTo(Color.Parse("#123456")));
        }
        finally
        {
            SyntaxHighlighting.UnregisterCustomTheme(themeName);
        }
    }

    [Test]
    public void RegisteringTheSameNameReplacesTheCachedThemeAndParsesOnce()
    {
        const string themeName = "LiveMarkdown.Tests.Replaced";
        var firstTheme = new TestRawTheme("#123456");
        var secondTheme = new TestRawTheme("#654321");

        try
        {
            SyntaxHighlighting.RegisterCustomTheme(themeName, firstTheme);

            var firstBlock = CreateCodeBlock(themeName);
            var secondBlock = CreateCodeBlock(themeName);

            Assert.That(GetForeground(firstBlock, "public"), Is.EqualTo(Color.Parse("#123456")));
            Assert.That(GetForeground(secondBlock, "public"), Is.EqualTo(Color.Parse("#123456")));
            Assert.That(firstTheme.TokenColorsReadCount, Is.EqualTo(1));

            SyntaxHighlighting.RegisterCustomTheme(themeName, secondTheme);
            var replacedBlock = CreateCodeBlock(themeName);

            Assert.That(GetForeground(replacedBlock, "public"), Is.EqualTo(Color.Parse("#654321")));
            Assert.That(secondTheme.TokenColorsReadCount, Is.EqualTo(1));
        }
        finally
        {
            SyntaxHighlighting.UnregisterCustomTheme(themeName);
        }
    }

    [Test]
    public Task WarmUp_Highlight_AndApply_WorkOffUIThreadAndMatchFormatInlines() =>
        HeadlessSession.Current.Dispatch(async () =>
        {
            const string themeName = "LiveMarkdown.Tests.OffThreadWarm";
            const string sampleCode = "public class AsyncDemo { }\npublic int Value => 42;";

            try
            {
                SyntaxHighlighting.RegisterCustomTheme(themeName, new TestRawTheme("#ABCDEF"));
                Assert.That(SyntaxHighlighting.IsWarm("csharp", ThemeName.DarkPlus, themeName), Is.False);

                var highlighted = await Task.Run(() =>
                {
                    SyntaxHighlighting.WarmUp("csharp", ThemeName.DarkPlus, themeName);
                    return SyntaxHighlighting.Create("csharp").Highlight(sampleCode, ThemeName.DarkPlus, themeName);
                });

                Assert.That(SyntaxHighlighting.IsWarm("csharp", ThemeName.DarkPlus, themeName), Is.True);
                Assert.That(highlighted.Lines, Has.Count.EqualTo(2));

                var codeBlock = new CodeBlock();
                codeBlock.ApplyHighlightedCode(highlighted);
                Assert.That(codeBlock.Inlines.Text, Is.EqualTo(sampleCode));
                Assert.That(GetForeground(codeBlock, "public"), Is.EqualTo(Color.Parse("#ABCDEF")));
            }
            finally
            {
                SyntaxHighlighting.UnregisterCustomTheme(themeName);
            }
        }, CancellationToken.None);

    [Test]
    public Task SyntaxHighlightRequested_AllowsAsyncPreparationAndPreservesText() =>
        HeadlessSession.Current.Dispatch(async () =>
        {
            const string themeName = "LiveMarkdown.Tests.AsyncEvent";
            try
            {
                SyntaxHighlighting.RegisterCustomTheme(themeName, new TestRawTheme("#654321"));

                var renderer = new MarkdownRenderer
                {
                    CodeBlockCustomColorTheme = themeName
                };
                SyntaxHighlightRequestedEventArgs? captured = null;
                var eventCount = 0;

                renderer.AddHandler(CodeBlock.SyntaxHighlightRequestedEvent, (_, args) =>
                {
                    eventCount++;
                    if (args.IsWarm) return;
                    args.Handled = true;
                    captured = args;
                });

                renderer.DocumentUpdate = new MarkdownDocumentUpdate.Full(
                    Markdig.Markdown.Parse("```csharp\npublic class Demo {}\n```", MarkdownUpdateProducer.DefaultPipeline));

                var codeBlock = renderer.EnumerateTextBlocks().Single();
                Assert.That(eventCount, Is.EqualTo(1));
                Assert.That(captured, Is.Not.Null);
                Assert.That(captured!.IsWarm, Is.False);
                Assert.That(codeBlock.LayoutText, Is.EqualTo("public class Demo {}"));

                var block = codeBlock.FindLogicalAncestorOfType<CodeBlock>()!;
                await Task.Run(() =>
                {
                    captured.Prepare();
                    captured.Complete();
                });

                for (var attempt = 0; attempt < 50 && !EnumerateRuns(block.Inlines).Any(SyntaxHighlighting.IsRunFormatted); attempt++)
                {
                    Dispatcher.UIThread.RunJobs();
                    await Task.Delay(10);
                }

                Assert.That(GetForeground(block, "public"), Is.EqualTo(Color.Parse("#654321")));
                Assert.That(codeBlock.LayoutText, Is.EqualTo("public class Demo {}"));
            }
            finally
            {
                SyntaxHighlighting.UnregisterCustomTheme(themeName);
            }
        }, CancellationToken.None);

    [Test]
    public void Create_NormalizesLanguageCase_BeforeLoadingGrammar()
    {
        SyntaxHighlighting.WarmUp(ThemeName.DarkPlus);
        var highlighting = SyntaxHighlighting.Create("  TypeScript  ");
        var highlighted = highlighting.Highlight("const value = 42;");

        Assert.That(highlighted.Language, Is.EqualTo("typescript"));
        Assert.That(highlighted.Lines[0].Tokens.Any(static token => token.Foreground is not null), Is.True);
        Assert.That(SyntaxHighlighting.IsWarm("typescript", ThemeName.DarkPlus), Is.True);
    }

    [Test]
    public Task HighlightSyntax_WhenAutoSyntaxHighlightIsFalse_StillAppliesAsyncCompletion() =>
        HeadlessSession.Current.Dispatch(async () =>
        {
            const string themeName = "LiveMarkdown.Tests.ManualAsync";
            try
            {
                SyntaxHighlighting.RegisterCustomTheme(themeName, new TestRawTheme("#654321"));

                var codeBlock = new CodeBlock
                {
                    AutoSyntaxHighlight = false,
                    Language = "csharp",
                    CustomColorTheme = themeName,
                    Code = "public class Demo {}"
                };

                SyntaxHighlightRequestedEventArgs? captured = null;
                codeBlock.SyntaxHighlightRequested += (_, args) =>
                {
                    args.Handled = true;
                    captured = args;
                };

                codeBlock.HighlightSyntax();
                Assert.That(captured, Is.Not.Null);

                await Task.Run(() =>
                {
                    captured!.Prepare();
                    captured.Complete();
                });

                for (var attempt = 0; attempt < 50 && !EnumerateRuns(codeBlock.Inlines).Any(SyntaxHighlighting.IsRunFormatted); attempt++)
                {
                    Dispatcher.UIThread.RunJobs();
                    await Task.Delay(10);
                }

                Assert.That(GetForeground(codeBlock, "public"), Is.EqualTo(Color.Parse("#654321")));
            }
            finally
            {
                SyntaxHighlighting.UnregisterCustomTheme(themeName);
            }
        }, CancellationToken.None);

    [Test]
    public Task CodeBlockNode_MultiLineUpdate_RaisesSyntaxHighlightRequestedOnce() =>
        HeadlessSession.Current.Dispatch(() =>
        {
            var renderer = new MarkdownRenderer();
            var eventCount = 0;
            renderer.AddHandler(CodeBlock.SyntaxHighlightRequestedEvent, (_, _) => eventCount++);

            renderer.DocumentUpdate = new MarkdownDocumentUpdate.Full(
                Markdig.Markdown.Parse("```csharp\nvar a = 1;\nvar b = 2;\nvar c = 3;\n```", MarkdownUpdateProducer.DefaultPipeline));

            Assert.That(eventCount, Is.EqualTo(1));
        }, CancellationToken.None);

    private static CodeBlock CreateCodeBlock(string? customThemeName)
    {
        var codeBlock = new CodeBlock
        {
            Language = "csharp",
            CustomColorTheme = customThemeName,
            Code = "public class Demo {}"
        };

        return codeBlock;
    }

    private static Color? GetForeground(CodeBlock codeBlock, string text)
    {
        foreach (var run in EnumerateRuns(codeBlock.Inlines))
        {
            if (run.Text != text) continue;
            return (run.Foreground as ISolidColorBrush)?.Color;
        }

        Assert.Fail($"The highlighted code did not contain a run with text '{text}'.");
        return null;
    }

    private static IEnumerable<Run> EnumerateRuns(InlineCollection inlines)
    {
        foreach (var inline in inlines)
        {
            if (inline is Run run)
            {
                yield return run;
            }
            else if (inline is Span span)
            {
                foreach (var nestedRun in EnumerateRuns(span.Inlines))
                    yield return nestedRun;
            }
        }
    }

    private sealed class TestRawTheme : IRawTheme
    {
        private readonly string _foreground;

        public TestRawTheme(string foreground)
        {
            _foreground = foreground;
        }

        public int TokenColorsReadCount { get; private set; }

        public string GetName() => "LiveMarkdown test theme";

        public string GetInclude() => string.Empty;

        public ICollection<IRawThemeSetting> GetSettings() => [];

        public ICollection<IRawThemeSetting> GetTokenColors()
        {
            TokenColorsReadCount++;
            return [new TestRawThemeSetting(_foreground)];
        }

        public ICollection<KeyValuePair<string, object>> GetGuiColors() => [];
    }

    private sealed class TestRawThemeSetting : IRawThemeSetting
    {
        private readonly string _foreground;

        public TestRawThemeSetting(string foreground)
        {
            _foreground = foreground;
        }

        public string GetName() => "keyword";

        public object GetScope() => "storage.modifier.public.cs";

        public IThemeSetting GetSetting() => new TestThemeSetting(_foreground);
    }

    private sealed class TestThemeSetting : IThemeSetting
    {
        private readonly string _foreground;

        public TestThemeSetting(string foreground)
        {
            _foreground = foreground;
        }

        public object GetFontStyle() => string.Empty;

        public string GetBackground() => string.Empty;

        public string GetForeground() => _foreground;
    }
}
