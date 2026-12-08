using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Presents a Mermaid diagram and its streaming or fallback source through a replaceable template.
/// </summary>
/// <remarks>
/// Content contains the persistent source fallback; Diagram contains the persistent drawing
/// surface. A template may arrange these independently and optionally add PanAndZoom or preview/expand actions.
/// </remarks>
[PseudoClasses(":open", ":loading", ":error", ":ready", ":source")]
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter), IsRequired = false)]
[TemplatePart(PanAndZoomPartName, typeof(PanAndZoom), IsRequired = false)]
[TemplatePart(ExpandButtonPartName, typeof(Button), IsRequired = false)]
[TemplatePart(PreviewButtonPartName, typeof(Button), IsRequired = false)]
[TemplatePart(CopyButtonPartName, typeof(Button), IsRequired = false)]
public partial class MarkdownMermaid : MarkdownContentControl
{
    /// <summary>
    /// Gets the template part name for the fallback source presenter.
    /// </summary>
    public new const string ContentPresenterPartName = MarkdownContentControl.ContentPresenterPartName;

    /// <summary>
    /// Gets the template part name for the diagram pan-and-zoom host.
    /// </summary>
    public const string PanAndZoomPartName = "PART_PanAndZoom";

    /// <summary>
    /// Gets the template part name for the diagram expand button.
    /// </summary>
    public const string ExpandButtonPartName = "PART_ExpandButton";

    /// <summary>
    /// Gets the template part name for the inline preview click target button.
    /// </summary>
    public const string PreviewButtonPartName = "PART_PreviewButton";

    /// <summary>
    /// Gets the template part name for the Mermaid source copy button.
    /// </summary>
    public const string CopyButtonPartName = "PART_CopyButton";

    private const uint SpiGetClientAreaAnimation = 0x1042;

    /// <summary>
    /// Defines the <see cref="Source"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> SourceProperty =
        AvaloniaProperty.Register<MarkdownMermaid, string?>(nameof(Source));

    /// <summary>
    /// Defines the <see cref="IsOpen"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<MarkdownMermaid, bool>(nameof(IsOpen));

    /// <summary>
    /// Defines the <see cref="IsSourceVisible"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsSourceVisibleProperty =
        AvaloniaProperty.Register<MarkdownMermaid, bool>(nameof(IsSourceVisible));

    /// <summary>
    /// Defines the <see cref="IsRevealAnimationEnabled"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsRevealAnimationEnabledProperty =
        AvaloniaProperty.Register<MarkdownMermaid, bool>(nameof(IsRevealAnimationEnabled), true);

    /// <summary>
    /// Defines the <see cref="IsRendered"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownMermaid, bool> IsRenderedProperty =
        AvaloniaProperty.RegisterDirect<MarkdownMermaid, bool>(nameof(IsRendered), control => control.IsRendered);

    /// <summary>
    /// Defines the <see cref="IsFallbackVisible"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownMermaid, bool> IsFallbackVisibleProperty =
        AvaloniaProperty.RegisterDirect<MarkdownMermaid, bool>(nameof(IsFallbackVisible), control => control.IsFallbackVisible);

    /// <summary>
    /// Defines the <see cref="Diagram"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownMermaid, MermaidPresenter> DiagramProperty =
        AvaloniaProperty.RegisterDirect<MarkdownMermaid, MermaidPresenter>(nameof(Diagram), control => control.Diagram);

    /// <summary>
    /// Defines the <see cref="Error"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownMermaid, string?> ErrorProperty =
        AvaloniaProperty.RegisterDirect<MarkdownMermaid, string?>(nameof(Error), control => control.Error);

    /// <summary>
    /// Defines the <see cref="HasError"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownMermaid, bool> HasErrorProperty =
        AvaloniaProperty.RegisterDirect<MarkdownMermaid, bool>(nameof(HasError), control => control.HasError);

    /// <summary>
    /// Defines the <see cref="IsDiagramReady"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownMermaid, bool> IsDiagramReadyProperty =
        AvaloniaProperty.RegisterDirect<MarkdownMermaid, bool>(nameof(IsDiagramReady), control => control.IsDiagramReady);

    /// <summary>
    /// Defines the <see cref="IsLoading"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownMermaid, bool> IsLoadingProperty =
        AvaloniaProperty.RegisterDirect<MarkdownMermaid, bool>(nameof(IsLoading), control => control.IsLoading);

