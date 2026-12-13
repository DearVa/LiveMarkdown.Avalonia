using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Presents a Markdown image inside a replaceable frame without restarting its image load.
/// </summary>
/// <remarks>
/// The persistent Image remains available for AsyncImageLoader cache, decoder, and handler
/// configuration. Templates present Content and may add captions, loading placeholders, or expand actions.
/// </remarks>
[PseudoClasses(":loading", ":loaded", ":failed", ":linked")]
[TemplatePart(ExpandButtonPartName, typeof(Button), IsRequired = false)]
public partial class MarkdownImage : MarkdownContentControl
{
    /// <summary>
    /// Gets the template part name for the image expand button.
    /// </summary>
    public const string ExpandButtonPartName = "PART_ExpandButton";

    private const uint SpiGetClientAreaAnimation = 0x1042;
    private const double ClickTapDistanceThreshold = 4.0;

    /// <summary>
    /// Defines the <see cref="Source"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> SourceProperty =
        AvaloniaProperty.Register<MarkdownImage, string?>(nameof(Source));

    /// <summary>
    /// Defines the <see cref="Stretch"/> property.
    /// </summary>
    public static readonly StyledProperty<Stretch> StretchProperty =
        AvaloniaProperty.Register<MarkdownImage, Stretch>(nameof(Stretch), Stretch.Uniform);

    /// <summary>
    /// Defines the <see cref="AltText"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> AltTextProperty =
        AvaloniaProperty.Register<MarkdownImage, string?>(nameof(AltText));

    /// <summary>
    /// Defines the <see cref="IsLinked"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsLinkedProperty =
        AvaloniaProperty.Register<MarkdownImage, bool>(nameof(IsLinked));

    /// <summary>
    /// Defines the <see cref="IsLoadAnimationEnabled"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsLoadAnimationEnabledProperty =
        AvaloniaProperty.Register<MarkdownImage, bool>(nameof(IsLoadAnimationEnabled), true, inherits: true);

    /// <summary>
    /// Defines the <see cref="LoadState"/> property.
    /// </summary>
    public static readonly DirectProperty<MarkdownImage, AsyncImageLoadState> LoadStateProperty =
        AvaloniaProperty.RegisterDirect<MarkdownImage, AsyncImageLoadState>(nameof(LoadState), o => o.LoadState);

    /// <summary>
    /// Gets or sets the image URI resolved by the Markdown node.
    /// </summary>
    public string? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>
    /// Gets or sets how the image fits its available space.
    /// </summary>
    public Stretch Stretch
    {
        get => GetValue(StretchProperty);
        set => SetValue(StretchProperty, value);
    }

    /// <summary>
    /// Gets or sets the alternative text extracted from the Markdown image node.
    /// </summary>
    public string? AltText
    {
        get => GetValue(AltTextProperty);
        set => SetValue(AltTextProperty, value);
    }

