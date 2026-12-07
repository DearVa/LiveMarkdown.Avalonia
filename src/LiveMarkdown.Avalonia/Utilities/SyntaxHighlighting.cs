using System.Collections.Concurrent;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Types;
using TextMateSharp.Registry;
using TextMateSharp.Themes;
using FontStyle = Avalonia.Media.FontStyle;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Handles syntax highlighting for source code using TextMateSharp
/// and renders it into an Avalonia InlineCollection.
/// </summary>
public sealed class SyntaxHighlighting
{
    /// <summary>
    /// The axaml class name used to mark formatted runs.
    /// </summary>
    public const string FormattedClassName = "formatted";

    /// <summary>
    /// Checks if a Run has already been formatted.
    /// </summary>
    /// <param name="run"></param>
    /// <returns></returns>
    public static bool IsRunFormatted(Run run) => run.Classes.Contains(FormattedClassName);

    private static readonly Lazy<(RegistryOptions Options, Registry Registry)> RegistryState = new(
        static () =>
        {
            // We only need to get a Registry from it, so the ThemeName here is not used
            // for syntax highlighting. This ensures that grammars are loaded only once
            // and shared across SyntaxHighlighting instances.
            var options = new RegistryOptions(default);
            return (options, new Registry(options));
        },
        LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly StringComparer CustomThemeNameComparer = StringComparer.Ordinal;
    private static readonly Dictionary<string, CustomThemeRegistration> CustomThemeRegistrations = new(CustomThemeNameComparer);
    private static readonly Dictionary<ThemeName, Lazy<ThemeCacheEntry>> BuiltInThemeCache = [];
    private static readonly Dictionary<string, WeakReference<SyntaxHighlighting>> LanguageCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> LoadedLanguages = new(StringComparer.OrdinalIgnoreCase);

#if NET10_0_OR_GREATER
    private static readonly Lock ThemeCacheLock = new();
    private readonly Lock _grammarLock = new();
#else
    private static readonly object ThemeCacheLock = new();
    private readonly object _grammarLock = new();
#endif

    private readonly string _languageName;
    private readonly IGrammar? _grammar;

    /// <summary>
    /// Registers or replaces a custom TextMate theme.
    /// Custom theme names are kept separate from the built-in <see cref="ThemeName"/> values.
    /// </summary>
    /// <param name="name">The name used by <see cref="CodeBlock.CustomColorTheme"/>.</param>
    /// <param name="theme">The raw TextMate theme.</param>
    /// <exception cref="ArgumentException">Thrown when the name is empty or conflicts with a built-in theme name.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="theme"/> is null.</exception>
    public static void RegisterCustomTheme(string name, IRawTheme theme)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(theme);

        if (Enum.GetNames<ThemeName>().Any(builtInName => CustomThemeNameComparer.Equals(builtInName, name)))
        {
            throw new ArgumentException($"The custom theme name '{name}' conflicts with a built-in theme.", nameof(name));
        }

        lock (ThemeCacheLock)
        {
            var rawThemes = CustomThemeRegistrations.ToDictionary(
                static pair => pair.Key,
                static pair => pair.Value.RawTheme,
                CustomThemeNameComparer);
            rawThemes[name] = theme;

            // Recreate registrations with one immutable include snapshot. This also
            // invalidates dependants when a theme included by another custom theme changes.
            CustomThemeRegistrations.Clear();
            foreach (var pair in rawThemes)
            {
                CustomThemeRegistrations.Add(
                    pair.Key,
                    new CustomThemeRegistration(pair.Value, rawThemes));
            }
        }
    }

    /// <summary>
    /// Removes a previously registered custom theme and invalidates its parsed cache.
    /// </summary>
    /// <param name="name">The registered custom theme name.</param>
    /// <returns><see langword="true"/> if a theme was removed; otherwise <see langword="false"/>.</returns>
    public static bool UnregisterCustomTheme(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        lock (ThemeCacheLock)
        {
            if (!CustomThemeRegistrations.Remove(name)) return false;

            var rawThemes = CustomThemeRegistrations.ToDictionary(
                static pair => pair.Key,
                static pair => pair.Value.RawTheme,
                CustomThemeNameComparer);

            CustomThemeRegistrations.Clear();
            foreach (var pair in rawThemes)
            {
                CustomThemeRegistrations.Add(pair.Key, new CustomThemeRegistration(pair.Value, rawThemes));
            }
            return true;
        }
    }

