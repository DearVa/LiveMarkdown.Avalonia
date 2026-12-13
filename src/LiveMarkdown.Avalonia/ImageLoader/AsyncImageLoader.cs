using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Represents the loading state of an <see cref="Image"/> managed by <see cref="AsyncImageLoader"/>.
/// </summary>
public enum AsyncImageLoadState
{
    /// <summary>
    /// No image source is currently assigned.
    /// </summary>
    None,

    /// <summary>
    /// The image is currently being fetched or decoded.
    /// </summary>
    Loading,

    /// <summary>
    /// The image loaded and decoded successfully.
    /// </summary>
    Loaded,

    /// <summary>
    /// The image source was invalid or failed to load or decode.
    /// </summary>
    Failed
}

/// <summary>
/// Asynchronously loads images from a given source URL and caches them.
/// </summary>
public static class AsyncImageLoader
{
    /// <summary>
    /// Attached property for the image load state.
    /// </summary>
    public static readonly AttachedProperty<AsyncImageLoadState> StateProperty =
        AvaloniaProperty.RegisterAttached<Image, Image, AsyncImageLoadState>("State");

    /// <summary>
    /// Sets the current load state for the image.
    /// </summary>
    public static void SetState(Image obj, AsyncImageLoadState value) => obj.SetValue(StateProperty, value);

    /// <summary>
    /// Gets the current load state for the image.
    /// </summary>
    public static AsyncImageLoadState GetState(Image obj) => obj.GetValue(StateProperty);

    /// <summary>
    /// Attached property for the image source URL.
    /// </summary>
    public static readonly AttachedProperty<string?> SourceProperty =
        AvaloniaProperty.RegisterAttached<Image, Image, string?>("Source");

    /// <summary>
    /// Sets the source URL for the image.
    /// </summary>
    public static void SetSource(Image obj, string? value) => obj.SetValue(SourceProperty, value);

    /// <summary>
    /// Gets the source URL for the image.
    /// </summary>
    public static string? GetSource(Image obj) => obj.GetValue(SourceProperty);

    /// <summary>
    /// Attached property for the SizeToContent behavior.
    /// </summary>
    public static readonly AttachedProperty<SizeToContent> SizeToContentProperty =
        AvaloniaProperty.RegisterAttached<Image, Image, SizeToContent>("SizeToContent", SizeToContent.WidthAndHeight);

    /// <summary>
    /// Sets the SizeToContent behavior for the image.
    /// Indicates whether the image should size itself to its content by setting Width and Height.
    /// </summary>
    public static void SetSizeToContent(Image obj, SizeToContent value) => obj.SetValue(SizeToContentProperty, value);

    /// <summary>
    /// Gets the SizeToContent behavior for the image.
    /// </summary>
    public static SizeToContent GetSizeToContent(Image obj) => obj.GetValue(SizeToContentProperty);

    /// <summary>
    /// Attached property for the image cache.
    /// </summary>
    public static readonly AttachedProperty<AsyncImageLoaderCache?> CacheProperty =
        AvaloniaProperty.RegisterAttached<Image, Image, AsyncImageLoaderCache?>("Cache");

    /// <summary>
    /// Sets the cache for the image loader.
    /// You can use one of the built-in caches (convert from string), or implement your own.
    /// built-in caches include: `None`, `Ram`, `File` and `Disk`. Default is `Ram`.
    /// </summary>
    public static void SetCache(Image obj, AsyncImageLoaderCache? value) => obj.SetValue(CacheProperty, value);

    /// <summary>
    /// Gets the cache for the image loader.
    /// </summary>
    public static AsyncImageLoaderCache? GetCache(Image obj) => obj.GetValue(CacheProperty);

    /// <summary>
    /// Gets or sets the default cache used if an Image does not have its own cache set.
    /// </summary>
    public static AsyncImageLoaderCache? DefaultCache { get; set; } = RamBasedAsyncImageLoaderCache.Shared;

    /// <summary>
    /// Attached property for custom image loaders.
    /// </summary>
    public static readonly AttachedProperty<IReadOnlyCollection<AsyncImageLoaderHandler>> HandlersProperty =
        AvaloniaProperty.RegisterAttached<Image, Image, IReadOnlyCollection<AsyncImageLoaderHandler>>(
            "Handlers",
            [
                HttpAsyncImageLoaderHandler.Shared,
                LocalFileAsyncImageLoaderHandler.Shared,
                AvaloniaResourceAsyncImageLoaderHandler.Shared,
                DataUrlAsyncImageLoaderHandler.Shared,
                RawAsyncImageLoaderHandler.Shared
            ]);

