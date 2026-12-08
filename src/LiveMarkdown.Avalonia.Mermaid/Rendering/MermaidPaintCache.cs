using System.Collections.Concurrent;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Dash patterns used by cached native Mermaid pens.
/// </summary>
internal enum MermaidDashKind
{
    Solid,
    Dashed,
    ShortDashed,
    Dotted
}

/// <summary>
/// Provides bounded caches of immutable brushes, pens, and shared color helpers for Mermaid renderers.
/// </summary>
internal static class MermaidPaintCache
{
    private const int MaxCacheEntries = 512;

    /// <summary>
    /// Default 12-color categorical palette aligned with Mermaider's Tableau-derived palette.
    /// </summary>
    public static readonly IReadOnlyList<Color> DefaultDataPalette =
    [
        Color.Parse("#4e79a7"), Color.Parse("#f28e2b"), Color.Parse("#e15759"), Color.Parse("#76b7b2"),
        Color.Parse("#59a14f"), Color.Parse("#edc948"), Color.Parse("#b07aa1"), Color.Parse("#ff9da7"),
        Color.Parse("#9c755f"), Color.Parse("#bab0ac"), Color.Parse("#6b9ac4"), Color.Parse("#d4a373")
    ];

    public static readonly Color SuccessColor = Color.Parse("#59a14f");
    public static readonly Color WarningColor = Color.Parse("#f28e2b");
    public static readonly Color FailureColor = Color.Parse("#e15759");
    public static readonly Color InfoColor = Color.Parse("#4e79a7");
    public static readonly Color NeutralColor = Color.Parse("#7f8c8d");

    private static readonly IImmutableBrush DarkContrastBrush = new ImmutableSolidColorBrush(Color.Parse("#18181B"));
    private static readonly IImmutableBrush LightContrastBrush = Brushes.White;

    private static readonly ImmutableDashStyle DashedStyle = new([4, 4], 0);
    private static readonly ImmutableDashStyle ShortDashedStyle = new([4, 3], 0);
    private static readonly ImmutableDashStyle DottedStyle = new([2, 3], 0);

    private static readonly ConcurrentDictionary<uint, ImmutableSolidColorBrush> BrushCache = new();
    private static readonly ConcurrentDictionary<PenKey, ImmutablePen> PenCache = new();
    private static readonly ConcurrentDictionary<CustomDashPenKey, ImmutablePen> CustomDashPenCache = new();

    private readonly record struct PenKey(uint Argb, int QuantizedThickness, MermaidDashKind Dash, PenLineCap Cap, PenLineJoin Join);

    private readonly struct CustomDashPenKey : IEquatable<CustomDashPenKey>
    {
        private readonly uint _argb;
        private readonly int _quantizedThickness;
        private readonly PenLineCap _cap;
        private readonly PenLineJoin _join;
        private readonly long[] _dashBits;
        private readonly int _hashCode;

        public CustomDashPenKey(
            uint argb,
            int quantizedThickness,
            PenLineCap cap,
            PenLineJoin join,
            IReadOnlyList<double> dashPattern)
        {
            _argb = argb;
            _quantizedThickness = quantizedThickness;
            _cap = cap;
            _join = join;
            _dashBits = new long[dashPattern.Count];

            var hash = new HashCode();
            hash.Add(argb);
            hash.Add(quantizedThickness);
            hash.Add(cap);
            hash.Add(join);
            hash.Add(_dashBits.Length);

            for (var i = 0; i < dashPattern.Count; i++)
            {
                var bits = BitConverter.DoubleToInt64Bits(dashPattern[i]);
                if (bits == long.MinValue)
                {
                    bits = 0L;
                }

                _dashBits[i] = bits;
                hash.Add(bits);
            }

            _hashCode = hash.ToHashCode();
        }

        public bool Equals(CustomDashPenKey other) =>
            _argb == other._argb &&
            _quantizedThickness == other._quantizedThickness &&
            _cap == other._cap &&
            _join == other._join &&
            _dashBits.AsSpan().SequenceEqual(other._dashBits);

        public override bool Equals(object? obj) => obj is CustomDashPenKey other && Equals(other);

        public override int GetHashCode() => _hashCode;
    }

