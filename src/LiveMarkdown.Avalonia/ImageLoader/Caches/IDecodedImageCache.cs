using System.Diagnostics.CodeAnalysis;
using Avalonia.Media;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Represents an in-memory level-1 cache storing already decoded <see cref="IImage"/> instances
/// so virtualized or repeated image controls can resolve them synchronously on the UI thread.
/// </summary>
/// <remarks>
/// <para>
/// Unlike <see cref="AsyncImageLoaderCache"/> (the level-2 asynchronous cache that stores raw encoded bytes and
/// HTTP validation metadata via <see cref="AsyncImageLoader.CacheProperty"/> / <see cref="AsyncImageLoader.DefaultCache"/>),
/// <see cref="IDecodedImageCache"/> caches decoded UI-ready <see cref="IImage"/> objects via
/// <see cref="AsyncImageLoader.DecodedCacheProperty"/> / <see cref="AsyncImageLoader.DefaultDecodedCache"/>
/// to avoid thread hops and redundant decoding.
/// </para>
/// <para>
/// Implementations must be thread-safe: <see cref="TryGet"/> and <see cref="Remove"/> may be
/// called synchronously from the UI thread, while <see cref="Set"/> is called from background
/// worker threads after decoding finishes. Implementations should not dispose evicted
/// <see cref="IImage"/> instances because active UI controls may still reference them.
/// </para>
/// </remarks>
public interface IDecodedImageCache
{
    /// <summary>
    /// Attempts to retrieve a cached decoded image for the specified URI.
    /// </summary>
    /// <param name="uri">The image source URI.</param>
    /// <param name="image">When this method returns <see langword="true"/>, contains the cached image.</param>
    /// <returns><see langword="true"/> if a non-expired cached image was found; otherwise, <see langword="false"/>.</returns>
    bool TryGet(Uri uri, [NotNullWhen(true)] out IImage? image);

    /// <summary>
    /// Stores or updates a decoded image for the specified URI.
    /// </summary>
    /// <param name="uri">The image source URI.</param>
    /// <param name="image">The decoded image to cache.</param>
    /// <param name="expiresAt">Optional UTC expiration timestamp after which the entry should no longer be served.</param>
    void Set(Uri uri, IImage image, DateTimeOffset? expiresAt = null);

    /// <summary>
    /// Removes any cached entry associated with the specified URI.
    /// </summary>
    /// <param name="uri">The image source URI to remove.</param>
    void Remove(Uri uri);

    /// <summary>
    /// Removes all entries from the cache.
    /// </summary>
    void Clear();
}