    /// <summary>
    /// Sets the custom image loader handlers.
    /// You can add your own handlers to support custom URI schemes.
    /// Default is `Http`, `LocalFile`, `AvaloniaResource`. (HTTP supports redirects and HTTPS)
    /// </summary>
    public static void SetHandlers(Image obj, IReadOnlyCollection<AsyncImageLoaderHandler> value) => obj.SetValue(HandlersProperty, value);

    /// <summary>
    /// Gets the custom image loader handlers.
    /// </summary>
    public static IReadOnlyCollection<AsyncImageLoaderHandler> GetHandlers(Image obj) => obj.GetValue(HandlersProperty);

    /// <summary>
    /// Attached property for image decoders. If null, the DefaultDecoders will be used.
    /// </summary>
    public static readonly AttachedProperty<IReadOnlyCollection<IImageDecoder>?> DecodersProperty =
        AvaloniaProperty.RegisterAttached<Image, Image, IReadOnlyCollection<IImageDecoder>?>("Decoders");

    /// <summary>
    /// Sets the image decoders used to parse the stream into an IImage.
    /// Evaluated in order until one returns a non-null IImage.
    /// </summary>
    public static void SetDecoders(Image obj, IReadOnlyCollection<IImageDecoder>? value) => obj.SetValue(DecodersProperty, value);

    /// <summary>
    /// Gets the image decoders.
    /// </summary>
    public static IReadOnlyCollection<IImageDecoder>? GetDecoders(Image obj) => obj.GetValue(DecodersProperty);

    /// <summary>
    /// Gets or sets the default image decoders used if an Image does not have its own decoders set.
    /// </summary>
    public static IReadOnlyCollection<IImageDecoder> DefaultDecoders { get; set; } = [DefaultBitmapDecoder.Shared];

    /// <summary>
    /// Gets or sets the maximum total estimated byte budget of the in-memory decoded bitmap cache.
    /// Set to 0 or a negative value to disable the decoded bitmap cache. The default is 64 MiB.
    /// </summary>
    public static long MaxDecodedCacheSizeBytes
    {
        get;
        set
        {
            field = value;
            lock (DecodedCacheLock)
            {
                TrimDecodedCacheLocked();
            }
        }
    } = 64L * 1024L * 1024L;

