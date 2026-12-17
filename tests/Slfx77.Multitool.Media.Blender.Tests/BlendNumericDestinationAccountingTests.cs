// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks that persistent numeric-query accounting follows actual search and local traversal work.</summary>
public sealed class BlendNumericDestinationAccountingTests
{
    private const int Components = 16;
    private static readonly int[] KeyCounts = [64, 4096];

    /// <summary>Exact-key, between-key and narrow-range queries visit only logarithmic searches and nearby controls.</summary>
    /// <param name="query">Zero selects a matching key, one a between-key instant, and two a narrow interval.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void DenseLocalQueriesHaveLogarithmicWorkAndUnchangedBounds(int query)
    {
        var token = TestContext.Current.CancellationToken;
        var sparse = Prepare(64);
        var dense = Prepare(4096);
        var sparseWork = MeasureLocal(sparse);
        var denseWork = MeasureLocal(dense);
        Assert.InRange(denseWork, 1, 3 * 12 + 3 * Components + 6);
        Assert.InRange(denseWork - sparseWork, 0, 3 * 6 + 3);

        // <summary>Compares a charged interval query with its uncharged result and returns the work count for the selected key neighborhood.</summary>
        // <param name="result">Destination whose middle key anchors the captured query variant.</param>
        int MeasureLocal(BlendNumericDestinationResult result)
        {
            var key = result.Times[result.Times.Count / 2];
            var first = query == 0 ? key : key + .0001f;
            var last = query == 2 ? key + .0002f : first;
            var expected = result.Enclose(first, last, token);
            var charged = 0;
            var actual = result.Enclose(first, last, token, count => charged += count);
            Assert.Equal(expected, actual);
            return charged;
        }
    }

    /// <summary>Repeated full-playback queries reuse owned complete bounds with work independent of the key count.</summary>
    [Fact]
    public void FullWindowWorkIsIndependentOfKeyCountAndRetainsCompleteBounds()
    {
        var token = TestContext.Current.CancellationToken;
        foreach (var keyCount in KeyCounts)
        {
            var result = Prepare(keyCount);
            var charged = 0;
            var actual = result.Enclose(0, result.PlaybackDurationSeconds, token, count => charged += count);
            Assert.Equal(result.RuntimeEnvelope, actual);
            Assert.Equal(Components, charged);
            charged = 0;
            Assert.Equal(actual, result.Enclose(0, result.PlaybackDurationSeconds, token, count => charged += count));
            Assert.Equal(Components, charged);
        }
    }

    /// <summary>One stored endpoint bit outside the complete-range identity retains the local chord query.</summary>
    /// <param name="changeFirst">Moves the start inward instead of the end.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NearFullWindowsDoNotReuseTheCompleteEnvelope(bool changeFirst)
    {
        var token = TestContext.Current.CancellationToken;
        var result = Prepare(64);
        var first = changeFirst ? float.Epsilon : 0;
        var last = changeFirst ? result.PlaybackDurationSeconds : MathF.BitDecrement(result.PlaybackDurationSeconds);
        var charged = 0;
        var actual = result.Enclose(first, last, token, count => charged += count);
        Assert.Equal(result.Enclose(first, last, token), actual);
        Assert.True(charged > Components);
    }

    /// <summary>A callback refusal or cancellation on the final admitted unit prevents publication and preserves identity.</summary>
    /// <param name="cancel">Cancels from the work observer instead of throwing its exact budget refusal.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkObserverFailureOrCancellationPublishesNoWindow(bool cancel)
    {
        var token = TestContext.Current.CancellationToken;
        var result = Prepare(64);
        var completeWork = 0;
        var expected = result.Enclose(0, result.PlaybackDurationSeconds, token, count => completeWork += count);
        var failure = new NotSupportedException("The persistent work allowance is exhausted.");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        IReadOnlyList<SceneClockInterval>? published = null;
        var admitted = 0;
        var error = Record.Exception(() => published = result.Enclose(0, result.PlaybackDurationSeconds,
            cancellation.Token, count =>
            {
                if (admitted + count == completeWork)
                {
                    if (cancel)
                    {
                        cancellation.Cancel();
                    }
                    else
                    {
                        throw failure;
                    }
                }

                admitted += count;
            }));
        Assert.Null(published);
        if (cancel)
        {
            Assert.Equal(cancellation.Token, Assert.IsType<OperationCanceledException>(error).CancellationToken);
        }
        else
        {
            Assert.Same(failure, error);
        }

        Assert.Equal(cancel ? completeWork : completeWork - 1, admitted);
        Assert.Equal(expected, result.Enclose(0, result.PlaybackDurationSeconds, token));
    }

    /// <summary>Builds an immutable full-width curve whose spacing exceeds the native fuzzy matching reach.</summary>
    private static BlendNumericDestinationResult Prepare(int keyCount)
    {
        var times = new float[keyCount];
        var values = new float[keyCount * Components];
        for (var key = 0; key < keyCount; key++)
        {
            times[key] = key / 1024f;
            for (var lane = 0; lane < Components; lane++)
            {
                values[key * Components + lane] = (key + lane) / 4096f;
            }
        }

        return BlendNumericDestinationCertificate.Prepare(times, values, Components, SceneInterpolation.Linear, null,
            TestContext.Current.CancellationToken);
    }
}
