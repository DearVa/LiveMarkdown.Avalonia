using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Mermaider.Models;
using MermaidRenderOptions = Mermaider.Models.RenderOptions;
using Point = Avalonia.Point;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Avalonia control that parses Mermaid source and renders supported diagrams using native drawing APIs.
/// </summary>
/// <remarks>
/// The presenter owns the styled properties that determine visual appearance. Diagram-specific
/// renderers should read colors, pens, and font sizes from this control instead of hard-coding
/// renderer-local constants.
/// </remarks>
public class MermaidPresenter : Control
{
    /// <summary>
    /// Defines the <see cref="Document"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidDocument?> DocumentProperty =
        AvaloniaProperty.Register<MermaidPresenter, MermaidDocument?>(nameof(Document));

    /// <summary>
    /// Gets or sets an externally parsed and positioned <see cref="MermaidDocument"/>.
    /// When set, this document takes precedence over <see cref="Text"/> and skips synchronous parsing on the UI thread.
    /// </summary>
    public MermaidDocument? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="Text"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<MermaidPresenter, string?>(nameof(Text));

    /// <summary>
    /// Mermaid diagram definition text.
    /// </summary>
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="RenderErrorText"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> RenderErrorTextProperty =
        AvaloniaProperty.Register<MermaidPresenter, bool>(nameof(RenderErrorText), true);