    /// <summary>
    /// Gets or sets the initial cooldown duration for the negative failure cache before
    /// a failed URI is retried. Set to <see cref="TimeSpan.Zero"/> or negative to disable failure caching.
    /// The default is 30 seconds.
    /// </summary>
    public static TimeSpan InitialFailureCooldown { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets or sets the maximum backoff cooldown duration for repeated failures on the same URI.
    /// The default is 5 minutes.
    /// </summary>
    public static TimeSpan MaxFailureCooldown { get; set; } = TimeSpan.FromMinutes(5);

    private const int MaxFailureCacheEntries = 1024;
    private const int MinimumEstimatedBitmapBytes = 1024;

    private static readonly Dictionary<Image, (Task task, CancellationTokenSource cts)> ImageLoadTasks = new();
    private static readonly ConditionalWeakTable<Image, ImageLifecycleState> LifecycleStates = new();

#if NET10_0_OR_GREATER
    private static readonly Lock InFlightLock = new();
#else
    private static readonly object InFlightLock = new();
#endif
    private static readonly Dictionary<FetchKey, InFlightFetch> InFlightFetches = new();

#if NET10_0_OR_GREATER
    private static readonly Lock FailureCacheLock = new();
#else
    private static readonly object FailureCacheLock = new();
#endif
    private static readonly Dictionary<FetchKey, FailureEntry> FailureCache = new();

#if NET10_0_OR_GREATER
    private static readonly Lock DecodedCacheLock = new();
#else
    private static readonly object DecodedCacheLock = new();
#endif
    private static readonly Dictionary<DecodedCacheKey, LinkedListNode<DecodedCacheNode>> DecodedCacheMap = new();
    private static readonly LinkedList<DecodedCacheNode> DecodedCacheLru = new();
    private static long _decodedCacheTotalBytes;

    static AsyncImageLoader()
    {
        SourceProperty.Changed.AddClassHandler<Image>(HandleSourceChanged);
    }

    /// <summary>
    /// Clears any cached failure and decoded bitmap entries for the image's current source
    /// and restarts loading it. Must be called on the UI thread.
    /// </summary>
    /// <param name="image">The target image control to reload.</param>
    public static void Reload(Image image)
    {
        var source = GetSource(image);
        if (Uri.TryCreate(source, UriKind.RelativeOrAbsolute, out var uri))
        {
            ClearFailureCache(uri);
            ClearDecodedCache(uri);
        }

        if (ImageLoadTasks.Remove(image, out var pair))
        {
            pair.cts.Cancel();
        }

        var state = LifecycleStates.GetOrCreateValue(image);
        EnsureLifecycleHooks(image, state);
        state.ResumeOnAttach = false;

        StartLoad(image, source, bypassCaches: true);
    }

    /// <summary>
    /// Clears failure cooldown entries for a specific URI, or for all URIs when <paramref name="uri"/> is null.
    /// </summary>
    /// <param name="uri">The URI to clear from the failure cache, or null to clear all entries.</param>
    public static void ClearFailureCache(Uri? uri = null)
    {
        lock (FailureCacheLock)
        {
            if (uri is null)
            {
                FailureCache.Clear();
                return;
            }

            List<FetchKey>? toRemove = null;
            foreach (var key in FailureCache.Keys)
            {
                if (!key.Uri.Equals(uri)) continue;
                toRemove ??= new List<FetchKey>();
                toRemove.Add(key);
            }

            if (toRemove is null) return;
            foreach (var key in toRemove)
            {
                FailureCache.Remove(key);
            }
        }
    }

    /// <summary>
    /// Clears in-memory decoded bitmap cache entries for a specific URI, or for all URIs when <paramref name="uri"/> is null.
    /// </summary>
    /// <param name="uri">The URI to clear from the decoded cache, or null to clear all entries.</param>
    public static void ClearDecodedCache(Uri? uri = null)
    {
        lock (DecodedCacheLock)
        {
            if (uri is null)
            {
                DecodedCacheMap.Clear();
                DecodedCacheLru.Clear();
                _decodedCacheTotalBytes = 0;
                return;
            }

            List<DecodedCacheKey>? toRemove = null;
            foreach (var key in DecodedCacheMap.Keys)
            {
                if (!key.Uri.Equals(uri)) continue;
                toRemove ??= new List<DecodedCacheKey>();
                toRemove.Add(key);
            }

            if (toRemove is null) return;
            foreach (var key in toRemove)
            {
                if (!DecodedCacheMap.Remove(key, out var node)) continue;
                DecodedCacheLru.Remove(node);
                _decodedCacheTotalBytes -= node.Value.EstimatedBytes;
            }
        }
    }

    private static void HandleSourceChanged(Image sender, AvaloniaPropertyChangedEventArgs args)
    {
        // This method is always called on the UI thread, so we can safely access the UI elements.
        var state = LifecycleStates.GetOrCreateValue(sender);
        EnsureLifecycleHooks(sender, state);
        state.ResumeOnAttach = false;

        if (ImageLoadTasks.Remove(sender, out var pair))
        {
            pair.cts.Cancel();
        }

        StartLoad(sender, args.NewValue as string, bypassCaches: false);
    }

    private static void EnsureLifecycleHooks(Image image, ImageLifecycleState state)
    {
        if (state.IsHooked) return;
        state.IsHooked = true;
        image.DetachedFromVisualTree += HandleImageDetachedFromVisualTree;
        image.AttachedToVisualTree += HandleImageAttachedToVisualTree;
    }

    private static void HandleImageDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is not Image image) return;
        if (!ImageLoadTasks.Remove(image, out var pair)) return;