    /// <summary>
    /// Returns whether the grammar for <paramref name="languageName"/> and the resolved theme are already cached in memory.
    /// Calling this method never triggers lazy registry, grammar, or theme loading.
    /// </summary>
    /// <param name="languageName">The language identifier.</param>
    /// <param name="themeName">The built-in fallback theme.</param>
    /// <param name="customThemeName">An optional registered custom theme name.</param>
    /// <returns><see langword="true"/> when both the language lookup and target theme are already cached.</returns>
    public static bool IsWarm(string languageName, ThemeName themeName = ThemeName.DarkPlus, string? customThemeName = null)
    {
        if (string.IsNullOrWhiteSpace(languageName) || !RegistryState.IsValueCreated)
        {
            return false;
        }

        var normalizedLanguage = NormalizeLanguageName(languageName);
        lock (LanguageCache)
        {
            if (!LoadedLanguages.Contains(normalizedLanguage))
            {
                return false;
            }
        }

        lock (ThemeCacheLock)
        {
            if (!string.IsNullOrWhiteSpace(customThemeName) &&
                CustomThemeRegistrations.TryGetValue(customThemeName, out var customRegistration))
            {
                return customRegistration.Cache.IsValueCreated;
            }

            return BuiltInThemeCache.TryGetValue(themeName, out var builtInCache) && builtInCache.IsValueCreated;
        }
    }

    /// <summary>
    /// Pre-loads the shared TextMate registry and parses the specified theme. Safe to call on any thread.
    /// </summary>
    /// <param name="themeName">The built-in fallback theme to cache.</param>
    /// <param name="customThemeName">An optional registered custom theme name to cache instead.</param>
    public static void WarmUp(ThemeName themeName = ThemeName.DarkPlus, string? customThemeName = null)
    {
        _ = RegistryState.Value;
        _ = ResolveTheme(themeName, customThemeName);
    }

    /// <summary>
    /// Pre-loads the shared TextMate registry, the resolved theme, and the grammar for <paramref name="languageName"/>.
    /// Safe to call on any thread.
    /// </summary>
    /// <param name="languageName">The language identifier to preload.</param>
    /// <param name="themeName">The built-in fallback theme to cache.</param>
    /// <param name="customThemeName">An optional registered custom theme name to cache instead.</param>
    public static void WarmUp(string languageName, ThemeName themeName = ThemeName.DarkPlus, string? customThemeName = null)
    {
        ArgumentNullException.ThrowIfNull(languageName);
        WarmUp(themeName, customThemeName);
        if (!string.IsNullOrWhiteSpace(languageName))
        {
            _ = Create(languageName);
        }
    }

    /// <summary>
    /// Creates or retrieves a cached SyntaxHighlighting instance for the specified language.
    /// </summary>
    /// <param name="languageName"></param>
    /// <returns></returns>
    public static SyntaxHighlighting Create(string languageName)
    {
        ArgumentNullException.ThrowIfNull(languageName);
        var normalizedLanguage = NormalizeLanguageName(languageName);
        lock (LanguageCache)
        {
            if (LanguageCache.TryGetValue(normalizedLanguage, out var weakRef) && weakRef.TryGetTarget(out var cached))
            {
                LoadedLanguages.Add(normalizedLanguage);
                return cached;
            }

            var instance = new SyntaxHighlighting(normalizedLanguage);
            LanguageCache[normalizedLanguage] = new WeakReference<SyntaxHighlighting>(instance);
            LoadedLanguages.Add(normalizedLanguage);
            return instance;
        }
    }

    private static string NormalizeLanguageName(string languageName) => languageName.Trim().ToLowerInvariant();

