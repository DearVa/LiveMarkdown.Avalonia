using System.Net;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using NUnit.Framework;

namespace LiveMarkdown.Avalonia.Tests;

[TestFixture]
[NonParallelizable]
public class AsyncImageLoaderTests
{
    private static readonly byte[] TinyPngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private AsyncImageLoaderCache? _originalDefaultCache;
    private IDecodedImageCache? _originalDefaultDecodedCache;
    private TimeSpan _originalInitialFailureCooldown;
    private TimeSpan _originalMaxFailureCooldown;

    [SetUp]
    public void SetUp()
    {
        _originalDefaultCache = AsyncImageLoader.DefaultCache;
        _originalDefaultDecodedCache = AsyncImageLoader.DefaultDecodedCache;
        _originalInitialFailureCooldown = AsyncImageLoader.InitialFailureCooldown;
        _originalMaxFailureCooldown = AsyncImageLoader.MaxFailureCooldown;

        AsyncImageLoader.DefaultCache = null;
        AsyncImageLoader.DefaultDecodedCache = null;
        AsyncImageLoader.InitialFailureCooldown = TimeSpan.FromSeconds(30);
        AsyncImageLoader.MaxFailureCooldown = TimeSpan.FromMinutes(5);
        AsyncImageLoader.ClearFailureCache();
    }

    [TearDown]
    public void TearDown()
    {
        AsyncImageLoader.DefaultCache = _originalDefaultCache;
        AsyncImageLoader.DefaultDecodedCache = _originalDefaultDecodedCache;
        AsyncImageLoader.InitialFailureCooldown = _originalInitialFailureCooldown;
        AsyncImageLoader.MaxFailureCooldown = _originalMaxFailureCooldown;
        AsyncImageLoader.ClearFailureCache();
    }

