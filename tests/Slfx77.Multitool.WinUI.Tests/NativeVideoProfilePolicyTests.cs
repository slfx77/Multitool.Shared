using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Checks documented native H.264 geometry admission without a Windows decoder or a decoded playback substitute.</summary>
public sealed class NativeVideoProfilePolicyTests
{
    private const string SmallTrackReason =
        "Windows H.264 decoding requires at least 48 x 48 pixels; this track is 32 x 24.";

    /// <summary>The documented minimum is inclusive and does not impose an inferred maximum resolution.</summary>
    /// <param name="width">The known coded width.</param>
    /// <param name="height">The known coded height.</param>
    [Theory]
    [InlineData(48u, 48u)]
    [InlineData(48u, 96u)]
    [InlineData(96u, 48u)]
    [InlineData(96u, 64u)]
    [InlineData(128u, 96u)]
    [InlineData(uint.MaxValue, uint.MaxValue)]
    public void MinimumBoundaryAndLargerGeometryRemainUnclassified(uint width, uint height)
    {
        Assert.Null(NativeVideoProfilePolicy.GetUnsupportedReason("H264", width, height));
        Assert.Null(NativeVideoProfilePolicy.GetUnsupportedReason("H264ES", width, height));
    }

    /// <summary>Either undersized axis establishes the exact Windows decoder constraint.</summary>
    /// <param name="width">The complete source width.</param>
    /// <param name="height">The complete source height.</param>
    [Theory]
    [InlineData(47u, 48u)]
    [InlineData(48u, 47u)]
    [InlineData(1u, 96u)]
    [InlineData(96u, 1u)]
    [InlineData(32u, 24u)]
    [InlineData(48u, 32u)]
    public void EachAxisUsesTheDocumentedMinimum(uint width, uint height)
    {
        Assert.Equal(FormattableString.Invariant(
                $"Windows H.264 decoding requires at least 48 x 48 pixels; this track is {width} x {height}."),
            NativeVideoProfilePolicy.GetUnsupportedReason("H264", width, height));
    }

    /// <summary>Partial geometry never becomes a refusal based on one known small axis.</summary>
    /// <param name="width">The width, possibly unknown.</param>
    /// <param name="height">The height, possibly unknown.</param>
    [Theory]
    [InlineData(0u, 0u)]
    [InlineData(0u, 24u)]
    [InlineData(32u, 0u)]
    [InlineData(0u, 96u)]
    [InlineData(128u, 0u)]
    public void UnknownGeometryRemainsUnknown(uint width, uint height)
    {
        Assert.Null(NativeVideoProfilePolicy.GetUnsupportedReason("H264", width, height));
    }

    /// <summary>WinRT strings and the two verified Media Foundation subtype identities admit case-insensitive comparison.</summary>
    /// <param name="subtype">An H.264 subtype name or Windows SDK GUID alias.</param>
    [Theory]
    [InlineData("H264")]
    [InlineData("h264")]
    [InlineData("H264ES")]
    [InlineData("H264Es")]
    [InlineData("h264_es")]
    [InlineData("MFVideoFormat_H264")]
    [InlineData("mfvideoformat_h264_es")]
    [InlineData("34363248-0000-0010-8000-00aa00389b71")]
    [InlineData("{34363248-0000-0010-8000-00AA00389B71}")]
    [InlineData("3F40F4F0-5622-4FF8-B6D8-A17A584BEE5E")]
    [InlineData("{3f40f4f0-5622-4ff8-b6d8-a17a584bee5e}")]
    public void VerifiedSubtypeAliasesHaveTheSameExactReason(string subtype)
    {
        Assert.Equal(SmallTrackReason, NativeVideoProfilePolicy.GetUnsupportedReason(subtype, 32, 24));
    }

