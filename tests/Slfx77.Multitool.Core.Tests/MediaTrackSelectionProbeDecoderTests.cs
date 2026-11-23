// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.ControlGallery;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the real probe's seek interception independently of native scheduling and decoder timing.</summary>
public sealed class MediaTrackSelectionProbeDecoderTests
{
    /// <summary>A predecessor restore must finish without consuming the gate reserved for the exact replacement selection.</summary>
    /// <param name="video">The preceding seek's selected video occurrence, including an audio-only bridge.</param>
    /// <param name="audio">The preceding seek's selected audio occurrence.</param>
    [Theory]
    [InlineData("video-original", "audio-original")]
    [InlineData("video-alternate", "audio-original")]
    [InlineData("video-original", "audio-alternate")]
    [InlineData(null, "audio-alternate")]
    public async Task DifferentSelectionForwardsWithoutConsumingGate(string? video, string audio)
    {
        var inner = new MediaTrackSelectionProbeTestDecoder();
        await using var probe = new MediaTrackSelectionProbeDecoder(inner);
        var expected = new DecodedMediaTrackSelection("video-alternate", "audio-alternate");
        var entered = probe.BlockNextSeek(expected);
        var previous = new DecodedMediaSeekRequest(inner.Description.TimelineOrigin + TimeSpan.FromMilliseconds(125),
            new DecodedMediaTrackSelection(video, audio));
        var forwarded = probe.SeekAsync(previous, TestContext.Current.CancellationToken).AsTask();
        Task<DecodedMediaPosition>? blocked = null;
        try
        {
            Assert.True(forwarded.IsCompletedSuccessfully);
            var previousResult = await forwarded;
            Assert.False(entered.IsCompleted);
            Assert.Same(previous, Assert.Single(inner.Seeks));
            Assert.Equal(new DecodedMediaPosition(previous.Position, previous.Selection), previousResult);
            Assert.Equal(previous.Selection, probe.Selection);
            Assert.Same(inner.Description, probe.Description);

            // A distinct equal record must match; occurrence values, not object identity, define the requested pair.
            var requested = new DecodedMediaSeekRequest(inner.Description.TimelineOrigin,
                new DecodedMediaTrackSelection("video-alternate", "audio-alternate"));
            blocked = probe.SeekAsync(requested, TestContext.Current.CancellationToken).AsTask();
            await entered.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.False(blocked.IsCompleted);
            Assert.Single(inner.Seeks);
            Assert.Equal(previous.Selection, probe.Selection);
            Assert.Equal(0, inner.DisposeCalls);

            probe.ReleaseBlockedSeek();
            var actual = await blocked.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Equal(new DecodedMediaPosition(requested.Position, expected), actual);
            Assert.Collection(inner.Seeks, item => Assert.Same(previous, item), item => Assert.Same(requested, item));
            Assert.Equal(TestContext.Current.CancellationToken, inner.LastSeekToken);
            Assert.Equal(expected, probe.Selection);
            Assert.Equal(0, probe.CanceledSeeks);
            Assert.Equal(0, probe.DisposeCalls);
            Assert.Equal(0, probe.LateCalls);
        }
        finally
        {
            probe.ReleaseBlockedSeek();
            await forwarded;
            if (blocked is not null)
            {
                await blocked;
            }
        }
    }

    /// <summary>Canceling the intended interception leaves the actual decoder's position, selection and ownership untouched.</summary>
    [Fact]
    public async Task MatchingSeekCancellationRetainsDecoderForSubsequentWork()
    {
        var inner = new MediaTrackSelectionProbeTestDecoder();
        await using var probe = new MediaTrackSelectionProbeDecoder(inner);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var original = probe.Selection;
        var expected = new DecodedMediaTrackSelection("video-alternate", "audio-alternate");
        var entered = probe.BlockNextSeek(expected);
        var requested = new DecodedMediaSeekRequest(inner.Description.TimelineOrigin, expected);
        var blocked = probe.SeekAsync(requested, cancellation.Token).AsTask();
        try
        {
            await entered.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.False(blocked.IsCompleted);
            Assert.Empty(inner.Seeks);
            cancellation.Cancel();
            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => blocked);
            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.Equal(1, probe.CanceledSeeks);
            Assert.Equal(original, probe.Selection);
            Assert.Empty(inner.Seeks);
            Assert.Equal(0, inner.DisposeCalls);
            Assert.Equal(0, probe.DisposeCalls);

            var forwarded = probe.SeekAsync(requested, TestContext.Current.CancellationToken);
            Assert.True(forwarded.IsCompletedSuccessfully);
            Assert.Equal(new DecodedMediaPosition(requested.Position, expected), await forwarded);
            Assert.Same(requested, Assert.Single(inner.Seeks));
            Assert.Equal(expected, probe.Selection);
            Assert.Equal(0, probe.LateCalls);
            await probe.DisposeAsync();
            await probe.DisposeAsync();
            Assert.Equal(1, probe.DisposeCalls);
            Assert.Equal(1, inner.DisposeCalls);
        }
        finally
        {
            cancellation.Cancel();
            probe.ReleaseBlockedSeek();
            try
            {
                await blocked;
            }
            catch (OperationCanceledException)
            {
            }
        }
    }
}
