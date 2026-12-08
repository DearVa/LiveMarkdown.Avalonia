using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mermaider.Models;
using NUnit.Framework;
using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace LiveMarkdown.Avalonia.Tests;

[TestFixture]
[NonParallelizable]
public class MermaidAllDiagramsTests
{
    private const string UserChineseGanttSample = """
        gantt
            title 项目排期
            dateFormat YYYY-MM-DD
            section 设计
            需求调研 :done, a1, 2026-01-01, 7d
            原型设计 :active, a2, after a1, 10d
            section 开发
            后端实现 :b1, after a2, 20d
            前端实现 :b2, after a2, 25d
        """;

    public static IEnumerable<TestCaseData> AllNewDiagramSamples()
    {
        yield return new TestCaseData("Gantt", UserChineseGanttSample).SetName("Render_Gantt_ChineseSchedule");

        yield return new TestCaseData("Mindmap", """
            mindmap
              root((核心架构 Core))
                输入解析
                  (GFM 词法)
                  {{流式增量}}
                图表引擎
                  [原生 DrawingContext]
                  ))零 SVG 开销((
                主题系统
                  )深浅色自适应(
            """).SetName("Render_Mindmap");

        yield return new TestCaseData("XyChart", """
            xychart-beta
                title "季度营收与增长"
                x-axis [Q1, Q2, Q3, Q4]
                y-axis "金额 (万元)" 0 --> 120
                bar [45, 68, 82, 108]
                line [38, 56, 79, 102]
            """).SetName("Render_XyChart");

        yield return new TestCaseData("Kanban", """
            kanban
              待办事项
                需求评审
                接口联调
              进行中
                甘特图渲染
              已完成
                架构升级
            """).SetName("Render_Kanban");

        yield return new TestCaseData("Journey", """
            journey
                title 用户首次使用体验
                section 浏览与创建
                打开文档 : 5 : 开发者
                输入甘特图语法 : 4 : 开发者, 设计师
                section 查看与交互
                缩放查看细节 : 5 : 开发者
                导出汇报 : 3 : 设计师
            """).SetName("Render_Journey");

        yield return new TestCaseData("Requirement", """
            requirementDiagram
                requirement perf_req {
                    id: REQ-01
                    text: 首帧渲染耗时需低于 16ms
                    risk: high
                    verifymethod: test
                }
                element native_renderer {
                    type: Avalonia Control
                    docRef: MermaidPresenter.cs
                }
                native_renderer - satisfies -> perf_req
            """).SetName("Render_Requirement");

        yield return new TestCaseData("C4", """
            C4Context
                title 系统上下文视图
                Person(user, "终端用户", "浏览 Markdown 文档与架构图")
                System_Boundary(app, "桌面应用") {
                    System(viewer, "LiveMarkdown", "Avalonia 原生渲染引擎")
                    SystemDb(cache, "本地缓存", "样式与几何缓存")
                }
                System_Ext(cloud, "远端服务", "协作与数据同步")
                Rel(user, viewer, "阅读与交互")
                BiRel(viewer, cache, "读写")
                Rel(viewer, cloud, "同步状态", "HTTPS")
            """).SetName("Render_C4");

        yield return new TestCaseData("Architecture", """
            architecture-beta
                group edge(cloud)[接入层]
                group core(server)[核心服务]
                service gw(internet)[网关] in edge
                service api(server)[业务API] in core
                service db(database)[主数据库] in core
                gw:R --> L:api
                api:R --> L:db
            """).SetName("Render_Architecture");

        yield return new TestCaseData("Block", """
            block-beta
                columns 3
                Frontend["前端视图"] Backend["渲染核心"] Engine["引擎管线"]
                space
                Cache["几何与画刷缓存"]:2 Storage("本地持久化")
                Frontend -->|IPC| Backend
                Backend --> Storage
            """).SetName("Render_Block");

        yield return new TestCaseData("Sankey", """
            sankey-beta
                总预算,研发投入,120
                总预算,市场推广,45
                研发投入,前端体验,55
                研发投入,后端引擎,65
                市场推广,开发者社区,45
            """).SetName("Render_Sankey");

        yield return new TestCaseData("Packet", """
            packet-beta
                title 自定义帧结构
                0-15: "魔数 (Magic)"
                16-23: "版本号"
                24-31: "标志位"
                32-63: "载荷长度"
            """).SetName("Render_Packet");

        yield return new TestCaseData("TreeView", """
            treeView-beta
                LiveMarkdown.Avalonia/ ## 仓库根目录
                    src/ ## 源代码
                        LiveMarkdown.Avalonia.Mermaid/ :::highlight
                            Rendering/ ## 图表原生渲染器
                            MarkdownMermaid.cs icon(file:code) ## Markdown 集成控件
                    tests/ ## 自动化测试
            """).SetName("Render_TreeView");
    }