    /// <summary>
    /// Defines the <see cref="DiagramTypeName"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownMermaid, string?> DiagramTypeNameProperty =
        AvaloniaProperty.RegisterDirect<MarkdownMermaid, string?>(nameof(DiagramTypeName), control => control.DiagramTypeName);

    /// <summary>
    /// Identifies the <see cref="BuildRequested"/> routed event.
    /// </summary>
    public static readonly RoutedEvent<MermaidBuildRequestedEventArgs> BuildRequestedEvent =
        RoutedEvent.Register<MarkdownMermaid, MermaidBuildRequestedEventArgs>(nameof(BuildRequested), RoutingStrategies.Bubble);

    /// <summary>
    /// Raised when a closed Mermaid fence needs a <see cref="MermaidDocument"/> built.
    /// Set <see cref="RoutedEventArgs.Handled"/> to <see langword="true"/> and invoke
    /// <see cref="MermaidBuildRequestedEventArgs.Build"/> followed by <see cref="MermaidBuildRequestedEventArgs.Complete"/>
    /// to offload parsing and graph layout from the UI thread.
    /// </summary>
    public event EventHandler<MermaidBuildRequestedEventArgs>? BuildRequested
    {
        add => AddHandler(BuildRequestedEvent, value);
        remove => RemoveHandler(BuildRequestedEvent, value);
    }

    /// <summary>
    /// Identifies the <see cref="ExpandRequested"/> routed event.
    /// </summary>
    public static readonly RoutedEvent<RoutedEventArgs> ExpandRequestedEvent =
        RoutedEvent.Register<MarkdownMermaid, RoutedEventArgs>(nameof(ExpandRequested), RoutingStrategies.Bubble);

    /// <summary>
    /// Raised when a template preview or expand button requests opening the diagram in a dedicated reader window.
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
        RoutedEvent.Register<MarkdownMermaid, RoutedEventArgs>(nameof(CopyingToClipboard), RoutingStrategies.Bubble);

    /// <summary>
    /// Raised when a template copy button copies the Mermaid source to the clipboard.
    /// Set <see cref="RoutedEventArgs.Handled"/> to <see langword="true"/> to suppress the default clipboard copy.
    /// </summary>
    public event EventHandler<RoutedEventArgs>? CopyingToClipboard
    {
        add => AddHandler(CopyingToClipboardEvent, value);
        remove => RemoveHandler(CopyingToClipboardEvent, value);
    }

    /// <summary>
    /// Gets or sets the Mermaid source.
    /// </summary>
    public string? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the Markdown code fence is still open.
    /// </summary>
    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the user explicitly toggled showing the Mermaid source code.
    /// </summary>
    public bool IsSourceVisible
    {
        get => GetValue(IsSourceVisibleProperty);
        set => SetValue(IsSourceVisibleProperty, value);
    }

    /// <summary>
    /// Gets or sets whether a streamed diagram gently fades in once when first ready.
    /// </summary>
    public bool IsRevealAnimationEnabled
    {
        get => GetValue(IsRevealAnimationEnabledProperty);
        set => SetValue(IsRevealAnimationEnabledProperty, value);
    }

    /// <summary>
    /// Gets whether the closed fence should display its diagram instead of fallback source text.
    /// </summary>
    public bool IsRendered
    {
        get => _isRendered;
        private set => SetAndRaise(IsRenderedProperty, ref _isRendered, value);
    }

    /// <summary>
    /// Gets whether the fallback source presenter should be visible (while streaming, failed, or viewing source).
    /// </summary>
    public bool IsFallbackVisible
    {
        get => _isFallbackVisible;
        private set => SetAndRaise(IsFallbackVisibleProperty, ref _isFallbackVisible, value);
    }

    /// <summary>
    /// Gets the current parse or layout error message when the closed diagram failed to render.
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
    /// Gets whether the closed diagram failed to parse or lay out.
    /// </summary>
    public bool HasError => _error is not null;

    /// <summary>
    /// Gets whether the closed diagram parsed cleanly and is ready to display or expand.
    /// </summary>
    public bool IsDiagramReady
    {
        get => _isDiagramReady;
        private set => SetAndRaise(IsDiagramReadyProperty, ref _isDiagramReady, value);
    }

    /// <summary>
    /// Gets whether a background Mermaid build requested via <see cref="BuildRequested"/> is currently in progress.
    /// </summary>
    public bool IsLoading
    {
        get => _isLoading;
        private set => SetAndRaise(IsLoadingProperty, ref _isLoading, value);
    }

