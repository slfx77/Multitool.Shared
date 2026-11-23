// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks bounded repair discovery without treating sparse samples as complete clip evidence.</summary>
public sealed class ModelGltfGranny2RefinementDiscoveryTests
{
    private static readonly float[] ExpectedProbes = [.5f, .25f, .75f, 1.5f, 1.25f, 1.75f];

    /// <summary>A partial batch returns immediately after its probe scan instead of requiring 64 failures.</summary>
    [Fact]
    public void PartialBatchVisitsMidpointsAndQuartersWithoutClaimingCoverage()
    {
        var probes = new List<float>();
        var charged = 0;
        var count = ModelGltfGranny2RefinementDiscovery.Collect([(0, 1), (1, 2)], point =>
        {
            probes.Add(point);
            return point < 1;
        }, work => charged += work, TestContext.Current.CancellationToken);
        Assert.Equal(3, count);
        Assert.Equal(ExpectedProbes, probes);
        Assert.Equal(8, charged);
    }

    /// <summary>The existing 64-request cap stops before later intervals or probes can execute.</summary>
    [Fact]
    public void FullBatchStopsBeforeRemainingCandidateWork()
    {
        var probes = new List<float>();
        var enumerated = 0;
        var charged = 0;
        var count = ModelGltfGranny2RefinementDiscovery.Collect(Windows(() => enumerated++), point =>
        {
            probes.Add(point);
            return true;
        }, work => charged += work, TestContext.Current.CancellationToken);
        Assert.Equal(64, count);
        Assert.Equal(64, probes.Distinct().Count());
        Assert.Equal(22, enumerated);
        Assert.Equal(86, charged);
        Assert.Equal(21.5f, probes[^1]);
    }

    /// <summary>Stored-time adjacency never creates endpoint duplicates or invented real-valued probes.</summary>
    [Fact]
    public void AdjacentStoredTimesHaveOnlyRepresentableInteriorProbes()
    {
        var first = 1f;
        var next = MathF.BitIncrement(first);
        var middle = MathF.BitIncrement(next);
        var stop = MathF.BitIncrement(middle);
        var probes = new List<float>();
        var count = ModelGltfGranny2RefinementDiscovery.Collect([(first, next), (next, stop)], point =>
        {
            probes.Add(point);
            return false;
        }, static _ => { }, TestContext.Current.CancellationToken);
        Assert.Equal(0, count);
        Assert.Equal(middle, Assert.Single(probes));
    }

    /// <summary>Caller work limits, original certificate failures and cancellation remain terminal.</summary>
    [Fact]
    public void BudgetCertificateAndCancellationFailuresPropagate()
    {
        (float First, float Last)[] windows = [(0, 1)];
        var failure = new NotSupportedException("existing shared allowance");
        var token = TestContext.Current.CancellationToken;
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => ModelGltfGranny2RefinementDiscovery.Collect(
            windows, static _ => throw new InvalidOperationException("Budget must run first."), _ => throw failure,
            token)));
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => ModelGltfGranny2RefinementDiscovery.Collect(
            windows, _ => throw failure, static _ => { }, token)));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var canceled = Assert.Throws<OperationCanceledException>(() => ModelGltfGranny2RefinementDiscovery.Collect(
            windows, static _ => throw new InvalidOperationException("Canceled work must not execute."),
            static _ => { }, cancellation.Token));
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Throws<ArgumentException>(() => ModelGltfGranny2RefinementDiscovery.Collect(
            [(1, 2), (0, 1)], static _ => false, static _ => { }, token));
    }

    /// <summary>Successful probes consume the optional allowance even when a repair batch remains partial or empty.</summary>
    /// <param name="mixed">Whether alternate probes request repairs instead of every singleton passing.</param>
    /// <param name="expectedRequests">The exact number of failed probes before the independent probe cap.</param>
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 32)]
    public void PassingAndMixedProbesStopAtTheIndependentWorkCap(bool mixed, int expectedRequests)
    {
        var probes = new List<float>();
        var enumerated = 0;
        var charged = 0;
        var count = ModelGltfGranny2RefinementDiscovery.Collect(Windows(() => enumerated++), point =>
        {
            // This interval and the imminent callback must both have been charged before the callback runs.
            Assert.Equal(enumerated + probes.Count + 1, charged);
            probes.Add(point);
            return mixed && probes.Count % 2 == 0;
        }, work => charged += work, TestContext.Current.CancellationToken);

        Assert.Equal(64, ModelGltfGranny2RefinementDiscovery.MaximumProbes);
        Assert.Equal(expectedRequests, count);
        Assert.Equal(64, probes.Count);
        Assert.Equal(64, probes.Distinct().Count());
        Assert.Equal(22, enumerated);
        Assert.Equal(86, charged);
        Assert.Equal(21.5f, probes[^1]);
    }

    /// <summary>Cancellation from the final allowed callback still propagates instead of returning a capped result.</summary>
    [Fact]
    public void CancellationInsideLastAllowedProbePreventsCompletedDiscovery()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var probed = 0;
        var enumerated = 0;
        var charged = 0;
        var error = Assert.Throws<OperationCanceledException>(() =>
            ModelGltfGranny2RefinementDiscovery.Collect(Windows(() => enumerated++), _ =>
            {
                Assert.Equal(enumerated + probed + 1, charged);
                if (++probed == 64)
                {
                    cancellation.Cancel();
                }

                return false;
            }, work => charged += work, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(64, probed);
        Assert.Equal(22, enumerated);
        Assert.Equal(86, charged);
    }

    /// <summary>Refuses any read beyond the partial final interval of the bounded repair batch.</summary>
    /// <param name="visited">Observes each interval actually pulled by the consumer.</param>
    /// <returns>Exactly 22 intervals before the deliberately unreachable failure.</returns>
    private static IEnumerable<(float First, float Last)> Windows(Action visited)
    {
        for (var interval = 0; interval < 22; interval++)
        {
            visited();
            yield return (interval, interval + 1);
        }

        throw new InvalidOperationException("The request cap must stop before the next interval.");
    }
}
