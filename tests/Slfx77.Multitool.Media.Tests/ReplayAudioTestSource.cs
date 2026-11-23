using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Produces deterministic complete PCM frames with controllable extent, cancellation and cleanup failures.</summary>
internal sealed class ReplayAudioTestSource : ISeekableAudioSource, IAudioAnalysisIdentityProvider
{
    /// <summary>Creates a fixed-length source, with optional deliberate disagreement between actual and declared extent.</summary>
    /// <param name="frames">Declared frame count, including invalid metadata used by admission tests.</param>
    /// <param name="actualFrames">Actual complete frames available from the fixture.</param>
    public ReplayAudioTestSource(long? frames = 10003, long? actualFrames = null)
    {
        FrameCount = frames;
        ActualFrames = actualFrames ?? Math.Max(0, frames ?? 0);
    }

    /// <summary>The actual renderer extent, independent of deliberately malformed declared metadata.</summary>
    public long ActualFrames { get; }

    /// <summary>Limits returned frames to exercise legal short complete-frame reads.</summary>
    public int MaximumReturnedFrames { get; init; } = int.MaxValue;

    /// <summary>Overrides only the reported sample count to exercise invalid cursor results.</summary>
    public int? ReportedSampleCount { get; init; }

    /// <summary>Runs after rendering to model cancellation that arrives while a source is working.</summary>
    public Action? AfterRead { get; init; }

    /// <summary>Records requested frame counts, including the one-frame EOF probe.</summary>
    public List<int> ReadRequests { get; } = [];

    /// <summary>The number of cleanup attempts that must fail without releasing the source.</summary>
    public int DisposalFailuresRemaining { get; set; }

    /// <summary>The exact injected cleanup error, allowing preservation checks without string matching.</summary>
    public IOException DisposalFailure { get; } = new("Synthetic cursor cleanup failed.");

    /// <summary>Counts actual source cleanup attempts.</summary>
    public int DisposalAttempts { get; private set; }

    /// <summary>Whether source cleanup eventually completed.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>The renderer's actual dependency identity, when available.</summary>
    public AudioWaveformCacheKey? Identity { get; init; }

    /// <summary>Counts identity queries to detect accidental reads or unnecessary reopening.</summary>
    public int IdentityCalls { get; private set; }

    /// <inheritdoc />
    public int SampleRate { get; set; } = 48000;

    /// <inheritdoc />
    public int Channels { get; set; } = 2;

    /// <inheritdoc />
    public long? FrameCount { get; set; }

    /// <inheritdoc />
    /// <summary>Advertises no native seeking so the wrapper must open an independent cursor and replay frames.</summary>
    public DecodedMediaSeekKind SeekKind => DecodedMediaSeekKind.None;

    /// <inheritdoc />
    public long FramePosition { get; set; }

    /// <inheritdoc />
    /// <summary>Counts a live identity query and returns the configured identity without reading or moving PCM.</summary>
    /// <param name="cancellationToken">Cancellation checked after disposal admission and before counting the query.</param>
    /// <returns>The same configured identity reference, or null when none was supplied.</returns>
    public ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        IdentityCalls++;
        return ValueTask.FromResult(Identity);
    }

    /// <inheritdoc />
    /// <summary>
    ///     Renders deterministic complete frames, advances the fixture cursor and invokes its post-read hook before
    ///     reporting a count.
    /// </summary>
    /// <param name="samples">
    ///     Caller-owned interleaved output memory; tests provide valid channel metadata before admitted
    ///     reads.
    /// </param>
    /// <param name="cancellationToken">
    ///     Checked with disposal before rendering; cancellation triggered by the hook is left for
    ///     the wrapper to observe.
    /// </param>
    /// <returns>The number of float samples written unless ReportedSampleCount deliberately substitutes an invalid result.</returns>
    /// <remarks>
    ///     Records requested frames and honors the fixture's short-read limit and actual extent, independently of declared
    ///     FrameCount.
    ///     No automatic rollback occurs when the post-read hook cancels or throws.
    /// </remarks>
    public ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        var requested = samples.Length / Channels;
        ReadRequests.Add(requested);
        var frames = (int)Math.Min(Math.Min(requested, MaximumReturnedFrames), ActualFrames - FramePosition);
        for (var frame = 0; frame < frames; frame++)
        for (var channel = 0; channel < Channels; channel++)
        {
            samples.Span[frame * Channels + channel] = Sample(FramePosition + frame, channel);
        }

        FramePosition += frames;
        AfterRead?.Invoke();
        return ValueTask.FromResult(ReportedSampleCount ?? frames * Channels);
    }

    /// <inheritdoc />
    /// <summary>Returns an unsupported-seek failure for every request, requiring independent replay instead.</summary>
    /// <param name="frameIndex">The requested position, ignored without moving the fixture cursor.</param>
    /// <param name="cancellationToken">Unused; even canceled requests receive the same unsupported-seek failure.</param>
    /// <returns>A faulted operation containing NotSupportedException.</returns>
    public ValueTask<long> SeekAsync(long frameIndex, CancellationToken cancellationToken = default)
    {
        return ValueTask.FromException<long>(new NotSupportedException("The fixture requires independent replay."));
    }

    /// <inheritdoc />
    /// <summary>
    ///     Counts each cleanup attempt, preserves the cursor while configured failures remain, and then marks it
    ///     disposed.
    /// </summary>
    /// <returns>A faulted operation with the exact retained DisposalFailure, or completed cleanup when no failures remain.</returns>
    /// <remarks>
    ///     Each injected failure decrements the remaining count; repeated successful calls are still counted to expose
    ///     duplicate retirement.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        DisposalAttempts++;
        if (DisposalFailuresRemaining > 0)
        {
            DisposalFailuresRemaining--;
            return ValueTask.FromException(DisposalFailure);
        }

        IsDisposed = true;
        return ValueTask.CompletedTask;
    }

    /// <summary>Produces deterministic stereo values from the absolute frame, independent of chunk boundaries.</summary>
    /// <param name="frame">The absolute complete frame index.</param>
    /// <param name="channel">The interleaved channel index.</param>
    /// <returns>A normalized sample retaining channel polarity.</returns>
    public static float Sample(long frame, int channel)
    {
        return frame % 1000 / 1000f * (channel % 2 == 0 ? 1 : -1);
    }
}