    public static ImmutableSolidColorBrush GetBrush(Color color)
    {
        var key = ((uint)color.A << 24) | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
        if (BrushCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        if (BrushCache.Count >= MaxCacheEntries)
        {
            BrushCache.Clear();
        }

        var brush = new ImmutableSolidColorBrush(color);
        BrushCache.TryAdd(key, brush);
        return brush;
    }

    public static ImmutableSolidColorBrush GetBrush(Color color, byte alpha) =>
        GetBrush(WithAlpha(color, alpha));

    public static ImmutablePen GetPen(
        Color color,
        double thickness,
        MermaidDashKind dash = MermaidDashKind.Solid,
        PenLineCap cap = PenLineCap.Flat,
        PenLineJoin join = PenLineJoin.Miter)
    {
        var quantized = (int)Math.Round(Math.Max(0.1, thickness) * 100);
        var argb = ((uint)color.A << 24) | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
        var key = new PenKey(argb, quantized, dash, cap, join);
        if (PenCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        if (PenCache.Count >= MaxCacheEntries)
        {
            PenCache.Clear();
        }

        var dashStyle = dash switch
        {
            MermaidDashKind.Dashed => DashedStyle,
            MermaidDashKind.ShortDashed => ShortDashedStyle,
            MermaidDashKind.Dotted => DottedStyle,
            _ => null
        };

        var pen = new ImmutablePen(GetBrush(color), quantized / 100.0, dashStyle, cap, join);
        PenCache.TryAdd(key, pen);
        return pen;
    }

    public static IPen? GetPen(
        IBrush? brush,
        double thickness,
        MermaidDashKind dash = MermaidDashKind.Solid,
        PenLineCap cap = PenLineCap.Flat,
        PenLineJoin join = PenLineJoin.Miter)
    {
        if (brush is null || thickness <= 0)
        {
            return null;
        }

        if (brush is ISolidColorBrush solid)
        {
            return GetPen(solid.Color, thickness, dash, cap, join);
        }

        var dashStyle = dash switch
        {
            MermaidDashKind.Dashed => DashedStyle,
            MermaidDashKind.ShortDashed => ShortDashedStyle,
            MermaidDashKind.Dotted => DottedStyle,
            _ => null
        };
        return new Pen(brush, thickness, dashStyle, cap, join);
    }

    public static ImmutablePen GetPen(
        Color color,
        double thickness,
        IReadOnlyList<double>? dashPattern,
        PenLineCap cap = PenLineCap.Flat,
        PenLineJoin join = PenLineJoin.Miter)
    {
        if (dashPattern is null || dashPattern.Count == 0)
        {
            return GetPen(color, thickness, MermaidDashKind.Solid, cap, join);
        }

        if (dashPattern.Count == 2)
        {
            var a = dashPattern[0];
            var b = dashPattern[1];
            if (Math.Abs(a - 4) < 1e-6 && Math.Abs(b - 4) < 1e-6)
            {
                return GetPen(color, thickness, MermaidDashKind.Dashed, cap, join);
            }

            if (Math.Abs(a - 4) < 1e-6 && Math.Abs(b - 3) < 1e-6)
            {
                return GetPen(color, thickness, MermaidDashKind.ShortDashed, cap, join);
            }

            if (Math.Abs(a - 2) < 1e-6 && Math.Abs(b - 3) < 1e-6)
            {
                return GetPen(color, thickness, MermaidDashKind.Dotted, cap, join);
            }
        }

        var quantized = (int)Math.Round(Math.Max(0.1, thickness) * 100);
        var argb = ((uint)color.A << 24) | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
        var key = new CustomDashPenKey(argb, quantized, cap, join, dashPattern);
        if (CustomDashPenCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        if (CustomDashPenCache.Count >= MaxCacheEntries)
        {
            CustomDashPenCache.Clear();
        }

        var pen = new ImmutablePen(GetBrush(color), quantized / 100.0, new ImmutableDashStyle([.. dashPattern], 0), cap, join);
        CustomDashPenCache.TryAdd(key, pen);
        return pen;
    }

    public static IPen? GetPen(
        IBrush? brush,
        double thickness,
        IReadOnlyList<double>? dashPattern,
        PenLineCap cap = PenLineCap.Flat,
        PenLineJoin join = PenLineJoin.Miter)
    {
        if (brush is null || thickness <= 0)
        {
            return null;
        }

        if (brush is ISolidColorBrush solid)
        {
            return GetPen(solid.Color, thickness, dashPattern, cap, join);
        }

        var dashStyle = dashPattern is { Count: > 0 } ? new ImmutableDashStyle(dashPattern, 0) : null;
        return new Pen(brush, thickness, dashStyle, cap, join);
    }

    public static Color GetPaletteColor(IReadOnlyList<Color>? palette, int index)
    {
        var source = palette is { Count: > 0 } ? palette : DefaultDataPalette;
        var safeIndex = ((index % source.Count) + source.Count) % source.Count;
        return source[safeIndex];
    }

    public static Color WithAlpha(Color color, byte alpha) =>
        new(alpha, color.R, color.G, color.B);

    public static Color GetBrushColor(IBrush? brush, Color fallback) =>
        brush is ISolidColorBrush solid ? solid.Color : fallback;

    public static Color Blend(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return new Color(
            (byte)Math.Round(a.A + (b.A - a.A) * t),
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    public static IBrush GetContrastForeground(Color fill)
    {
        static double Linearize(byte channel)
        {
            var srgb = channel / 255.0;
            return srgb <= 0.03928 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }

        var luminance =
            0.2126 * Linearize(fill.R) +
            0.7152 * Linearize(fill.G) +
            0.0722 * Linearize(fill.B);

        return luminance > 0.36 ? DarkContrastBrush : LightContrastBrush;
    }

    public static IBrush ResolveOpaqueSurfaceBrush(MermaidPresenter presenter)
    {
        if (IsOpaque(presenter.BackgroundBrush))
        {
            return presenter.BackgroundBrush!;
        }

        if (IsOpaque(presenter.EdgeLabelBackground))
        {
            return presenter.EdgeLabelBackground!;
        }

        if (IsOpaque(presenter.NodeFill))
        {
            return presenter.NodeFill!;
        }

        return Brushes.White;

        static bool IsOpaque(IBrush? brush) =>
            brush is not null && (brush is not ISolidColorBrush solid || solid.Color.A > 0);
    }
}
