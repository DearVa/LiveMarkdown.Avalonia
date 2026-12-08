<div align="center">

<img src="https://raw.githubusercontent.com/DearVa/LiveMarkdown.Avalonia/main/img/icon-large.png" alt="LiveMarkdown.Avalonia Logo" width="128" height="128" />

<h1>LiveMarkdown.Avalonia</h1>

**High performance, real-time Markdown renderer for AI/LLM**

<p align="center">
  <a href="https://deepwiki.com/DearVa/LiveMarkdown.Avalonia"><img src="https://deepwiki.com/badge.svg" alt="Ask DeepWiki"></a>
  <a href="https://www.nuget.org/packages/LiveMarkdown.Avalonia/"><img src="https://img.shields.io/nuget/v/LiveMarkdown.Avalonia.svg?style=flat-square" alt="NuGet"></a>
  <a href="https://dotnet.microsoft.com/"><img src="https://img.shields.io/badge/.NET-8.0%20%7C%2010.0%20%7C%2011.0-512BD4.svg?style=flat-square" alt=".NET 8, .NET 10, and .NET 11"></a>
  <a href="https://avaloniaui.net/"><img src="https://img.shields.io/badge/Avalonia-12-blue.svg?style=flat-square" alt="Avalonia 12"></a>
  <a href="https://github.com/DearVa/LiveMarkdown.Avalonia/issues"><img src="https://img.shields.io/github/issues/DearVa/LiveMarkdown.Avalonia.svg?style=flat-square" alt="GitHub issues"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-Apache%202.0-blue.svg?style=flat-square" alt="License"></a>
</p>

<br/>

<img src="https://raw.githubusercontent.com/DearVa/LiveMarkdown.Avalonia/main/img/demo.gif" alt="LiveMarkdown.Avalonia Demo" width="800" />

</div>

<br/>

## 👋 Introduction

`LiveMarkdown.Avalonia` is a High-performance Markdown viewer for Avalonia applications.
It supports **real-time rendering** of Markdown content, so it's ideal for applications that require dynamic text
updating, **especially when streaming large model outputs**.

## ⭐ Features