    [Test]
    public Task Singleflight_ConcurrentLoadsForSameUri_InvokeHandlerOnce() => Run(async () =>
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new FakeImageHandler((_, _, _) =>
            gate.Task.ContinueWith(
                _ => AsyncImageLoaderResponse.FromStream(new MemoryStream(TinyPngBytes, writable: false), AsyncImageLoaderCacheMetadata.Create(new Uri("https://singleflight.test/a.png"))),
                TaskContinuationOptions.ExecuteSynchronously));

        var first = CreateTestImage(handler);
        var second = CreateTestImage(handler);
        const string uri = "https://singleflight.test/a.png";

        AsyncImageLoader.SetSource(first, uri);
        AsyncImageLoader.SetSource(second, uri);

        await WaitUntilAsync(() => handler.InvocationCount == 1);
        Assert.That(handler.InvocationCount, Is.EqualTo(1));

        gate.SetResult();

        await WaitUntilAsync(() =>
            AsyncImageLoader.GetState(first) == AsyncImageLoadState.Loaded &&
            AsyncImageLoader.GetState(second) == AsyncImageLoadState.Loaded);

        Assert.Multiple(() =>
        {
            Assert.That(handler.InvocationCount, Is.EqualTo(1));
            Assert.That(first.Source, Is.Not.Null);
            Assert.That(second.Source, Is.Not.Null);
        });
    });

    [Test]
    public Task VisualTreeLifecycle_DetachCancelsSoleSubscriber_AndReattachResumesLoad() => Run(async () =>
    {
        var firstCanceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowSecondComplete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempt = 0;

        var handler = new FakeImageHandler(async (uri, _, token) =>
        {
            var current = Interlocked.Increment(ref attempt);
            if (current == 1)
            {
                using var registration = token.Register(() => firstCanceled.TrySetResult());
                await Task.Delay(Timeout.Infinite, token);
            }

            await allowSecondComplete.Task.WaitAsync(token);
            return AsyncImageLoaderResponse.FromStream(
                new MemoryStream(TinyPngBytes, writable: false),
                AsyncImageLoaderCacheMetadata.Create(uri));
        });

        var image = CreateTestImage(handler);
        var window = new Window { Width = 200, Height = 200, Content = image };
        window.Show();
        window.UpdateLayout();

        try
        {
            AsyncImageLoader.SetSource(image, "https://lifecycle.test/detach.png");
            await WaitUntilAsync(() => handler.InvocationCount == 1);
            Assert.That(AsyncImageLoader.GetState(image), Is.EqualTo(AsyncImageLoadState.Loading));

            // Detaching cancels the in-flight load for the sole subscriber.
            window.Content = null;
            window.UpdateLayout();

            await firstCanceled.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.That(AsyncImageLoader.GetState(image), Is.EqualTo(AsyncImageLoadState.Loading));

            // Reattaching resumes the pending load and completes without negative caching.
            window.Content = image;
            window.UpdateLayout();

            await WaitUntilAsync(() => handler.InvocationCount == 2);
            allowSecondComplete.SetResult();

            await WaitUntilAsync(() => AsyncImageLoader.GetState(image) == AsyncImageLoadState.Loaded);
            Assert.That(image.Source, Is.InstanceOf<Bitmap>());
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task VisualTreeLifecycle_DetachDoesNotCancelSharedLoadWhileOtherSubscriberActive() => Run(async () =>
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = false;

        var handler = new FakeImageHandler(async (uri, _, token) =>
        {
            using var registration = token.Register(() => canceled = true);
            await gate.Task.WaitAsync(token);
            return AsyncImageLoaderResponse.FromStream(
                new MemoryStream(TinyPngBytes, writable: false),
                AsyncImageLoaderCacheMetadata.Create(uri));
        });

        var detachedImage = CreateTestImage(handler);
        var activeImage = CreateTestImage(handler);
        var window = new Window
        {
            Width = 200,
            Height = 200,
            Content = new StackPanel { Children = { detachedImage, activeImage } }
        };
        window.Show();
        window.UpdateLayout();

        try
        {
            const string uri = "https://lifecycle.test/shared.png";
            AsyncImageLoader.SetSource(detachedImage, uri);
            AsyncImageLoader.SetSource(activeImage, uri);

            await WaitUntilAsync(() => handler.InvocationCount == 1);

            ((StackPanel)window.Content!).Children.Remove(detachedImage);
            window.UpdateLayout();
            await Task.Delay(50);

            Assert.That(canceled, Is.False);

            gate.SetResult();
            await WaitUntilAsync(() => AsyncImageLoader.GetState(activeImage) == AsyncImageLoadState.Loaded);
            Assert.That(AsyncImageLoader.GetState(detachedImage), Is.EqualTo(AsyncImageLoadState.Loading));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task NegativeCache_FailedUriSkipsSubsequentRequestsUntilCooldownClearedOrReloaded() => Run(async () =>
    {
        var shouldFail = true;
        var handler = new FakeImageHandler((uri, _, _) =>
        {
            if (shouldFail)
            {
                return Task.FromException<AsyncImageLoaderResponse>(new HttpRequestException("Simulated network error"));
            }

            return Task.FromResult(
                AsyncImageLoaderResponse.FromStream(
                    new MemoryStream(TinyPngBytes, writable: false),
                    AsyncImageLoaderCacheMetadata.Create(uri)));
        });

        const string uri = "https://negative.test/fail.png";
        var first = CreateTestImage(handler);
        AsyncImageLoader.SetSource(first, uri);

        await WaitUntilAsync(() => AsyncImageLoader.GetState(first) == AsyncImageLoadState.Failed);
        Assert.That(handler.InvocationCount, Is.EqualTo(1));

        // Second request within cooldown synchronously fails with 0 handler calls.
        var second = CreateTestImage(handler);
        AsyncImageLoader.SetSource(second, uri);
        Assert.Multiple(() =>
        {
            Assert.That(AsyncImageLoader.GetState(second), Is.EqualTo(AsyncImageLoadState.Failed));
            Assert.That(handler.InvocationCount, Is.EqualTo(1));
        });

        // Explicit Reload bypasses failure cooldown and recovers once backend recovers.
        shouldFail = false;
        AsyncImageLoader.Reload(second);

        await WaitUntilAsync(() => AsyncImageLoader.GetState(second) == AsyncImageLoadState.Loaded);
        Assert.That(handler.InvocationCount, Is.EqualTo(2));
    });

    [Test]
    public Task NegativeCache_CanceledLoadDoesNotEnterFailureCache() => Run(async () =>
    {
        var attempt = 0;
        var handler = new FakeImageHandler(async (uri, _, token) =>
        {
            if (Interlocked.Increment(ref attempt) == 1)
            {
                await Task.Delay(Timeout.Infinite, token);
            }

            return AsyncImageLoaderResponse.FromStream(
                new MemoryStream(TinyPngBytes, writable: false),
                AsyncImageLoaderCacheMetadata.Create(uri));
        });

        var image = CreateTestImage(handler);
        var window = new Window { Width = 200, Height = 200, Content = image };
        window.Show();
        window.UpdateLayout();

        try
        {
            const string uri = "https://negative.test/canceled.png";
            AsyncImageLoader.SetSource(image, uri);
            await WaitUntilAsync(() => handler.InvocationCount == 1);

            window.Content = null;
            window.UpdateLayout();
            await Task.Delay(40);

            var second = CreateTestImage(handler);
            AsyncImageLoader.SetSource(second, uri);

            await WaitUntilAsync(() => AsyncImageLoader.GetState(second) == AsyncImageLoadState.Loaded);
            Assert.That(handler.InvocationCount, Is.EqualTo(2));
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task DefaultDecodedCache_IsNull_AndDoesNotCacheAcrossSequentialLoads() => Run(async () =>
    {
        Assert.That(_originalDefaultDecodedCache, Is.Null);

        var handler = new FakeImageHandler((uri, _, _) =>
            Task.FromResult(
                AsyncImageLoaderResponse.FromStream(
                    new MemoryStream(TinyPngBytes, writable: false),
                    AsyncImageLoaderCacheMetadata.Create(uri))));

        const string uri = "https://l1cache.test/disabled-by-default.png";
        var first = CreateTestImage(handler);
        AsyncImageLoader.SetSource(first, uri);
        await WaitUntilAsync(() => AsyncImageLoader.GetState(first) == AsyncImageLoadState.Loaded);

        var second = CreateTestImage(handler);
        AsyncImageLoader.SetSource(second, uri);
        await WaitUntilAsync(() => AsyncImageLoader.GetState(second) == AsyncImageLoadState.Loaded);

        Assert.That(handler.InvocationCount, Is.EqualTo(2));
    });

    [Test]
    public Task DecodedBitmapCache_SecondImageResolvesSynchronouslyAndSkipsRevealAnimation() => Run(async () =>
    {
        var handler = new FakeImageHandler((uri, _, _) =>
            Task.FromResult(
                AsyncImageLoaderResponse.FromStream(
                    new MemoryStream(TinyPngBytes, writable: false),
                    AsyncImageLoaderCacheMetadata.Create(uri))));

        const string uri = "https://l1cache.test/hit.png";
        var first = CreateTestMarkdownImage(handler);
        var second = CreateTestMarkdownImage(handler);
        var window = new Window
        {
            Width = 300,
            Height = 300,
            Content = new StackPanel { Children = { first, second } }
        };
        AsyncImageLoader.SetDecodedCache(window, new LruDecodedImageCache());
        window.Show();
        window.UpdateLayout();

        try
        {
            first.Source = uri;
            await WaitUntilAsync(() => first.LoadState == AsyncImageLoadState.Loaded);

            second.Source = uri;

            Assert.Multiple(() =>
            {
                Assert.That(second.LoadState, Is.EqualTo(AsyncImageLoadState.Loaded));
                Assert.That(second.Image.Opacity, Is.EqualTo(1d));
                Assert.That(second.Image.Source, Is.SameAs(first.Image.Source));
                Assert.That(handler.InvocationCount, Is.EqualTo(1));
            });
        }
        finally
        {
            window.Close();
        }
    });

    [Test]
    public Task DecodedBitmapCache_RespectsNoStoreMetadata() => Run(async () =>
    {
        AsyncImageLoader.DefaultDecodedCache = new LruDecodedImageCache();

        var handler = new FakeImageHandler((uri, _, _) =>
        {
            var metadata = AsyncImageLoaderCacheMetadata.Create(uri);
            metadata.NoStore = true;
            return Task.FromResult(
                AsyncImageLoaderResponse.FromStream(
                    new MemoryStream(TinyPngBytes, writable: false),
                    metadata));
        });

        const string uri = "https://l1cache.test/nostore.png";
        var first = CreateTestImage(handler);
        AsyncImageLoader.SetSource(first, uri);
        await WaitUntilAsync(() => AsyncImageLoader.GetState(first) == AsyncImageLoadState.Loaded);

        var second = CreateTestImage(handler);
        AsyncImageLoader.SetSource(second, uri);
        await WaitUntilAsync(() => AsyncImageLoader.GetState(second) == AsyncImageLoadState.Loaded);

        Assert.That(handler.InvocationCount, Is.EqualTo(2));
    });

    [Test]
    public void LruDecodedImageCache_EvictsLeastRecentlyUsedAndRespectsExpiration()
    {
        // A 1x1 bitmap uses MinimumEstimatedBytes (4096 B). Cap at 8192 B to hold at most 2 entries.
        var cache = new LruDecodedImageCache(maxSizeBytes: 8192);
        var uriA = new Uri("https://lru.test/a.png");
        var uriB = new Uri("https://lru.test/b.png");
        var uriC = new Uri("https://lru.test/c.png");
        var uriExpired = new Uri("https://lru.test/expired.png");

        using var bitmapA = CreateTinyBitmap();
        using var bitmapB = CreateTinyBitmap();
        using var bitmapC = CreateTinyBitmap();
        using var bitmapExpired = CreateTinyBitmap();

        cache.Set(uriA, bitmapA);
        cache.Set(uriB, bitmapB);

        // Touch A so B becomes least recently used.
        Assert.That(cache.TryGet(uriA, out var hitA), Is.True);
        Assert.That(hitA, Is.SameAs(bitmapA));

        cache.Set(uriC, bitmapC);
        Assert.Multiple(() =>
        {
            Assert.That(cache.TryGet(uriB, out _), Is.False);
            Assert.That(cache.TryGet(uriA, out _), Is.True);
            Assert.That(cache.TryGet(uriC, out _), Is.True);
        });

        // Expired entry is not returned.
        cache.Set(uriExpired, bitmapExpired, DateTimeOffset.UtcNow.AddSeconds(-1));
        Assert.That(cache.TryGet(uriExpired, out _), Is.False);

        // Shrinking MaxSizeBytes to 0 clears existing entries.
        cache.MaxSizeBytes = 0;
        Assert.Multiple(() =>
        {
            Assert.That(cache.TryGet(uriA, out _), Is.False);
            Assert.That(cache.TryGet(uriC, out _), Is.False);
        });
    }

    [Test]
    public void WeakDecodedImageCache_ReusesAliveImageAndReleasesUnreferencedEntries()
    {
        var cache = new WeakDecodedImageCache();
        var uriAlive = new Uri("https://weak.test/alive.png");
        var uriTransient = new Uri("https://weak.test/transient.png");
        var uriExpired = new Uri("https://weak.test/expired.png");

        using var aliveBitmap = CreateTinyBitmap();
        cache.Set(uriAlive, aliveBitmap);
        Assert.That(cache.TryGet(uriAlive, out var aliveHit), Is.True);
        Assert.That(aliveHit, Is.SameAs(aliveBitmap));

        using (var expiredBitmap = CreateTinyBitmap())
        {
            cache.Set(uriExpired, expiredBitmap, DateTimeOffset.UtcNow.AddSeconds(-1));
            Assert.That(cache.TryGet(uriExpired, out _), Is.False);
        }

        StoreUnreferencedWeakBitmap(cache, uriTransient);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(cache.TryGet(uriTransient, out _), Is.False);
        Assert.That(cache.TryGet(uriAlive, out _), Is.True);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void StoreUnreferencedWeakBitmap(WeakDecodedImageCache cache, Uri uri)
    {
        var transient = CreateTinyBitmap();
        cache.Set(uri, transient);
    }

    private static Bitmap CreateTinyBitmap()
    {
        using var stream = new MemoryStream(TinyPngBytes, writable: false);
        return new Bitmap(stream);
    }

    [Test]
    public async Task HttpHandler_EnforcesMaxConcurrentRequestsAndMaxResponseSizeBytes()
    {
        var activeCount = 0;
        var peakConcurrent = 0;
        var releaseGates = new List<TaskCompletionSource<HttpResponseMessage>>();
        var gateLock = new object();

        var messageHandler = new CallbackHttpMessageHandler(async (_, token) =>
        {
            var nowActive = Interlocked.Increment(ref activeCount);
            UpdateMax(ref peakConcurrent, nowActive);
            try
            {
                var tcs = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
                lock (gateLock)
                {
                    releaseGates.Add(tcs);
                }

                return await tcs.Task.WaitAsync(token);
            }
            finally
            {
                Interlocked.Decrement(ref activeCount);
            }
        });

        var handler = new HttpAsyncImageLoaderHandler(new HttpClient(messageHandler))
        {
            MaxConcurrentRequests = 2,
            MaxResponseSizeBytes = 10
        };

        async Task LoadAndDisposeAsync(Uri uri)
        {
            await using var response = await handler.LoadAsync(uri, null, CancellationToken.None);
            Assert.That(response.Stream, Is.Not.Null);
            using var copy = new MemoryStream();
            await response.Stream!.CopyToAsync(copy);
        }

        var requests = Enumerable.Range(0, 5)
            .Select(i => LoadAndDisposeAsync(new Uri($"https://http.test/{i}.png")))
            .ToArray();

        await Task.Delay(50);
        Assert.That(peakConcurrent, Is.LessThanOrEqualTo(2));

        // Unblock initial batch and subsequent batches until all complete.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!requests.All(t => t.IsCompleted))
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail("Timed out waiting for throttled HTTP requests to complete.");
            }

            List<TaskCompletionSource<HttpResponseMessage>> pending;
            lock (gateLock)
            {
                pending = releaseGates.Where(t => !t.Task.IsCompleted).ToList();
            }

            foreach (var tcs in pending)
            {
                tcs.TrySetResult(
                    new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent([1, 2, 3, 4])
                    });
            }

            await Task.Delay(10);
        }

        await Task.WhenAll(requests);

        // Verify Content-Length exceeding MaxResponseSizeBytes throws and releases semaphore slot.
        var allowSizedOk = false;
        var sizedMessageHandler = new CallbackHttpMessageHandler((_, _) =>
        {
            if (!allowSizedOk)
            {
                var oversized = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(new byte[20])
                };
                oversized.Content.Headers.ContentLength = 20;
                return Task.FromResult(oversized);
            }

            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent([1, 2, 3])
                });
        });
        var sizedHandler = new HttpAsyncImageLoaderHandler(new HttpClient(sizedMessageHandler))
        {
            MaxConcurrentRequests = 1,
            MaxResponseSizeBytes = 10
        };
        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await sizedHandler.LoadAsync(new Uri("https://http.test/too-big-header.png"), null, CancellationToken.None));

        allowSizedOk = true;
        await using (var recoveredSizedResponse = await sizedHandler.LoadAsync(
                         new Uri("https://http.test/sized-ok.png"),
                         null,
                         CancellationToken.None))
        {
            Assert.That(recoveredSizedResponse.Stream, Is.Not.Null);
        }

        // Verify chunked stream without Content-Length exceeding MaxResponseSizeBytes throws and releases slot.
        var chunkedMessageHandler = new CallbackHttpMessageHandler((_, _) =>
        {
            var streamContent = new StreamContent(new NonSeekableReadStream(new byte[20]));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = streamContent });
        });
        var chunkedHandler = new HttpAsyncImageLoaderHandler(new HttpClient(chunkedMessageHandler))
        {
            MaxConcurrentRequests = 1,
            MaxResponseSizeBytes = 10
        };
        await using var chunkedResponse = await chunkedHandler.LoadAsync(
            new Uri("https://http.test/too-big-stream.png"),
            null,
            CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            using var copy = new MemoryStream();
            await chunkedResponse.Stream!.CopyToAsync(copy);
        });
        await chunkedResponse.DisposeAsync();

        // Confirm semaphore slot was released and another load can proceed cleanly.
        chunkedHandler.MaxResponseSizeBytes = 64;
        await using var okResponse = await chunkedHandler.LoadAsync(
            new Uri("https://http.test/ok.png"),
            null,
            CancellationToken.None);
        Assert.That(okResponse.Stream, Is.Not.Null);
    }

    private static Image CreateTestImage(AsyncImageLoaderHandler handler)
    {
        var image = new Image();
        AsyncImageLoader.SetCache(image, null);
        AsyncImageLoader.SetHandlers(image, [handler]);
        AsyncImageLoader.SetDecoders(image, [DefaultBitmapDecoder.Shared]);
        return image;
    }

    private static MarkdownImage CreateTestMarkdownImage(AsyncImageLoaderHandler handler)
    {
        var markdownImage = new MarkdownImage();
        AsyncImageLoader.SetCache(markdownImage.Image, null);
        AsyncImageLoader.SetHandlers(markdownImage.Image, [handler]);
        AsyncImageLoader.SetDecoders(markdownImage.Image, [DefaultBitmapDecoder.Shared]);
        return markdownImage;
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail($"Condition was not met within {timeoutMs} ms.");
            }

            Dispatcher.UIThread.RunJobs();
            await Task.Delay(15);
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void UpdateMax(ref int target, int value)
    {
        while (true)
        {
            var current = Volatile.Read(ref target);
            if (value <= current) return;
            if (Interlocked.CompareExchange(ref target, value, current) == current) return;
        }
    }

    private static Task Run(Func<Task> action) => HeadlessSession.Current.Dispatch(action, CancellationToken.None);

    private sealed class FakeImageHandler(
        Func<Uri, AsyncImageLoaderCacheMetadata?, CancellationToken, Task<AsyncImageLoaderResponse>> handler)
        : AsyncImageLoaderHandler
    {
        private int _invocationCount;

        public int InvocationCount => Volatile.Read(ref _invocationCount);

        public override IEnumerable<string> SupportedSchemes => ["http", "https"];

        public override Task<Stream> LoadAsync(Uri uri, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public override Task<AsyncImageLoaderResponse> LoadAsync(
            Uri uri,
            AsyncImageLoaderCacheMetadata? cachedMetadata,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _invocationCount);
            return handler(uri, cachedMetadata, cancellationToken);
        }
    }

    private sealed class CallbackHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            callback(request, cancellationToken);
    }

    private sealed class NonSeekableReadStream(byte[] data) : Stream
    {
        private int _offset;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => _offset;
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var remaining = data.Length - _offset;
            if (remaining <= 0) return 0;
            var toCopy = Math.Min(count, remaining);
            Buffer.BlockCopy(data, _offset, buffer, offset, toCopy);
            _offset += toCopy;
            return toCopy;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var remaining = data.Length - _offset;
            if (remaining <= 0) return ValueTask.FromResult(0);
            var toCopy = Math.Min(buffer.Length, remaining);
            data.AsMemory(_offset, toCopy).CopyTo(buffer);
            _offset += toCopy;
            return ValueTask.FromResult(toCopy);
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