    /// <summary>Other codecs, raw decoded subtypes and unrecognized labels receive no H.264 restriction.</summary>
    /// <param name="subtype">An unknown identity or a subtype outside the encoded H.264 policy.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("H.264")]
    [InlineData("avc1")]
    [InlineData("HEVC")]
    [InlineData("H264_HDCP")]
    [InlineData("NV12")]
    [InlineData("BGRA8")]
    [InlineData("ARGB32")]
    [InlineData("34363249-0000-0010-8000-00aa00389b71")]
    public void UnknownOrDecodedRawSubtypesRemainUnclassified(string? subtype)
    {
        Assert.Null(NativeVideoProfilePolicy.GetUnsupportedReason(subtype, 32, 24));
    }

    /// <summary>A separately proven profile refusal neither rewrites the native status nor fabricates a native failure.</summary>
    /// <param name="status">A fully supported, degraded or unrecognized native decoder status.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(99)]
    public void SelectedProfileRefusalPreservesNativeStatus(int status)
    {
        var original = new NativeMediaTrackSupportState(status, null, SmallTrackReason);
        NativeMediaTrackSupportState[] tracks = [original];
        var failure = Assert.IsType<NativeMediaUnsupportedException>(
            NativeMediaTrackSupportPolicy.Inspect(tracks, 0, true, "video"));
        Assert.Equal(original, Assert.Single(tracks));
        Assert.Equal(status, tracks[0].DecoderStatus);
        Assert.Equal(0, failure.NativeErrorCode);
        Assert.Null(failure.ExtendedErrorCode);
        Assert.Null(failure.InnerException);
        Assert.False(failure.IsMissingCodec);
        Assert.Equal(SmallTrackReason, failure.ProfileConstraint);
        Assert.Equal(FormattableString.Invariant($"Windows video track 0 reported decoder status {status}. ") +
                     SmallTrackReason, failure.Message);
    }

