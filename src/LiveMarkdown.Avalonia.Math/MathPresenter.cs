using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using RaTeX;
using RaTeX.Avalonia;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Presents a formula or its source fallback inside a replaceable control template.
/// </summary>
[PseudoClasses(":open", ":error", ":ready")]
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter), IsRequired = false)]
[TemplatePart(ExpandButtonPartName, typeof(Button), IsRequired = false)]
[TemplatePart(CopyButtonPartName, typeof(Button), IsRequired = false)]
public class MathPresenter : MarkdownContentControl
{
    /// <summary>
    /// Gets the template part name for the formula or fallback content presenter.
    /// </summary>
    public new const string ContentPresenterPartName = MarkdownContentControl.ContentPresenterPartName;

    /// <summary>
    /// Gets the template part name for the formula expand button.
    /// </summary>
    public const string ExpandButtonPartName = "PART_ExpandButton";

    /// <summary>
    /// Gets the template part name for the LaTeX source copy button.
    /// </summary>
    public const string CopyButtonPartName = "PART_CopyButton";

    /// <summary>
    /// Identifies the <see cref="ExpandRequested"/> routed event.
    /// </summary>
    public static readonly RoutedEvent<RoutedEventArgs> ExpandRequestedEvent =
        RoutedEvent.Register<MathPresenter, RoutedEventArgs>(nameof(ExpandRequested), RoutingStrategies.Bubble);

    /// <summary>
    /// Raised when a template expand button requests opening the formula in a dedicated reader window.
    /// </summary>
    public event EventHandler<RoutedEventArgs>? ExpandRequested
    {
        add => AddHandler(ExpandRequestedEvent, value);
        remove => RemoveHandler(ExpandRequestedEvent, value);
    }

    /// <summary>
    /// Identifies the <see cref="CopyingToClipboard"/> routed event.
    /// </summary>
    public static readonly RoutedEvent<RoutedEventArgs> CopyingToClipboardEvent =
        RoutedEvent.Register<MathPresenter, RoutedEventArgs>(nameof(CopyingToClipboard), RoutingStrategies.Bubble);

    /// <summary>
    /// Raised when a template copy button copies the LaTeX source to the clipboard.
    /// Set <see cref="RoutedEventArgs.Handled"/> to <see langword="true"/> to suppress the default clipboard copy.
    /// </summary>
    public event EventHandler<RoutedEventArgs>? CopyingToClipboard
    {
        add => AddHandler(CopyingToClipboardEvent, value);
        remove => RemoveHandler(CopyingToClipboardEvent, value);
    }

    static MathPresenter()
    {
        // Keep zero-config default rendering when Math has no dedicated Styles.axaml,
        // without blocking implicit ControlTheme keys targeting MathPresenter.
        TemplateProperty.OverrideDefaultValue<MathPresenter>(
            new FuncControlTemplate<MathPresenter>((_, scope) =>
                new ContentPresenter
                {
                    Name = ContentPresenterPartName,
                    [~ContentPresenter.BackgroundProperty] = new TemplateBinding(BackgroundProperty),
                    [~ContentPresenter.BackgroundSizingProperty] = new TemplateBinding(BackgroundSizingProperty),
                    [~ContentPresenter.BorderBrushProperty] = new TemplateBinding(BorderBrushProperty),
                    [~ContentPresenter.BorderThicknessProperty] = new TemplateBinding(BorderThicknessProperty),
                    [~ContentPresenter.CornerRadiusProperty] = new TemplateBinding(CornerRadiusProperty),
                    [~ContentPresenter.PaddingProperty] = new TemplateBinding(PaddingProperty),
                    [~ContentPresenter.ContentProperty] = new TemplateBinding(ContentProperty),
                    [~ContentPresenter.ContentTemplateProperty] = new TemplateBinding(ContentTemplateProperty),
                    [~ContentPresenter.HorizontalContentAlignmentProperty] = new TemplateBinding(HorizontalContentAlignmentProperty),
                    [~ContentPresenter.VerticalContentAlignmentProperty] = new TemplateBinding(VerticalContentAlignmentProperty)
                }.RegisterInNameScope(scope)));
    }

    private readonly MarkdownTextBlock _textBlock;
    private readonly FormulaControl _formula;

    private bool _updating;
    private string? _parseError;
    private string? _error;
    private bool _isRendered;

    /// <summary>
    /// Defines the <see cref="Source"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> SourceProperty =
        AvaloniaProperty.Register<MathPresenter, string?>(nameof(Source));