        pair.cts.Cancel();
        LifecycleStates.GetOrCreateValue(image).ResumeOnAttach = true;
    }

    private static void HandleImageAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is not Image image) return;
        if (!LifecycleStates.TryGetValue(image, out var state) || !state.ResumeOnAttach) return;

        state.ResumeOnAttach = false;
        if (GetState(image) != AsyncImageLoadState.Loading || ImageLoadTasks.ContainsKey(image)) return;

        StartLoad(image, GetSource(image), bypassCaches: false);
    }

    private static void StartLoad(Image sender, string? source, bool bypassCaches)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            sender.Source = null;
            ApplySizeToContent(sender, null);
            SetState(sender, AsyncImageLoadState.None);
            return;
        }

        if (!Uri.TryCreate(source, UriKind.RelativeOrAbsolute, out var uri))
        {
            sender.Source = null;
            ApplySizeToContent(sender, null);
            SetState(sender, AsyncImageLoadState.Failed);
            return;
        }

        var scheme = uri.IsAbsoluteUri ? uri.Scheme : string.Empty;
        var handler = GetHandlers(sender).FirstOrDefault(h => h.SupportedSchemes.Contains(scheme, StringComparer.OrdinalIgnoreCase));
        if (handler is null)
        {
            sender.Source = null;
            ApplySizeToContent(sender, null);
            SetState(sender, AsyncImageLoadState.Failed);
            return;
        }

        var decoders = GetDecoders(sender) ?? DefaultDecoders;
        var cache = GetCache(sender) ?? DefaultCache;
        var fetchKey = new FetchKey(uri, handler, cache);
        var decodedKey = new DecodedCacheKey(uri, handler, cache, decoders);

        if (!bypassCaches)
        {
            if (TryGetDecodedBitmap(decodedKey, DateTimeOffset.UtcNow, out var cachedBitmap))
            {
                sender.Source = cachedBitmap;
                ApplySizeToContent(sender, cachedBitmap);
                SetState(sender, AsyncImageLoadState.Loaded);
                return;
            }

            if (TryIsFailureCached(fetchKey, DateTimeOffset.UtcNow))
            {
                sender.Source = null;
                ApplySizeToContent(sender, null);
                SetState(sender, AsyncImageLoadState.Failed);
                return;
            }
        }

        SetState(sender, AsyncImageLoadState.Loading);
        var newPair = CreateLoadPair(sender, fetchKey, decodedKey, decoders);
        ImageLoadTasks.Add(sender, newPair);
    }

    private static void ApplySizeToContent(Image image, IImage? loadedImage)
    {
        var sizeToContent = GetSizeToContent(image);
        if (sizeToContent == SizeToContent.Manual) return;

        var (imageWidth, imageHeight) = loadedImage switch
        {
            Bitmap bitmap => (bitmap.PixelSize.Width, bitmap.PixelSize.Height),
            not null => (loadedImage.Size.Width, loadedImage.Size.Height),
            _ => (double.NaN, double.NaN)
        };

        if (double.IsSubnormal(imageWidth) || imageWidth <= 1d || double.IsSubnormal(imageHeight) || imageHeight <= 1d)
        {
            image.Width = double.NaN;
            image.Height = double.NaN;
            return;
        }

        var actualWidth = Math.Min(imageWidth, image.MaxWidth);
        var actualHeight = Math.Min(imageHeight, image.MaxHeight);

        var widthRatio = actualWidth / imageWidth;
        var heightRatio = actualHeight / imageHeight;
        var minRatio = Math.Min(widthRatio, heightRatio);
        actualWidth = imageWidth * minRatio;
        actualHeight = imageHeight * minRatio;

        image.Width = sizeToContent.HasFlag(SizeToContent.Width) ? actualWidth : double.NaN;
        image.Height = sizeToContent.HasFlag(SizeToContent.Height) ? actualHeight : double.NaN;
    }

    private static (Task task, CancellationTokenSource cts) CreateLoadPair(
        Image image,
        FetchKey fetchKey,
        DecodedCacheKey decodedKey,
        IReadOnlyCollection<IImageDecoder> decoders)
    {
        var cts = new CancellationTokenSource();
        var inFlight = AcquireInFlightFetch(fetchKey);
        var task = Task.Run(() => LoadAndApplyAsync(image, fetchKey, decodedKey, decoders, inFlight, cts), CancellationToken.None);
        return (task, cts);
    }

    private static InFlightFetch AcquireInFlightFetch(FetchKey fetchKey)
    {
        lock (InFlightLock)
        {
            if (InFlightFetches.TryGetValue(fetchKey, out var existing))
            {
                existing.SubscriberCount++;
                return existing;
            }

            var created = new InFlightFetch(fetchKey);
            InFlightFetches.Add(fetchKey, created);
            return created;
        }
    }

    private static async Task<FetchResult> RunInFlightFetchAsync(FetchKey fetchKey, InFlightFetch inFlight)
    {
        try
        {
            var fetchResult = await FetchBytesAsync(fetchKey.Uri, fetchKey.Handler, fetchKey.Cache, inFlight.SharedCts.Token)
                .ConfigureAwait(false);
            if (fetchResult.Bytes is not { Length: > 0 })
            {
                RecordInFlightFailureOnce(fetchKey, inFlight);
            }

            return fetchResult;
        }
        catch (OperationCanceledException) when (inFlight.SharedCts.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            RecordInFlightFailureOnce(fetchKey, inFlight);
            return default;
        }
        finally
        {
            lock (InFlightLock)
            {
                if (InFlightFetches.TryGetValue(fetchKey, out var current) && ReferenceEquals(current, inFlight))
                {
                    InFlightFetches.Remove(fetchKey);
                }

                inFlight.IsCompleted = true;
                if (inFlight.SubscriberCount == 0)
                {
                    inFlight.SharedCts.Dispose();
                }
            }
        }
    }

    private static void RecordInFlightFailureOnce(FetchKey fetchKey, InFlightFetch inFlight)
    {
        if (Interlocked.CompareExchange(ref inFlight.FailureRecorded, 1, 0) == 0)
        {
            RecordFailure(fetchKey);
        }
    }

    private static void ReleaseInFlightSubscription(FetchKey fetchKey, InFlightFetch inFlight)
    {
        CancellationTokenSource? ctsToCancel = null;
        CancellationTokenSource? ctsToDispose = null;

        lock (InFlightLock)
        {
            inFlight.SubscriberCount--;
            if (inFlight.SubscriberCount == 0)
            {
                if (!inFlight.IsCompleted)
                {
                    if (InFlightFetches.TryGetValue(fetchKey, out var current) && ReferenceEquals(current, inFlight))
                    {
                        InFlightFetches.Remove(fetchKey);
                    }

                    ctsToCancel = inFlight.SharedCts;
                }
                else
                {
                    ctsToDispose = inFlight.SharedCts;
                }
            }
        }

        if (ctsToCancel is not null)
        {
            try
            {
                ctsToCancel.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        ctsToDispose?.Dispose();
    }

    private static async Task LoadAndApplyAsync(
        Image image,
        FetchKey fetchKey,
        DecodedCacheKey decodedKey,
        IReadOnlyCollection<IImageDecoder> decoders,
        InFlightFetch inFlight,
        CancellationTokenSource cts)
    {
        IImage? result = null;
        var shouldApply = false;

        try
        {
            FetchResult fetchResult;
            try
            {
                fetchResult = await inFlight.Task.WaitAsync(cts.Token).ConfigureAwait(false);
            }
            finally
            {
                ReleaseInFlightSubscription(fetchKey, inFlight);
            }

            if (fetchResult.Bytes is { Length: > 0 })
            {
                if (TryGetDecodedBitmap(decodedKey, DateTimeOffset.UtcNow, out var alreadyDecoded))
                {
                    result = alreadyDecoded;
                    ClearFailure(fetchKey);
                }
                else
                {
                    await using var byteStream = new MemoryStream(fetchResult.Bytes, writable: false);
                    result = await DecodeAsync(image, byteStream, fetchKey.Uri, decoders, cts.Token).ConfigureAwait(false);

                    if (result is null && fetchResult.FromCache && fetchKey.Cache is not null)
                    {
                        await fetchKey.Cache.RemoveAsync(fetchKey.Uri, cts.Token).ConfigureAwait(false);
                        fetchResult = await FetchFromHandlerAsync(fetchKey.Uri, fetchKey.Handler, cachedEntry: null, cts.Token).ConfigureAwait(false);
                        if (fetchResult.Bytes is { Length: > 0 })
                        {
                            await using var retryStream = new MemoryStream(fetchResult.Bytes, writable: false);
                            result = await DecodeAsync(image, retryStream, fetchKey.Uri, decoders, cts.Token).ConfigureAwait(false);
                        }
                    }

                    if (result is not null)
                    {
                        ClearFailure(fetchKey);

                        if (fetchKey.Cache is not null &&
                            !fetchResult.FromCache &&
                            fetchResult is { Bytes: { Length: > 0 } bytesToCache, Metadata: { } metadataToCache } &&
                            Interlocked.CompareExchange(ref inFlight.L2WriteClaimed, 1, 0) == 0)
                        {
                            await using var cacheWriteStream = new MemoryStream(bytesToCache, writable: false);
                            await fetchKey.Cache.SetAsync(fetchKey.Uri, cacheWriteStream, metadataToCache, cts.Token).ConfigureAwait(false);
                        }

                        if (result is Bitmap bitmap)
                        {
                            StoreDecodedBitmap(decodedKey, bitmap, fetchResult.Metadata);
                        }
                    }
                    else
                    {
                        RecordInFlightFailureOnce(fetchKey, inFlight);
                    }
                }
            }

            shouldApply = true;
        }
        catch (OperationCanceledException)
        {
            // Subscriber detached or a newer source replaced this request.
        }
        catch
        {
            RecordInFlightFailureOnce(fetchKey, inFlight);
            shouldApply = true;
        }

        if (!shouldApply || cts.IsCancellationRequested)
        {
            Dispatcher.UIThread.Post(cts.Dispose);
            return;
        }

        try
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (!ImageLoadTasks.TryGetValue(image, out var pair) || pair.cts != cts)
                {
                    return;
                }

                ImageLoadTasks.Remove(image);

                if (!cts.IsCancellationRequested)
                {
                    image.Source = result;
                    ApplySizeToContent(image, result);
                    SetState(image, result is not null ? AsyncImageLoadState.Loaded : AsyncImageLoadState.Failed);
                }
            });
        }
        finally
        {
            cts.Dispose();
        }
    }

    private static async Task<FetchResult> FetchBytesAsync(
        Uri uri,
        AsyncImageLoaderHandler handler,
        AsyncImageLoaderCache? cache,
        CancellationToken cancellationToken)
    {
        AsyncImageLoaderCacheEntry? cachedEntry = null;

        try
        {
            cachedEntry = cache is null ? null : await cache.GetAsync(uri, cancellationToken).ConfigureAwait(false);
            if (cachedEntry is not null && cachedEntry.Metadata.IsFresh(DateTimeOffset.UtcNow))
            {
                var cachedBytes = await ReadStreamBytesAsync(cachedEntry.Stream, cancellationToken).ConfigureAwait(false);
                if (cachedBytes.Length > 0)
                {
                    return new FetchResult(cachedBytes, cachedEntry.Metadata.Clone(), FromCache: true);
                }

                if (cache is not null)
                {
                    await cache.RemoveAsync(uri, cancellationToken).ConfigureAwait(false);
                }

                await cachedEntry.DisposeAsync().ConfigureAwait(false);
                cachedEntry = null;
            }

            var responseResult = await FetchFromHandlerAsync(uri, handler, cachedEntry, cancellationToken).ConfigureAwait(false);
            if (responseResult.IsNotModified && cachedEntry is not null)
            {
                if (cache is not null && responseResult.Metadata is not null)
                {
                    await cache.TouchAsync(uri, responseResult.Metadata, cancellationToken).ConfigureAwait(false);
                }

                var updatedMetadata = cachedEntry.Metadata.Clone();
                if (responseResult.Metadata is not null)
                {
                    updatedMetadata.UpdateFromValidation(responseResult.Metadata);
                }

                var cachedBytes = await ReadStreamBytesAsync(cachedEntry.Stream, cancellationToken).ConfigureAwait(false);
                if (cachedBytes.Length > 0)
                {
                    return new FetchResult(cachedBytes, updatedMetadata, FromCache: true);
                }

                return default;
            }

            return responseResult;
        }
        finally
        {
            if (cachedEntry is not null)
            {
                await cachedEntry.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private static async Task<FetchResult> FetchFromHandlerAsync(
        Uri uri,
        AsyncImageLoaderHandler handler,
        AsyncImageLoaderCacheEntry? cachedEntry,
        CancellationToken cancellationToken)
    {
        await using var response = await handler.LoadAsync(uri, cachedEntry?.Metadata, cancellationToken).ConfigureAwait(false);
        if (response.IsNotModified)
        {
            return new FetchResult(null, response.Metadata, FromCache: false, IsNotModified: true);
        }

        if (response.Stream is null)
        {
            return default;
        }

        var bytes = await ReadStreamBytesAsync(response.Stream, cancellationToken).ConfigureAwait(false);
        return bytes.Length == 0 ? default : new FetchResult(bytes, response.Metadata, FromCache: false);
    }

    private static async Task<byte[]> ReadStreamBytesAsync(Stream stream, CancellationToken cancellationToken)
    {
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream, cancellationToken).ConfigureAwait(false);
        return memoryStream.ToArray();
    }

    private static async Task<IImage?> DecodeAsync(
        Image image,
        Stream stream,
        Uri uri,
        IReadOnlyCollection<IImageDecoder> decoders,
        CancellationToken cancellationToken)
    {
        if (!stream.CanSeek)
        {
            await using var memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream, cancellationToken).ConfigureAwait(false);
            memoryStream.Position = 0;
            return await DecodeAsync(image, memoryStream, uri, decoders, cancellationToken).ConfigureAwait(false);
        }

        foreach (var decoder in decoders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            stream.Position = 0;

            var result = await decoder.TryDecodeAsync(image, stream, uri, cancellationToken).ConfigureAwait(false);
            if (result is not null)
            {
                return result;
            }
        }

        return null;
    }

    private static bool TryGetDecodedBitmap(DecodedCacheKey key, DateTimeOffset now, out Bitmap? bitmap)
    {
        lock (DecodedCacheLock)
        {
            if (MaxDecodedCacheSizeBytes <= 0 || !DecodedCacheMap.TryGetValue(key, out var node))
            {
                bitmap = null;
                return false;
            }

            if (node.Value.ExpiresAt is { } expiresAt && expiresAt <= now)
            {
                DecodedCacheMap.Remove(key);
                DecodedCacheLru.Remove(node);
                _decodedCacheTotalBytes -= node.Value.EstimatedBytes;
                bitmap = null;
                return false;
            }

            DecodedCacheLru.Remove(node);
            DecodedCacheLru.AddFirst(node);
            bitmap = node.Value.Bitmap;
            return true;
        }
    }

    private static void StoreDecodedBitmap(DecodedCacheKey key, Bitmap bitmap, AsyncImageLoaderCacheMetadata? metadata)
    {
        if (MaxDecodedCacheSizeBytes <= 0) return;
        if (metadata is { NoStore: true } or { NoCache: true }) return;

        var estimatedBytes = Math.Max(
            MinimumEstimatedBitmapBytes,
            (long)bitmap.PixelSize.Width * bitmap.PixelSize.Height * 4L);
        if (estimatedBytes > MaxDecodedCacheSizeBytes) return;

        var entry = new DecodedCacheNode(key, bitmap, estimatedBytes, metadata?.ExpiresAt);
        lock (DecodedCacheLock)
        {
            if (MaxDecodedCacheSizeBytes <= 0) return;

            if (DecodedCacheMap.TryGetValue(key, out var existingNode))
            {
                _decodedCacheTotalBytes -= existingNode.Value.EstimatedBytes;
                existingNode.Value = entry;
                DecodedCacheLru.Remove(existingNode);
                DecodedCacheLru.AddFirst(existingNode);
            }
            else
            {
                var node = new LinkedListNode<DecodedCacheNode>(entry);
                DecodedCacheMap.Add(key, node);
                DecodedCacheLru.AddFirst(node);
            }

            _decodedCacheTotalBytes += estimatedBytes;
            TrimDecodedCacheLocked();
        }
    }

    private static void TrimDecodedCacheLocked()
    {
        var maxBytes = MaxDecodedCacheSizeBytes;
        if (maxBytes <= 0)
        {
            DecodedCacheMap.Clear();
            DecodedCacheLru.Clear();
            _decodedCacheTotalBytes = 0;
            return;
        }

        while (_decodedCacheTotalBytes > maxBytes && DecodedCacheLru.Last is { } last)
        {
            DecodedCacheLru.RemoveLast();
            DecodedCacheMap.Remove(last.Value.Key);
            _decodedCacheTotalBytes -= last.Value.EstimatedBytes;
            // Never dispose evicted Bitmaps here because live Image controls may still reference them.
        }
    }

    private static bool TryIsFailureCached(FetchKey key, DateTimeOffset now)
    {
        if (InitialFailureCooldown <= TimeSpan.Zero) return false;

        lock (FailureCacheLock)
        {
            if (!FailureCache.TryGetValue(key, out var entry))
            {
                return false;
            }

            if (entry.RetryAfterUtc > now)
            {
                return true;
            }

            FailureCache.Remove(key);
            return false;
        }
    }

    private static void RecordFailure(FetchKey key)
    {
        var initialCooldown = InitialFailureCooldown;
        if (initialCooldown <= TimeSpan.Zero) return;

        var maxCooldown = MaxFailureCooldown > initialCooldown ? MaxFailureCooldown : initialCooldown;
        var now = DateTimeOffset.UtcNow;

        lock (FailureCacheLock)
        {
            var failureCount = FailureCache.TryGetValue(key, out var existing) ? existing.FailureCount + 1 : 1;
            var multiplier = 1L << Math.Min(failureCount - 1, 5);
            var maxTicks = maxCooldown.Ticks;
            var backoffTicks = initialCooldown.Ticks > maxTicks / multiplier ? maxTicks : initialCooldown.Ticks * multiplier;

            FailureCache[key] = new FailureEntry(failureCount, now.AddTicks(backoffTicks));

            if (FailureCache.Count > MaxFailureCacheEntries)
            {
                PruneFailureCacheLocked(now);
            }
        }
    }

    private static void ClearFailure(FetchKey key)
    {
        lock (FailureCacheLock)
        {
            FailureCache.Remove(key);
        }
    }

    private static void PruneFailureCacheLocked(DateTimeOffset now)
    {
        List<FetchKey>? expired = null;
        var oldestKey = default(FetchKey);
        var hasOldest = false;
        var oldestRetry = DateTimeOffset.MaxValue;

        foreach (var (key, entry) in FailureCache)
        {
            if (entry.RetryAfterUtc <= now)
            {
                expired ??= new List<FetchKey>();
                expired.Add(key);
            }
            else if (entry.RetryAfterUtc < oldestRetry)
            {
                oldestRetry = entry.RetryAfterUtc;
                oldestKey = key;
                hasOldest = true;
            }
        }

        if (expired is not null)
        {
            foreach (var key in expired)
            {
                FailureCache.Remove(key);
            }
        }

        if (FailureCache.Count > MaxFailureCacheEntries && hasOldest)
        {
            FailureCache.Remove(oldestKey);
        }
    }

    private sealed class ImageLifecycleState
    {
        public bool IsHooked;
        public bool ResumeOnAttach;
    }

    private sealed class InFlightFetch
    {
        public InFlightFetch(FetchKey fetchKey)
        {
            SubscriberCount = 1;
            Task = System.Threading.Tasks.Task.Run(() => RunInFlightFetchAsync(fetchKey, this), CancellationToken.None);
        }

        public CancellationTokenSource SharedCts { get; } = new();
        public int SubscriberCount;
        public int L2WriteClaimed;
        public int FailureRecorded;
        public bool IsCompleted;
        public Task<FetchResult> Task { get; }
    }

    private readonly record struct FetchResult(
        byte[]? Bytes,
        AsyncImageLoaderCacheMetadata? Metadata,
        bool FromCache,
        bool IsNotModified = false
    );

    private readonly record struct FailureEntry(int FailureCount, DateTimeOffset RetryAfterUtc);

    private readonly record struct DecodedCacheNode(
        DecodedCacheKey Key,
        Bitmap Bitmap,
        long EstimatedBytes,
        DateTimeOffset? ExpiresAt
    );

    private readonly struct FetchKey(Uri uri, AsyncImageLoaderHandler handler, AsyncImageLoaderCache? cache) : IEquatable<FetchKey>
    {
        public Uri Uri { get; } = uri;
        public AsyncImageLoaderHandler Handler { get; } = handler;
        public AsyncImageLoaderCache? Cache { get; } = cache;

        public bool Equals(FetchKey other) =>
            Uri.Equals(other.Uri) &&
            ReferenceEquals(Handler, other.Handler) &&
            ReferenceEquals(Cache, other.Cache);

        public override bool Equals(object? obj) => obj is FetchKey other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(
                Uri,
                RuntimeHelpers.GetHashCode(Handler),
                Cache is null ? 0 : RuntimeHelpers.GetHashCode(Cache));
    }

    private readonly struct DecodedCacheKey(
        Uri uri,
        AsyncImageLoaderHandler handler,
        AsyncImageLoaderCache? cache,
        IReadOnlyCollection<IImageDecoder> decoders
    ) : IEquatable<DecodedCacheKey>
    {
        private readonly AsyncImageLoaderHandler _handler = handler;
        private readonly AsyncImageLoaderCache? _cache = cache;
        private readonly IImageDecoder[] _decoders = decoders as IImageDecoder[] ?? decoders.ToArray();

        public Uri Uri { get; } = uri;

        public bool Equals(DecodedCacheKey other)
        {
            if (!Uri.Equals(other.Uri) ||
                !ReferenceEquals(_handler, other._handler) ||
                !ReferenceEquals(_cache, other._cache) ||
                _decoders.Length != other._decoders.Length)
            {
                return false;
            }

            for (var i = 0; i < _decoders.Length; i++)
            {
                if (!ReferenceEquals(_decoders[i], other._decoders[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object? obj) => obj is DecodedCacheKey other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(Uri);
            hash.Add(RuntimeHelpers.GetHashCode(_handler));
            hash.Add(_cache is null ? 0 : RuntimeHelpers.GetHashCode(_cache));
            foreach (var decoder in _decoders)
            {
                hash.Add(RuntimeHelpers.GetHashCode(decoder));
            }

            return hash.ToHashCode();
        }
    }
}
