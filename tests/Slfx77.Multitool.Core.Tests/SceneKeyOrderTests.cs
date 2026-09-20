using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicit last-source-key selection without modifying authored arrays.</summary>
public sealed class SceneKeyOrderTests
{
    private static readonly float[] InterleavedTimes = [3, 1, 2, 1, 0, 3, 2];
    private static readonly int[] InterleavedIndices = [4, 3, 6, 5];
    private static readonly float[] DuplicateTimes = [2, 2, 2];
    private static readonly int[] DuplicateIndices = [2];
    private static readonly float[] SignedZeroTimes = [-0.0f, 1, 0.0f, -0.0f];
    private static readonly int[] SignedZeroIndices = [3, 1];
    private static readonly float[] SingleTime = [5];
    private static readonly int[] SingleIndex = [0];
    private static readonly float[] AdjacentTimes = [1, MathF.BitIncrement(1), 1];
    private static readonly int[] AdjacentIndices = [2, 1];

    /// <summary>Unsorted and interleaved duplicate keys retain their final original indices in time order.</summary>
    [Fact]
    public void UnsortedInterleavedDuplicatesSelectLastOriginalIndices()
    {
        var indices = SceneKeyOrder.LastAtEachTime(InterleavedTimes, TestContext.Current.CancellationToken);

        Assert.Equal(InterleavedIndices, indices);
    }

    /// <summary>A channel containing only duplicate times retains precisely its final source key.</summary>
    [Fact]
    public void DuplicateOnlyTimesRetainFinalSourceIndex()
    {
        var indices = SceneKeyOrder.LastAtEachTime(DuplicateTimes, TestContext.Current.CancellationToken);

        Assert.Equal(DuplicateIndices, indices);
    }

    /// <summary>Both zero signs share one timestamp and participate in last-source-index selection.</summary>
    [Fact]
    public void SignedZerosAreTheSameTime()
    {
        var indices = SceneKeyOrder.LastAtEachTime(SignedZeroTimes, TestContext.Current.CancellationToken);

        Assert.Equal(SignedZeroIndices, indices);
    }

    /// <summary>Adjacent representable times remain distinct because duplicate selection uses exact equality.</summary>
    [Fact]
    public void AdjacentFiniteTimesRemainDistinct()
    {
        var indices = SceneKeyOrder.LastAtEachTime(AdjacentTimes, TestContext.Current.CancellationToken);

        Assert.Equal(AdjacentIndices, indices);
    }

    /// <summary>Empty and single-key sources need no special caller handling.</summary>
    [Fact]
    public void EmptyAndSingleSourcesAreSupported()
    {
        Assert.Empty(SceneKeyOrder.LastAtEachTime(Array.Empty<float>(), TestContext.Current.CancellationToken));
        Assert.Equal(SingleIndex, SceneKeyOrder.LastAtEachTime(SingleTime, TestContext.Current.CancellationToken));
    }

    /// <summary>Selection leaves the source unchanged and owns its result after subsequent source edits.</summary>
    [Fact]
    public void SourceIsUnmodifiedAndResultIsOwned()
    {
        var source = (float[])InterleavedTimes.Clone();
        var indices = SceneKeyOrder.LastAtEachTime(source, TestContext.Current.CancellationToken);

        Assert.Equal(InterleavedTimes, source);
        Array.Fill(source, 99);
        Assert.Equal(InterleavedIndices, indices);
    }

    /// <summary>Mutable collection interfaces cannot replace, append or clear selected source indices.</summary>
    [Fact]
    public void ResultRejectsMutation()
    {
        var indices = SceneKeyOrder.LastAtEachTime(InterleavedTimes, TestContext.Current.CancellationToken);
        var mutable = Assert.IsAssignableFrom<IList<int>>(indices);

        Assert.True(mutable.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => mutable[0] = 99);
        Assert.Throws<NotSupportedException>(() => mutable.Add(99));
        Assert.Throws<NotSupportedException>(mutable.Clear);
        Assert.Equal(InterleavedIndices, indices);
    }

    /// <summary>Invalid entries fail explicitly even when earlier valid keys were already scanned.</summary>
    /// <param name="time">The invalid time to reject.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(-float.Epsilon)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NegativeAndNonfiniteTimesAreRejected(float time)
    {
        float[] times = [0, time];

        var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneKeyOrder.LastAtEachTime(times, TestContext.Current.CancellationToken));

        Assert.Equal("times", error.ParamName);
    }

    /// <summary>A missing source reports its argument name.</summary>
    [Fact]
    public void NullSourceIsRejected()
    {
        var error = Assert.Throws<ArgumentNullException>(() =>
            SceneKeyOrder.LastAtEachTime(null!, TestContext.Current.CancellationToken));

        Assert.Equal("times", error.ParamName);
    }

    /// <summary>Already-canceled requests are rejected even for empty sources.</summary>
    [Fact]
    public void CancellationIsObservedBeforeScanning()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var populatedError = Assert.Throws<OperationCanceledException>(() =>
            SceneKeyOrder.LastAtEachTime(InterleavedTimes, cancellation.Token));
        var emptyError = Assert.Throws<OperationCanceledException>(() =>
            SceneKeyOrder.LastAtEachTime(Array.Empty<float>(), cancellation.Token));

        Assert.Equal(cancellation.Token, populatedError.CancellationToken);
        Assert.Equal(cancellation.Token, emptyError.CancellationToken);
    }

    /// <summary>Cancellation from a source read stops further reads and prevents a partial result.</summary>
    /// <param name="cancelIndex">The source index whose read cancels the request.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(6)]
    public void CancellationDuringScanStopsBeforePublication(int cancelIndex)
    {
        using var cancellation = new CancellationTokenSource();
        var times = new SceneKeyOrderTestTimes(InterleavedTimes, cancellation, cancelIndex);

        var error = Assert.Throws<OperationCanceledException>(() =>
            SceneKeyOrder.LastAtEachTime(times, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(cancelIndex + 1, times.ReadCount);
    }
}
