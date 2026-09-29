using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Observes decoded-owner disposal without creating a decoder or native media source.</summary>
internal sealed class NativeDecodedPresentationTestSession : IDecodedMediaSession
{
    private readonly Func<ValueTask>? _dispose;

    /// <summary>Creates an owner with optional controlled disposal for ordering and reentrancy checks.</summary>
    /// <param name="dispose">Optional action invoked whenever disposal is requested.</param>
    internal NativeDecodedPresentationTestSession(Func<ValueTask>? dispose = null)
    {
        _dispose = dispose;
    }

    /// <summary>The number of disposal calls, including calls that fail or remain pending.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>Configurable metadata for selection checks, empty by default for retirement-only tests.</summary>
    public DecodedMediaDescription Description { get; init; } = new([], TimeSpan.Zero, null, DecodedMediaSeekKind.None);

    /// <summary>The selected occurrences, changed directly only to model an already completed coordinated seek.</summary>
    public DecodedMediaTrackSelection Selection { get; set; } = new(null, null);

    /// <summary>The generation remains zero because this session never decodes or seeks.</summary>
    public long Generation => 0;

    /// <summary>Rejects unexpected video reads in a disposal-only test.</summary>
    /// <param name="cancellationToken">Unused because this test session cannot read.</param>
    /// <returns>No sample; this method always throws.</returns>
    public ValueTask<DecodedVideoSample?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The retirement fixture does not decode video.");
    }

    /// <summary>Rejects unexpected audio reads in a disposal-only test.</summary>
    /// <param name="maximumFrames">Unused because this test session cannot read.</param>
    /// <param name="cancellationToken">Unused because this test session cannot read.</param>
    /// <returns>No sample; this method always throws.</returns>
    public ValueTask<DecodedAudioSample?> ReadAudioAsync(int maximumFrames,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The retirement fixture does not decode audio.");
    }

    /// <summary>Rejects unexpected seeking in a disposal-only test.</summary>
    /// <param name="request">Unused because this test session cannot seek.</param>
    /// <param name="cancellationToken">Unused because this test session cannot seek.</param>
    /// <returns>No position; this method always throws.</returns>
    public ValueTask<DecodedMediaSeekResult> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The retirement fixture does not seek.");
    }

    /// <summary>Records the call and runs the optional controlled cleanup.</summary>
    /// <returns>The configured cleanup or an already completed operation.</returns>
    public ValueTask DisposeAsync()
    {
        DisposeCalls++;
        return _dispose?.Invoke() ?? ValueTask.CompletedTask;
    }
}
