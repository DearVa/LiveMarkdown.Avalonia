using System.Net;
using System.Net.Http.Headers;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// Loads image bytes over HTTP and HTTPS.
/// </summary>
/// <param name="httpClient">The HTTP client used to send image requests.</param>
public class HttpAsyncImageLoaderHandler(HttpClient httpClient) : AsyncImageLoaderHandler
{
    private SemaphoreSlim? _concurrencySemaphore = new(8, 8);

    /// <summary>
    /// Gets a shared HTTP image loader handler using a pooled, redirect-enabled <see cref="HttpClient"/>.
    /// </summary>
    public static HttpAsyncImageLoaderHandler Shared { get; } = new();

    /// <inheritdoc/>
    public override IEnumerable<string> SupportedSchemes => ["http", "https"];

    /// <summary>
    /// Gets or sets whether HTTP conditional request headers should be sent when
    /// cached metadata contains validators. The default is true.
    /// </summary>
    public bool EnableConditionalRequests { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum number of concurrent HTTP image requests allowed by this handler.
    /// Set to 0 or a negative value to disable concurrency throttling. The default is 8.
    /// </summary>
    public int MaxConcurrentRequests
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            _concurrencySemaphore = value > 0 ? new SemaphoreSlim(value, value) : null;
        }
    } = 8;

    /// <summary>
    /// Gets or sets the maximum allowed response body size in bytes.
    /// Set to 0 or a negative value to disable the size limit. The default is 32 MiB.
    /// </summary>
    public long MaxResponseSizeBytes { get; set; } = 32L * 1024L * 1024L;

    /// <summary>
    /// Gets or sets an optional per-request timeout enforced in addition to any caller cancellation token
    /// and the underlying <see cref="HttpClient.Timeout"/>.
    /// </summary>
    public TimeSpan? RequestTimeout { get; set; }

    private HttpAsyncImageLoaderHandler() : this(CreateDefaultHttpClient()) { }

    private static HttpClient CreateDefaultHttpClient() =>
        new(
            new SocketsHttpHandler
            {
                AllowAutoRedirect = true,
                MaxConnectionsPerServer = 6,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                AutomaticDecompression = DecompressionMethods.All
            })
        {
            Timeout = TimeSpan.FromSeconds(20)
        };

    /// <inheritdoc/>
    public override async Task<Stream> LoadAsync(Uri uri, CancellationToken cancellationToken)
    {
        await using var response = await LoadAsync(uri, null, cancellationToken).ConfigureAwait(false);
        if (response.Stream is null) return Stream.Null;

        var memoryStream = new MemoryStream();
        await response.Stream.CopyToAsync(memoryStream, cancellationToken).ConfigureAwait(false);
        memoryStream.Position = 0;
        return memoryStream;
    }

    /// <inheritdoc/>
    public override async Task<AsyncImageLoaderResponse> LoadAsync(
        Uri uri,
        AsyncImageLoaderCacheMetadata? cachedMetadata,
        CancellationToken cancellationToken)
    {
        if (uri.Scheme != "http" && uri.Scheme != "https") throw new NotSupportedException("Only HTTP and HTTPS URIs are supported.");

        CancellationTokenSource? timeoutCts = null;
        var effectiveToken = cancellationToken;
        if (RequestTimeout is { } timeout && timeout > TimeSpan.Zero)
        {
            timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);
            effectiveToken = timeoutCts.Token;
        }

        var semaphore = _concurrencySemaphore;
        var semaphoreAcquired = false;
        if (semaphore is not null)
        {
            try
            {
                await semaphore.WaitAsync(effectiveToken).ConfigureAwait(false);
                semaphoreAcquired = true;
            }
            catch
            {
                timeoutCts?.Dispose();
                throw;
            }
        }

        HttpResponseMessage? response = null;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            ApplyValidators(request, cachedMetadata);

            response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, effectiveToken).ConfigureAwait(false);
            var metadata = CreateMetadata(uri, response);

            if (response.StatusCode == HttpStatusCode.NotModified)
            {
                response.Dispose();
                timeoutCts?.Dispose();
                if (semaphoreAcquired && semaphore is not null) semaphore.Release();
                return AsyncImageLoaderResponse.NotModified(metadata);
            }

            if (MaxResponseSizeBytes > 0 &&
                response.Content.Headers.ContentLength is { } contentLength &&
                contentLength > MaxResponseSizeBytes)
            {
                throw new InvalidOperationException(
                    $"Image response size ({contentLength} bytes) exceeds MaxResponseSizeBytes ({MaxResponseSizeBytes} bytes).");
            }

            response.EnsureSuccessStatusCode();

            var rawStream = await response.Content.ReadAsStreamAsync(effectiveToken).ConfigureAwait(false);
            var stream = MaxResponseSizeBytes > 0 ? new BoundedReadStream(rawStream, MaxResponseSizeBytes) : rawStream;
            var owner = new ResponseResourceOwner(response, semaphoreAcquired ? semaphore : null, timeoutCts);
            return AsyncImageLoaderResponse.FromStream(stream, metadata, owner);
        }
        catch
        {
            response?.Dispose();
            timeoutCts?.Dispose();
            if (semaphoreAcquired && semaphore is not null) semaphore.Release();
            throw;
        }
    }

    private void ApplyValidators(HttpRequestMessage request, AsyncImageLoaderCacheMetadata? metadata)
    {
        if (!EnableConditionalRequests || metadata is null) return;

        var etag = metadata.GetHttpETag();
        if (!string.IsNullOrWhiteSpace(etag))
        {
            if (EntityTagHeaderValue.TryParse(etag, out var entityTag))
            {
                request.Headers.IfNoneMatch.Add(entityTag);
            }
            else
            {
                request.Headers.TryAddWithoutValidation("If-None-Match", etag);
            }
        }

        if (metadata.GetHttpLastModified() is { } lastModified)
        {
            request.Headers.IfModifiedSince = lastModified;
        }
    }

    private static AsyncImageLoaderCacheMetadata CreateMetadata(Uri uri, HttpResponseMessage response)
    {
        var now = DateTimeOffset.UtcNow;
        var cacheControl = response.Headers.CacheControl;
        var metadata = AsyncImageLoaderCacheMetadata.Create(uri);

        metadata.CreatedAt = now;
        metadata.StoredAt = now;
        metadata.LastAccessedAt = now;
        metadata.Length = response.Content.Headers.ContentLength;
        metadata.NoStore = cacheControl?.NoStore == true;
        metadata.NoCache = cacheControl?.NoCache == true;
        metadata.SetHttpCacheControl(cacheControl?.ToString());
        metadata.SetHttpETag(response.Headers.ETag?.ToString());
        metadata.SetHttpLastModified(response.Content.Headers.LastModified);
        metadata.SetContentType(response.Content.Headers.ContentType?.ToString());

        if (cacheControl?.MaxAge is { } maxAge)
        {
            metadata.ExpiresAt = now.Add(maxAge);
        }
        else if (response.Content.Headers.Expires is { } expires)
        {
            metadata.ExpiresAt = expires;
        }

        return metadata;
    }

    private sealed class ResponseResourceOwner(
        HttpResponseMessage response,
        SemaphoreSlim? semaphore,
        CancellationTokenSource? timeoutCts) : IDisposable
    {
        private HttpResponseMessage? _response = response;
        private SemaphoreSlim? _semaphore = semaphore;
        private CancellationTokenSource? _timeoutCts = timeoutCts;

        public void Dispose()
        {
            Interlocked.Exchange(ref _response, null)?.Dispose();
            Interlocked.Exchange(ref _timeoutCts, null)?.Dispose();
            Interlocked.Exchange(ref _semaphore, null)?.Release();
        }
    }

    private sealed class BoundedReadStream(Stream inner, long maxBytes) : Stream
    {
        private long _bytesRead;

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => _bytesRead;
            set => throw new NotSupportedException();
        }

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = inner.Read(buffer, offset, count);
            TrackBytesRead(read);
            return read;
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            var read = await inner.ReadAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
            TrackBytesRead(read);
            return read;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            TrackBytesRead(read);
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing) inner.Dispose();
            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            await inner.DisposeAsync().ConfigureAwait(false);
            await base.DisposeAsync().ConfigureAwait(false);
        }

        private void TrackBytesRead(int read)
        {
            if (read <= 0) return;

            _bytesRead += read;
            if (_bytesRead > maxBytes)
            {
                throw new InvalidOperationException($"Image response stream exceeded MaxResponseSizeBytes ({maxBytes} bytes).");
            }
        }
    }
}