- 🚀 **High-performance rendering powered by [Markdig](https://github.com/xoofx/markdig)**
- 🔄 **Real-time updates**: Automatically re-renders changes in Markdown content
- 🎨 **Customizable styles**: Easily style Markdown elements using Avalonia's powerful styling system
- 🔗 **Link support**: Clickable links with customizable behavior
- 📊 **Table support**: Render tables with proper formatting
- 📜 **Code block syntax highlighting**: Supports multiple languages with [TextMateSharp](https://github.com/danipen/TextMateSharp)
- 🖼️ **Image support**: Load online, local even `avares` images asynchronously
- ✍️ **Selectable text**: Text can be selected across different Markdown elements
- 🔎 **Text search and customizable highlights**: Search rendered or off-screen Markdown with shared literal matching, custom matchers, and CSS-like highlight styles
- 🧮 **LaTeX support**: Render mathematical expressions using [RaTeX](https://github.com/Sylinko/RaTeX.Net)
- 🖋️ **Mermaid diagram full support**: Render flowcharts, sequence diagrams, and more using [Mermaider](https://github.com/nullean/mermaider)
- 🛠️ **Extensible Markdown pipeline**: Register custom Markdown nodes and extend the rendering pipeline

## ❤️ Sponsor

This project is fully open-source and free. Your support will improve this project a lot. I sincerely thank all my
sponsors!

<a href="https://afdian.com/a/DearVa"><img width="200" src="https://pic1.afdiancdn.com/static/img/welcome/button-sponsorme.png" alt="爱发电"></a>
<a href="https://github.com/sponsors/Sylinko"><img width="180" src="https://github.com/Sylinko/.github/blob/main/images/github-sponsor.svg" alt="Sponsor on GitHub"></a>

## ✈️ Roadmap

- [x] Basic Markdown rendering
- [x] Real-time updates
- [x] Link support
- [x] Table support
- [x] Code block syntax highlighting
- [x] Image support
  - [x] Bitmap
  - [x] SVG
  - [x] Online images
  - [x] Local images
  - [x] `avares` images
  - [x] Extensible Async image loading
  - [x] Extensible Image caching (Memory and File-based, with HTTP freshness support)
- [x] Selectable text across elements
- [x] Text search and customizable highlights
- [x] LaTeX support
- [ ] HTML support
- [x] Mermaid diagram support
  - [x] Pan&Zoom support
  - [x] Flowchart
  - [x] State diagram
  - [x] Sequence diagram
  - [x] Class diagram
  - [x] ER diagram
  - [x] Pie chart
  - [x] Quadrant chart
  - [x] Timeline chart
  - [x] Git Graph
  - [x] Radar Graph
  - [x] Treemap
  - [x] Venn diagram
- [x] Extensible Markdown pipeline and node registration
- [x] Customizable styles for Markdown elements

## 🚀 Getting Started

### 1. Install the NuGet package

You can install the latest version from NuGet CLI:

```bash
dotnet add package LiveMarkdown.Avalonia
```

or use the NuGet Package Manager in your IDE.

### 2. Register the Markdown styles in your Avalonia application

```xml
<Application
  x:Class="YourAppClass" xmlns="https://github.com/avaloniaui"
  xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" RequestedThemeVariant="Default">

  <Application.Styles>
    <!-- Your other styles here -->
    <StyleInclude Source="avares://LiveMarkdown.Avalonia/Styles.axaml"/>
  </Application.Styles>

  <Application.Resources>
    <!-- Your other resources here -->
    <ResourceDictionary>
      <ResourceDictionary.MergedDictionaries>
        <ResourceInclude Source="avares://LiveMarkdown.Avalonia/Defaults.axaml"/>
      </ResourceDictionary.MergedDictionaries>
    </ResourceDictionary>
  </Application.Resources>
</Application>
```

### 3. Use the `MarkdownRenderer` control in your XAML

Add the `MarkdownRenderer` control to your `.axaml` file:

```xml
<YourControl
  xmlns:md="clr-namespace:LiveMarkdown.Avalonia;assembly=LiveMarkdown.Avalonia">
  <md:MarkdownRenderer x:Name="MarkdownRenderer"/>
</YourControl>
```

Then stream Markdown content through `MarkdownBuilder`:

```csharp
var markdownBuilder = new ObservableStringBuilder();
MarkdownRenderer.MarkdownBuilder = markdownBuilder;

// Append each chunk received from the streaming source.
markdownBuilder.Append("# Hello, Markdown!");
markdownBuilder.Append("\n\nThis is a **live** Markdown viewer for Avalonia applications.");

// Clearing or replacing text also triggers a render update.
markdownBuilder.Clear();
```

`MarkdownBuilder` is the primary API for live output. Its change events let the renderer update the visual tree
incrementally instead of treating every token as an unrelated document. `ObservableStringBuilder` is not thread-safe;
update it on the Avalonia UI thread. See the FAQ for completed-document caching and application-owned parsing pipelines.

To fade in newly streamed text chunks while newly appearing lines rise gently, set the mode on the renderer:

```xml
<md:MarkdownRenderer StreamingRevealMode="Character" StreamingRevealDuration="0:0:0.220" StreamingRevealRiseDuration="0:0:0.380" StreamingRevealOffset="4" />
```

`Line` fades in each new visual line instead. `StreamingRevealDuration` controls the fade-in time (default 220 ms; set `0` to skip fading), `StreamingRevealRiseDuration` controls how long newly appearing lines take to rise into place (default 380 ms), and `StreamingRevealOffset` controls the rise distance in DIPs (default `4`, set `0` to disable).
Loading a complete document shows it immediately, and selecting text finishes its reveal.
The default mode is `None`.

If you want to load local images with relative paths, you can set the `MarkdownRenderer.ImageBasePath` property.

### 4. (Optional) Enable LaTeX rendering

LaTeX is supported via the `LiveMarkdown.Avalonia.Math` package. You can install it via NuGet:

```bash
dotnet add package LiveMarkdown.Avalonia.Math
```

Then register both the `MathInlineNode` and `MathBlockNode` before using LaTeX in your Markdown content (e.g. App.axaml.cs):

```csharp
using LiveMarkdown.Avalonia;

MarkdownNode.Register<MathInlineNode>();
MarkdownNode.Register<MathBlockNode>(); // This is also required for block-level LaTeX support, e.g. $$...$$

// Also, you can use the following code to register/unregister multiple nodes at once if needed:
MarkdownNode.Edit(builder => builder
    .Register<MathInlineNode>()
    .Register<MathBlockNode>()
    // .Unregister<SomeBuiltInNode>() // You can even unregister some built-in nodes if you want to disable certain Markdown features
);
```

### 5. (Optional) Enable SVG image rendering

SVG rendering is supported via the `LiveMarkdown.Avalonia.Svg` or `LiveMarkdown.Avalonia.Svg.Skia` package. You can install one of them via NuGet:

```bash
dotnet add package LiveMarkdown.Avalonia.Svg
```

or

```bash
dotnet add package LiveMarkdown.Avalonia.Svg.Skia
```

> [!NOTE]
> The `LiveMarkdown.Avalonia.Svg` and `LiveMarkdown.Avalonia.Svg.Skia` packages provide two different implementations for SVG rendering.
> The former uses `Svg.Controls.Avalonia` which is more Avalonia-native, while the latter uses `Svg.Skia` which is more powerful and has better compatibility.

Then register the `SvgImageDecoder` into the `AsyncImageLoader` before using SVG images in your Markdown content (e.g. App.axaml.cs):

```csharp
using LiveMarkdown.Avalonia;

AsyncImageLoader.DefaultDecoders =
[
    SvgImageDecoder.Shared,
    DefaultBitmapDecoder.Shared
];
```

You can also set the `AsyncImageLoader.Decoders` property on a per-renderer basis if you want different renderers to use different decoders.

### 6. (Optional) Enable Mermaid diagram rendering

Mermaid diagram rendering is supported via the `LiveMarkdown.Avalonia.Mermaid` package. You can install it via NuGet:

```bash
dotnet add package LiveMarkdown.Avalonia.Mermaid
```

Then register the `MermaidBlockNode` before using Mermaid diagrams in your Markdown content (e.g. App.axaml.cs):

```csharp
using LiveMarkdown.Avalonia;

MarkdownRenderer.ConfigurePipeline += x => x.UseMermaid();
MarkdownNode.Register<MermaidBlockNode>();
```

You can also include the default Mermaid styles and override them from your application styles:

```xml
<StyleInclude Source="avares://LiveMarkdown.Avalonia.Mermaid/Styles.axaml"/>
```

#### Supported Diagrams & Mermaider options

`LiveMarkdown.Avalonia.Mermaid` natively renders all **24** Mermaid diagram types supported by Mermaider 0.19.0 directly through Avalonia `DrawingContext` (no browser or SVG DOM dependency):

- **Flow & Architecture**: Flowchart, State, Sequence, Class, Entity Relationship (ER), Requirement, C4 (Context / Container / Component / Dynamic / Deployment), Architecture, Block
- **Planning & Docs**: Gantt, Mindmap, Kanban, User Journey, Timeline, Git Graph
- **Data & Specialized**: XY Chart (bar / line / box), Pie, Quadrant, Radar, Treemap, Venn, Sankey, Packet, TreeView

`MermaidPresenter.RenderOptions` lets the native renderer use Mermaider options for parsing constraints, layout spacing, custom layout providers, strict mode, and rounded-edge routing:

```csharp
using LiveMarkdown.Avalonia;
using Mermaider.Models;

var presenter = new MermaidPresenter
{
    RenderOptions = new RenderOptions
    {
        Padding = 56,
        NodeSpacing = 48,
        LayerSpacing = 72,
        RoundedEdges = false,
        Strict = new StrictStylingOptions
        {
            Mode = StrictStylingMode.Block,
            // Add pre-approved classes here when strict mode is enabled.
            AllowedClasses = []
        }
    }
};
```

`StrictStylingOptions` defaults to stripping source-authored styles. The example explicitly uses `Block` to reject them.

The native renderer intentionally does not map `RenderOptions` color, font, or theme values back into Avalonia properties. Use Avalonia styles for visual appearance instead, for example `md|MermaidPresenter.MermaidBlock` for the presenter and renderer-part selectors such as `md|MermaidPresenter md|DefaultRenderer` (or `md|GanttRenderer`, `md|C4Renderer`, etc.) for diagram-specific tokens.

For Markdown Mermaid blocks, complex `RenderOptions` objects are usually easiest to configure in C# in one central place. You can also assign a shared options object from a style:

```xml
<Style Selector="md|MermaidPresenter.MermaidBlock">
  <Setter Property="RenderOptions" Value="{StaticResource MermaidRenderOptions}"/>
</Style>
```

Current native synchronization scope & upstream Mermaider 0.19.0 notes:

- Flowchart, state, and requirement diagrams honor `Padding`, `NodeSpacing`, `LayerSpacing`, and related `RenderOptions` constraints (`AllowedDiagrams`, `Limits`, `ParseMode`).
- Mermaider 0.19.0 defaults `RenderOptions.ParseMode` to `ParseMode.Strict` and attaches `ParseDiagnostics.Locate` line/column context on parse errors; set `ParseMode = ParseMode.Lenient` if legacy unvalidated diagrams are required.
- Upstream syntax specifics: `radar-beta` requires ASCII axis IDs with optional quoted display labels (`axis id["Label"]`); `block-beta` uses explicit edge lines (`A -->|label| B`) rather than inline flowchart arrow blocks; `treeView-beta` uses `## description` and `icon(...)` annotations; `xychart-beta` `box` series expect 5-value `[min, q1, median, q3, max]` entries; `packet-beta` supports bit indices `0..4095`.
- Colors, fonts, and Mermaid theme variables remain Avalonia style concerns in native rendering.

#### Customizing Colors & Sizes

`MermaidPresenter` exposes global palette, semantic brush, and proportional font-scaling properties, while each diagram renderer (`GanttRenderer`, `KanbanRenderer`, `MindmapRenderer`, `C4Renderer`, etc.) exposes diagram-specific palettes and geometry tokens:

- **Global colors & font scaling** on `MermaidPresenter`:
  - `DataPalette` accepts a `MermaidColorPalette` (including comma- or semicolon-delimited hex/named color strings in XAML, e.g. `"#2563EB, #059669, #D97706, #DC2626"`).
  - Semantic status brushes (`InfoBrush`, `SuccessBrush`, `WarningBrush`, `DangerBrush`, `NeutralBrush`) drive semantic elements such as Gantt task states, Kanban priorities, Journey sentiment, Requirement risk badges, and folder bands.
  - `FontSize` (default `14` on `MermaidPresenter`, supporting both property inheritance and style setters) proportionally scales font sizes across the **18** renderers whose layouts are computed natively in Avalonia (`Gantt`, `Mindmap`, `XYChart`, `Kanban`, `Journey`, `Requirement`, `C4`, `Block`, `Sankey`, `Packet`, `TreeView`, `Pie`, `Quadrant`, `Timeline`, `GitGraph`, `Radar`, `Treemap`, `Venn`). Setting an explicit font-size property on an individual renderer overrides global scaling.
- **Per-renderer overrides & upstream-positioned diagrams**:
  - Each renderer part can be styled in XAML via nested selectors (e.g. `md|MermaidPresenter md|GanttRenderer`) for fine-grained palette overrides, corner radii (`BarCornerRadius`, `CardCornerRadius`, `CellCornerRadius`), row/column sizing (`RowHeight`, `MinColumnWidth`, `MaxLabelWidth`, `NodeWidth`), and stroke widths. `RequirementRenderer` inherits `RenderOptions.Padding`, `NodeSpacing`, and `LayerSpacing` unless overridden by explicit `RequirementRenderer.NodeSpacing` / `LayerSpacing` setters.
  - The **6** diagrams whose node positions and sizes are pre-computed during parsing by Mermaider (`Flowchart`, `State`, `Sequence`, `Class`, `ER`, `Architecture`) keep their upstream topology untouched; spacing for `Flowchart`, `State`, and `Requirement` is configured via `RenderOptions` (`NodeSpacing`, `LayerSpacing`, `Padding`), while colors, strokes, corner radii, and junction sizes remain styleable in Avalonia.

```xml
<Style Selector="md|MermaidPresenter.MermaidBlock">
  <Setter Property="FontSize" Value="15"/>
  <Setter Property="DataPalette" Value="#2563EB, #0D9488, #D97706, #E11D48"/>
  <Setter Property="SuccessBrush" Value="#16A34A"/>
  <Setter Property="DangerBrush" Value="#DC2626"/>
</Style>

<Style Selector="md|MermaidPresenter.MermaidBlock md|GanttRenderer">
  <Setter Property="RowHeight" Value="36"/>
  <Setter Property="MaxLabelWidth" Value="300"/>
  <Setter Property="BarCornerRadius" Value="6"/>
</Style>
```

### 7. (Optional) Configure Image cache

`AsyncImageLoader` uses the in-memory `RamBasedAsyncImageLoaderCache.Shared` by default.
If you want persistent caching for remote images, enable the file-backed cache explicitly:

```xml
<Image md:AsyncImageLoader.Source="https://example.com/image.png" md:AsyncImageLoader.Cache="File"/>
```

Or set it globally:

```csharp
AsyncImageLoader.DefaultCache = FileBasedAsyncImageLoaderCache.Shared;
```

`FileBasedAsyncImageLoaderCache` defaults to a cache directory under `%LocalAppData%/LiveMarkdown.ImageCache`,
but you can configure it to any directory you want.

```csharp
using LiveMarkdown.Avalonia;

FileBasedAsyncImageLoaderCache.CacheDirectory = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "YourApp",
    "ImageCache");
FileBasedAsyncImageLoaderCache.MaxCacheSizeBytes = 256L * 1024L * 1024L;
FileBasedAsyncImageLoaderCache.MaxEntrySizeBytes = 32L * 1024L * 1024L;
FileBasedAsyncImageLoaderCache.DefaultFreshnessLifetime = TimeSpan.FromDays(7);
HttpAsyncImageLoaderHandler.Shared.EnableConditionalRequests = true;
```

The file cache stores original image bytes under SHA-256 keys and uses common HTTP freshness/validation headers
such as `Cache-Control`, `Expires`, `ETag`, and `Last-Modified` when available.

For advanced scenarios, you can even implement your own `AsyncImageLoaderCache`.

## Links and node hooks

### Style link states

Links remain `Span` elements: their text wraps, supports partial selection, and can contain bold, italic, or code
inlines. `Link.IsPointerOver` and `Link.IsPressed` are read-only Avalonia DirectProperties reflected by the
`:pointerover` and `:pressed` pseudo-classes. Use regular styles rather than replacing a link with a control:

```xml
<md:MarkdownRenderer>
  <md:MarkdownRenderer.Styles>
    <Style Selector="md|Link:pointerover">
      <Setter Property="TextDecorations">
        <TextDecorationCollection>
          <TextDecoration Location="Underline"
                          StrokeThickness="1" StrokeThicknessUnit="Pixel"
                          StrokeDashArray="2,2"/>
        </TextDecorationCollection>
      </Setter>
    </Style>
  </md:MarkdownRenderer.Styles>
</md:MarkdownRenderer>
```

Existing `LinkClick`, `LinkCommand`, `LinkContextMenu`, and link open/copy commands remain available with their
original contracts. Renderer-generated `LinkClickedEventArgs` now also include `Link`; the existing constructor
and `HRef` remain unchanged, and arguments constructed with only a URI have a null `Link`. `IsClicked` retains its
existing meaning rather than becoming browser-history tracking. Link identity no longer occupies `FontFeatures`,
so nested formatting and application-specified font features can be used independently of hit testing.

### Anchor a tooltip or preview

`LinkPointerOverChanged` bubbles from a `MarkdownTextBlock` to its `MarkdownRenderer` and other visual ancestors.
It uses Avalonia's `RoutedEventArgs`; `Source` is the text block and `PointerOverLink` is its current target. It fires
on target transitions, not on every pointer movement. A target change, removal, hiding, or selection drag ends the
hover. To position a host-owned tooltip or preview, query the link's rendered fragments on the UI thread:

```csharp
using Avalonia.Interactivity;

MarkdownRenderer.LinkPointerOverChanged += HandleLinkPointerOverChanged;

void HandleLinkPointerOverChanged(object? sender, RoutedEventArgs e)
{
    if (e.Source is not MarkdownTextBlock block) return;
    if (block.PointerOverLink is not { } link)
    {
        // Close or cancel any preview associated with this text block.
        return;
    }

    if (block.GetInlineGeometry(link) is not { } geometry) return;
    var fragments = geometry.GetRects(MarkdownRenderer);
    // Anchor the preview to the appropriate fragment, not the union of all wrapped lines.
    foreach (var fragment in fragments)
    {
        Console.WriteLine($"{link.HRef}: {fragment}");
    }
}
```

`PointerOverLinkProperty` also supports bindings, `GetObservable`, and native `PropertyChanged` notifications when
old/new values are needed. Dispose subscriptions when the host detaches. The library provides target state and
geometry; preview delays, content, requests, and popup lifetime belong to the application.

### Customize nodes with lifecycle hooks

Register typed delegates on one renderer, or use `MarkdownNode.GlobalHooks` for application-wide defaults. The type
parameter matches the node and derived node types; it does not refer to the Markdig syntax type or Avalonia element.
Register before assigning content to affect the first render:

```csharp
var renderer = new MarkdownRenderer();
var registration = renderer.NodeHooks.Register<LinkInlineNode>(
    afterUpdate: context =>
    {
        if (context.Result == NodeUpdateResult.Applied && context.Node.Inline is Link link)
        {
            link.Classes.Set("local-file", link.HRef is { IsAbsoluteUri: true, IsFile: true });
        }
    },
    cleanup: context => context.Node.Inline.Classes.Remove("local-file"));

// The same API supports global registration, including custom node subclasses.
var global = MarkdownNode.GlobalHooks.Register<CodeBlockNode>(
    initialize: context => context.Node.Control.Classes.Add("application-code"),
    cleanup: context => context.Node.Control.Classes.Remove("application-code"));

// Dispose both handles on the UI thread when their owning application/view scope ends.
registration.Dispose();
global.Dispose();
```

For icons, embed only the icon in an `InlineUIContainer`, leaving the link label as normal inlines. See [Keep an inline icon across updates](#keep-an-inline-icon-across-updates) for the complete example.

### Inline geometry reference

`MarkdownTextBlock.GetInlineGeometry(inline)` works for links and other inlines. The snapshot contains the owning
block, inline, start, length, and read-only `Rects` in block coordinates. `GetRects(visual)` transforms them using the
current visual transform and returns an empty list for unrelated roots. Obtain a fresh snapshot after reflow or
content changes. Queries return null before layout or for an inline owned by another block; they do not trigger
measurement. Ranges use the existing block-local UTF-16 `LayoutText` coordinates, not Markdown source offsets.
Embedded controls retain their existing one-position representation. `GetInlineAt(point)` finds the deepest inline;
`GetLinkAt(point)` finds the innermost link. Both take block-local points and reject empty space outside text-range
boxes. For code-chip backgrounds including padding, keep using `GetCodeInlineAt` and `GetCodeInlineRects`.

### Hook lifecycle and ordering

Each registration groups any combination of four callbacks:

- `initialize`: once before the node's first affected update for this registration. The element exists, but content and
  layout may not exist yet. This is a hook lifetime, not a visual-tree event.
- `beforeUpdate`: before synchronization, including the initial update. Temporarily remove your own extra children here
  so they do not interfere with the renderer's indexed child reconciliation.
- `afterUpdate`: after the attempt, with `Applied`, `Rejected`, `Failed`, or `Canceled` and the original exception.
  Completion runs in reverse order, including the paired callback whose `beforeUpdate` threw, but not pairs whose
  `beforeUpdate` never entered. Completion-only observers run after an attempt once initialization succeeded.
- `cleanup`: once when the node is released or the registration is canceled. Remove your own additions, event
  subscriptions, requests, and other resources here. Arbitrary property changes are not automatically rolled back.

For each node, global callbacks enter before local ones, in registration order; completion and node-release cleanup
unwind in reverse. Child updates nest inside their parent's update. Unaffected nodes do not run update callbacks.
Registering a hook does not trigger a render: existing nodes initialize on their next affected update. Visual detach,
hiding, and reattachment do not release nodes. Removal, replacement, an empty document, or clearing `DocumentUpdate`
does. Custom composite node authors must override `ReleaseChildren()` to release owned child nodes outside the
standard proxies; standalone node owners call `Release()` when done.

Callbacks, registration, and disposal are synchronous and UI-thread-only. Each document synchronization captures one
global/local registration snapshot: changes made inside callbacks affect later synchronizations, not later siblings
in the same pass. Disposing during a pass lets its current callbacks finish, then cleans live participants before the
outermost active pass returns. Outside a pass, disposal cleans participating nodes immediately. Repeated disposal is
safe. Exceptions propagate; remaining completion/cleanup callbacks still run and multiple failures are aggregated.
Do not synchronously replace the same renderer's document from a hook.

The small readonly contexts expose the typed `Node`, owning `Renderer`, and `Element`. Update contexts additionally
expose the current `MarkdownObject`, `Change`, and `CancellationToken`; these inputs are transient and should not be
retained or passed to background work. Create a cancellation scope in `initialize`, update asynchronous content through
the UI dispatcher, and cancel it in `cleanup` when fetching application-owned metadata such as favicons.

### Keep an inline icon across updates


This example uses a `Path`; replace it with a file icon or favicon control in the application. Only the icon is
embedded, so label wrapping, formatting, selection, and link hit testing remain in the normal text flow:

```csharp
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

var icons = new Dictionary<LinkInlineNode, InlineUIContainer>();
var iconHooks = renderer.NodeHooks.Register<LinkInlineNode>(
    initialize: context => icons.Add(context.Node, new InlineUIContainer(new Avalonia.Controls.Shapes.Path
    {
        Width = 12, Height = 12, IsHitTestVisible = false, Fill = Brushes.DodgerBlue, Stretch = Stretch.Uniform,
        Data = Geometry.Parse("M 1,5 L 8,5 L 8,2 L 12,6 L 8,10 L 8,7 L 1,7 Z")
    })),
    beforeUpdate: context => context.Node.Inlines.Remove(icons[context.Node]),
    afterUpdate: context =>
    {
        if (context.Result == NodeUpdateResult.Applied &&
            context.Update.MarkdownObject is Markdig.Syntax.Inlines.LinkInline { IsImage: false })
        {
            context.Node.Inlines.Insert(0, icons[context.Node]);
        }
    },
    cleanup: context =>
    {
        context.Node.Inlines.Remove(icons[context.Node]);
        icons.Remove(context.Node);
    });

// Also removes existing icons; no additional render is needed.
iconHooks.Dispose();
```

An embedded icon occupies one U+FFFC position in `LayoutText`; non-text icons do not add copied text. Rendered search
and geometry use those real positions. If the application also uses an off-screen `MarkdownTextProjector`, its
projection must account for the same added object positions before using offsets to navigate the decorated render.

## Search text and customize highlights

`MarkdownRenderer.ApplyTextSearch` searches the text of the Markdown text blocks owned by the renderer and paints the
matching ranges without changing text shaping or line breaking. The convenience overload supports literal matching,
case sensitivity, and whole-word matching:

```csharp
using Avalonia;
using Avalonia.Media;
using LiveMarkdown.Avalonia;

var highlightStyles = new TextHighlightStyles();
highlightStyles.Set(
    MarkdownRenderer.DefaultTextSearchHighlightName,
    new TextHighlightStyle
    {
        Background = new SolidColorBrush(Color.FromArgb(96, 255, 193, 7)),
        Foreground = Brushes.Black,
        CornerRadius = new CornerRadius(2),
        Padding = new Thickness(1, 0),
    });

// HighlightStyles is inherited by the MarkdownTextBlock controls inside the renderer.
MarkdownTextBlock.SetHighlightStyles(MarkdownRenderer, highlightStyles);

var matches = MarkdownRenderer.ApplyTextSearch(
    "render",
    TextSearchOptions.WholeWord,
    priority: 0);

foreach (var match in matches)
{
    // match.Block is the concrete MarkdownTextBlock containing the match.
    // match.Range uses UTF-16 offsets local to that block.
}

// Remove the active search and its ranges.
MarkdownRenderer.ClearTextSearch();
```

For full control over matching, pass a `TextSearchMatcher`. The matcher receives the concrete text block and its local
layout text, and returns `TextHighlightRange` values in UTF-16 coordinates:

```csharp
using System;

var matches = MarkdownRenderer.ApplyTextSearch(
    static (_, text) =>
    {
        var index = text.IndexOf("TODO", StringComparison.Ordinal);
        return index >= 0
            ? [new TextHighlightRange(index, "TODO".Length)]
            : [];
    },
    highlightName: "todo",
    priority: 1);
```

Named ranges can also be assigned directly to a `MarkdownTextBlock`:

```csharp
block.Highlights.Set(
    "current-match",
    [new TextHighlightRange(start: 12, length: 6)],
    priority: 10);
```

Use `TextHighlightStyles.Set` to define the visual style for each name. A style can specify `Background`, `Foreground`,
`CornerRadius`, and `Padding`; the registry priority determines which overlapping highlight wins.

### Search Markdown without creating a visual tree

`MarkdownTextProjector` parses a committed builder snapshot with the same Markdig pipeline used by
`MarkdownRenderer`. It produces one searchable buffer for each visual Markdown text block, without constructing
Avalonia controls:

```csharp
var projector = new MarkdownTextProjector();
var pattern = new TextSearchPattern("render");

// Capture the text and its matching version on the builder's owning thread.
var snapshot = markdownBuilder.CaptureSnapshot();
var projection = await Task.Run(
    () => projector.Project(snapshot, cancellationToken),
    cancellationToken);

// Discard stale work if the source changed while it was being projected.
if (projection.SourceVersion == markdownBuilder.Version)
{
    var matchCount = projection.Buffers.Sum(
        buffer => pattern.FindRanges(buffer.Text).Count());
}
```

`MarkdownTextBuffer.Text` is a Markdig `StringSlice`. Simple literals and single-line code blocks can therefore reuse
their existing source storage; only projections that combine multiple inline fragments allocate one final string.
`TextSearchPattern.FindRanges(StringSlice)` returns offsets local to the slice, so callers must not add
`StringSlice.Start` when mapping a result to a `MarkdownTextBlock`.

Derive from `MarkdownTextProjector` when custom Markdig nodes have searchable visual text. The default traversal calls
the protected virtual `AppendBlock`, `AppendLeafBlock`, `AppendCodeBlock`, `AppendInlines`, and `AppendInline` hooks.
Override `TryGetDirectInlineText` as well when a custom single inline can expose an existing `StringSlice` without
building a string. `BlockNode.HasMoreSpecificBlockNodeFactory` and `InlineNode.HasRegisteredInlineNodeFactory` are
public helpers for keeping custom projection dispatch consistent with renderer factory registration.

For example, an application-specific inline can expose the same display text in both the composite and direct paths:

```csharp
public sealed class AppMarkdownTextProjector : MarkdownTextProjector
{
    protected override void AppendInline(
        Markdig.Syntax.Inlines.Inline inline,
        StringBuilder builder,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (inline is MentionInline mention)
        {
            builder.Append(mention.DisplayText);
            return;
        }

        base.AppendInline(inline, builder, cancellationToken);
    }

    protected override bool TryGetDirectInlineText(
        Markdig.Syntax.Inlines.Inline inline,
        CancellationToken cancellationToken,
        out StringSlice text)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (inline is MentionInline mention)
        {
            text = new StringSlice(mention.DisplayText);
            return true;
        }

        return base.TryGetDirectInlineText(inline, cancellationToken, out text);
    }
}
```

`MarkdownRenderer.RenderedTextProjection` exposes the equivalent buffers produced by the realized visual tree. It is an
Avalonia DirectProperty; observe `RenderedTextProjectionProperty` through a binding, `GetObservable`, or
`AvaloniaObject.PropertyChanged` when a consumer needs to replace an off-screen result with the authoritative rendered
result. Its `SourceVersion` identifies the rendered source version. `MarkdownTextBuffer.SourceSpan` identifies the
corresponding source range within that version; it is not a stable identity across later edits.

The off-screen projector covers the built-in Markdown nodes. Registered custom inline nodes are represented as embedded
objects, and custom nodes with specialized visual rendering may only be represented accurately by
`RenderedTextProjection` after the renderer is realized.

### Text coordinates and precise navigation

Search and highlight ranges always use UTF-16 offsets local to one `MarkdownTextBlock`:

| Property | Meaning |
|----------|---------|
| `ActualText` | Logical text used for copying, including text inside nested inline controls. |
| `LayoutText` | Exact text coordinate space of this block's own `TextLayout`. Embedded controls occupy one `U+FFFC` position and their child text blocks have independent coordinates. |

`TextSearchMatcher` receives `LayoutText`. The object-replacement position is deliberately not searchable. To navigate
to a concrete match, use `GetTextRangeBoundsInControl` and transform the returned rectangles to the owning viewport:

```csharp
var rectangles = match.Block.GetTextRangeBoundsInControl(
    match.Range.Start,
    match.Range.Length);
```

One range can produce multiple rectangles when it crosses a wrapped line.

## Interactive demo

With the .NET 11 SDK and the repository's submodules initialized, run the desktop host from the repository root:

```shell
dotnet run --project src/LiveMarkdown.Avalonia.Demo/LiveMarkdown.Avalonia.Demo.Desktop
```

- **Link**: real local-file samples, delayed path tooltips, reveal-on-click, and a shared right-click action menu.
  Executable targets require confirmation; missing files retain copy-path and existing-parent recovery.
- **Hooks**: switch renderer-local and global hooks, stream a document, and watch initialization, update pairing,
  and cleanup. The local hook adds a trailing arrow without changing the selectable link label.

Throughout the desktop Demo, hovering a web link shows its domain and automatically loads the preview. Text, favicon,
and cover appear as they arrive. Click the original link to open it in the browser.
See [Demo playgrounds](docs/DemoPlaygrounds.md) for ownership, platform routes, and verification steps.

## 🪄  Style Customization

Markdown elements can be styled using Avalonia's powerful styling system. You can override
the [default styles](https://github.com/DearVa/LiveMarkdown.Avalonia/blob/main/src/LiveMarkdown.Avalonia/Styles.axaml)
by defining your own styles in your application styles.

Avalonia Styling Docs:

- [Avalonia Styles](https://docs.avaloniaui.net/docs/styling)
- [Style selector syntax](https://docs.avaloniaui.net/docs/reference/styles/style-selector-syntax)

### Style a block without replacing its node

Block presentation is exposed through semantic controls. For example, change a table's frame and scrolling
policy directly; the node continues to own its cells and incremental updates:

```xml
<Style Selector="md|MarkdownTable">
  <Setter Property="Background" Value="#20252D"/>
  <Setter Property="BorderBrush" Value="#506070"/>
  <Setter Property="BorderThickness" Value="1"/>
  <Setter Property="CornerRadius" Value="8"/>
  <Setter Property="Padding" Value="12"/>
  <Setter Property="HorizontalScrollBarVisibility" Value="Auto"/>
</Style>
```

Use `MarkdownTableCell` for cells, `MarkdownQuote` for quotes, `MarkdownHeading` for headings,
`MarkdownList` / `MarkdownListItem` / `MarkdownListMarker` for lists, `MarkdownAlert` for alerts,
`MarkdownThematicBreak` for separators, and `MarkdownImage` for images. `MathPresenter` lives in the Math
assembly; `MarkdownMermaid` lives in the Mermaid assembly. `MarkdownRenderer` itself also supports a template.

The shared content template forwards `Background`, `BorderBrush`, `BorderThickness`, `CornerRadius`, `Padding`,
`ContentTemplate`, and content alignment. Document text follows its nearest templated owner's typography.
`CodeBlock` additionally exposes `HeaderBackground`; its frame, body padding, and text typography follow its
public properties.

### Replace a template, including at runtime

Keep the node-owned `Content` and present it with `PART_ContentPresenter`. This table template deliberately
removes the scroll viewer and adds a different frame:

```xml
<Style Selector="md|MarkdownTable">
  <Setter Property="Template">
    <ControlTemplate TargetType="md:MarkdownTable">
      <Border
        Background="{TemplateBinding Background}"
        BorderBrush="{TemplateBinding BorderBrush}"
        BorderThickness="{TemplateBinding BorderThickness}"
        CornerRadius="{TemplateBinding CornerRadius}"
        Padding="{TemplateBinding Padding}">
        <ContentPresenter
          x:Name="PART_ContentPresenter"
          Content="{TemplateBinding Content}"
          ContentTemplate="{TemplateBinding ContentTemplate}"
          HorizontalContentAlignment="{TemplateBinding HorizontalContentAlignment}"
          VerticalContentAlignment="{TemplateBinding VerticalContentAlignment}"/>
      </Border>
    </ControlTemplate>
  </Setter>
</Style>
```

Assign another `Template`, change the style, or clear a local template to return to the styled/default one.
The content and child nodes survive that replacement: streaming updates still target the same collections,
and text selection remains on the retained text controls. A template that omits content hides it; updates continue,
and presenting `Content` again shows the latest document. Set templates on the UI thread.

Template realization and reuse follow Avalonia's native `ContentControl` lifecycle.
`Template = null` removes presentation rather than disposing the content. CodeBlock handles its named
copy button through the bubbling event route, so reused templates need no new button subscription.

Template-specific state is available without inspecting borders or panels:

- `MarkdownHeading.Level` and `MarkdownAlert.Kind` describe the source block.
- `MarkdownTableCell.IsHeader`, `IsLastRow`, and `IsLastColumn` describe the cell; column alignment is carried by
  `HorizontalContentAlignment`. The existing `Header`, `LastRow`, and `LastColumn` classes remain available.
- `MarkdownListMarker.IsOrdered`, `Number`, and `Level` let a template replace marker text with an icon or badge.
- `MarkdownImage.Content` is the persistent `Image`. `Source` selects its URI; `Image` exposes the existing
  `AsyncImageLoader` cache/handler/decoder configuration. `Link.Image` still returns that image, while
  `Link.ImageContent` exposes the complete presentation.
- `MathPresenter.Content` is the current formula or source fallback. `Source`, `Mode`, `IsOpen`, `Error`, `HasError`,
  and `IsRendered` (`:ready`) are bindable; `Formula` and `Fallback` expose the retained rendering surfaces, and
  `CopyingToClipboard` lets templates or renderers intercept copy actions.
- `MarkdownMermaid.Content` is the source fallback, and `Diagram` is its retained `MermaidPresenter`. Use `IsOpen`,
  `IsLoading` (`:loading`), and `IsRendered` to switch presentations, handle `BuildRequested` (or assign a
  `MermaidDocument` built off-thread via `MermaidDocument.Parse`) for background parsing and layout, and handle
  `CopyingToClipboard` for custom copy actions. Its default template adds `PanAndZoom`, which custom templates may omit.
- `CodeBlock.Content` is its persistent `CodeTextBlock`, available before any template is applied. Present it
  through `PART_ContentPresenter`; scroll, language, wrap, and copy parts are optional. Handle `SyntaxHighlightRequested`
  (or use `SyntaxHighlighting.WarmUp`, `Highlight`, and `ApplyHighlightedCode`) to run grammar and theme preparation
  off the UI thread.

Default control themes live in `Themes/Controls.axaml` in the core and Mermaid assemblies and are merged by
those assemblies' existing `Styles.axaml` includes. Templates are resolved through Avalonia resources, not
loaded by control constructors. No additional Math style include is required: `MathPresenter` provides its own default
template and uses its own `MathPresenter` style key, so `md|MathPresenter` selectors and `ControlTheme` resources
target it directly.

To change a complete appearance rather than one property, define a named `ControlTheme` in your resources:

```xml
<ControlTheme x:Key="CompactTable"
              TargetType="md:MarkdownTable"
              BasedOn="{StaticResource {x:Type md:MarkdownTable}}">
  <Setter Property="Padding" Value="4"/>
  <Setter Property="CornerRadius" Value="0"/>
</ControlTheme>
```

Apply it using a style setter for `Theme`, or assign a different theme at runtime. A theme without `BasedOn`
provides a complete replacement; include its own `Template`. Local `Template` values still take precedence,
so clear them when switching to a theme-owned template. Derived controls can reuse their base control's
`StyleKeyOverride`, or provide a theme keyed by their own type.

The node-owned `StackPanel`, `MarkdownTableGrid`, and `MarkdownListGrid` remain content layout primitives, not
parts of the replaceable frame. Their spacing remains styleable. Do not replace node-owned `Content` or manually
edit its child collections merely to change decoration; use the surrounding template instead. Text runs, links,
and inline code keep their text-layout implementations so wrapping, selection, and search continue to work.

### Search content before it is displayed

`MarkdownRenderer.EnumerateTextBlocks()` returns node-owned text controls in document order without applying
styles, creating template parts, or running layout. `ApplyTextSearch` uses that content and retains its matcher
across document updates. A template that omits content does not remove that content from search; navigation
and pointer hit testing still require a realized layout.

For custom nodes, override `MarkdownNode.EnumerateTextBlocks()` and return the persistent text you own:

```csharp
public override IEnumerable<MarkdownTextBlock> EnumerateTextBlocks()
{
    yield return textBlock;
}
```

Composite nodes compose their children's declarations in document order. Explicitly include nested inline
text that represents document content once, exclude decorative text in both templates and embedded controls,
and return only the active textual representation for alternate content states. There is no control-tree
search fallback: inserting a text control into public `Inlines` alone does not declare it searchable.
Set each text block's `SourceSpan` to the corresponding Markdown source span. The base `BlockNode`
implementation handles a directly exposed `MarkdownTextBlock`; wrapped or custom content needs an override.

Each nested text block retains its own UTF-16 offsets. Its parent layout contains one `\uFFFC` placeholder
for the embedded control, rather than the child's flattened text. Apply search ranges to the returned block.

Document `SelectAll`, `SelectedText`/copy, and `ClearSelection` also use these declarations before and after
mounting. Omitting a presenter preserves selected content; `CanCopy` reflects whether the same document copy
projection is nonempty. Selection/copy excludes content hidden with `IsVisible=false`, including hidden
content ancestors, while clearing also removes hidden declared ranges. Shared scopes reach renderers through
unrealized content wrappers. Pointer hit testing remains visual: an undeclared label can have its own local
selection, but document commands neither include nor clear it.

Use `MarkdownTextProjector.Project(snapshot)` when you do not need Avalonia controls at all.
`RenderedTextProjection` remains a separate, layout-refreshed snapshot of the actual visual text; it can differ
from content search when a template hides content or adds labels. Creating a document updates its content
synchronously, while visual descendants appear through the normal template and layout lifecycle.

### Customizing Resources

The `<ResourceInclude Source="avares://LiveMarkdown.Avalonia/Defaults.axaml"/>` line in your `App.axaml` imports the
default resources used by the renderer. You can override these resources in your application to customize the look and
feel.

Here are the available resource keys:

| Key                            | Type     | Description                                         |
|--------------------------------|----------|-----------------------------------------------------|
| `BorderColor`                  | `Color`  | Color of borders (e.g., code blocks, tables)        |
| `ForegroundColor`              | `Color`  | Default text color                                  |
| `CardBackgroundColor`          | `Color`  | Background color for tables                         |
| `SecondaryCardBackgroundColor` | `Color`  | Background color for code blocks and quotes         |
| `CodeInlineColor`              | `Color`  | Text color for inline code                          |
| `QuoteBorderColor`             | `Color`  | Border color for blockquotes                        |
| `FontSizeS`                    | `Double` | Small font size (not used yet)                      |
| `FontSizeM`                    | `Double` | Medium font size (default text size)                |
| `FontSizeL`                    | `Double` | Large font size for Heading4, Heading5 and Heading6 |
| `FontSizeXl`                   | `Double` | Extra large font size for Heading3                  |
| `FontSize2Xl`                  | `Double` | 2XL font size for Heading2                          |
| `FontSize3Xl`                  | `Double` | 3XL font size for Heading1                          |

### Inline Code Style

`CodeInline` is a text run rather than an embedded control, so it participates in the paragraph's normal selection,
search, font fallback, bidirectional shaping, and line wrapping. It can be styled directly:

```xml
<!-- md maps to clr-namespace:LiveMarkdown.Avalonia;assembly=LiveMarkdown.Avalonia -->
<Style Selector="md|CodeInline">
  <Setter Property="Background" Value="#242424"/>
  <Setter Property="Foreground" Value="#E6B566"/>
  <Setter Property="CornerRadius" Value="4"/>
  <Setter Property="Padding" Value="2,0"/>
  <Setter Property="Margin" Value="6,0"/>
</Style>
```

Horizontal `Padding` and `Margin` reserve real layout width and therefore affect wrapping. Vertical `Padding` expands
the painted background, while vertical `Margin` insets the background and border within the existing line box. This
lets styles create space between inline-code borders without changing paragraph line height. In contrast,
`TextHighlightStyle.Padding` is always paint-only and never changes line breaking.

### Code Block Theme

You can customize the syntax highlighting theme for code blocks. The default theme is `DarkPlus`.

#### Global Setting

To set the theme globally for a `MarkdownRenderer` instance, use the `CodeBlockColorTheme` property:

```xml
<md:MarkdownRenderer CodeBlockColorTheme="LightPlus"/>
```

#### Custom Code Color Theme

Register an arbitrary TextMate `IRawTheme` once, then select it by name. Custom theme names are separate from the built-in `ThemeName` values:

```csharp
SyntaxHighlighting.RegisterCustomTheme("MyApp.Dark", rawTheme);
```

```xml
<md:MarkdownRenderer CodeBlockCustomColorTheme="MyApp.Dark"/>
```

When `CodeBlockCustomColorTheme` is not set, `CodeBlockColorTheme` remains the fallback. An unregistered custom name also falls back to `CodeBlockColorTheme`.

#### Per-CodeBlock Setting via Styles

You can also use Avalonia styles to set the theme for specific code blocks or based on conditions:

```xml
<Style Selector="md|CodeBlock">
  <Setter Property="ColorTheme" Value="SolarizedDark"/>
</Style>
```

or use registered custom theme names:

```xml
<Style Selector="md|CodeBlock">
  <Setter Property="CustomColorTheme" Value="MyApp.Dark"/>
</Style>
```

Supported themes are defined in `TextMateSharp.Grammars.ThemeName`.
Custom themes must be registered with `SyntaxHighlighting.RegisterCustomTheme` before they are used.
Custom names cannot collide with built-in `ThemeName` names.

### Emphasis Styles

By default, the renderer implements the standard Markdown emphasis styles (e.g., `*italic*`, `**bold**`, `~~strikethrough~~`) using simple font weight and style changes. If you want to customize these styles or extended styles like `==highlight==`, you can define your own styles for the corresponding elements.

Here is a sample style definition that customizes the emphasis styles and adds support for subscript, superscript, underline and highlight. Note that the `BaselineAlignment` seems to be ignored in some cases due to Avalonia's text layout behavior.

```xml
<Style Selector="md|MarkdownRenderer">
  <Style Selector="^ Span.Emphasis">
    <!-- You can even set the bold style separately for **star** and __underscore__ -->
    <!-- For a full list of available style classes, please refer to the source code of the renderer -->
    <!-- https://github.com/DearVa/LiveMarkdown.Avalonia/blob/main/src/LiveMarkdown.Avalonia/Nodes/Inline/EmphasisInlineNode.cs -->
    <Style Selector="^.Bold.Star">
      <Setter Property="FontWeight" Value="Bold"/>
    </Style>
    <Style Selector="^.Bold.Underscore">
      <Setter Property="FontWeight" Value="Normal"/>
    </Style>

    <!-- You can define custom styles for the extended emphasis elements like subscript, superscript, underline and highlight -->
    <Style Selector="^.Subscript">
      <Setter Property="BaselineAlignment" Value="Subscript"/>
      <Setter Property="FontSize" Value="8"/>
    </Style>
    <Style Selector="^.Superscript">
      <Setter Property="BaselineAlignment" Value="Superscript"/>
      <Setter Property="FontSize" Value="8"/>
    </Style>
    <Style Selector="^.Underline">
      <Setter Property="TextDecorations" Value="Underline"/>
    </Style>
    <Style Selector="^.Highlight">
      <Setter Property="Background" Value="DarkOrange"/>
    </Style>
  </Style>

  <!-- You can set the style for error LaTex rendering result like this -->
  <Style Selector="^ md|MarkdownTextBlock.Math.Error">
    <Setter Property="Foreground" Value="Red"/>
  </Style>

  <Style Selector="^ md|MarkdownTextBlock.MathBlock.Error">
    <Setter Property="Foreground" Value="Red"/>
  </Style>
</Style>
```

## 🤔 FAQ

- Q: Wait, I just want to render a single Markdown string. Why do I need `ObservableStringBuilder`?
- A: You do not need to manage an `ObservableStringBuilder` yourself just to bind one string. Use the built-in value converter:

  ```xml
  <md:MarkdownRenderer MarkdownBuilder="{Binding MarkdownString, Converter={x:Static md:ValueConverters.ToObservableStringBuilder}}"/>
  ```
  
  or set the `MarkdownBuilder` property in code-behind:
  
  ```csharp
  MarkdownRenderer.MarkdownBuilder = new ObservableStringBuilder(MarkdownString);
  ```

  `ObservableStringBuilder` becomes valuable when content is arriving or may continue to change. It preserves
  incremental change information and is the most efficient path for streaming output.

  For completed, immutable content that may be realized repeatedly—such as conversation history in a virtualized
  list—parse it once and keep the resulting `MarkdownDocumentUpdate` in the model. This trades memory for faster
  realization because the renderer can reuse the parsed `MarkdownDocument` whenever the item comes back on screen.

  ```csharp
  public sealed class ChatMessage
  {
      public required string Content { get; init; }

      public MarkdownDocumentUpdate? CachedDocumentUpdate { get; private set; }

      public async Task PrepareDocumentAsync()
      {
          if (CachedDocumentUpdate is not null) return;

          var content = Content;
          CachedDocumentUpdate = await Task.Run(() =>
          {
              var document = Markdown.Parse(content, MarkdownUpdateProducer.DefaultPipeline);
              return new MarkdownDocumentUpdate.Full(document);
          });
      }
  }

  await message.PrepareDocumentAsync();

  // DocumentUpdate must be assigned on the Avalonia UI thread.
  MarkdownRenderer.DocumentUpdate = message.CachedDocumentUpdate;
  ```

  `DocumentUpdate` can also be bound directly from a view model:

  ```xml
  <md:MarkdownRenderer DocumentUpdate="{Binding CachedDocumentUpdate}" />
  ```

  Assigning it synchronously updates the visual children even before the renderer is attached, so its first measure sees
  the complete document. Treat every published `MarkdownDocument` as immutable. Release the cached update when
  reclaiming memory is more valuable than avoiding a later reparse.

- Q: How can I use a custom Markdown pipeline or own the update lifetime?
- A: Assign an application-owned `MarkdownUpdateProducer`. `MarkdownBuilder` is a convenience proxy to the renderer's
  lazily created producer, but it does not prevent replacing that producer:

  ```csharp
  renderer.UpdateProducer = new MarkdownUpdateProducer
  {
      Pipeline = customPipeline,
      MarkdownBuilder = markdownBuilder,
  };
  ```

  The producer observes and parses its source while it has subscribers and synchronously replays its latest valid update
  to a new subscriber. The renderer owns only its subscription. Custom producers can implement
  `IMarkdownUpdateProducer` and publish `MarkdownDocumentUpdate` values from another source.

- Q: Why some emojis not rendered correctly (rendered in single color)?
- A: This is a known issue caused by Skia (the render backend of Avalonia). You can upgrade SkiaSharp version (e.g. >=
  3.117.0) to fix this. [Related issue](https://github.com/AvaloniaUI/Avalonia/issues/18677)

- Q: How does cross-block text selection work?
- A: `MarkdownRenderer` uses `MarkdownTextBlock` to provide selection across Markdown blocks, including paragraphs,
  headings, tables, inline code, and code blocks. By default, the bundled style marks each `MarkdownRenderer` as a
  selection scope, so users can drag-select text across all selectable text blocks inside the same renderer.

  If you need multiple renderers or custom containers to share one selection, set
  `MarkdownTextBlock.IsSelectionScope="True"` on their nearest shared visual parent:
  
  ```xml
  <StackPanel md:MarkdownTextBlock.IsSelectionScope="True">
    <md:MarkdownRenderer/>
    <md:MarkdownRenderer/>
  </StackPanel>
  ```
  
  When scopes are nested, the topmost scope is used. This makes it possible to set a broad application-level selection
  scope, while still keeping the default renderer-level behavior for simple cases. The old
  `MarkdownRenderer.SelectionScopeName` API is kept for compatibility, but new code should use
  `MarkdownTextBlock.IsSelectionScope`.

  The platform's Select All shortcut and `SelectAll()` select visible text in the current scope. After a renderer
  changes the selection, all renderers in that scope update `CanCopy`, so a menu attached to any of them can bind to
  that property. `Copy()` copies the current scope's selected text.
  
  During drag selection, moving the pointer outside a `ScrollViewer` automatically scrolls the nearest scrollable parent.
  For nested scroll viewers, the renderer follows Avalonia scroll chaining: it tries the inner `ScrollViewer` first and
  continues to outer scroll viewers only when `ScrollViewer.IsScrollChainingEnabled` allows it.

- Q: Why is LaTeX like `\(xxx\)` not rendered?
- A: The default Markdig math parser supports `$...$` and `$$...$$`. To support `\(...\)` and `\[...\]`, enable the
  extended math parser before creating any `MarkdownRenderer` instances:

  ```csharp
  MarkdownRenderer.ConfigurePipeline += x => x.UseExtendedMathematics();
  MarkdownNode.Edit(builder => builder
      .Register<MathInlineNode>()
      .Register<MathBlockNode>()
  );
  ```

## 🤝 Contributing

We welcome issues, feature ideas, and PRs! See [CONTRIBUTING.md](CONTRIBUTING.md) for guidelines.

## 📄 License

Distributed under the Apache 2.0 License. See [LICENSE](LICENSE) for more information.

[![FOSSA Status](https://app.fossa.com/api/projects/git%2Bgithub.com%2FDearVa%2FLiveMarkdown.Avalonia.svg?type=large)](https://app.fossa.com/projects/git%2Bgithub.com%2FDearVa%2FLiveMarkdown.Avalonia?ref=badge_large)

### Third-Party Licenses

- **markdig** - [BSD-2-Clause License](https://github.com/xoofx/markdig/blob/master/license.txt)
  - Markdown parser for Everywhere.Markdown rendering
  - Source repo: https://github.com/xoofx/markdig
- **Svg.Skia** - [MIT License](https://github.com/wieslawsoltes/Svg.Skia/blob/master/LICENSE.TXT)
  - Svg rendering for images
  - Source repo: https://github.com/wieslawsoltes/Svg.Skia
- **TextMateSharp** - [MIT License](https://github.com/danipen/TextMateSharp/blob/master/LICENSE.md)
  - Syntax highlighting for code blocks
  - Source repo: https://github.com/danipen/TextMateSharp
- **RaTeX / RaTeX.Avalonia** - [MIT License](https://github.com/Sylinko/RaTeX.Net/blob/main/LICENSE)
  - LaTeX rendering support
  - Source repo: https://github.com/Sylinko/RaTeX.Net
- **Mermaider** - [MIT License](https://github.com/nullean/mermaider/blob/main/LICENSE.txt)
  - LA pure dotnet mermaid parser, layout engine AND renderer, no js runtime, AOT ready.
  - Source repo: https://github.com/nullean/mermaider