    /// <summary>
    /// Gets the detected Mermaid diagram type name when parsed cleanly.
    /// </summary>
    public string? DiagramTypeName
    {
        get => _diagramTypeName;
        private set => SetAndRaise(DiagramTypeNameProperty, ref _diagramTypeName, value);
    }

    /// <summary>
    /// Gets the drawing surface retained across template replacements.
    /// </summary>
    public MermaidPresenter Diagram { get; } = new()
    {
        Classes = { "MermaidBlock" }
    };

    private readonly MarkdownTextBlock _fallback = new()
    {
        Classes = { "MermaidBlock" }
    };

    private bool _updating;
    private string? _error;
    private bool _isRendered = true;
    private bool _isFallbackVisible;
    private bool _isDiagramReady;
    private bool _isLoading;
    private string? _diagramTypeName;
    private bool _hasSeenOpenState;
    private string? _revealedSource;
    private string? _builtSource;
    private MermaidRenderOptions? _builtOptions;
    private string? _pendingSource;
    private MermaidRenderOptions? _pendingOptions;
    private PanAndZoom? _panAndZoom;
    private int _buildGeneration;
    private CancellationTokenSource? _buildCts;
    private CancellationTokenSource? _revealCts;

    /// <summary>
    /// Gets the persistent source text used while the code fence is open, failed, or inspecting source.
    /// </summary>
    public MarkdownTextBlock Fallback => _fallback;

