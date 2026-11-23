using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies identity forwarding through the production decoder session's cancellation and retirement boundary.</summary>
public sealed class DecodedMediaAnalysisIdentityTests
{
    /// <summary>Identity work preserves the provider result, rejects canceled results and drains before decoder-input release.</summary>
    [Fact]
    public async Task IdentityForwardingAndCancellationRetainDecoderUntilProviderDrains()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = new AudioWaveformCacheKey([1, 2, 3]);
        var calls = 0;
        var decoder = new DecodedMediaIdentityTestDecoder
        {
            Identity = async _ =>
            {
                if (++calls == 1)
                {
                    return expected;
                }

                entered.TrySetResult();
                await release.Task.ConfigureAwait(false);
                return expected;
            }
        };
        var session = new DecodedMediaSession(decoder);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        try
        {
            var selection = session.Selection;
            Assert.Same(expected, await session.GetAnalysisIdentityAsync(TestContext.Current.CancellationToken));
            Assert.Equal(selection, session.Selection);
            Assert.Equal(0, session.Generation);
            var pending = session.GetAnalysisIdentityAsync(cancellation.Token).AsTask();
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            cancellation.Cancel();
            Assert.True(decoder.IdentityToken.IsCancellationRequested);
            Assert.False(pending.IsCompleted);
            var retirement = session.DisposeAsync().AsTask();
            Assert.False(retirement.IsCompleted);
            Assert.Equal(0, decoder.Disposals);
            release.TrySetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            await retirement.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(2, decoder.IdentityCalls);
            Assert.Equal(0, decoder.AudioReads);
            Assert.Equal(0, decoder.VideoReads);
            Assert.Equal(1, decoder.Disposals);
            Assert.False(decoder.DisposedDuringIdentity);
        }
        finally
        {
            release.TrySetResult();
            await session.DisposeAsync();
        }
    }
}
