using System.Diagnostics.CodeAnalysis;
using Avalonia.Media;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Thread-safe weak-reference decoded image cache that shares live or recently collected
/// <see cref="IImage"/> instances without retaining unmanaged bitmap memory after controls are freed.
/// </summary>
public sealed class WeakDecodedImageCache : IDecodedImageCache
{
    private const int PruneInterval = 64;

    /// <summary>
    /// Gets a shared <see cref="WeakDecodedImageCache"/> instance.
    /// </summary>
    public static WeakDecodedImageCache Shared { get; } = new();

#if NET10_0_OR_GREATER
    private readonly Lock _lock = new();
#else
    private readonly object _lock = new();
#endif

    private readonly Dictionary<Uri, WeakEntry> _entries = new();
    private int _writesSincePrune;

    /// <inheritdoc />
    public bool TryGet(Uri uri, [NotNullWhen(true)] out IImage? image)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_lock)
        {
            if (!_entries.TryGetValue(uri, out var entry))
            {
                image = null;
                return false;
            }

            if ((entry.ExpiresAt is { } expiresAt && expiresAt <= now) ||
                !entry.Reference.TryGetTarget(out var target))
            {
                _entries.Remove(uri);
                image = null;
                return false;
            }

            image = target;
            return true;
        }
    }

    /// <inheritdoc />
    public void Set(Uri uri, IImage image, DateTimeOffset? expiresAt = null)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_lock)
        {
            _entries[uri] = new WeakEntry(new WeakReference<IImage>(image), expiresAt);
            _writesSincePrune++;
            if (_writesSincePrune >= PruneInterval)
            {
                _writesSincePrune = 0;
                PruneDeadEntriesLocked(now);
            }
        }
    }

    /// <inheritdoc />
    public void Remove(Uri uri)
    {
        lock (_lock)
        {
            _entries.Remove(uri);
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        lock (_lock)
        {
            _entries.Clear();
            _writesSincePrune = 0;
        }
    }

    private void PruneDeadEntriesLocked(DateTimeOffset now)
    {
        List<Uri>? deadKeys = null;
        foreach (var (key, entry) in _entries)
        {
            if ((entry.ExpiresAt is { } expiresAt && expiresAt <= now) || !entry.Reference.TryGetTarget(out _))
            {
                deadKeys ??= new List<Uri>();
                deadKeys.Add(key);
            }
        }

        if (deadKeys is null) return;
        foreach (var key in deadKeys)
        {
            _entries.Remove(key);
        }
    }

    private readonly record struct WeakEntry(WeakReference<IImage> Reference, DateTimeOffset? ExpiresAt);
}