    /// <summary>
    /// Initializes the source fallback independently of the template's layout.
    /// </summary>
    public MarkdownMermaid()
    {
        LogicalChildren.Add(Diagram);
        Content = _fallback;
        // Owned surfaces follow the wrapper independently of the template. Diagram-specific
        // label sizes and brushes remain configurable on Diagram rather than being reset here.
        Diagram.Bind(FontFamilyProperty, this.GetObservable(FontFamilyProperty));
        Diagram.Bind(FontSizeProperty, this.GetObservable(FontSizeProperty));
        Diagram.Bind(ForegroundProperty, this.GetObservable(ForegroundProperty));
        Diagram.PropertyChanged += HandleDiagramPropertyChanged;
        _fallback.Bind(TextBlock.FontFamilyProperty, this.GetObservable(FontFamilyProperty));
        _fallback.Bind(TextBlock.FontSizeProperty, this.GetObservable(FontSizeProperty));
        _fallback.Bind(TextBlock.FontWeightProperty, this.GetObservable(FontWeightProperty));
        _fallback.Bind(TextBlock.FontStyleProperty, this.GetObservable(FontStyleProperty));
        _fallback.Bind(TextBlock.FontStretchProperty, this.GetObservable(FontStretchProperty));
        _fallback.Bind(TextBlock.ForegroundProperty, this.GetObservable(ForegroundProperty));

        AddHandler(Button.ClickEvent, HandleTemplateButtonClick, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>
    /// Applies a source update and its fence state together, without parsing an intermediate value.
    /// </summary>
    /// <param name="source">The current diagram source.</param>
    /// <param name="isOpen">Whether the containing code fence is still open.</param>
    public void Update(string source, bool isOpen) => Update(source, isOpen, null);

    internal void Update(string source, bool isOpen, MarkdownRenderer? routingFallback)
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

        UpdateContent(routingFallback);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (_updating)
        {
            return;
        }

        if (change.Property == SourceProperty || change.Property == IsOpenProperty)
        {
            UpdateContent(null);
        }
        else if (change.Property == IsSourceVisibleProperty)
        {
            SyncVisualState();
        }
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _panAndZoom = e.NameScope.Find<PanAndZoom>(PanAndZoomPartName);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CancelRevealAnimation();
        if (IsDiagramReady)
        {
            Diagram.Opacity = 1;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void HandleDiagramPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (_updating)
        {
            return;
        }

        if (change.Property == MermaidPresenter.RenderOptionsProperty)
        {
            if (!IsOpen && !ReferenceEquals(_builtOptions, Diagram.RenderOptions))
            {
                UpdateContent(null);
            }

            return;
        }

        if (change.Property == MermaidPresenter.ErrorProperty ||
            change.Property == MermaidPresenter.HasDiagramProperty ||
            change.Property == MermaidPresenter.DiagramTypeNameProperty)
        {
            SyncVisualState();
        }
    }

    private void UpdateContent(MarkdownRenderer? routingFallback)
    {
        if (IsOpen)
        {
            CancelPendingBuild();
            IsLoading = false;
            _builtSource = null;
            _builtOptions = null;
            Diagram.Document = null;
            SyncVisualState();
            return;
        }

        var source = Source ?? string.Empty;
        var options = Diagram.RenderOptions;
        if (!IsLoading &&
            string.Equals(_builtSource, source, StringComparison.Ordinal) &&
            ReferenceEquals(_builtOptions, options) &&
            Diagram.Document is not null)
        {
            SyncVisualState();
            return;
        }

        if (IsLoading &&
            string.Equals(_pendingSource, source, StringComparison.Ordinal) &&
            ReferenceEquals(_pendingOptions, options))
        {
            return;
        }

        CancelPendingBuild();
        var generation = ++_buildGeneration;
        var cts = new CancellationTokenSource();
        var token = cts.Token;
        var completedInline = false;

        var args = new MermaidBuildRequestedEventArgs(
            BuildRequestedEvent,
            this,
            source,
            options,
            token,
            document =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (generation != _buildGeneration || token.IsCancellationRequested || IsOpen)
                {
                    return;
                }

                completedInline = true;
                if (ReferenceEquals(_buildCts, cts))
                {
                    _buildCts = null;
                    _pendingSource = null;
                    _pendingOptions = null;
                }

                cts.Dispose();
                var previousBuiltSource = _builtSource;
                _updating = true;
                try
                {
                    _builtSource = source;
                    _builtOptions = options;
                    IsLoading = false;
                    Diagram.Text = source;
                    Diagram.Document = document;
                    Diagram.EnsureState();
                }
                finally
                {
                    _updating = false;
                }

                if (!string.Equals(previousBuiltSource, source, StringComparison.Ordinal))
                {
                    _panAndZoom?.ResetView();
                }

                SyncVisualState();
            });

        RaiseEvent(args);
        if (!args.Handled && !completedInline && this.GetLogicalParent() is null && routingFallback is not null)
        {
            routingFallback.RaiseEvent(args);
        }

        if (!args.Handled && !completedInline)
        {
            args.Complete(args.Build());
            return;
        }

        if (!completedInline && generation == _buildGeneration && !token.IsCancellationRequested)
        {
            _buildCts = cts;
            _pendingSource = source;
            _pendingOptions = options;
            _builtSource = null;
            _builtOptions = null;
            IsLoading = true;
            _updating = true;
            try
            {
                Diagram.Document = null;
                Diagram.Text = null;
            }
            finally
            {
                _updating = false;
            }

            SyncVisualState();
        }
        else if (!completedInline)
        {
            cts.Dispose();
        }
    }

    private void CancelPendingBuild()
    {
        _buildGeneration++;
        _pendingSource = null;
        _pendingOptions = null;
        if (_buildCts is not { } cts)
        {
            return;
        }

        _buildCts = null;
        cts.Cancel();
        cts.Dispose();
    }

    private void SyncVisualState()
    {
        if (IsOpen)
        {
            _hasSeenOpenState = true;
            Error = null;
            IsDiagramReady = false;
            DiagramTypeName = null;
            CancelRevealAnimation();
            Diagram.Opacity = 1;
        }
        else if (IsLoading)
        {
            Error = null;
            IsDiagramReady = false;
            DiagramTypeName = null;
            CancelRevealAnimation();
            Diagram.Opacity = 1;
        }
        else
        {
            Error = Diagram.Error;
            IsDiagramReady = !HasError && Diagram.HasDiagram;
            DiagramTypeName = Diagram.DiagramTypeName;
        }

        var showFallback = IsOpen || IsLoading || HasError || IsSourceVisible;
        IsFallbackVisible = showFallback;
        IsRendered = !showFallback;
        _fallback.Text = Source;
        _fallback.Classes.Set("Error", !IsOpen && !IsLoading && HasError);

        PseudoClasses.Set(":open", IsOpen);
        PseudoClasses.Set(":loading", IsLoading);
        PseudoClasses.Set(":error", !IsOpen && !IsLoading && HasError);
        PseudoClasses.Set(":ready", IsDiagramReady);
        PseudoClasses.Set(":source", IsSourceVisible);

        UpdateRevealState();
    }

    private void UpdateRevealState()
    {
        if (IsOpen)
        {
            return;
        }

        if (!IsDiagramReady)
        {
            CancelRevealAnimation();
            _revealedSource = null;
            Diagram.Opacity = 1;
            return;
        }

        if (IsSourceVisible || string.Equals(_revealedSource, Source, StringComparison.Ordinal))
        {
            CancelRevealAnimation();
            _revealedSource = Source;
            Diagram.Opacity = 1;
            return;
        }

        _revealedSource = Source;
        if (IsRevealAnimationEnabled && _hasSeenOpenState && this.IsAttachedToVisualTree() && AreOsAnimationsEnabled())
        {
            StartRevealAnimation();
        }
        else
        {
            Diagram.Opacity = 1;
        }
    }

    private async void StartRevealAnimation()
    {
        CancelRevealAnimation();
        var cts = _revealCts = new CancellationTokenSource();

        try
        {
            Diagram.Opacity = 0;
            var animation = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(200),
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0d),
                        Setters = { new Setter(OpacityProperty, 0d) }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1d),
                        Setters = { new Setter(OpacityProperty, 1d) }
                    }
                }
            };

            await animation.RunAsync(Diagram, cts.Token);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_revealCts, cts))
            {
                _revealCts = null;
            }

            cts.Dispose();
            if (IsDiagramReady)
            {
                Diagram.Opacity = 1;
            }
        }
    }

    private void CancelRevealAnimation()
    {
        if (_revealCts is null) return;
        _revealCts.Cancel();
        _revealCts = null;
    }

    private static bool AreOsAnimationsEnabled()
    {
        if (!OperatingSystem.IsWindows())
        {
            return true;
        }

        try
        {
            return !SystemParametersInfo(SpiGetClientAreaAnimation, 0, out var enabled, 0) || enabled;
        }
        catch
        {
            return true;
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint uiAction, uint uiParam, [MarshalAs(UnmanagedType.Bool)] out bool pvParam, uint fWinIni);

    private async void HandleTemplateButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button button || button.TemplatedParent != this)
        {
            return;
        }

        if (button.Name is ExpandButtonPartName or PreviewButtonPartName)
        {
            if (IsDiagramReady)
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
}

