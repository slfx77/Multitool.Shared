using System.Text;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Produces cached native scene artwork through the existing offscreen renderer and application thumbnail cache.</summary>
/// <remarks>
/// Callers schedule requests through their bounded thumbnail worker. This owner serializes admitted work,
/// adds no playback clock or gallery cache, and creates its capture thread/device only after a cache miss.
/// Persistence uses the application's existing quota and verified RGBA format, without PNG round trips.
/// Input acquisition and cleanup must not depend on UI dispatch when a synchronous gallery worker awaits
/// this producer. Source generation checks and gallery realization checks remain with the caller.
/// </remarks>
public sealed class NativeSceneThumbnailProducer : IAsyncDisposable
{
    private readonly ApplicationThumbnailCache? _cache;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private NativeSceneCapture? _capture;
    private volatile bool _stopping;
    private bool _disposed;

    /// <summary>Retains optional application storage without opening the cache or creating native resources.</summary>
    /// <param name="cache">The shared per-application cache owner, or null for uncached native artwork.</param>
    public NativeSceneThumbnailProducer(ApplicationThumbnailCache? cache = null) => _cache = cache;

    /// <summary>Returns valid stored artwork or captures one complete image before optional cache publication.</summary>
    /// <param name="key">The caller's complete identity covering exact source/occurrence and same-read primary,
    /// companion, animation and appearance inputs, including the renderer/adaptor recipe, dimensions, camera,
    /// framing policy, sample time and seed. Null explicitly skips persistence while reusing this capture owner.
    /// Localized labels and session generations must not define persistence.</param>
    /// <param name="acquire">Creates a fresh owned input only on a cache miss. Acquire any capture-specific
    /// source lease inside this invoked factory; native capture releases it after proven retirement.</param>
    /// <param name="request">The exact capture recipe represented by the key, with explicit native allocation limits.</param>
    /// <param name="cancellationToken">Cancels admission, cache work and capture; checked before returning either path.</param>
    /// <returns>Caller-owned straight-alpha RGBA8 pixels at the requested dimensions.</returns>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled before a complete result was returned.</exception>
    /// <exception cref="InvalidOperationException">Native admission, device creation or proven retirement failed.</exception>
    /// <remarks>
    /// The storage key additionally namespaces the caller's digest and output dimensions. A valid cache entry
    /// with unexpected dimensions is a miss; it is never returned or deleted outside the cache's ownership
    /// protocol. The caller retains source ownership independently while preparing the key and awaiting this
    /// method, because a hit never invokes the input factory. Expected optional storage failures are handled
    /// by the shared cache; native, acquisition and cleanup failures remain observable. Cache I/O runs on
    /// background tasks. Calls waiting for admission remain the caller's bounded scheduling responsibility.
    /// </remarks>
    public async Task<DecodedImage> GetAsync(ThumbnailCacheKey? key,
        Func<CancellationToken, Task<NativeSceneInput>> acquire, NativeSceneCaptureRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(acquire);
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(_stopping, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_stopping, this);
            cancellationToken.ThrowIfCancellationRequested();
            var storageKey = key is null ? null : CreateStorageKey(key, request);
            (ThumbnailDiskCache? Cache, DecodedImage? Image) cached = default;
            if (storageKey is not null && _cache is not null)
                cached = await Task.Run(() => ReadCache(storageKey, cancellationToken), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (cached.Image is { } hit && hit.Width == request.Width && hit.Height == request.Height) return hit;

            _capture ??= new NativeSceneCapture();
            var image = await _capture.CaptureAsync(acquire, request, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (cached.Cache is { } cache && storageKey is not null)
            {
                await Task.Run(() => cache.TryStore(storageKey, image, cancellationToken), cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }
            return image;
        }
        finally { _gate.Release(); }
    }

    /// <summary>Stops admission and drains capture work before releasing the owned native device and render thread.</summary>
    /// <returns>Completion after every admitted request and native retirement has finished.</returns>
    /// <remarks>Callers cancel and drain their thumbnail worker before releasing its source snapshot. This method
    /// does not cancel source-owned tokens or dispose shared application storage. Native cleanup failures retain
    /// the capture owner for a later disposal attempt and remain observable to all callers. Concurrent calls
    /// serialize through the same admission gate; a failed cleanup never reopens request admission.</remarks>
    public async ValueTask DisposeAsync()
    {
        _stopping = true;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed) return;
            if (_capture is not null) await _capture.DisposeAsync().ConfigureAwait(false);
            _capture = null;
            _disposed = true;
        }
        finally { _gate.Release(); }
    }

    /// <summary>Opens optional persistence and reads owned pixels on an already scheduled background worker.</summary>
    /// <param name="key">The complete producer-namespaced storage key.</param>
    /// <param name="cancellationToken">Cancels cache initialization, lease admission and bounded reads.</param>
    /// <returns>The optional shared storage instance and a verified image, or null image on a miss.</returns>
    private (ThumbnailDiskCache? Cache, DecodedImage? Image) ReadCache(ThumbnailCacheKey key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cache = _cache?.TryOpen(cancellationToken);
        return (cache, cache?.TryRead(key, cancellationToken));
    }

    /// <summary>Separately frames a fixed producer revision, caller digest and output dimensions into a bounded identity.</summary>
    /// <param name="key">The caller's complete source and rendering identity.</param>
    /// <param name="request">The positive output dimensions, already validated by the capture request.</param>
    /// <returns>A new digest independent of display labels and source generations.</returns>
    private static ThumbnailCacheKey CreateStorageKey(ThumbnailCacheKey key, NativeSceneCaptureRequest request)
    {
        using var identity = new MemoryStream(128);
        using (var writer = new BinaryWriter(identity, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write("shared-native-scene-thumbnail-v1");
            writer.Write(key.Digest);
            writer.Write(request.Width);
            writer.Write(request.Height);
        }
        return new ThumbnailCacheKey(identity.GetBuffer().AsSpan(0, checked((int)identity.Length)));
    }
}