    private static ThemeCacheEntry GetBuiltInThemeCacheEntry(ThemeName themeName)
    {
        Lazy<ThemeCacheEntry>? cache;
        lock (ThemeCacheLock)
        {
            if (!BuiltInThemeCache.TryGetValue(themeName, out cache))
            {
                cache = new Lazy<ThemeCacheEntry>(
                    () =>
                    {
                        var options = RegistryState.Value.Options;
                        return new ThemeCacheEntry(options.LoadTheme(themeName), new ThemeRegistryOptions(options, EmptyCustomThemes));
                    },
                    LazyThreadSafetyMode.ExecutionAndPublication);
                BuiltInThemeCache.Add(themeName, cache);
            }
        }

        return cache.Value;
    }

    private static ThemeCacheEntry ResolveTheme(ThemeName fallbackThemeName, string? customThemeName)
    {
        if (!string.IsNullOrWhiteSpace(customThemeName))
        {
            CustomThemeRegistration? registration;

            lock (ThemeCacheLock)
            {
                CustomThemeRegistrations.TryGetValue(customThemeName, out registration);
            }

            if (registration is not null) return registration.Cache.Value;
        }

        return GetBuiltInThemeCacheEntry(fallbackThemeName);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SyntaxHighlighting"/> class.
    /// </summary>
    /// <param name="languageName"></param>
    private SyntaxHighlighting(string languageName)
    {
        _languageName = languageName;
        var (options, registry) = RegistryState.Value;
        var scopeName = options.GetScopeByLanguageId(languageName) ?? options.GetScopeByExtension('.' + languageName);
        if (scopeName == null) return;

        _grammar = registry.LoadGrammar(scopeName);
    }

    /// <summary>
    /// Tokenizes <paramref name="code"/> and resolves theme styles into an immutable <see cref="HighlightedCode"/>.
    /// Safe to call from any thread.
    /// </summary>
    /// <param name="code">The source code string to tokenize.</param>
    /// <param name="themeName">The built-in fallback theme.</param>
    /// <param name="customThemeName">An optional registered custom theme name.</param>
    /// <returns>An immutable syntax-highlighted result ready to apply on the UI thread.</returns>
    public HighlightedCode Highlight(string code, ThemeName themeName = ThemeName.DarkPlus, string? customThemeName = null)
    {
        ArgumentNullException.ThrowIfNull(code);

        var splitLines = code.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);
        var resultLines = new HighlightedLine[splitLines.Length];
        if (_grammar is null)
        {
            for (var i = 0; i < splitLines.Length; i++)
            {
                resultLines[i] = new HighlightedLine(splitLines[i], []);
            }

            return new HighlightedCode(_languageName, resultLines);
        }

        var theme = ResolveTheme(themeName, customThemeName);
        lock (_grammarLock)
        {
            IStateStack? ruleStack = null;
            for (var i = 0; i < splitLines.Length; i++)
            {
                var line = splitLines[i];
                var tokenized = _grammar.TokenizeLine(line, ruleStack, TimeSpan.MaxValue);
                ruleStack = tokenized.RuleStack;

                var tokens = new HighlightedToken[tokenized.Tokens.Length];
                for (var t = 0; t < tokenized.Tokens.Length; t++)
                {
                    var token = tokenized.Tokens[t];
                    var start = Math.Clamp(token.StartIndex, 0, line.Length);
                    var length = Math.Clamp(token.EndIndex - start, 0, line.Length - start);
                    tokens[t] = MatchTokenStyle(start, length, token.Scopes, theme);
                }

                resultLines[i] = new HighlightedLine(line, tokens);
            }
        }

        return new HighlightedCode(_languageName, resultLines);
    }

