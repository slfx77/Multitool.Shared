// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks held endpoint removal without losing cubic motion or swallowing cancellation.</summary>
public sealed class ModelGltfClockKeyListTests
{
    private static readonly float[] AdjacentLinearValues = [1, 2, 3];
    private static readonly float[] AdjacentCubicValues = [0, 1, 0, 7, 2, 0, 0, 3, 9];

    /// <summary>A held run one Float32 instant long keeps its start and allows the next exact value.</summary>
    /// <param name="cubic">Whether endpoint records also retain incoming and outgoing tangents.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdjacentHeldRunsMergeOnlyTheRedundantEndpoint(bool cubic)
    {
        var previous = MathF.BitDecrement(1);
        var keys = new ModelGltfClockKeyList(1, cubic);
        keys.Push(0, [1], null, null, true);
        keys.Push(previous, [2], [7], null, true);
        keys.Push(1, [2], null, null, true);
        keys.Push(1, [3], null, [9], true);

        var output = keys.ToArrays(false, 1e-6, TestContext.Current.CancellationToken);

        Assert.Equal(new[] { 0f, previous, 1f }, output.Times);
        Assert.Equal(cubic ? AdjacentCubicValues : AdjacentLinearValues, output.Values);
        Assert.InRange(output.ErrorUlp, 0, ModelGltfClockLowering.MaximumKeyTimeErrorUlp);
    }

    /// <summary>Different predecessor values and nonzero cubic motion are never discarded to make a key fit.</summary>
    /// <param name="sameValue">Whether the predecessor has the endpoint's value but retains cubic motion.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdjacentDistinctOrMovingKeysStillRefuse(bool sameValue)
    {
        var keys = new ModelGltfClockKeyList(1, true);
        keys.Push(MathF.BitDecrement(1), [sameValue ? 2 : 1], null, sameValue ? [1] : null, true);
        keys.Push(1, [2], null, null, true);

        Assert.Throws<NotSupportedException>(() => keys.Push(1, [3], null, null, true));
        Assert.Equal(2, keys.Count);
    }

    /// <summary>Equal endpoint values still describe motion when either tangent facing the segment is nonzero.</summary>
    /// <param name="outgoing">The first retained key's tangent into the segment.</param>
    /// <param name="incoming">The last retained key's tangent from the segment.</param>
    [Theory]
    [InlineData(2d, 0d)]
    [InlineData(0d, -3d)]
    [InlineData(2d, -3d)]
    public void TrimPreservesMotionBetweenEqualCubicValues(double outgoing, double incoming)
    {
        var token = TestContext.Current.CancellationToken;
        var keys = new ModelGltfClockKeyList(1, true);
        keys.Push(0, [5], [9], null, false);
        keys.Push(1, [5], null, [outgoing], false);
        keys.Push(2, [5], [incoming], null, false);
        keys.Push(3, [5], null, [7], false);

        keys.TrimHolds(token);
        var output = keys.ToArrays(false, 1e-6, token);

        Assert.Equal(new[] { 1f, 2f }, output.Times);
        Assert.Equal(new[] { 0f, 5f, (float)outgoing, (float)incoming, 5f, 0f }, output.Values);
        // At the midpoint of this one-second cubic segment, h00=h01=1/2 and h10=-h11=1/8.
        var midpoint = 0.5 * output.Values[1] + 0.125 * output.Values[2]
                                              + 0.5 * output.Values[4] - 0.125 * output.Values[3];
        Assert.Equal(5 + 0.125 * (outgoing - incoming), midpoint);
        Assert.True(midpoint > 5);
    }

    /// <summary>A completely held curve keeps one value and remains usable for subsequent key collection.</summary>
    /// <param name="cubic">Whether the held keys carry cubic tangent slots.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompleteHoldKeepsOneKeyAndAllListsStayAligned(bool cubic)
    {
        var token = TestContext.Current.CancellationToken;
        var keys = new ModelGltfClockKeyList(1, cubic);
        for (var time = 0; time < 8; time++)
        {
            keys.Push(time, [5], null, null, false);
        }

        keys.TrimHolds(token);
        Assert.Equal(1, keys.Count);
        keys.Push(8, [6], null, null, false);
        var output = keys.ToArrays(false, 1e-6, token);

        Assert.Equal(new[] { 7f, 8f }, output.Times);
        Assert.Equal(cubic ? new[] { 0f, 5f, 0f, 0f, 6f, 0f } : new[] { 5f, 6f }, output.Values);
    }

    /// <summary>A canceled trim leaves the collected curve intact and can be retried with a live token.</summary>
    [Fact]
    public void CancellationStopsTrimWithoutChangingKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var keys = new ModelGltfClockKeyList(1, false);
        keys.Push(0, [2], null, null, false);
        keys.Push(1, [2], null, null, false);
        keys.Push(2, [3], null, null, false);
        keys.Push(3, [3], null, null, false);
        var before = keys.ToArrays(false, 1e-6, token);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var exception = Assert.Throws<OperationCanceledException>(() => keys.TrimHolds(cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        var after = keys.ToArrays(false, 1e-6, token);
        Assert.Equal(before.Times, after.Times);
        Assert.Equal(before.Values, after.Values);
        keys.TrimHolds(token);
        var retried = keys.ToArrays(false, 1e-6, token);
        Assert.Equal(new[] { 1f, 2f }, retried.Times);
        Assert.Equal(new[] { 2f, 3f }, retried.Values);
    }

    /// <summary>Cancellation takes precedence over validating or materializing an invalid output value.</summary>
    /// <param name="cubic">Whether output has tangent slots.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationStopsOutputBeforeValueValidation(bool cubic)
    {
        var keys = new ModelGltfClockKeyList(1, cubic);
        keys.Push(0, [double.MaxValue], null, null, false);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var exception = Assert.Throws<OperationCanceledException>(() => keys.ToArrays(false, 1e-6, cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        Assert.Equal(1, keys.Count);
        Assert.Throws<NotSupportedException>(() => keys.ToArrays(false, 1e-6, TestContext.Current.CancellationToken));
    }
}