/// <summary>
/// Provides data for the <see cref="MarkdownMermaid.BuildRequested"/> event, allowing handlers
/// to build a <see cref="MermaidDocument"/> synchronously or on a background thread and supply cached results.
/// </summary>
public sealed class MermaidBuildRequestedEventArgs : RoutedEventArgs
{
    private readonly Action<MermaidDocument> _completeOnUiThread;
    private int _isCompleted;

    /// <summary>
    /// Gets the Mermaid diagram source to parse and lay out.
    /// </summary>
    public string DiagramSource { get; }

    /// <summary>
    /// Gets the optional Mermaider options active on the diagram presenter.
    /// </summary>
    public MermaidRenderOptions? RenderOptions { get; }

    /// <summary>
    /// Gets the cancellation token signaled when the diagram source changes, re-opens, or changes options.
    /// </summary>
    public CancellationToken CancellationToken { get; }

    internal MermaidBuildRequestedEventArgs(
        RoutedEvent routedEvent,
        object sourceControl,
        string diagramSource,
        MermaidRenderOptions? renderOptions,
        CancellationToken cancellationToken,
        Action<MermaidDocument> completeOnUiThread)
        : base(routedEvent, sourceControl)
    {
        DiagramSource = diagramSource;
        RenderOptions = renderOptions;
        CancellationToken = cancellationToken;
        _completeOnUiThread = completeOnUiThread;
    }

    /// <summary>
    /// Parses and computes model layouts into an immutable <see cref="MermaidDocument"/>. Safe to call on any thread.
    /// </summary>
    /// <returns>The parsed <see cref="MermaidDocument"/>.</returns>
    public MermaidDocument Build() => MermaidDocument.Parse(DiagramSource, RenderOptions);

    /// <summary>
    /// Delivers the built <see cref="MermaidDocument"/> to the owning <see cref="MarkdownMermaid"/> on the UI thread.
    /// Safe to call from any thread; stale or cancelled completions are ignored.
    /// </summary>
    /// <param name="document">The built or cached Mermaid document.</param>
    public void Complete(MermaidDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (CancellationToken.IsCancellationRequested || Interlocked.Exchange(ref _isCompleted, 1) != 0)
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            _completeOnUiThread(document);
        }
        else
        {
            Dispatcher.UIThread.Post(() => _completeOnUiThread(document), DispatcherPriority.Normal);
        }
    }
}