    /// <summary>
    ///     Playable or unresolved alternatives prevent initial absent-selection inference, and later deselection stays
    ///     intentional.
    /// </summary>
    [Fact]
    public void MixedAlternativesAndLaterDeselectionKeepTheirExistingMeaning()
    {
        NativeMediaTrackSupportState[] mixed = [new(0, null, SmallTrackReason), new(0, null), new(3, null)];
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(mixed, -1, true, "video"));
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(mixed, 1, true, "video"));
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(mixed, 2, false, "video"));
        Assert.IsType<NativeMediaUnsupportedException>(NativeMediaTrackSupportPolicy.Inspect(mixed, 0, false, "video"));
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(
            [new NativeMediaTrackSupportState(0, null, SmallTrackReason), new NativeMediaTrackSupportState(99, null)],
            -1, true, "video"));
        NativeMediaTrackSupportState[] refused = [new(3, null, SmallTrackReason), new(1, null), new(2, null)];
        var failure = Assert.IsType<NativeMediaUnsupportedException>(
            NativeMediaTrackSupportPolicy.Inspect(refused, -1, true, "video"));
        Assert.Equal(SmallTrackReason, failure.ProfileConstraint);
        Assert.Equal(0, failure.NativeErrorCode);
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(refused, -1, false, "video"));
    }

    /// <summary>Unknown status without an explicit nonblank reason still proves no unsupported profile.</summary>
    /// <param name="reason">Absent or blank profile metadata.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void UnknownStatusAloneDoesNotRefuse(string? reason)
    {
        NativeMediaTrackSupportState[] tracks = [new(99, null, reason)];
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(tracks, 0, true, "video"));
        Assert.Null(NativeMediaTrackSupportPolicy.Inspect(tracks, -1, true, "video"));
    }

    /// <summary>Original operational errors override a profile-only refusal without changing their object or HRESULT.</summary>
    /// <param name="hresult">A missing-file, access, abort, memory, generic or ambiguous media-type error.</param>
    [Theory]
    [InlineData(unchecked((int)0x80070002))]
    [InlineData(unchecked((int)0x80070003))]
    [InlineData(unchecked((int)0x80070005))]
    [InlineData(unchecked((int)0x80004004))]
    [InlineData(unchecked((int)0x8007000E))]
    [InlineData(unchecked((int)0x80004005))]
    [InlineData(unchecked((int)0xC00D36B4))]
    public void OriginalOpeningErrorTakesPrecedence(int hresult)
    {
        var original = new NativeMediaPolicyTestException("Original opening error", hresult);
        foreach (var status in new[] { 0, 3, 99 })
        {
            NativeMediaTrackSupportState[] tracks = [new(status, original, SmallTrackReason)];
            Assert.Same(original, NativeMediaTrackSupportPolicy.Inspect(tracks, 0, true, "video"));
            Assert.Same(original, NativeMediaTrackSupportPolicy.Inspect(tracks, -1, true, "video"));
            Assert.Equal(hresult, tracks[0].OpenError!.HResult);
        }
    }

    /// <summary>Cancellation, access and memory exception identities survive profile metadata and unsupported statuses.</summary>
    [Fact]
    public void OperationalExceptionTypesPreserveIdentity()
    {
        var canceled = new CancellationToken(true);
#pragma warning disable CA2201 // Supply the actual native failure type to verify it propagates unchanged instead of triggering codec fallback.
        Exception[] errors =
        [
            new OperationCanceledException(canceled), new UnauthorizedAccessException("access"),
            new OutOfMemoryException("memory")
        ];
#pragma warning restore CA2201
        foreach (var error in errors)
        {
            foreach (var status in new[] { 0, 1, 2, 3, 99 })
            {
                Assert.Same(error,
                    NativeMediaTrackSupportPolicy.Inspect(
                        [new NativeMediaTrackSupportState(status, error, SmallTrackReason)], 0, true, "video"));
            }

            Assert.Null(NativeMediaTrackSupportPolicy.Inspect(
            [
                new NativeMediaTrackSupportState(0, error, SmallTrackReason), new NativeMediaTrackSupportState(0, null)
            ], 1, true, "video"));
        }

        Assert.Equal(canceled, ((OperationCanceledException)errors[0]).CancellationToken);
    }

    /// <summary>Actual native unsupported status and missing-codec HRESULTs keep their established structured classification.</summary>
    [Fact]
    public void OriginalNativeUnsupportedFailuresRemainNativeFailures()
    {
        foreach (var status in new[] { 1, 2 })
        {
            var failure = Assert.IsType<NativeMediaUnsupportedException>(
                NativeMediaTrackSupportPolicy.Inspect(
                    [new NativeMediaTrackSupportState(status, null, SmallTrackReason)], 0, true, "video"));
            Assert.Equal(4, failure.NativeErrorCode);
            Assert.Null(failure.ProfileConstraint);
        }

        var missing = new NativeMediaPolicyTestException("Missing codec", unchecked((int)0xC00D5212));
        var missingFailure = Assert.IsType<NativeMediaUnsupportedException>(
            NativeMediaTrackSupportPolicy.Inspect([new NativeMediaTrackSupportState(0, missing, SmallTrackReason)], 0,
                true, "video"));
        Assert.Same(missing, missingFailure.InnerException);
        Assert.Equal(missing.HResult, missingFailure.ExtendedErrorCode);
        Assert.True(missingFailure.IsMissingCodec);
        Assert.Null(missingFailure.ProfileConstraint);
    }

    /// <summary>The named factory keeps its exact constraint separate from native status and rejects absent evidence.</summary>
    [Fact]
    public void ProfileFactoryRetainsExactEvidenceWithoutNativeError()
    {
        var failure = NativeMediaUnsupportedException.FromProfileConstraint(SmallTrackReason, "track diagnostic");
        Assert.Equal(SmallTrackReason, failure.ProfileConstraint);
        Assert.Equal("track diagnostic", failure.Message);
        Assert.Equal(0, failure.NativeErrorCode);
        Assert.Null(failure.ExtendedErrorCode);
        Assert.Null(failure.InnerException);
        Assert.False(failure.IsMissingCodec);
        Assert.Throws<ArgumentException>(() =>
            NativeMediaUnsupportedException.FromProfileConstraint(" ", "track diagnostic"));
    }
}