    /// <summary>
    /// Gets or sets whether this image is wrapped inside an outer hyperlink (such as a clickable badge).
    /// </summary>
    public bool IsLinked
    {
        get => GetValue(IsLinkedProperty);
        set => SetValue(IsLinkedProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the initial image load uses a brief fade-in transition.
    /// </summary>
    public bool IsLoadAnimationEnabled
    {
        get => GetValue(IsLoadAnimationEnabledProperty);
        set => SetValue(IsLoadAnimationEnabledProperty, value);
    }

    /// <summary>
    /// Gets the current load state reported by <see cref="AsyncImageLoader"/>.
    /// </summary>
    public AsyncImageLoadState LoadState
    {
        get => _loadState;
        private set
        {
            if (SetAndRaise(LoadStateProperty, ref _loadState, value))
            {
                UpdateLoadStatePseudoClasses();
                HandleLoadStateTransition(value);
            }
        }
    }

    /// <summary>
    /// Identifies the <see cref="ExpandRequested"/> routed event.
    /// </summary>
    public static readonly RoutedEvent<RoutedEventArgs> ExpandRequestedEvent =
        RoutedEvent.Register<MarkdownImage, RoutedEventArgs>(nameof(ExpandRequested), RoutingStrategies.Bubble);

    /// <summary>
    /// Raised when the user activates an unlinked loaded image or its template expand button.
    /// </summary>
    public event EventHandler<RoutedEventArgs>? ExpandRequested
    {
        add => AddHandler(ExpandRequestedEvent, value);
        remove => RemoveHandler(ExpandRequestedEvent, value);
    }

    /// <summary>
    /// Gets the persistent image used by the existing asynchronous image loader.
    /// </summary>
    public Image Image { get; }

    private AsyncImageLoadState _loadState = AsyncImageLoadState.None;
    private string? _revealedSource;
    private bool _wasLoadingForCurrentSource;
    private CancellationTokenSource? _revealCts;
    private IPointer? _pressedPointer;
    private Point _pressedPoint;

    /// <summary>
    /// Initializes the image content independently of its surrounding template.
    /// </summary>
    public MarkdownImage()
    {
        Image = new Image
        {
            Classes = { "Link" },
            [!Image.StretchProperty] = this[!StretchProperty]
        };
        Image.PropertyChanged += HandleImagePropertyChanged;
        Content = Image;

        AddHandler(Button.ClickEvent, HandleTemplateButtonClick, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>
    /// Clears any cached entries for the current image source and restarts loading it.
    /// </summary>
    public void Reload()
    {
        _wasLoadingForCurrentSource = false;
        _revealedSource = null;
        AsyncImageLoader.Reload(Image);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CancelRevealAnimation();
        if (LoadState == AsyncImageLoadState.Loaded)
        {
            Image.Opacity = 1;
        }

        _pressedPointer = null;
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == SourceProperty)
        {
            _wasLoadingForCurrentSource = false;
            AsyncImageLoader.SetSource(Image, Source);
            LoadState = AsyncImageLoader.GetState(Image);
            if (LoadState == AsyncImageLoadState.Loaded && !_wasLoadingForCurrentSource)
            {
                CancelRevealAnimation();
                _revealedSource = Source;
                Image.Opacity = 1;
            }
        }
        else if (change.Property == IsLinkedProperty)
        {
            PseudoClasses.Set(":linked", IsLinked);
        }
    }

    /// <inheritdoc />
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        if (e.Handled || IsLinked || LoadState != AsyncImageLoadState.Loaded || !e.Pointer.IsPrimary)
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _pressedPointer = e.Pointer;
        _pressedPoint = e.GetPosition(this);
    }

    /// <inheritdoc />
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (_pressedPointer != e.Pointer || e.InitialPressMouseButton != MouseButton.Left)
        {
            return;
        }

        _pressedPointer = null;
        if (e.Handled || IsLinked || LoadState != AsyncImageLoadState.Loaded)
        {
            return;
        }

        var delta = e.GetPosition(this) - _pressedPoint;
        if (Math.Abs(delta.X) <= ClickTapDistanceThreshold && Math.Abs(delta.Y) <= ClickTapDistanceThreshold)
        {
            var args = new RoutedEventArgs(ExpandRequestedEvent, this);
            RaiseEvent(args);
            if (args.Handled)
            {
                e.Handled = true;
            }
        }
    }

    /// <inheritdoc />
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_pressedPointer == e.Pointer)
        {
            _pressedPointer = null;
        }
    }

    private void HandleImagePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == AsyncImageLoader.StateProperty)
        {
            LoadState = AsyncImageLoader.GetState(Image);
        }
    }

    private void HandleTemplateButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is Button { Name: ExpandButtonPartName } button && button.TemplatedParent == this)
        {
            RaiseEvent(new RoutedEventArgs(ExpandRequestedEvent, this));
            e.Handled = true;
        }
    }

    private void UpdateLoadStatePseudoClasses()
    {
        PseudoClasses.Set(":loading", _loadState == AsyncImageLoadState.Loading);
        PseudoClasses.Set(":loaded", _loadState == AsyncImageLoadState.Loaded);
        PseudoClasses.Set(":failed", _loadState == AsyncImageLoadState.Failed);
    }

    private void HandleLoadStateTransition(AsyncImageLoadState state)
    {
        switch (state)
        {
            case AsyncImageLoadState.Loading:
                _wasLoadingForCurrentSource = true;
                CancelRevealAnimation();
                if (!string.Equals(_revealedSource, Source, StringComparison.Ordinal))
                {
                    Image.Opacity = 0;
                }
                break;

            case AsyncImageLoadState.Loaded:
                var shouldAnimate = _wasLoadingForCurrentSource;
                _wasLoadingForCurrentSource = false;
                if (!shouldAnimate || string.Equals(_revealedSource, Source, StringComparison.Ordinal))
                {
                    CancelRevealAnimation();
                    _revealedSource = Source;
                    Image.Opacity = 1;
                    return;
                }

                _revealedSource = Source;
                if (IsLoadAnimationEnabled && this.IsAttachedToVisualTree() && AreOsAnimationsEnabled())
                {
                    StartRevealAnimation();
                }
                else
                {
                    Image.Opacity = 1;
                }
                break;

            default:
                _wasLoadingForCurrentSource = false;
                CancelRevealAnimation();
                _revealedSource = null;
                Image.Opacity = 1;
                break;
        }
    }

    private async void StartRevealAnimation()
    {
        CancelRevealAnimation();
        var cts = _revealCts = new CancellationTokenSource();

        try
        {
            Image.Opacity = 0;
            var animation = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(220),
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

            await animation.RunAsync(Image, cts.Token);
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
            if (LoadState == AsyncImageLoadState.Loaded)
            {
                Image.Opacity = 1;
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
}