    /// <summary>
    /// Gets or sets whether parse or layout error messages are drawn directly onto the diagram surface.
    /// </summary>
    public bool RenderErrorText
    {
        get => GetValue(RenderErrorTextProperty);
        set => SetValue(RenderErrorTextProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="Error"/> property.
    /// </summary>
    public static readonly DirectProperty<MermaidPresenter, string?> ErrorProperty =
        AvaloniaProperty.RegisterDirect<MermaidPresenter, string?>(nameof(Error), o => o.Error);

    /// <summary>
    /// Gets the current parse or layout error message, if any.
    /// </summary>
    public string? Error
    {
        get => _error;
        private set
        {
            var oldHasError = HasError;
            if (SetAndRaise(ErrorProperty, ref _error, value) && oldHasError != HasError)
            {
                RaisePropertyChanged(HasErrorProperty, oldHasError, HasError);
            }
        }
    }

    /// <summary>
    /// Defines the <see cref="HasError"/> property.
    /// </summary>
    public static readonly DirectProperty<MermaidPresenter, bool> HasErrorProperty =
        AvaloniaProperty.RegisterDirect<MermaidPresenter, bool>(nameof(HasError), o => o.HasError);

    /// <summary>
    /// Gets whether the current diagram text failed to parse or lay out.
    /// </summary>
    public bool HasError => _error is not null;

    /// <summary>
    /// Defines the <see cref="HasDiagram"/> property.
    /// </summary>
    public static readonly DirectProperty<MermaidPresenter, bool> HasDiagramProperty =
        AvaloniaProperty.RegisterDirect<MermaidPresenter, bool>(nameof(HasDiagram), o => o.HasDiagram);

    /// <summary>
    /// Gets whether a valid diagram is available for rendering.
    /// </summary>
    public bool HasDiagram
    {
        get => _hasDiagram;
        private set => SetAndRaise(HasDiagramProperty, ref _hasDiagram, value);
    }

    /// <summary>
    /// Defines the <see cref="DiagramTypeName"/> property.
    /// </summary>
    public static readonly DirectProperty<MermaidPresenter, string?> DiagramTypeNameProperty =
        AvaloniaProperty.RegisterDirect<MermaidPresenter, string?>(nameof(DiagramTypeName), o => o.DiagramTypeName);

    /// <summary>
    /// Gets the detected Mermaid diagram type name when a valid diagram is parsed.
    /// </summary>
    public string? DiagramTypeName
    {
        get => _diagramTypeName;
        private set => SetAndRaise(DiagramTypeNameProperty, ref _diagramTypeName, value);
    }

    /// <summary>
    /// Defines the <see cref="RenderOptions"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidRenderOptions?> RenderOptionsProperty =
        AvaloniaProperty.Register<MermaidPresenter, MermaidRenderOptions?>(nameof(RenderOptions));

    /// <summary>
    /// Mermaider options used by the native parse, layout, and strict-validation pipeline.
    /// </summary>
    /// <remarks>
    /// These options are forwarded to Mermaider where the native path delegates work to Mermaider,
    /// such as graph layout spacing, custom layout providers, strict mode, and rounded-edge routing.
    /// Visual choices such as colors and fonts are intentionally controlled by Avalonia styles instead.
    /// </remarks>
    public MermaidRenderOptions? RenderOptions
    {
        get => GetValue(RenderOptionsProperty);
        set => SetValue(RenderOptionsProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="FontFamily"/> property.
    /// </summary>
    public static readonly StyledProperty<FontFamily> FontFamilyProperty =
        TextBlock.FontFamilyProperty.AddOwner<MermaidPresenter>();

    /// <summary>
    /// Font family for diagram text. Default is system default font.
    /// </summary>
    public FontFamily FontFamily
    {
        get => GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="FontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> FontSizeProperty =
        TextBlock.FontSizeProperty.AddOwner<MermaidPresenter>();

    /// <summary>
    /// Font size for diagram text. Default is 12.0.
    /// </summary>
    public double FontSize
    {
        get => GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="NodeLabelFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> NodeLabelFontSizeProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(NodeLabelFontSize), 16);

    /// <summary>
    /// Font size used for primary node labels.
    /// </summary>
    public double NodeLabelFontSize
    {
        get => GetValue(NodeLabelFontSizeProperty);
        set => SetValue(NodeLabelFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="EdgeLabelFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> EdgeLabelFontSizeProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(EdgeLabelFontSize), 14);

    /// <summary>
    /// Font size used for labels attached to edges and connectors.
    /// </summary>
    public double EdgeLabelFontSize
    {
        get => GetValue(EdgeLabelFontSizeProperty);
        set => SetValue(EdgeLabelFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="GroupHeaderFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> GroupHeaderFontSizeProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(GroupHeaderFontSize), 14);

    /// <summary>
    /// Font size used for group or subgraph header labels.
    /// </summary>
    public double GroupHeaderFontSize
    {
        get => GetValue(GroupHeaderFontSizeProperty);
        set => SetValue(GroupHeaderFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="MemberFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> MemberFontSizeProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(MemberFontSize), 14);

    /// <summary>
    /// Font size used for member-like rows, such as future class diagram fields and methods.
    /// </summary>
    public double MemberFontSize
    {
        get => GetValue(MemberFontSizeProperty);
        set => SetValue(MemberFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="AnnotationFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> AnnotationFontSizeProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(AnnotationFontSize), 12);

    /// <summary>
    /// Font size used for secondary annotations, notes, and low-emphasis diagram text.
    /// </summary>
    public double AnnotationFontSize
    {
        get => GetValue(AnnotationFontSizeProperty);
        set => SetValue(AnnotationFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="KeyBadgeFontSize"/> property.
    /// </summary>
    public static readonly StyledProperty<double> KeyBadgeFontSizeProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(KeyBadgeFontSize), 12);

    /// <summary>
    /// Font size used for compact badges or key labels in chart-like diagrams.
    /// </summary>
    public double KeyBadgeFontSize
    {
        get => GetValue(KeyBadgeFontSizeProperty);
        set => SetValue(KeyBadgeFontSizeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="BackgroundBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> BackgroundBrushProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(BackgroundBrush), Brushes.Transparent);

    /// <summary>
    /// Background brush for the entire diagram. Default is Transparent.
    /// </summary>
    public IBrush? BackgroundBrush
    {
        get => GetValue(BackgroundBrushProperty);
        set => SetValue(BackgroundBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="GroupFill"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> GroupFillProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(GroupFill), new SolidColorBrush(new Color(0xFF, 0xF2, 0xF2, 0xF2)));

    /// <summary>
    /// Fill brush for groups/clusters. Default is a light gray color (#FFF2F2F2).
    /// </summary>
    public IBrush? GroupFill
    {
        get => GetValue(GroupFillProperty);
        set => SetValue(GroupFillProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="GroupHeaderFill"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> GroupHeaderFillProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(GroupHeaderFill), new SolidColorBrush(new Color(0xFF, 0xE2, 0xE2, 0xE2)));

    /// <summary>
    /// Fill brush for group headers. Default is a slightly darker gray color (#FFE2E2E2).
    /// </summary>
    public IBrush? GroupHeaderFill
    {
        get => GetValue(GroupHeaderFillProperty);
        set => SetValue(GroupHeaderFillProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="NodeFill"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> NodeFillProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(NodeFill), new SolidColorBrush(new Color(0xFF, 0xEC, 0xEC, 0xFF)));

    /// <summary>
    /// Fill brush for nodes. Default is a light blue color (#FFECECFF).
    /// </summary>
    public IBrush? NodeFill
    {
        get => GetValue(NodeFillProperty);
        set => SetValue(NodeFillProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="AccentFill"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> AccentFillProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(AccentFill), new SolidColorBrush(new Color(0xFF, 0xFF, 0xF5, 0xAD)));

    /// <summary>
    /// Fill brush for accents (e.g. highlighted nodes). Default is a light orange color (#FFFFF5AD).
    /// </summary>
    public IBrush? AccentFill
    {
        get => GetValue(AccentFillProperty);
        set => SetValue(AccentFillProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="Foreground"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextBlock.ForegroundProperty.AddOwner<MermaidPresenter>();

    /// <summary>
    /// Foreground brush for diagram text. Default is system default foreground color (usually black).
    /// </summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="SecondaryForeground"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> SecondaryForegroundProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(SecondaryForeground), new SolidColorBrush(new Color(0xFF, 0x33, 0x33, 0x33)));

    /// <summary>
    /// Foreground brush for secondary text (e.g. edge labels). Default is a dark gray color (#FF333333).
    /// </summary>
    public IBrush? SecondaryForeground
    {
        get => GetValue(SecondaryForegroundProperty);
        set => SetValue(SecondaryForegroundProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="AccentForeground"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> AccentForegroundProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(AccentForeground), Brushes.Black);

    /// <summary>
    /// Foreground brush for accents (e.g. highlighted nodes). Default is black.
    /// </summary>
    public IBrush? AccentForeground
    {
        get => GetValue(AccentForegroundProperty);
        set => SetValue(AccentForegroundProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ArrowFill"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> ArrowFillProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(ArrowFill), Brushes.White);

    /// <summary>
    /// Fill brush for arrows. Default is white.
    /// </summary>
    public IBrush? ArrowFill
    {
        get => GetValue(ArrowFillProperty);
        set => SetValue(ArrowFillProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="EdgeLabelBackground"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> EdgeLabelBackgroundProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(EdgeLabelBackground), Brushes.White);

    /// <summary>
    /// Background brush for edge labels. Default is white.
    /// </summary>
    public IBrush? EdgeLabelBackground
    {
        get => GetValue(EdgeLabelBackgroundProperty);
        set => SetValue(EdgeLabelBackgroundProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="GroupStroke"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> GroupStrokeProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(GroupStroke), new SolidColorBrush(new Color(0xFF, 0xCC, 0xCC, 0xCC)));

    /// <summary>
    /// Stroke brush for groups/clusters. Default is a medium gray color (#FFCCCCCC).
    /// </summary>
    public IBrush? GroupStroke
    {
        get => GetValue(GroupStrokeProperty);
        set => SetValue(GroupStrokeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="GroupStrokeThickness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> GroupStrokeThicknessProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(GroupStrokeThickness), 2);

    /// <summary>
    /// Stroke thickness for groups/clusters. Default is 2.
    /// </summary>
    public double GroupStrokeThickness
    {
        get => GetValue(GroupStrokeThicknessProperty);
        set => SetValue(GroupStrokeThicknessProperty, value);
    }

    /// <summary>
    /// Cached GroupPen based on the current GroupStroke and GroupStrokeThickness properties. This is used to optimize pen creation during rendering.
    /// </summary>
    internal IPen? GroupPen => GetCachedPen(ref _groupPen, GroupStroke, GroupStrokeThickness);

    /// <summary>
    /// Defines the <see cref="NodeStroke"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> NodeStrokeProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(NodeStroke), new SolidColorBrush(new Color(0xFF, 0x93, 0x70, 0xDB)));

    /// <summary>
    /// Stroke brush for nodes. Default is a purple color (#FF9370DB).
    /// </summary>
    public IBrush? NodeStroke
    {
        get => GetValue(NodeStrokeProperty);
        set => SetValue(NodeStrokeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="NodeStrokeThickness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> NodeStrokeThicknessProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(NodeStrokeThickness), 1);

    /// <summary>
    /// Stroke thickness for nodes. Default is 1.
    /// </summary>
    public double NodeStrokeThickness
    {
        get => GetValue(NodeStrokeThicknessProperty);
        set => SetValue(NodeStrokeThicknessProperty, value);
    }

    /// <summary>
    /// Cached NodePen based on the current NodeStroke and NodeStrokeThickness properties. This is used to optimize pen creation during rendering.
    /// </summary>
    internal IPen? NodePen => GetCachedPen(ref _nodePen, NodeStroke, NodeStrokeThickness);

    /// <summary>
    /// Defines the <see cref="AccentStroke"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> AccentStrokeProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(AccentStroke), new SolidColorBrush(new Color(0xFF, 0xCC, 0xCC, 0x00)));

    /// <summary>
    /// Stroke brush for accents (e.g. highlighted nodes). Default is a transparent yellow color (#FFCCCC00).
    /// </summary>
    public IBrush? AccentStroke
    {
        get => GetValue(AccentStrokeProperty);
        set => SetValue(AccentStrokeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="AccentStrokeThickness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> AccentStrokeThicknessProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(AccentStrokeThickness), 1);

    /// <summary>
    /// Stroke thickness for accents (e.g. highlighted nodes). Default is 1.
    /// </summary>
    public double AccentStrokeThickness
    {
        get => GetValue(AccentStrokeThicknessProperty);
        set => SetValue(AccentStrokeThicknessProperty, value);
    }

    /// <summary>
    /// Cached AccentPen based on the current AccentStroke and AccentStrokeThickness properties. This is used to optimize pen creation during rendering.
    /// </summary>
    internal IPen? AccentPen => GetCachedPen(ref _accentPen, AccentStroke, AccentStrokeThickness);

    /// <summary>
    /// Defines the <see cref="LineStroke"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> LineStrokeProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(LineStroke), Brushes.White);

    /// <summary>
    /// Stroke brush for lines (e.g. edges). Default is white.
    /// </summary>
    public IBrush? LineStroke
    {
        get => GetValue(LineStrokeProperty);
        set => SetValue(LineStrokeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="LineStrokeThickness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> LineStrokeThicknessProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(LineStrokeThickness), 1.5);

    /// <summary>
    /// Stroke thickness for lines (e.g. edges). Default is 1.5.
    /// </summary>
    public double LineStrokeThickness
    {
        get => GetValue(LineStrokeThicknessProperty);
        set => SetValue(LineStrokeThicknessProperty, value);
    }

    /// <summary>
    /// Cached LinePen based on the current LineStroke and LineStrokeThickness properties. This is used to optimize pen creation during rendering.
    /// </summary>
    internal IPen? LinePen => GetCachedPen(ref _linePen, LineStroke, LineStrokeThickness);

    /// <summary>
    /// Defines the <see cref="ThickLineStroke"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> ThickLineStrokeProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(ThickLineStroke), Brushes.White);

    /// <summary>
    /// Stroke brush for thick lines (e.g. bold edges). Default is white.
    /// </summary>
    public IBrush? ThickLineStroke
    {
        get => GetValue(ThickLineStrokeProperty);
        set => SetValue(ThickLineStrokeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="ThickLineStrokeThickness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ThickLineStrokeThicknessProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(ThickLineStrokeThickness), 2.5);

    /// <summary>
    /// Stroke thickness for thick lines (e.g. bold edges). Default is 2.5.
    /// </summary>
    public double ThickLineStrokeThickness
    {
        get => GetValue(ThickLineStrokeThicknessProperty);
        set => SetValue(ThickLineStrokeThicknessProperty, value);
    }

    /// <summary>
    /// Cached ThickLinePen based on the current ThickLineStroke and ThickLineStrokeThickness properties. This is used to optimize pen creation during rendering.
    /// </summary>
    internal IPen? ThickLinePen => GetCachedPen(ref _thickLinePen, ThickLineStroke, ThickLineStrokeThickness);

    /// <summary>
    /// Defines the <see cref="DottedLineStroke"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> DottedLineStrokeProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(DottedLineStroke), Brushes.White);

    /// <summary>
    /// Stroke brush for dotted lines (e.g. dotted edges). Default is white.
    /// </summary>
    public IBrush? DottedLineStroke
    {
        get => GetValue(DottedLineStrokeProperty);
        set => SetValue(DottedLineStrokeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DottedLineStrokeThickness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> DottedLineStrokeThicknessProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(DottedLineStrokeThickness), 1.5);

    /// <summary>
    /// Stroke thickness for dotted lines (e.g. dotted edges). Default is 1.5.
    /// </summary>
    public double DottedLineStrokeThickness
    {
        get => GetValue(DottedLineStrokeThicknessProperty);
        set => SetValue(DottedLineStrokeThicknessProperty, value);
    }

    /// <summary>
    /// Cached DottedLinePen based on the current DottedLineStroke and DottedLineStrokeThickness properties. This is used to optimize pen creation during rendering.
    /// </summary>
    internal IPen? DottedLinePen => GetCachedPen(ref _dottedLinePen, DottedLineStroke, DottedLineStrokeThickness, DottedDashStyle);

    /// <summary>
    /// Defines the <see cref="EdgeLabelStroke"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> EdgeLabelStrokeProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(EdgeLabelStroke), new SolidColorBrush(new Color(0xFF, 0xDD, 0xDD, 0xDD)));

    /// <summary>
    /// Stroke brush for edge label borders. Default is a light gray color (#FFDDDDDD).
    /// </summary>
    public IBrush? EdgeLabelStroke
    {
        get => GetValue(EdgeLabelStrokeProperty);
        set => SetValue(EdgeLabelStrokeProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="EdgeLabelStrokeThickness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> EdgeLabelStrokeThicknessProperty =
        AvaloniaProperty.Register<MermaidPresenter, double>(nameof(EdgeLabelStrokeThickness), 1);

    /// <summary>
    /// Stroke thickness for edge label borders. Default is 1.
    /// </summary>
    public double EdgeLabelStrokeThickness
    {
        get => GetValue(EdgeLabelStrokeThicknessProperty);
        set => SetValue(EdgeLabelStrokeThicknessProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DataPalette"/> property.
    /// </summary>
    public static readonly StyledProperty<MermaidColorPalette?> DataPaletteProperty =
        AvaloniaProperty.Register<MermaidPresenter, MermaidColorPalette?>(nameof(DataPalette), MermaidColorPalette.Default);

    /// <summary>
    /// Categorical color palette inherited by chart, Gantt, Kanban, Mindmap, Sankey, XY, Block, Packet, and TreeView renderers when no per-renderer palette is set.
    /// </summary>
    public MermaidColorPalette? DataPalette
    {
        get => GetValue(DataPaletteProperty);
        set => SetValue(DataPaletteProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="InfoBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> InfoBrushProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(InfoBrush), MermaidPaintCache.GetBrush(MermaidPaintCache.InfoColor));

    /// <summary>
    /// Semantic accent brush used for informational or active states (such as active Gantt tasks or requirement accents).
    /// </summary>
    public IBrush? InfoBrush
    {
        get => GetValue(InfoBrushProperty);
        set => SetValue(InfoBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="SuccessBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> SuccessBrushProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(SuccessBrush), MermaidPaintCache.GetBrush(MermaidPaintCache.SuccessColor));

    /// <summary>
    /// Semantic brush used for positive or planned states (such as planned Gantt tasks, low risk, or positive Journey scores).
    /// </summary>
    public IBrush? SuccessBrush
    {
        get => GetValue(SuccessBrushProperty);
        set => SetValue(SuccessBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="WarningBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> WarningBrushProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(WarningBrush), MermaidPaintCache.GetBrush(MermaidPaintCache.WarningColor));

    /// <summary>
    /// Semantic brush used for warning or milestone states (such as Gantt milestones, medium risk, or neutral Journey scores).
    /// </summary>
    public IBrush? WarningBrush
    {
        get => GetValue(WarningBrushProperty);
        set => SetValue(WarningBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="DangerBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> DangerBrushProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(DangerBrush), MermaidPaintCache.GetBrush(MermaidPaintCache.FailureColor));

    /// <summary>
    /// Semantic brush used for critical or high-severity states (such as critical Gantt tasks, high risk, or negative Journey scores).
    /// </summary>
    public IBrush? DangerBrush
    {
        get => GetValue(DangerBrushProperty);
        set => SetValue(DangerBrushProperty, value);
    }

    /// <summary>
    /// Defines the <see cref="NeutralBrush"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> NeutralBrushProperty =
        AvaloniaProperty.Register<MermaidPresenter, IBrush?>(nameof(NeutralBrush), MermaidPaintCache.GetBrush(MermaidPaintCache.NeutralColor));

    /// <summary>
    /// Semantic brush used for completed or secondary states (such as completed Gantt tasks or external C4 entities).
    /// </summary>
    public IBrush? NeutralBrush
    {
        get => GetValue(NeutralBrushProperty);
        set => SetValue(NeutralBrushProperty, value);
    }

    /// <summary>
    /// Cached EdgeLabelPen based on the current EdgeLabelStroke and EdgeLabelStrokeThickness properties. This is used to optimize pen creation during rendering.
    /// </summary>
    internal IPen? EdgeLabelPen => GetCachedPen(ref _edgeLabelPen, EdgeLabelStroke, EdgeLabelStrokeThickness);

    internal IPen? StateEndPen => GetCachedPen(ref _stateEndPen, Foreground, Math.Max(NodeStrokeThickness * 2, 1));

    private readonly record struct CustomPenKey(string? Color, string? Width, IPen? Fallback);

    private readonly Dictionary<string, IBrush> _brushCache = new();
    private readonly Dictionary<CustomPenKey, IPen> _penCache = new();
    private static readonly DashStyle DottedDashStyle = new([4, 4], 0);

    private IPen? _groupPen;
    private IPen? _nodePen;
    private IPen? _accentPen;
    private IPen? _linePen;
    private IPen? _thickLinePen;
    private IPen? _dottedLinePen;
    private IPen? _edgeLabelPen;
    private IPen? _stateEndPen;

    private MermaidRenderer? _activeRenderer;
    private MermaidDocument? _parsedDocument;
    private MermaidDiagramState _state = MermaidDiagramState.Empty;
    private bool _isDocumentDirty = true;
    private bool _isMeasureDirty = true;
    private string? _error;
    private bool _hasDiagram;
    private string? _diagramTypeName;

    private static readonly AvaloniaProperty[] MeasureAffectingProperties =
    [
        DocumentProperty,
        TextProperty,
        RenderOptionsProperty,
        FontFamilyProperty,
        FontSizeProperty,
        NodeLabelFontSizeProperty,
        EdgeLabelFontSizeProperty,
        GroupHeaderFontSizeProperty,
        MemberFontSizeProperty,
        AnnotationFontSizeProperty,
        KeyBadgeFontSizeProperty
    ];

    private static readonly HashSet<AvaloniaProperty> MeasureAffectingPropertySet =
        [.. MeasureAffectingProperties];

    static MermaidPresenter()
    {
        FontSizeProperty.OverrideDefaultValue<MermaidPresenter>(14.0);

        AffectsMeasure<MermaidPresenter>(MeasureAffectingProperties);

        AffectsRender<MermaidPresenter>(
            DocumentProperty,
            RenderOptionsProperty,
            BackgroundBrushProperty,
            GroupFillProperty,
            GroupHeaderFillProperty,
            NodeFillProperty,
            AccentFillProperty,
            ForegroundProperty,
            SecondaryForegroundProperty,
            AccentForegroundProperty,
            ArrowFillProperty,
            EdgeLabelBackgroundProperty,
            GroupStrokeProperty,
            GroupStrokeThicknessProperty,
            NodeStrokeProperty,
            NodeStrokeThicknessProperty,
            AccentStrokeProperty,
            AccentStrokeThicknessProperty,
            LineStrokeProperty,
            LineStrokeThicknessProperty,
            ThickLineStrokeProperty,
            ThickLineStrokeThicknessProperty,
            DottedLineStrokeProperty,
            DottedLineStrokeThicknessProperty,
            EdgeLabelStrokeProperty,
            EdgeLabelStrokeThicknessProperty,
            DataPaletteProperty,
            InfoBrushProperty,
            SuccessBrushProperty,
            WarningBrushProperty,
            DangerBrushProperty,
            NeutralBrushProperty,
            RenderErrorTextProperty,
            FontFamilyProperty,
            FontSizeProperty,
            NodeLabelFontSizeProperty,
            EdgeLabelFontSizeProperty,
            GroupHeaderFontSizeProperty,
            MemberFontSizeProperty,
            AnnotationFontSizeProperty,
            KeyBadgeFontSizeProperty);
    }

    /// <summary>
    /// Returns a cached brush for a Mermaider style color, or a presenter-provided fallback.
    /// </summary>
    /// <remarks>
    /// This method is primarily for renderer code that needs to honor per-node or per-edge style
    /// overrides from the parsed model. Invalid colors and Mermaid's <c>none</c> value intentionally
    /// fall back to the current Avalonia style instead of throwing during rendering.
    /// </remarks>
    public IBrush? GetCachedBrush(string? colorHex, IBrush? fallback)
    {
        var normalized = MermaidStyleValue.NormalizeColor(colorHex);
        if (normalized is null || normalized.Equals("none", StringComparison.OrdinalIgnoreCase)) return fallback;
        if (_brushCache.TryGetValue(normalized, out var brush)) return brush;

        try
        {
            var parsed = new SolidColorBrush(Color.Parse(normalized));
            _brushCache[normalized] = parsed;
            return parsed;
        }
        catch
        {
            return fallback;
        }
    }

    /// <summary>
    /// Returns a cached pen for Mermaider style stroke values, preserving fallback dash and cap settings.
    /// </summary>
    /// <remarks>
    /// Width strings are parsed using invariant culture because Mermaid style data is culture-neutral.
    /// If either color or width is unusable, the fallback pen is returned so malformed diagram style
    /// snippets do not break the entire diagram.
    /// </remarks>
    public IPen? GetCachedPen(string? colorHex, string? widthString, IPen? fallback)
    {
        var normalizedColor = MermaidStyleValue.NormalizeColor(colorHex);
        var normalizedWidth = MermaidStyleValue.NormalizeLength(widthString);
        if (normalizedColor is null && normalizedWidth is null) return fallback;
        var key = new CustomPenKey(normalizedColor, normalizedWidth, fallback);
        if (_penCache.TryGetValue(key, out var existingPen)) return existingPen;

        var brush = GetCachedBrush(normalizedColor, fallback?.Brush);
        var width = fallback?.Thickness ?? 0d;
        if (double.TryParse(normalizedWidth, NumberStyles.Float, CultureInfo.InvariantCulture, out var w)) width = w;
        if (brush is null || width <= 0) return fallback;

        var pen = new Pen(
            brush,
            width,
            fallback?.DashStyle,
            fallback?.LineCap ?? PenLineCap.Flat,
            fallback?.LineJoin ?? PenLineJoin.Miter,
            fallback?.MiterLimit ?? 10);
        _penCache[key] = pen;
        return pen;
    }

    private static IPen? GetCachedPen(ref IPen? cachedPen, IBrush? brush, double thickness, IDashStyle? dashStyle = null)
    {
        if (cachedPen is not null) return cachedPen;
        if (brush is null || thickness <= 0) return null;
        cachedPen = new Pen(brush, thickness, dashStyle);
        return cachedPen;
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (MeasureAffectingPropertySet.Contains(change.Property))
        {
            _isMeasureDirty = true;
        }

        switch (change.Property.Name)
        {
            case nameof(Document):
                _parsedDocument = Document;
                _isDocumentDirty = Document is null;
                _state = MermaidDiagramState.Empty;
                break;
            case nameof(Text):
            case nameof(RenderOptions):
                if (Document is null)
                {
                    _parsedDocument = null;
                    _isDocumentDirty = true;
                    _state = MermaidDiagramState.Empty;
                }
                break;
            case nameof(Foreground):
                _stateEndPen = null;
                _penCache.Clear();
                break;
            case nameof(GroupStroke):
            case nameof(GroupStrokeThickness):
                _groupPen = null;
                _penCache.Clear();
                break;
            case nameof(NodeStroke):
            case nameof(NodeStrokeThickness):
                _nodePen = null;
                _stateEndPen = null;
                _penCache.Clear();
                break;
            case nameof(AccentStroke):
            case nameof(AccentStrokeThickness):
                _accentPen = null;
                _penCache.Clear();
                break;
            case nameof(LineStroke):
            case nameof(LineStrokeThickness):
                _linePen = null;
                _penCache.Clear();
                break;
            case nameof(ThickLineStroke):
            case nameof(ThickLineStrokeThickness):
                _thickLinePen = null;
                _penCache.Clear();
                break;
            case nameof(DottedLineStroke):
            case nameof(DottedLineStrokeThickness):
                _dottedLinePen = null;
                _penCache.Clear();
                break;
            case nameof(EdgeLabelStroke):
            case nameof(EdgeLabelStrokeThickness):
                _edgeLabelPen = null;
                _penCache.Clear();
                break;
        }
    }

    /// <summary>
    /// Ensures the current <see cref="Document"/> or <see cref="Text"/> has been parsed and measured
    /// into <see cref="Error"/>, <see cref="HasDiagram"/>, and <see cref="DiagramTypeName"/> state.
    /// </summary>
    public void EnsureState()
    {
        if (Document is { } externalDocument)
        {
            if (!ReferenceEquals(_parsedDocument, externalDocument))
            {
                _parsedDocument = externalDocument;
                _isMeasureDirty = true;
            }

            _isDocumentDirty = false;
        }
        else if (_isDocumentDirty)
        {
            _parsedDocument = MermaidDocument.Parse(Text, RenderOptions);
            _isDocumentDirty = false;
            _isMeasureDirty = true;
        }

        if (!_isMeasureDirty)
        {
            return;
        }

        _state = BuildVisualState(_parsedDocument ?? MermaidDocument.Empty);
        _isMeasureDirty = false;
        Error = _state.Error?.Message;
        HasDiagram = _state.Diagram is not null && _state.Error is null;
        DiagramTypeName = _state.DiagramType?.ToString();
    }

    internal void InvalidateDiagramMeasure()
    {
        _isMeasureDirty = true;
        InvalidateMeasure();
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        EnsureState();
        return _state.DesiredSize;
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext dc)
    {
        if (_isDocumentDirty ||
            _isMeasureDirty ||
            (_state == MermaidDiagramState.Empty && (Document is { Diagram: not null } || (Document is null && Text is { Length: > 0 }))))
        {
            EnsureState();
        }

        var state = _state;
        DrawBackground(dc);

        if (state.Error is { } error)
        {
            if (RenderErrorText)
            {
                DrawError(dc, error);
            }
            return;
        }

        switch (state.Diagram)
        {
            case PositionedSequenceDiagram positionedSequenceDiagram:
            {
                UseRendererPart<SequenceRenderer>().RenderDiagram(dc, this, positionedSequenceDiagram);
                break;
            }
            case PositionedClassDiagram positionedClassDiagram:
            {
                UseRendererPart<ClassRenderer>().RenderDiagram(dc, this, positionedClassDiagram);
                break;
            }
            case PositionedErDiagram positionedErDiagram:
            {
                UseRendererPart<ErRenderer>().RenderDiagram(dc, this, positionedErDiagram);
                break;
            }
            case PieChart pieChart:
            {
                UseRendererPart<PieRenderer>().RenderDiagram(dc, this, pieChart);
                break;
            }
            case QuadrantChart quadrantChart:
            {
                UseRendererPart<QuadrantRenderer>().RenderDiagram(dc, this, quadrantChart);
                break;
            }
            case TimelineDiagram timelineDiagram:
            {
                UseRendererPart<TimelineRenderer>().RenderDiagram(dc, this, timelineDiagram);
                break;
            }
            case GitGraph gitGraph:
            {
                UseRendererPart<GitGraphRenderer>().RenderDiagram(dc, this, gitGraph);
                break;
            }
            case RadarChart radarChart:
            {
                UseRendererPart<RadarRenderer>().RenderDiagram(dc, this, radarChart);
                break;
            }
            case TreemapDiagram treemapDiagram:
            {
                UseRendererPart<TreemapRenderer>().RenderDiagram(dc, this, treemapDiagram);
                break;
            }
            case VennDiagram vennDiagram:
            {
                UseRendererPart<VennRenderer>().RenderDiagram(dc, this, vennDiagram);
                break;
            }
            case GanttDiagram ganttDiagram:
            {
                UseRendererPart<GanttRenderer>().RenderDiagram(dc, this, ganttDiagram);
                break;
            }
            case MindmapDiagram mindmapDiagram:
            {
                UseRendererPart<MindmapRenderer>().RenderDiagram(dc, this, mindmapDiagram);
                break;
            }
            case XyChart xyChart:
            {
                UseRendererPart<XyChartRenderer>().RenderDiagram(dc, this, xyChart);
                break;
            }
            case KanbanDiagram kanbanDiagram:
            {
                UseRendererPart<KanbanRenderer>().RenderDiagram(dc, this, kanbanDiagram);
                break;
            }
            case JourneyDiagram journeyDiagram:
            {
                UseRendererPart<JourneyRenderer>().RenderDiagram(dc, this, journeyDiagram);
                break;
            }
            case RequirementDiagram requirementDiagram:
            {
                UseRendererPart<RequirementRenderer>().RenderDiagram(dc, this, requirementDiagram);
                break;
            }
            case C4Diagram c4Diagram:
            {
                UseRendererPart<C4Renderer>().RenderDiagram(dc, this, c4Diagram);
                break;
            }
            case PositionedArchitectureDiagram architectureDiagram:
            {
                UseRendererPart<ArchitectureRenderer>().RenderDiagram(dc, this, architectureDiagram);
                break;
            }
            case BlockDiagram blockDiagram:
            {
                UseRendererPart<BlockRenderer>().RenderDiagram(dc, this, blockDiagram);
                break;
            }
            case SankeyDiagram sankeyDiagram:
            {
                UseRendererPart<SankeyRenderer>().RenderDiagram(dc, this, sankeyDiagram);
                break;
            }
            case PacketDiagram packetDiagram:
            {
                UseRendererPart<PacketRenderer>().RenderDiagram(dc, this, packetDiagram);
                break;
            }
            case TreeViewDiagram treeViewDiagram:
            {
                UseRendererPart<TreeViewRenderer>().RenderDiagram(dc, this, treeViewDiagram);
                break;
            }
            case PreparedPositionedGraph preparedGraph:
            {
                UseRendererPart<DefaultRenderer>().RenderGraph(dc, this, preparedGraph, RenderOptions);
                break;
            }
            case PositionedGraph positionedGraph:
            {
                UseRendererPart<DefaultRenderer>().RenderGraph(dc, this, PreparedPositionedGraph.Prepare(positionedGraph), RenderOptions);
                break;
            }
        }
    }

    private TRenderer CreateRendererPart<TRenderer>() where TRenderer : MermaidRenderer, new()
    {
        var renderer = new TRenderer();
        renderer.AttachOwner(this);
        return renderer;
    }

    private TRenderer UseRendererPart<TRenderer>() where TRenderer : MermaidRenderer, new()
    {
        if (_activeRenderer is TRenderer activeRenderer)
        {
            return activeRenderer;
        }

        ClearActiveRendererPart();
        var renderer = CreateRendererPart<TRenderer>();
        _activeRenderer = renderer;
        LogicalChildren.Add(renderer);
        return renderer;
    }

    private void ClearActiveRendererPart()
    {
        if (_activeRenderer is null)
        {
            return;
        }

        LogicalChildren.Remove(_activeRenderer);
        _activeRenderer = null;
    }

    private void UseRendererPart(DiagramType diagramType)
    {
        switch (diagramType)
        {
            case DiagramType.Flowchart:
            case DiagramType.State:
                UseRendererPart<DefaultRenderer>();
                break;
            case DiagramType.Sequence:
                UseRendererPart<SequenceRenderer>();
                break;
            case DiagramType.Class:
                UseRendererPart<ClassRenderer>();
                break;
            case DiagramType.Er:
                UseRendererPart<ErRenderer>();
                break;
            case DiagramType.Pie:
                UseRendererPart<PieRenderer>();
                break;
            case DiagramType.Quadrant:
                UseRendererPart<QuadrantRenderer>();
                break;
            case DiagramType.Timeline:
                UseRendererPart<TimelineRenderer>();
                break;
            case DiagramType.GitGraph:
                UseRendererPart<GitGraphRenderer>();
                break;
            case DiagramType.Radar:
                UseRendererPart<RadarRenderer>();
                break;
            case DiagramType.Treemap:
                UseRendererPart<TreemapRenderer>();
                break;
            case DiagramType.Venn:
                UseRendererPart<VennRenderer>();
                break;
            case DiagramType.Gantt:
                UseRendererPart<GanttRenderer>();
                break;
            case DiagramType.Mindmap:
                UseRendererPart<MindmapRenderer>();
                break;
            case DiagramType.XyChart:
                UseRendererPart<XyChartRenderer>();
                break;
            case DiagramType.Kanban:
                UseRendererPart<KanbanRenderer>();
                break;
            case DiagramType.Journey:
                UseRendererPart<JourneyRenderer>();
                break;
            case DiagramType.Requirement:
                UseRendererPart<RequirementRenderer>();
                break;
            case DiagramType.C4:
                UseRendererPart<C4Renderer>();
                break;
            case DiagramType.Architecture:
                UseRendererPart<ArchitectureRenderer>();
                break;
            case DiagramType.Block:
                UseRendererPart<BlockRenderer>();
                break;
            case DiagramType.Sankey:
                UseRendererPart<SankeyRenderer>();
                break;
            case DiagramType.Packet:
                UseRendererPart<PacketRenderer>();
                break;
            case DiagramType.TreeView:
                UseRendererPart<TreeViewRenderer>();
                break;
            default:
                ClearActiveRendererPart();
                break;
        }
    }

    private MermaidDiagramState BuildVisualState(MermaidDocument document)
    {
        if (ReferenceEquals(document, MermaidDocument.Empty) || (document.Diagram is null && document.Error is null))
        {
            ClearActiveRendererPart();
            return MermaidDiagramState.Empty;
        }

        if (document.Error is { } error)
        {
            ClearActiveRendererPart();
            return MermaidDiagramState.Failed(error, MeasureError(error), document.Input);
        }

        try
        {
            var diagramType = document.DiagramType!.Value;
            UseRendererPart(diagramType);

            object diagram = document.Diagram!;
            var size = document.BaseSize;

            switch (diagramType)
            {
                case DiagramType.Sequence:
                    size = UseRendererPart<SequenceRenderer>().MeasureDiagram(this, (PositionedSequenceDiagram)diagram);
                    break;
                case DiagramType.Er:
                    var preparedEr = UseRendererPart<ErRenderer>().PrepareDiagram(this, (PositionedErDiagram)diagram);
                    diagram = preparedEr;
                    size = new Size(preparedEr.Width, preparedEr.Height);
                    break;
                case DiagramType.Pie:
                    size = UseRendererPart<PieRenderer>().MeasureDiagram((PieChart)diagram);
                    break;
                case DiagramType.Quadrant:
                    size = UseRendererPart<QuadrantRenderer>().MeasureDiagram((QuadrantChart)diagram);
                    break;
                case DiagramType.Timeline:
                    size = UseRendererPart<TimelineRenderer>().MeasureDiagram((TimelineDiagram)diagram);
                    break;
                case DiagramType.GitGraph:
                    size = UseRendererPart<GitGraphRenderer>().MeasureDiagram((GitGraph)diagram);
                    break;
                case DiagramType.Radar:
                    size = UseRendererPart<RadarRenderer>().MeasureDiagram((RadarChart)diagram);
                    break;
                case DiagramType.Treemap:
                    size = UseRendererPart<TreemapRenderer>().MeasureDiagram((TreemapDiagram)diagram);
                    break;
                case DiagramType.Venn:
                    size = UseRendererPart<VennRenderer>().MeasureDiagram((VennDiagram)diagram);
                    break;
                case DiagramType.Gantt:
                    size = UseRendererPart<GanttRenderer>().MeasureDiagram(this, (GanttDiagram)diagram);
                    break;
                case DiagramType.Mindmap:
                    size = UseRendererPart<MindmapRenderer>().MeasureDiagram(this, (MindmapDiagram)diagram);
                    break;
                case DiagramType.XyChart:
                    size = UseRendererPart<XyChartRenderer>().MeasureDiagram(this, (XyChart)diagram);
                    break;
                case DiagramType.Kanban:
                    size = UseRendererPart<KanbanRenderer>().MeasureDiagram(this, (KanbanDiagram)diagram);
                    break;
                case DiagramType.Journey:
                    size = UseRendererPart<JourneyRenderer>().MeasureDiagram(this, (JourneyDiagram)diagram);
                    break;
                case DiagramType.Requirement:
                    size = UseRendererPart<RequirementRenderer>().MeasureDiagram(this, (RequirementDiagram)diagram);
                    break;
                case DiagramType.C4:
                    size = UseRendererPart<C4Renderer>().MeasureDiagram(this, (C4Diagram)diagram);
                    break;
                case DiagramType.Architecture:
                    size = UseRendererPart<ArchitectureRenderer>().MeasureDiagram(this, (PositionedArchitectureDiagram)diagram);
                    break;
                case DiagramType.Block:
                    size = UseRendererPart<BlockRenderer>().MeasureDiagram(this, (BlockDiagram)diagram);
                    break;
                case DiagramType.Sankey:
                    size = UseRendererPart<SankeyRenderer>().MeasureDiagram(this, (SankeyDiagram)diagram);
                    break;
                case DiagramType.Packet:
                    size = UseRendererPart<PacketRenderer>().MeasureDiagram(this, (PacketDiagram)diagram);
                    break;
                case DiagramType.TreeView:
                    size = UseRendererPart<TreeViewRenderer>().MeasureDiagram(this, (TreeViewDiagram)diagram);
                    break;
            }

            return MermaidDiagramState.Success(diagramType, diagram, size, document.Input!);
        }
        catch (Exception ex)
        {
            ClearActiveRendererPart();
            return MermaidDiagramState.Failed(ex, MeasureError(ex), document.Input);
        }
    }

    private void DrawBackground(DrawingContext dc)
    {
        if (BackgroundBrush is null || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        dc.DrawRectangle(BackgroundBrush, null, new Rect(0, 0, Bounds.Width, Bounds.Height));
    }

    private void DrawError(DrawingContext dc, Exception error)
    {
        var text = CreateErrorText(error, Bounds.Width > 16 ? Bounds.Width - 16 : double.PositiveInfinity);
        dc.DrawText(text, new Point(8, 8));
    }

    private Size MeasureError(Exception error)
    {
        var message = $"Failed to render Mermaid diagram: {error.Message}";
        var singleLine = MermaidTextRenderer.MeasureText(this, message, EdgeLabelFontSize);
        var width = Math.Clamp(singleLine.Width + 16, 240, 520);
        var wrapped = MermaidTextRenderer.MeasureText(this, message, EdgeLabelFontSize, maxWidth: Math.Max(1, width - 16));
        var height = Math.Max(EdgeLabelFontSize * 1.35, wrapped.Height) + 16;
        return new Size(width, height);
    }

    private FormattedText CreateErrorText(Exception error, double maxTextWidth)
    {
        return new FormattedText(
            $"Failed to render Mermaid diagram: {error.Message}",
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily),
            EdgeLabelFontSize,
            SecondaryForeground ?? Foreground)
        {
            MaxTextWidth = maxTextWidth,
            TextAlignment = TextAlignment.Left
        };
    }
}