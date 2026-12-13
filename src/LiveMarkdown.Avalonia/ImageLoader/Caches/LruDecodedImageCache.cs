using System.Diagnostics.CodeAnalysis;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Thread-safe strong-reference LRU cache bounded by estimated decoded image byte size.
/// Ideal for heavily virtualized feeds that need guaranteed zero-flicker synchronous scroll-back hits.
/// </summary>
public sealed class LruDecodedImageCache : IDecodedImageCache
{
    /// <summary>
    /// Default memory budget in bytes (64 MiB).
    /// </summary>
    public const long DefaultMaxSizeBytes = 64L * 1024L * 1024L;

    private const long MinimumEstimatedBytes = 4096L;

    /// <summary>
    /// Gets a shared <see cref="LruDecodedImageCache"/> instance configured with <see cref="DefaultMaxSizeBytes"/>.
    /// </summary>
    public static LruDecodedImageCache Shared { get; } = new();

#if NET10_0_OR_GREATER
    private readonly Lock _lock = new();
#else
    private readonly object _lock = new();
#endif

    private readonly Dictionary<Uri, LinkedListNode<CacheEntry>> _map = new();
    private readonly LinkedList<CacheEntry> _lru = new();
    private long _maxSizeBytes;
    private long _totalBytes;

    /// <summary>
    /// Initializes a new <see cref="LruDecodedImageCache"/> instance.
    /// </summary>
    /// <param name="maxSizeBytes">
    /// Maximum total estimated byte budget. Values less than or equal to 0 disable caching and clear existing entries.
    /// </param>
    public LruDecodedImageCache(long maxSizeBytes = DefaultMaxSizeBytes)
    {
        _maxSizeBytes = maxSizeBytes;
    }

    /// <summary>
    /// Gets or sets the maximum total estimated byte budget of cached images.
    /// Setting a value less than or equal to 0 clears the cache and disables storing new entries.
    /// </summary>
    public long MaxSizeBytes
    {
        get
        {
            lock (_lock)
            {
                return _maxSizeBytes;
            }
        }
        set
        {
            lock (_lock)
            {
                _maxSizeBytes = value;
                TrimLocked();
            }
        }
    }

    /// <inheritdoc />
    public bool TryGet(Uri uri, [NotNullWhen(true)] out IImage? image)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_lock)
        {
            if (_maxSizeBytes <= 0 || !_map.TryGetValue(uri, out var node))
            {
                image = null;
                return false;
            }

            if (node.Value.ExpiresAt is { } expiresAt && expiresAt <= now)
            {
                _map.Remove(uri);
                _lru.Remove(node);
                _totalBytes -= node.Value.EstimatedBytes;
                image = null;
                return false;
            }

            _lru.Remove(node);
            _lru.AddFirst(node);
            image = node.Value.Image;
            return true;
        }
    }

    /// <inheritdoc />
    public void Set(Uri uri, IImage image, DateTimeOffset? expiresAt = null)
    {
        var estimatedBytes = EstimateBytes(image);

        lock (_lock)
        {
            if (_maxSizeBytes <= 0 || estimatedBytes > _maxSizeBytes)
            {
                if (_map.Remove(uri, out var staleNode))
                {
                    _lru.Remove(staleNode);
                    _totalBytes -= staleNode.Value.EstimatedBytes;
                }

                return;
            }

            var entry = new CacheEntry(uri, image, estimatedBytes, expiresAt);
            if (_map.TryGetValue(uri, out var existingNode))
            {
                _totalBytes -= existingNode.Value.EstimatedBytes;
                existingNode.Value = entry;
                _lru.Remove(existingNode);
                _lru.AddFirst(existingNode);
            }
            else
            {
                var node = new LinkedListNode<CacheEntry>(entry);
                _map.Add(uri, node);
                _lru.AddFirst(node);
            }

            _totalBytes += estimatedBytes;
            TrimLocked();
        }
    }

    /// <inheritdoc />
    public void Remove(Uri uri)
    {
        lock (_lock)
        {
            if (!_map.Remove(uri, out var node))
            {
                return;
            }

            _lru.Remove(node);
            _totalBytes -= node.Value.EstimatedBytes;
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        lock (_lock)
        {
            _map.Clear();
            _lru.Clear();
            _totalBytes = 0;
        }
    }

    private void TrimLocked()
    {
        if (_maxSizeBytes <= 0)
        {
            _map.Clear();
            _lru.Clear();
            _totalBytes = 0;
            return;
        }

        while (_totalBytes > _maxSizeBytes && _lru.Last is { } last)
        {
            _lru.RemoveLast();
            _map.Remove(last.Value.Uri);
            _totalBytes -= last.Value.EstimatedBytes;
            // Never dispose evicted images because live Image controls may still reference them.
        }
    }

    private static long EstimateBytes(IImage image) => image is Bitmap bitmap
        ? Math.Max(MinimumEstimatedBytes, (long)bitmap.PixelSize.Width * bitmap.PixelSize.Height * 4L)
        : MinimumEstimatedBytes;

    private readonly record struct CacheEntry(
        Uri Uri,
        IImage Image,
        long EstimatedBytes,
        DateTimeOffset? ExpiresAt
    );
}
