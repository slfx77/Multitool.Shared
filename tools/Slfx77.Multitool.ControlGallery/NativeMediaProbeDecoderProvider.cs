using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Counts real fallback admission calls, failing unexpected calls or delegating to an explicitly supplied provider.</summary>
internal sealed class NativeMediaProbeDecoderProvider : IMediaDecoderProvider
{
    private readonly IMediaDecoderProvider? _inner;
    private readonly Func<MediaDecoderInput, CancellationToken, ValueTask>? _beforeOpen;
    private int _calls;

    /// <summary>Configures a forbidden fallback by default, or a counted real provider for the optional native-unsupported fixture.</summary>
    /// <param name="inner">The real provider, or null to reject any invocation.</param>
    /// <param name="beforeOpen">Optional fixture gate before actual decoding; it must honor cancellation.</param>
    internal NativeMediaProbeDecoderProvider(IMediaDecoderProvider? inner = null,
        Func<MediaDecoderInput, CancellationToken, ValueTask>? beforeOpen = null)
    { _inner = inner; _beforeOpen = beforeOpen; }

    /// <summary>The stable diagnostic identity for this fixture provider.</summary>
    public string Id => "native-file-probe-fallback";

    /// <summary>The actual number of provider invocations, including any failed invocation.</summary>
    internal int Calls => Volatile.Read(ref _calls);

    /// <summary>Records entry before delegating, so successful native playback cannot silently consult a decoded provider.</summary>
    /// <param name="input">The same caller-retained immutable source supplied to native admission.</param>
    /// <param name="cancellationToken">The original preparation lifetime.</param>
    /// <returns>The real fallback decoder when one was explicitly supplied.</returns>
    /// <exception cref="InvalidOperationException">A path expected to remain native calls the fallback provider.</exception>
    public async ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _calls);
        if (_inner is null) throw new InvalidOperationException("Native admission unexpectedly invoked a fallback decoder.");
        if (_beforeOpen is not null) await _beforeOpen(input, cancellationToken).ConfigureAwait(false);
        return await _inner.TryOpenAsync(input, cancellationToken).ConfigureAwait(false);
    }
}
