using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Checks real selected-track policy independently of Windows codecs or a playback device.</summary>
public sealed class NativeMediaTrackSupportPolicyTests
{
    /// <summary>Supported and degraded selected tracks remain admitted despite unsupported alternatives.</summary>
    [Fact]
    public void SelectedPlayableTrackIgnoresUnsupportedAlternatives()
    {
        NativeMediaTrackSupportState[] tracks = [new(1, null), new(0, null), new(3, null)];
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(tracks, 1, true, "audio"));
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(tracks, 2, true, "audio"));
        Assert.IsType<NativeMediaUnsupportedException>(
            NativeMediaTrackSupportPolicy.Inspect(tracks, 0, false, "audio"));
    }

    /// <summary>Explicit unsupported subtype or properties trigger fallback even when no native HRESULT was supplied.</summary>
    /// <param name="status">The exact unsupported decoder status.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void SelectedUnsupportedTrackProducesTypedFailure(int status)
    {
        var failure = Assert.IsType<NativeMediaUnsupportedException>(
            NativeMediaTrackSupportPolicy.Inspect([new NativeMediaTrackSupportState(status, null)], 0, true, "video"));
        Assert.Equal(4, failure.NativeErrorCode);
        Assert.Null(failure.ExtendedErrorCode);
        Assert.Contains("video track 0", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Only the initial wholly unsupported unselected collection implies unsuccessful native selection.</summary>
    [Fact]
    public void InitialMissingSelectionDiffersFromIntentionalDeselection()
    {
        NativeMediaTrackSupportState[] unsupported = [new(1, null), new(2, null)];
        Assert.IsType<NativeMediaUnsupportedException>(
            NativeMediaTrackSupportPolicy.Inspect(unsupported, -1, true, "audio"));
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(unsupported, -1, false, "audio"));
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(
            [new NativeMediaTrackSupportState(1, null), new NativeMediaTrackSupportState(0, null)], -1, true, "audio"));
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(
            [new NativeMediaTrackSupportState(1, null), new NativeMediaTrackSupportState(3, null)], -1, true, "audio"));
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect([], -1, true, "audio"));
    }

    /// <summary>Explicit status may resolve an otherwise ambiguous native HRESULT while preserving the original error object.</summary>
    [Fact]
    public void ExplicitStatusRetainsOriginalError()
    {
        var original = new NativeMediaPolicyTestException("Unsupported encoder properties", unchecked((int)0xC00D36B4));
        var failure = Assert.IsType<NativeMediaUnsupportedException>(
            NativeMediaTrackSupportPolicy.Inspect([new NativeMediaTrackSupportState(2, original)], 0, true, "audio"));
        Assert.Same(original, failure.InnerException);
        Assert.Equal(original.HResult, failure.ExtendedErrorCode);
        Assert.False(failure.IsMissingCodec);
        Assert.Same(original,
            NativeMediaTrackSupportPolicy.Inspect([new NativeMediaTrackSupportState(0, original)], 0, true, "audio"));
    }

    /// <summary>Operational errors propagate unchanged despite stale unsupported metadata.</summary>
    /// <param name="hresult">An original file/access/abort/memory failure.</param>
    [Theory]
    [InlineData(unchecked((int)0x80070002))]
    [InlineData(unchecked((int)0x80070003))]
    [InlineData(unchecked((int)0x80070005))]
    [InlineData(unchecked((int)0x80004004))]
    [InlineData(unchecked((int)0x8007000E))]
    public void OperationalErrorsDoNotBecomeMissingCodecs(int hresult)
    {
        var original = new NativeMediaPolicyTestException("Operational failure", hresult);
        Assert.Same(original,
            NativeMediaTrackSupportPolicy.Inspect([new NativeMediaTrackSupportState(1, original)], 0, true, "audio"));
        Assert.Null(NativeMediaUnsupportedException.FromTrackStatus(2, original, "diagnostic"));
    }

    /// <summary>Cancellation keeps caller identity; unselected alternate failures do not fail the selected stream.</summary>
    [Fact]
    public void SelectedFailuresPreserveOwnershipAndCancellationIdentity()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var original = new OperationCanceledException(canceled.Token);
        Assert.Same(original,
            NativeMediaTrackSupportPolicy.Inspect([new NativeMediaTrackSupportState(2, original)], 0, true, "video"));
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(
            [new NativeMediaTrackSupportState(1, original), new NativeMediaTrackSupportState(0, null)], 1, true,
            "video"));
        var missingCodec = new NativeMediaPolicyTestException("Missing codec", unchecked((int)0xC00D5212));
        Assert.True(Assert.IsType<NativeMediaUnsupportedException>(
            NativeMediaTrackSupportPolicy.Inspect([new NativeMediaTrackSupportState(0, missingCodec)], 0, true,
                "audio")).IsMissingCodec);
    }

    /// <summary>Future or unresolved statuses remain unknown, and invalid selection/budget cannot hide as absent media.</summary>
    [Fact]
    public void UnknownStatusesAndBoundsRemainExplicit()
    {
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect([new NativeMediaTrackSupportState(99, null)], 0, true,
            "audio"));
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect([new NativeMediaTrackSupportState(99, null)], -1, true,
            "audio"));
        Assert.Throws<InvalidDataException>(() => NativeMediaTrackSupportPolicy.Inspect([], 0, true, "audio"));
        Assert.Throws<InvalidDataException>(() => NativeMediaTrackSupportPolicy.Inspect([], -2, true, "audio"));
        Assert.Throws<InvalidDataException>(() => NativeMediaTrackSupportPolicy.Inspect(
            new NativeMediaTrackSupportState[NativeMediaTrackSupportPolicy.MaximumTracks + 1], -1, false, "audio"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NativeMediaUnsupportedException.FromTrackStatus(3, null, "diagnostic"));
    }
}
