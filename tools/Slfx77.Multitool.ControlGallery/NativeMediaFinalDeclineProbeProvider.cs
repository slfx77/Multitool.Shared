using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Runs an explicitly injected provider failure through the actual provider chain.</summary>
/// <param name="open">The controlled outcome invoked through the real chain.</param>
internal sealed class NativeMediaFinalDeclineProbeProvider(
    Func<MediaDecoderInput, CancellationToken, ValueTask<IDecodedMediaDecoder?>> open) : IMediaDecoderProvider
{
    /// <summary>Identifies only this diagnostic provider, never an implemented game codec.</summary>
    public string Id => "final-decline-probe";

    /// <summary>Delegates the controlled observation without substituting the owning chain.</summary>
    /// <param name="input">The actual retained input passed by the production request.</param>
    /// <param name="cancellationToken">The same request lifetime.</param>
    /// <returns>The supplied provider outcome.</returns>
    public ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input,
        CancellationToken cancellationToken = default) => open(input, cancellationToken);
}
