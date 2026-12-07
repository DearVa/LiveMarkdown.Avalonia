using Avalonia.Media;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Represents a syntax-highlighted token produced by <see cref="SyntaxHighlighting"/>.
/// </summary>
/// <param name="StartIndex">The zero-based start character index within the source line.</param>
/// <param name="Length">The token character length within the source line.</param>
/// <param name="Foreground">The resolved foreground brush, if any.</param>
/// <param name="Background">The resolved background brush, if any.</param>
/// <param name="FontWeight">The resolved font weight.</param>
/// <param name="FontStyle">The resolved font style.</param>
/// <param name="IsUnderlined">Whether the token should be underlined.</param>
/// <param name="IsStrikethrough">Whether the token should have a strikethrough decoration.</param>
public readonly record struct HighlightedToken(
    int StartIndex,
    int Length,
    IBrush? Foreground,
    IBrush? Background,
    FontWeight FontWeight,
    FontStyle FontStyle,
    bool IsUnderlined,
    bool IsStrikethrough);

/// <summary>
/// Represents one syntax-highlighted line of source code.
/// </summary>
public sealed class HighlightedLine
{
    /// <summary>
    /// Gets the raw source text of the line.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the styled tokens extracted for the line.
    /// </summary>
    public IReadOnlyList<HighlightedToken> Tokens { get; }

    /// <summary>
    /// Initializes a new <see cref="HighlightedLine"/> instance.
    /// </summary>
    /// <param name="text">The raw line text.</param>
    /// <param name="tokens">The styled tokens for the line.</param>
    public HighlightedLine(string text, IReadOnlyList<HighlightedToken> tokens)
    {
        Text = text ?? throw new ArgumentNullException(nameof(text));
        Tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
    }
}

/// <summary>
/// Represents an immutable, thread-safe syntax-highlighting result that can be created off the UI thread
/// and later applied to <see cref="CodeBlock.Inlines"/> via <see cref="SyntaxHighlighting.Apply"/> or <see cref="CodeBlock.ApplyHighlightedCode"/>.
/// </summary>
public sealed class HighlightedCode
{
    /// <summary>
    /// Gets the language identifier used to tokenize this code block.
    /// </summary>
    public string Language { get; }

    /// <summary>
    /// Gets the syntax-highlighted lines in document order.
    /// </summary>
    public IReadOnlyList<HighlightedLine> Lines { get; }

    /// <summary>
    /// Initializes a new <see cref="HighlightedCode"/> instance.
    /// </summary>
    /// <param name="language">The normalized language identifier.</param>
    /// <param name="lines">The highlighted lines.</param>
    public HighlightedCode(string language, IReadOnlyList<HighlightedLine> lines)
    {
        Language = language ?? throw new ArgumentNullException(nameof(language));
        Lines = lines ?? throw new ArgumentNullException(nameof(lines));
    }
}