    [TestCaseSource(nameof(AllNewDiagramSamples))]
    public Task NewDiagrams_ParseMeasureAndRenderCleanly(string expectedTypeName, string source)
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            var document = MermaidDocument.Parse(source);
            Assert.That(document.Error, Is.Null, () => $"Unexpected parse error for {expectedTypeName}: {document.Error}");
            Assert.That(document.DiagramType?.ToString(), Is.EqualTo(expectedTypeName));

            var presenter = new MermaidPresenter
            {
                Document = document
            };
            presenter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            Assert.That(presenter.HasDiagram, Is.True);
            Assert.That(presenter.Error, Is.Null);
            Assert.That(presenter.DiagramTypeName, Is.EqualTo(expectedTypeName));
            Assert.That(presenter.DesiredSize.Width, Is.GreaterThan(80));
            Assert.That(presenter.DesiredSize.Height, Is.GreaterThan(40));

            presenter.Arrange(new Rect(presenter.DesiredSize));

            var drawing = new DrawingGroup();
            using (var dc = drawing.Open())
            {
                presenter.Render(dc);
            }

            Assert.That(drawing.Children, Is.Not.Empty, $"Expected non-empty drawing commands for {expectedTypeName}.");
        }, CancellationToken.None);
    }

    [Test]
    public Task NewChartRenderers_LayoutTokenChangesInvalidateDesiredSize()
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            var gantt = new MermaidPresenter { Text = UserChineseGanttSample };
            gantt.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var defaultHeight = gantt.DesiredSize.Height;

            var ganttRenderer = ((ILogical)gantt).LogicalChildren.OfType<GanttRenderer>().Single();
            ganttRenderer.RowHeight = 48d;
            gantt.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.That(gantt.DesiredSize.Height, Is.GreaterThan(defaultHeight));

            var packet = new MermaidPresenter
            {
                Text = """
                    packet-beta
                    0-15: "Src"
                    16-31: "Dst"
                    """
            };
            packet.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var defaultWidth = packet.DesiredSize.Width;

            var packetRenderer = ((ILogical)packet).LogicalChildren.OfType<PacketRenderer>().Single();
            packetRenderer.BitWidth = 30d;
            packet.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.That(packet.DesiredSize.Width, Is.GreaterThan(defaultWidth));
        }, CancellationToken.None);
    }

    [Test]
    public void Mermaider019Features_AllowedDiagrams_And_NewRelations_Work()
    {
        var blockedDoc = MermaidDocument.Parse(
            UserChineseGanttSample,
            new MermaidRenderOptions { AllowedDiagrams = DiagramTypes.Flowchart });
        Assert.That(blockedDoc.Error, Is.Not.Null);
        Assert.That(blockedDoc.Error!.Message, Does.Contain("Gantt"));

        var seqDoc = MermaidDocument.Parse("""
            sequenceDiagram
                A -x B : abort
            """);
        Assert.That(seqDoc.Error, Is.Null);
        var seq = seqDoc.Diagram as PositionedSequenceDiagram;
        Assert.That(seq, Is.Not.Null);
        Assert.That(seq!.Messages.Single().ArrowHead, Is.EqualTo(SequenceArrowHead.Cross));

        var classDoc = MermaidDocument.Parse("""
            classDiagram
                Alpha -- Beta : solid
                Gamma .. Delta : dashed
            """);
        Assert.That(classDoc.Error, Is.Null);
        var cls = classDoc.Diagram as PositionedClassDiagram;
        Assert.That(cls, Is.Not.Null);
        Assert.That(cls!.Relationships.Select(r => r.Type), Is.EquivalentTo(new[] { ClassRelationType.Link, ClassRelationType.DashedLink }));
    }

    [Test]
    public Task PanAndZoom_WideFitMeasuresAspectHeight_And_DoubleTapResetsView()
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            var child = new Border { Width = 1200, Height = 400 };
            var pan = new PanAndZoom
            {
                Content = child,
                FitToViewport = true
            };

            pan.Measure(new Size(600, double.PositiveInfinity));
            Assert.That(pan.DesiredSize.Width, Is.EqualTo(600).Within(0.5));
            Assert.That(pan.DesiredSize.Height, Is.EqualTo(200).Within(0.5));

            pan.Arrange(new Rect(0, 0, 600, 200));
            pan.ZoomIn(4.0);
            pan.PanBy(new Vector(45, 20));
            Assert.That(pan.Scale, Is.EqualTo(2.0).Within(0.01));

            var pointerArgs = new PointerPressedEventArgs(
                pan,
                new Pointer(0, PointerType.Mouse, true),
                pan,
                new global::Avalonia.Point(100, 100),
                0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
                KeyModifiers.None);
            pan.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, pointerArgs));
            Assert.That(pan.Scale, Is.EqualTo(0.5).Within(0.01));
            Assert.That(pan.Offset.X, Is.EqualTo(0).Within(0.5));
            Assert.That(pan.Offset.Y, Is.EqualTo(0).Within(0.5));
        }, CancellationToken.None);
    }

    [Test]
    public Task MarkdownMermaid_ChangingSourceResetsPanAndZoomView()
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            var mermaid = new MarkdownMermaid();
            mermaid.Styles.Add(new StyleInclude(new Uri("avares://LiveMarkdown.Avalonia.Tests/"))
            {
                Source = new Uri("avares://LiveMarkdown.Avalonia.Mermaid/Styles.axaml")
            });

            var window = new Window { Width = 640, Height = 480, Content = mermaid };
            try
            {
                mermaid.Update("flowchart LR\n    A --> B", false);
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var pan = mermaid.GetVisualDescendants().OfType<PanAndZoom>().FirstOrDefault();
                Assert.That(pan, Is.Not.Null);

                var initialScale = pan!.Scale;
                pan.ZoomIn(2.0);
                pan.PanBy(new Vector(30, -25));
                var zoomedScale = pan.Scale;
                var zoomedOffset = pan.Offset;
                Assert.That(zoomedScale, Is.GreaterThan(initialScale));

                mermaid.Update("flowchart LR\n    A --> B --> C --> D", false);
                Dispatcher.UIThread.RunJobs();

                Assert.That(pan.Scale, Is.LessThan(zoomedScale));
                Assert.That(pan.Offset, Is.Not.EqualTo(zoomedOffset));
                Assert.That(pan.Offset.X, Is.EqualTo(0).Within(1.0));
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Test]
    public void MermaidColorPalette_ParseAndTypeConverter_SupportDelimitedColors()
    {
        var palette = MermaidColorPalette.Parse("#FF1122, #334455; #667788");
        Assert.That(palette, Has.Count.EqualTo(3));
        Assert.That(palette[0], Is.EqualTo(Color.Parse("#FF1122")));
        Assert.That(palette[1], Is.EqualTo(Color.Parse("#334455")));
        Assert.That(palette[2], Is.EqualTo(Color.Parse("#667788")));

        Assert.That(MermaidColorPalette.TryParse("red, not-a-color", out _), Is.False);
        Assert.That(MermaidColorPalette.TryParse("   ", out _), Is.False);

        var converter = TypeDescriptor.GetConverter(typeof(MermaidColorPalette));
        Assert.That(converter.CanConvertFrom(typeof(string)), Is.True);
        var converted = converter.ConvertFrom("#112233, #445566") as MermaidColorPalette;
        Assert.That(converted, Is.Not.Null);
        Assert.That(converted!, Has.Count.EqualTo(2));
        Assert.That(converted![0], Is.EqualTo(Color.Parse("#112233")));

        var roundTrip = converter.ConvertToString(converted);
        Assert.That(roundTrip, Is.Not.Null.And.Contains(", "));
    }

    [Test]
    public Task MermaidPresenter_GlobalDataPaletteAndSemanticBrushes_PropagateAndAllowRendererOverrides()
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            var customPalette = MermaidColorPalette.Parse("#1122AA, #AA2211, #22AA44");
            var presenter = new MermaidPresenter
            {
                DataPalette = customPalette,
                InfoBrush = new SolidColorBrush(Color.Parse("#123456")),
                SuccessBrush = new SolidColorBrush(Color.Parse("#11AA22")),
                WarningBrush = new SolidColorBrush(Color.Parse("#EE9900")),
                DangerBrush = new SolidColorBrush(Color.Parse("#CC1122")),
                NeutralBrush = new SolidColorBrush(Color.Parse("#667788")),
                Text = """
                    kanban
                      Todo
                        task1[Implement tokens]@{ priority: "High" }
                        task2[Fix critical bug]@{ priority: "Very High" }
                      Done
                        task3[Publish docs]@{ priority: "Low" }
                    """
            };

            presenter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            presenter.Arrange(new Rect(presenter.DesiredSize));

            var defaultGroup = new DrawingGroup();
            using (var dc = defaultGroup.Open())
            {
                presenter.Render(dc);
            }

            Assert.That(defaultGroup.Children, Is.Not.Empty);
            var defaultColors = CollectFillColors(defaultGroup);
            // Global DataPalette (#1122AA / #AA2211) and semantic Warning/Danger/Info brushes must reach drawing
            Assert.That(defaultColors, Does.Contain(Color.Parse("#1122AA").ToString()));
            Assert.That(defaultColors, Does.Contain(Color.Parse("#EE9900").ToString()));
            Assert.That(defaultColors, Does.Contain(Color.Parse("#CC1122").ToString()));
            Assert.That(defaultColors, Does.Contain(Color.Parse("#123456").ToString()));

            var kanbanRenderer = ((ILogical)presenter).LogicalChildren.OfType<KanbanRenderer>().Single();
            kanbanRenderer.ColumnPalette = MermaidColorPalette.Parse("#9900FF");
            kanbanRenderer.ColumnCornerRadius = 12;

            var overrideGroup = new DrawingGroup();
            using (var dc = overrideGroup.Open())
            {
                presenter.Render(dc);
            }

            Assert.That(overrideGroup.Children, Is.Not.Empty);
            Assert.That(CollectFillColors(overrideGroup), Does.Contain(Color.Parse("#9900FF").ToString()));

            static HashSet<string> CollectFillColors(DrawingGroup root)
            {
                var result = new HashSet<string>(StringComparer.Ordinal);
                foreach (var child in root.Children)
                {
                    switch (child)
                    {
                        case GeometryDrawing { Brush: ISolidColorBrush solid }:
                            result.Add(solid.Color.ToString());
                            break;
                        case DrawingGroup nested:
                            result.UnionWith(CollectFillColors(nested));
                            break;
                    }
                }

                return result;
            }
        }, CancellationToken.None);
    }

    [Test]
    public Task MermaidPresenter_ExplicitRendererFontSize_OverridesGlobalScaling()
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            // Explicit per-renderer font size overrides should lock sizing independently of presenter.FontSize
            var treePresenter = new MermaidPresenter
            {
                FontSize = 14,
                Text = """
                    treeView-beta
                        "LiveMarkdown.Avalonia.Mermaid.Rendering"
                            "MainWindowApplicationController.axaml.cs"
                    """
            };
            treePresenter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var treeRenderer = ((ILogical)treePresenter).LogicalChildren.OfType<TreeViewRenderer>().Single();
            treeRenderer.LabelFontSize = 13;
            treePresenter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var lockedAt14 = treePresenter.DesiredSize;

            treePresenter.FontSize = 28;
            treePresenter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var lockedAt28 = treePresenter.DesiredSize;

            Assert.That(lockedAt28.Width, Is.EqualTo(lockedAt14.Width).Within(0.01));
            Assert.That(lockedAt28.Height, Is.EqualTo(lockedAt14.Height).Within(0.01));
        }, CancellationToken.None);
    }

    [Test]
    public Task NewRenderers_GeometryTokensInvalidateDesiredSize()
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            var kanban = new MermaidPresenter
            {
                Text = """
                    kanban
                      Todo
                        a[Short]
                    """
            };
            kanban.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var kanbanDefaultW = kanban.DesiredSize.Width;
            ((ILogical)kanban).LogicalChildren.OfType<KanbanRenderer>().Single().MinColumnWidth = 280;
            kanban.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.That(kanban.DesiredSize.Width, Is.GreaterThan(kanbanDefaultW));

            var sankey = new MermaidPresenter
            {
                Text = """
                    sankey-beta
                    A,B,10
                    """
            };
            sankey.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var sankeyDefaultW = sankey.DesiredSize.Width;
            ((ILogical)sankey).LogicalChildren.OfType<SankeyRenderer>().Single().NodeWidth = 42;
            sankey.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.That(sankey.DesiredSize.Width, Is.GreaterThan(sankeyDefaultW));

            var block = new MermaidPresenter
            {
                Text = """
                    block-beta
                      columns 2
                      A B
                    """
            };
            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var blockDefaultW = block.DesiredSize.Width;
            ((ILogical)block).LogicalChildren.OfType<BlockRenderer>().Single().MinCellWidth = 220;
            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.That(block.DesiredSize.Width, Is.GreaterThan(blockDefaultW));

            var gantt = new MermaidPresenter
            {
                Text = """
                    gantt
                        dateFormat YYYY-MM-DD
                        section Dev
                        VeryLongChineseTaskNameForMaxLabelWidthVerification测试超长中文任务名称 :a1, 2026-01-01, 5d
                    """
            };
            gantt.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var ganttRenderer = ((ILogical)gantt).LogicalChildren.OfType<GanttRenderer>().Single();
            ganttRenderer.MaxLabelWidth = 110;
            gantt.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var ganttNarrowW = gantt.DesiredSize.Width;

            ganttRenderer.MaxLabelWidth = 420;
            gantt.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.That(gantt.DesiredSize.Width, Is.GreaterThan(ganttNarrowW));
        }, CancellationToken.None);
    }

    [Test]
    public Task XyChart_HugeDegenerateBoxValues_MeasureCompletesBounded()
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            var presenter = new MermaidPresenter
            {
                Text = """
                    xychart-beta
                        x-axis [A]
                        box [100000000000000000000,100000000000000000000,100000000000000000000,100000000000000000000,100000000000000000000]
                    """
            };

            presenter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.That(presenter.HasDiagram, Is.True);
            Assert.That(presenter.DesiredSize.Width, Is.GreaterThan(0).And.LessThan(5000));
            Assert.That(presenter.DesiredSize.Height, Is.GreaterThan(0).And.LessThan(5000));
        }, CancellationToken.None);
    }

    [TestCase("0", "120", "0|24|48|72|96|120")]
    [TestCase("0", "0.004", "0|0.0008|0.0016|0.0024|0.0032|0.004")]
    [TestCase("1000000000", "1000000005", "1000000000|1000000001|1000000002|1000000003|1000000004|1000000005")]
    [TestCase("1000000000000", "1000000000000.5", "1000000000000|1000000000000.1|1000000000000.2|1000000000000.3|1000000000000.4|1000000000000.5")]
    public Task XyChart_ExplicitRanges_PreserveBoundsAndDistinctTickLabels(string minimum, string maximum, string expectedLabels)
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            var presenter = new MermaidPresenter
            {
                Text = $"""
                    xychart-beta
                        x-axis [A, B]
                        y-axis {minimum} --> {maximum}
                        line [{minimum}, {maximum}]
                    """
            };
            presenter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var renderer = ((ILogical)presenter).LogicalChildren.OfType<XyChartRenderer>().Single();
            var layout = typeof(XyChartRenderer)
                .GetField("_cachedLayout", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(renderer)!;
            var ticks = (System.Collections.IEnumerable)layout.GetType().GetProperty("NumericTicks")!.GetValue(layout)!;
            var labels = ticks.Cast<object>()
                .Select(t => (string)t.GetType().GetProperty("Label")!.GetValue(t)!)
                .ToArray();
            Assert.That(labels, Is.EqualTo(expectedLabels.Split('|')));
        }, CancellationToken.None);
    }

    [Test]
    public Task MermaidPresenter_InheritedFontSize_ScalesTreeViewAndKeepsLabelsVisible()
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            const string treeSource = """
                treeView-beta
                    root/
                        child-with-a-very-long-name.cs
                        another-child.cs
                """;

            var inherited = new MermaidPresenter
            {
                Text = treeSource,
                Foreground = Brushes.Black,
                SecondaryForeground = Brushes.Gray
            };
            var parent = new StackPanel { Children = { inherited } };
            parent.SetValue(TextBlock.FontSizeProperty, 28d);

            inherited.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            inherited.Arrange(new Rect(inherited.DesiredSize));

            var direct = new MermaidPresenter
            {
                Text = treeSource,
                FontSize = 28d,
                Foreground = Brushes.Black,
                SecondaryForeground = Brushes.Gray
            };
            direct.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            Assert.That(inherited.FontSize, Is.EqualTo(28d));
            Assert.That(inherited.DesiredSize.Width, Is.EqualTo(direct.DesiredSize.Width).Within(0.01));
            Assert.That(inherited.DesiredSize.Height, Is.EqualTo(direct.DesiredSize.Height).Within(0.01));

            var treeRenderer = ((ILogical)inherited).LogicalChildren.OfType<TreeViewRenderer>().Single();
            var layout = typeof(TreeViewRenderer)
                .GetField("_cachedLayout", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(treeRenderer)!;
            var labelFontSize = (double)layout.GetType().GetProperty("LabelFontSize")!.GetValue(layout)!;
            var rowHeight = (double)layout.GetType().GetProperty("RowHeight")!.GetValue(layout)!;
            Assert.That(labelFontSize, Is.EqualTo(25.0).Within(0.01));
            Assert.That(rowHeight, Is.GreaterThan(labelFontSize));

            var drawing = new DrawingGroup();
            using (var dc = drawing.Open())
            {
                inherited.Render(dc);
            }

            Assert.That(CountGlyphRunDrawings(drawing), Is.GreaterThanOrEqualTo(3));

            static int CountGlyphRunDrawings(DrawingGroup root)
            {
                var count = 0;
                foreach (var child in root.Children)
                {
                    if (child is GlyphRunDrawing)
                    {
                        count++;
                    }
                    else if (child is DrawingGroup nested)
                    {
                        count += CountGlyphRunDrawings(nested);
                    }
                }

                return count;
            }
        }, CancellationToken.None);
    }

    [Test]
    public Task SequenceRenderer_ChangingSelfMessageWidth_InvalidatesDesiredSize()
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            var presenter = new MermaidPresenter
            {
                Text = """
                    sequenceDiagram
                        participant A
                        A->>A: This is a long self message
                    """
            };
            presenter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var before = presenter.DesiredSize;

            var seqRenderer = ((ILogical)presenter).LogicalChildren.OfType<SequenceRenderer>().Single();
            seqRenderer.SelfMessageWidth = 500;
            presenter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var after = presenter.DesiredSize;

            Assert.That(after.Width, Is.GreaterThan(before.Width + 400));
            Assert.That(after.Height, Is.EqualTo(before.Height).Within(0.01));
        }, CancellationToken.None);
    }

    [TestCase(false)]
    [TestCase(true)]
    public Task RequirementRenderer_RenderOptionsInvalidateMeasure_AndAllowLocalOverrides(bool useDocument)
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            const string reqSource = """
                requirementDiagram
                    requirement a {
                        id: 1
                        text: A
                        risk: low
                        verifymethod: test
                    }
                    requirement b {
                        id: 2
                        text: B
                        risk: low
                        verifymethod: test
                    }
                    a - satisfies -> b
                """;

            var compact = new MermaidPresenter
            {
                Text = useDocument ? null : reqSource,
                Document = useDocument ? MermaidDocument.Parse(reqSource) : null,
                RenderOptions = new MermaidRenderOptions { Padding = 20, NodeSpacing = 20, LayerSpacing = 20 }
            };
            compact.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var compactSize = compact.DesiredSize;

            compact.RenderOptions = new MermaidRenderOptions { Padding = 200, NodeSpacing = 200, LayerSpacing = 200 };
            compact.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var spacedSize = compact.DesiredSize;

            Assert.That(spacedSize.Width, Is.GreaterThan(compactSize.Width + 200));
            Assert.That(spacedSize.Height, Is.GreaterThan(compactSize.Height + 200));

            var reqRenderer = ((ILogical)compact).LogicalChildren.OfType<RequirementRenderer>().Single();
            reqRenderer.LayerSpacing = 260;
            compact.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.That(compact.DesiredSize.Height, Is.GreaterThan(spacedSize.Height));
        }, CancellationToken.None);
    }

    [Test]
    public Task QuadrantRenderer_CustomAndSolidDashes_WorkUnderCommaDecimalCulture()
    {
        return HeadlessSession.Current.Dispatch(() =>
        {
            var previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                var presenter = new MermaidPresenter
                {
                    NodeStroke = Brushes.Black,
                    Text = """
                        quadrantChart
                            P: [0.3, 0.7]
                        """
                };
                presenter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                presenter.Arrange(new Rect(presenter.DesiredSize));

                var renderer = ((ILogical)presenter).LogicalChildren.OfType<QuadrantRenderer>().Single();
                renderer.DividerDashPattern = [1.2, 3.4];
                var firstGroup = new DrawingGroup();
                using (var dc = firstGroup.Open())
                {
                    presenter.Render(dc);
                }

                Assert.That(CollectDashArrays(firstGroup).Any(d => d is [1.2, 3.4]), Is.True);

                renderer.DividerDashPattern = [1.0, 2.0, 3.0, 4.0];
                var secondGroup = new DrawingGroup();
                using (var dc = secondGroup.Open())
                {
                    presenter.Render(dc);
                }

                var dashes = CollectDashArrays(secondGroup);
                Assert.That(dashes.Any(d => d is [1.0, 2.0, 3.0, 4.0]), Is.True);
                Assert.That(dashes.Any(d => d is [1.2, 3.4]), Is.False);

                renderer.DividerDashPattern = [];
                var solidGroup = new DrawingGroup();
                using (var dc = solidGroup.Open())
                {
                    presenter.Render(dc);
                }

                var solidDashes = CollectDashArrays(solidGroup);
                Assert.That(solidDashes, Is.Not.Empty);
                Assert.That(solidDashes.All(d => d is null || d.Length == 0), Is.True);
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }

            static List<double[]?> CollectDashArrays(DrawingGroup root)
            {
                var result = new List<double[]?>();
                foreach (var child in root.Children)
                {
                    if (child is GeometryDrawing { Pen: { } pen })
                    {
                        result.Add(pen.DashStyle?.Dashes?.ToArray());
                    }
                    else if (child is DrawingGroup nested)
                    {
                        result.AddRange(CollectDashArrays(nested));
                    }
                }

                return result;
            }
        }, CancellationToken.None);
    }
}