    /// <summary>
    /// Applies a precomputed <see cref="HighlightedCode"/> result into an <see cref="InlineCollection"/> on the UI thread.
    /// </summary>
    /// <param name="inlines">The target inline collection to populate.</param>
    /// <param name="highlighted">The precomputed highlighted result.</param>
    public static void Apply(InlineCollection inlines, HighlightedCode highlighted)
    {
        ArgumentNullException.ThrowIfNull(inlines);
        ArgumentNullException.ThrowIfNull(highlighted);

        inlines.Clear();
        var lines = highlighted.Lines;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Tokens.Count == 0)
            {
                inlines.Add(new Run(line.Text));
            }
            else if (line.Tokens.Count == 1)
            {
                var token = line.Tokens[0];
                var run = new Run(ExtractSlice(line.Text, token));
                ApplyTokenStyle(run, token);
                inlines.Add(run);
            }
            else
            {
                var span = new Span();
                for (var t = 0; t < line.Tokens.Count; t++)
                {
                    var token = line.Tokens[t];
                    var run = new Run(ExtractSlice(line.Text, token));
                    ApplyTokenStyle(run, token);
                    span.Inlines.Add(run);
                }

                inlines.Add(span);
            }

            if (i < lines.Count - 1)
            {
                inlines.Add(new LineBreak());
            }
        }
    }

    /// <summary>
    /// Formats the source code and populates the InlineCollection with styled runs.
    /// </summary>
    /// <param name="inlines">The inlines containing the source code.</param>
    /// <param name="themeName">The built-in fallback theme.</param>
    /// <param name="customThemeName">An optional registered custom theme name.</param>
    public void FormatInlines(InlineCollection inlines, ThemeName themeName = ThemeName.DarkPlus, string? customThemeName = null)
    {
        if (_grammar is null) return;

        var theme = ResolveTheme(themeName, customThemeName);
        lock (_grammarLock)
        {
            IStateStack? ruleStack = null;

            // Tokenize each line of the source code.
            for (var i = 0; i < inlines.Count; i++)
            {
                if (inlines[i] is not Run { Text: { } line } run) continue;
                if (IsRunFormatted(run)) continue;

                var result = _grammar.TokenizeLine(line, ruleStack, TimeSpan.MaxValue);
                ruleStack = result.RuleStack;

                if (result.Tokens.Length == 1)
                {
                    StyleRun(run, result.Tokens[0].Scopes, theme);
                }
                else
                {
                    // Create and style a Run for each token.
                    Span span;
                    inlines[i] = span = new Span();
                    foreach (var token in result.Tokens)
                    {
                        var text = line.Substring(token.StartIndex, Math.Min(token.EndIndex - token.StartIndex, line.Length - token.StartIndex));
                        run = new Run(text);
                        StyleRun(run, token.Scopes, theme);
                        span.Inlines.Add(run);
                    }
                }
            }
        }
    }

    private static string ExtractSlice(string line, in HighlightedToken token)
    {
        var start = Math.Clamp(token.StartIndex, 0, line.Length);
        var length = Math.Clamp(token.Length, 0, line.Length - start);
        return line.Substring(start, length);
    }

    private static HighlightedToken MatchTokenStyle(int startIndex, int length, IList<string> scopes, ThemeCacheEntry theme)
    {
        var themeRules = theme.Theme.Match(scopes);

        var foregroundId = -1;
        var backgroundId = -1;
        var fontStyle = TextMateSharp.Themes.FontStyle.NotSet;

        foreach (var themeRule in themeRules)
        {
            if (foregroundId == -1 && themeRule.foreground > 0)
                foregroundId = themeRule.foreground;

            if (backgroundId == -1 && themeRule.background > 0)
                backgroundId = themeRule.background;

            if (fontStyle == TextMateSharp.Themes.FontStyle.NotSet && themeRule.fontStyle > 0)
                fontStyle = themeRule.fontStyle;
        }

        return new HighlightedToken(
            startIndex,
            length,
            theme.GetBrush(foregroundId),
            theme.GetBrush(backgroundId),
            fontStyle != TextMateSharp.Themes.FontStyle.NotSet && (fontStyle & TextMateSharp.Themes.FontStyle.Bold) != 0
                ? FontWeight.Bold
                : FontWeight.Normal,
            fontStyle != TextMateSharp.Themes.FontStyle.NotSet && (fontStyle & TextMateSharp.Themes.FontStyle.Italic) != 0
                ? FontStyle.Italic
                : FontStyle.Normal,
            fontStyle != TextMateSharp.Themes.FontStyle.NotSet && (fontStyle & TextMateSharp.Themes.FontStyle.Underline) != 0,
            fontStyle != TextMateSharp.Themes.FontStyle.NotSet && (fontStyle & TextMateSharp.Themes.FontStyle.Strikethrough) != 0);
    }

    private static void ApplyTokenStyle(Run run, in HighlightedToken token)
    {
        if (!IsRunFormatted(run)) run.Classes.Add(FormattedClassName);
        if (token.Foreground is not null) run.Foreground = token.Foreground;
        if (token.Background is not null) run.Background = token.Background;
        if (token.FontStyle != FontStyle.Normal) run.FontStyle = token.FontStyle;
        if (token.FontWeight != FontWeight.Normal) run.FontWeight = token.FontWeight;
        if (token.IsUnderlined) ApplyDecoration(run, TextDecorations.Underline);
        if (token.IsStrikethrough) ApplyDecoration(run, TextDecorations.Strikethrough);
    }

    private static void ApplyDecoration(Run run, TextDecorationCollection decorations)
    {
        if (run.TextDecorations is null)
        {
            run.TextDecorations = decorations;
        }
        else
        {
            run.TextDecorations.AddRange(decorations);
        }
    }

    /// <summary>
    /// Applies styling to a Run based on the token's scopes and the current theme.
    /// </summary>
    /// <param name="run">The Run to style.</param>
    /// <param name="scopes">The scopes associated with the token.</param>
    /// <param name="theme">The resolved theme to use for styling.</param>
    private static void StyleRun(Run run, IList<string> scopes, ThemeCacheEntry theme)
    {
        ApplyTokenStyle(run, MatchTokenStyle(0, 0, scopes, theme));
    }

    private static readonly IReadOnlyDictionary<string, IRawTheme> EmptyCustomThemes =
        new Dictionary<string, IRawTheme>(CustomThemeNameComparer);

    /// <summary>
    /// A cached, parsed TextMate theme and its immutable brush cache.
    /// </summary>
    private sealed class ThemeCacheEntry(IRawTheme rawTheme, IRegistryOptions registryOptions)
    {
        public Theme Theme { get; } = Theme.CreateFromRawTheme(rawTheme, registryOptions);

        private readonly ConcurrentDictionary<int, IBrush> _colorBrushCache = new();

        public IBrush? GetBrush(int colorId)
        {
            if (colorId <= 0) return null;

            if (_colorBrushCache.TryGetValue(colorId, out var cachedBrush))
                return cachedBrush;

            var colorString = Theme.GetColor(colorId);
            if (!Color.TryParse(colorString, out var color)) return null;

            return _colorBrushCache.GetOrAdd(colorId, static (_, parsedColor) => new ImmutableSolidColorBrush(parsedColor), color);
        }
    }

    private sealed class CustomThemeRegistration(IRawTheme rawTheme, IReadOnlyDictionary<string, IRawTheme> customThemes)
    {
        public IRawTheme RawTheme { get; } = rawTheme;

        public Lazy<ThemeCacheEntry> Cache { get; } = new(
            () =>
            {
                var options = RegistryState.Value.Options;
                return new ThemeCacheEntry(rawTheme, new ThemeRegistryOptions(options, customThemes));
            },
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    private sealed class ThemeRegistryOptions(IRegistryOptions fallback, IReadOnlyDictionary<string, IRawTheme> customThemes) : IRegistryOptions
    {
        public IRawTheme GetTheme(string scopeName)
        {
            return customThemes.TryGetValue(scopeName, out var theme) ? theme : fallback.GetTheme(scopeName);
        }

        public IRawGrammar GetGrammar(string scopeName) => fallback.GetGrammar(scopeName);

        public ICollection<string> GetInjections(string scopeName) => fallback.GetInjections(scopeName);

        public IRawTheme GetDefaultTheme() => fallback.GetDefaultTheme();
    }
}