    /// <summary>
    /// Defines the <see cref="Mode"/> property.
    /// </summary>
    public static readonly StyledProperty<RatexMode> ModeProperty =
        AvaloniaProperty.Register<MathPresenter, RatexMode>(nameof(Mode), RatexMode.Display);

    /// <summary>
    /// Defines the <see cref="IsOpen"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<MathPresenter, bool>(nameof(IsOpen));

    /// <summary>
    /// Defines the <see cref="Error"/> property.
    /// </summary>
    public static readonly DirectProperty<MathPresenter, string?> ErrorProperty =
        AvaloniaProperty.RegisterDirect<MathPresenter, string?>(nameof(Error), control => control.Error);

    /// <summary>
    /// Defines the <see cref="HasError"/> property.
    /// </summary>
    public static readonly DirectProperty<MathPresenter, bool> HasErrorProperty =
        AvaloniaProperty.RegisterDirect<MathPresenter, bool>(nameof(HasError), control => control.HasError);

    /// <summary>
    /// Defines the <see cref="IsRendered"/> property.
    /// </summary>
    public static readonly DirectProperty<MathPresenter, bool> IsRenderedProperty =
        AvaloniaProperty.RegisterDirect<MathPresenter, bool>(nameof(IsRendered), control => control.IsRendered);

