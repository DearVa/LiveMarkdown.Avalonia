using Avalonia;
using Avalonia.Media;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Base class for Mermaid native renderer parts that can be targeted by Avalonia styles.
/// </summary>
/// <remarks>
/// Renderer parts are logical style objects rather than controls. A <see cref="MermaidPresenter"/>
/// owns them as logical children so selectors such as
/// <c>MermaidPresenter ClassRenderer</c> can tune diagram-specific geometry without putting every
/// small renderer token on the presenter itself. They do not participate in the visual tree, hit
/// testing, layout, or templating.
/// </remarks>
public abstract class MermaidRenderer : StyledElement
{
    /// <summary>
    /// Gets the presenter that owns this renderer part.
    /// </summary>
    protected MermaidPresenter? Owner { get; private set; }

    /// <summary>
    /// Assigns the presenter that should be invalidated when renderer styling changes.
    /// </summary>
    /// <remarks>
    /// This method is called by <see cref="MermaidPresenter"/> while it wires renderer parts into
    /// its logical tree. Application code normally styles renderer parts through selectors instead
    /// of setting the owner manually.
    /// </remarks>
    internal void AttachOwner(MermaidPresenter owner)
    {
        Owner = owner;
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (Owner is not { } owner || !ShouldInvalidatePresenter(change.Property))
        {
            return;
        }

        if (ShouldInvalidatePresenterMeasure(change.Property))
        {
            owner.InvalidateDiagramMeasure();
        }
        else
        {
            owner.InvalidateVisual();
        }
    }

    /// <summary>
    /// Determines whether a property change should invalidate the owning presenter.
    /// </summary>
    /// <remarks>
    /// Derived renderers can ignore purely diagnostic or cached properties by returning
    /// <see langword="false"/>. The default invalidates for properties registered on the concrete
    /// renderer type or one of its base types.
    /// </remarks>
    protected virtual bool ShouldInvalidatePresenter(AvaloniaProperty property) => property.OwnerType.IsInstanceOfType(this);

    /// <summary>
    /// Determines whether a renderer property change affects measurement rather than drawing only.
    /// </summary>
    /// <remarks>
    /// Most renderer tokens are drawing geometry and only need a visual invalidation. Override this
    /// for future properties that change the presenter's reported desired size.
    /// </remarks>
    protected virtual bool ShouldInvalidatePresenterMeasure(AvaloniaProperty property) => false;

    /// <summary>
    /// Resolves the active categorical palette from a renderer-specific override, the owning presenter's <see cref="MermaidPresenter.DataPalette"/>, or the default fallback palette.
    /// </summary>
    protected IReadOnlyList<Color> ResolvePalette(
        MermaidPresenter? presenter,
        AvaloniaProperty localPaletteProperty,
        IReadOnlyList<Color>? localPalette)
    {
        if (IsSet(localPaletteProperty) && localPalette is { Count: > 0 })
        {
            return localPalette;
        }

        if (presenter?.DataPalette is { Count: > 0 } globalPalette)
        {
            return globalPalette;
        }

        return localPalette is { Count: > 0 } ? localPalette : MermaidPaintCache.DefaultDataPalette;
    }

    /// <summary>
    /// Resolves a semantic color from an optional renderer-local brush override, the owning presenter's semantic brush, and a static fallback color.
    /// </summary>
    protected static Color ResolveSemanticColor(IBrush? localOverride, IBrush? presenterBrush, Color fallback)
    {
        if (localOverride is not null)
        {
            return MermaidPaintCache.GetBrushColor(localOverride, fallback);
        }

        if (presenterBrush is not null)
        {
            return MermaidPaintCache.GetBrushColor(presenterBrush, fallback);
        }

        return fallback;
    }

    /// <summary>
    /// Resolves a renderer font size, honoring explicit per-renderer overrides and otherwise scaling proportionally with <see cref="MermaidPresenter.FontSize"/> relative to 14 px.
    /// </summary>
    protected double ResolveFontSize(MermaidPresenter? presenter, AvaloniaProperty localFontSizeProperty, double localValue)
    {
        var baseValue = double.IsFinite(localValue) && localValue > 0 ? localValue : 12.0;
        if (IsSet(localFontSizeProperty))
        {
            return baseValue;
        }

        if (presenter is not null &&
            double.IsFinite(presenter.FontSize) &&
            presenter.FontSize > 0)
        {
            return Math.Max(6.0, baseValue * (presenter.FontSize / 14.0));
        }

        return baseValue;
    }
}