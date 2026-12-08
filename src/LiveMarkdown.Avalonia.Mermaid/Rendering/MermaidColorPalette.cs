using System.Collections;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Media;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Immutable color palette with XAML type-converter support for customizing Mermaid charts and diagrams.
/// </summary>
[TypeConverter(typeof(MermaidColorPaletteTypeConverter))]
public sealed class MermaidColorPalette : IReadOnlyList<Color>
{
    private readonly Color[] _colors;

    /// <summary>
    /// Gets the default 12-color categorical palette used when no custom palette is specified.
    /// </summary>
    public static MermaidColorPalette Default { get; } = new(MermaidPaintCache.DefaultDataPalette);

    /// <summary>
    /// Initializes a new palette from a sequence of colors.
    /// </summary>
    public MermaidColorPalette(IEnumerable<Color> colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        _colors = [.. colors];
        if (_colors.Length == 0)
        {
            throw new ArgumentException("A color palette must contain at least one color.", nameof(colors));
        }
    }

    /// <summary>
    /// Initializes a new palette from one or more colors.
    /// </summary>
    public MermaidColorPalette(params Color[] colors) : this((IEnumerable<Color>)colors)
    {
    }

    /// <inheritdoc/>
    public int Count => _colors.Length;

    /// <inheritdoc/>
    public Color this[int index] => _colors[index];

    /// <inheritdoc/>
    public IEnumerator<Color> GetEnumerator() => ((IEnumerable<Color>)_colors).GetEnumerator();

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => _colors.GetEnumerator();

    /// <summary>
    /// Parses a comma-, semicolon-, or whitespace-delimited list of Avalonia colors into a palette.
    /// </summary>
    public static MermaidColorPalette Parse(string text)
    {
        if (!TryParse(text, out var palette) || palette is null)
        {
            throw new FormatException($"Invalid color palette string: '{text}'.");
        }

        return palette;
    }

    /// <summary>
    /// Attempts to parse a comma-, semicolon-, or whitespace-delimited list of Avalonia colors into a palette.
    /// </summary>
    public static bool TryParse(string? text, out MermaidColorPalette? palette)
    {
        palette = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split([',', ';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        var colors = new Color[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!Color.TryParse(parts[i], out var color))
            {
                return false;
            }

            colors[i] = color;
        }

        palette = new MermaidColorPalette(colors);
        return true;
    }

    /// <inheritdoc/>
    public override string ToString() => string.Join(", ", _colors.Select(static c => $"#{c.ToUInt32():X8}"));
}

/// <summary>
/// Converts comma- or whitespace-separated XAML color lists into <see cref="MermaidColorPalette"/> instances.
/// </summary>
public sealed class MermaidColorPaletteTypeConverter : TypeConverter
{
    /// <inheritdoc/>
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) =>
        sourceType == typeof(string) || typeof(IEnumerable<Color>).IsAssignableFrom(sourceType) || base.CanConvertFrom(context, sourceType);

    /// <inheritdoc/>
    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) => value switch
    {
        string text => MermaidColorPalette.Parse(text),
        IEnumerable<Color> colors => new MermaidColorPalette(colors),
        _ => base.ConvertFrom(context, culture, value)
    };
}