    /// <summary>
    /// Gets or sets the LaTeX source to display.
    /// </summary>
    public string? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the formula uses inline or display layout.
    /// </summary>
    public RatexMode Mode
    {
        get => GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    /// <summary>
    /// Gets or sets whether streaming input is still inside an unclosed formula block.
    /// </summary>
    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <summary>
    /// Gets the current parsing or glyph-preparation error, if any.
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
    /// Gets whether the formula currently has a parsing or glyph-preparation error.
    /// </summary>
    public bool HasError => _error is not null;

    /// <summary>
    /// Gets whether a closed valid formula is rendered instead of the source fallback.
    /// </summary>
    public bool IsRendered
    {
        get => _isRendered;
        private set => SetAndRaise(IsRenderedProperty, ref _isRendered, value);
    }

    /// <summary>
    /// Gets the persistent formula rendering surface.
    /// </summary>
    public FormulaControl Formula => _formula;

    /// <summary>
    /// Gets the persistent selectable source fallback.
    /// </summary>
    public MarkdownTextBlock Fallback => _textBlock;

    /// <summary>
    /// Initializes a display-mode formula presenter.
    /// </summary>
    public MathPresenter() : this("MathBlock", RatexMode.Display)
    {
    }

    /// <summary>
    /// Initializes a formula presenter for the specified Markdown context.
    /// </summary>
    /// <param name="styleClass">The class applied to the presenter and its content.</param>
    /// <param name="mode">The initial formula layout mode.</param>
    public MathPresenter(string styleClass, RatexMode mode)
    {
        _updating = true;
        Mode = mode;
        Classes.Add(styleClass);
        _textBlock = new MarkdownTextBlock
        {
            Classes =
            {
                styleClass
            }
        };
        _formula = new FormulaControl
        {
            Classes =
            {
                styleClass
            },
            IsVisible = false,
            [!FormulaControl.FontSizeProperty] =
                this[!FontSizeProperty],
        };
        // Fallback content must follow the presenter even when used outside a renderer,
        // where the standalone MarkdownTextBlock style supplies its own typography.
        _textBlock.Bind(TextBlock.FontFamilyProperty, this.GetObservable(FontFamilyProperty));
        _textBlock.Bind(TextBlock.FontSizeProperty, this.GetObservable(FontSizeProperty));
        _textBlock.Bind(TextBlock.FontWeightProperty, this.GetObservable(FontWeightProperty));
        _textBlock.Bind(TextBlock.FontStyleProperty, this.GetObservable(FontStyleProperty));
        _textBlock.Bind(TextBlock.FontStretchProperty, this.GetObservable(FontStretchProperty));
        _textBlock.Bind(TextBlock.ForegroundProperty, this.GetObservable(ForegroundProperty));
        _formula.PropertyChanged += (_, change) =>
        {
            if (change.Property == FormulaControl.PreparationErrorProperty)
            {
                UpdateVisibility();
            }
            else if (change.Property == FormulaControl.BaselineProperty)
            {
                UpdateBaseline();
            }
        };
        Content = _textBlock;
        _updating = false;
        AddHandler(Button.ClickEvent, HandleTemplateButtonClick, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private async void HandleTemplateButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button button || button.TemplatedParent != this)
        {
            return;
        }

        if (button.Name == ExpandButtonPartName)
        {
            if (Error is null && !IsOpen && _formula.IsVisible)
            {
                RaiseEvent(new RoutedEventArgs(ExpandRequestedEvent, this));
            }
            e.Handled = true;
            return;
        }

        if (button.Name == CopyButtonPartName)
        {
            if (button.Command is not null) return;

            var copyArgs = new RoutedEventArgs(CopyingToClipboardEvent, this);
            RaiseEvent(copyArgs);
            if (copyArgs.Handled)
            {
                e.Handled = true;
                return;
            }

            try
            {
                if (!string.IsNullOrEmpty(Source) && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
                {
                    await clipboard.SetTextAsync(Source);
                }
            }
            catch
            {
                // Ignore clipboard errors in template actions.
            }

            e.Handled = true;
        }
    }

    /// <summary>
    /// Updates the source and fence state in one parse operation.
    /// </summary>
    /// <param name="source">The current LaTeX source.</param>
    /// <param name="isOpen">Whether the source block is still open.</param>
    public void Update(string source, bool isOpen = false)
    {
        _updating = true;
        try
        {
            SetCurrentValue(SourceProperty, source);
            SetCurrentValue(IsOpenProperty, isOpen);
        }
        finally
        {
            _updating = false;
        }

        Parse();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (!_updating && _formula is not null &&
            (change.Property == ForegroundProperty || change.Property == SourceProperty ||
             change.Property == ModeProperty || change.Property == IsOpenProperty))
        {
            Parse();
        }
    }

    private void Parse()
    {
        _parseError = null;
        DisplayList? displayList = null;
        if (!IsOpen && Source is not null)
        {
            var brush = GetValue(TextElement.ForegroundProperty) as ISolidColorBrush;
            var color = brush?.Color ?? Colors.Black;
            var options = new RatexOptions
            {
                Mode = Mode,
                DefaultColor = new RatexColor(
                    color.R / 255f,
                    color.G / 255f,
                    color.B / 255f,
                    (float)(color.A / 255d * (brush?.Opacity ?? 1)))
            };
            try
            {
                if (!Ratex.TryParseAndLayout(Source!, options, out displayList, out var error))
                {
                    _parseError = error.NativeMessage ?? "Unable to render formula.";
                }
                else
                {
                    // Keep node updates synchronous; only fallback glyphs need a second layout.
                    var metrics = FormulaLayout.MeasureFallbackGlyphs(displayList);
                    if (metrics.Length > 0 &&
                        !Ratex.TryParseAndLayoutWithFallbackMetrics(Source!, metrics, options, out displayList, out error))
                    {
                        _parseError = error.NativeMessage ?? "Unable to render formula.";
                    }
                }
            }
            catch (ArgumentException ex)
            {
                // Streaming input may temporarily contain an unpaired surrogate or NUL.
                displayList = null;
                _parseError = ex.Message;
            }
            catch (Exception ex) when (ex is RatexRenderException or InvalidOperationException or IOException)
            {
                displayList = null;
                _parseError = ex.Message;
            }
        }

        _formula.DisplayList = displayList;
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        var error = _parseError ?? _formula.PreparationError?.Message;
        Error = error;
        var rendered = !IsOpen && error is null && _formula.DisplayList is not null;
        IsRendered = rendered;
        PseudoClasses.Set(":error", error is not null);
        PseudoClasses.Set(":open", IsOpen);
        PseudoClasses.Set(":ready", rendered);
        _formula.IsVisible = rendered;
        _textBlock.IsVisible = !rendered;
        _textBlock.Classes.Set("Error", error is not null);
        _textBlock.Text = rendered ? null : Source;
        ToolTip.SetTip(_textBlock, error);
        Content = rendered ? _formula : _textBlock;
        UpdateBaseline();
    }

    private void UpdateBaseline()
    {
        if (_formula.IsVisible)
        {
            var origin = _formula.TranslatePoint(default, this) ?? default;
            TextBlock.SetBaselineOffset(this, origin.Y + _formula.Baseline);
        }
        else
        {
            ClearValue(TextBlock.BaselineOffsetProperty);
        }
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        var result = base.ArrangeOverride(finalSize);
        // Inline layout needs the baseline in the outer control's coordinates, including
        // padding or decorations supplied by a replacement template.
        UpdateBaseline();
        return result;
    }
}
