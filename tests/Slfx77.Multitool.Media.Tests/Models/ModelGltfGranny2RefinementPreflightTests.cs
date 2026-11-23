// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks bounded initial and repaired-key probes without treating their success as complete clip evidence.</summary>
public sealed class ModelGltfGranny2RefinementPreflightTests
{
    private static readonly float[] Endpoints = [0, 2];
    private static readonly float[] PriorRequests = [.25f, .25f, MathF.BitIncrement(.25f), .75f];
    private static readonly float[] UniqueRequests = [.25f, MathF.BitIncrement(.25f), .75f];
    private static readonly float[] RepresentedPoint = [.25f];

    /// <summary>Initial endpoints execute once each; successful probes neither create requests nor inspect the interior.</summary>
    [Fact]
    public void InitialEndpointsPrecedeInteriorDiscovery()
    {
        var probes = new List<float>();
        var charged = 0;
        var repair = ModelGltfGranny2RefinementDiscovery.Preflight(2, null, seconds =>
        {
            probes.Add(seconds);
            return false;
        }, count => charged += count, TestContext.Current.CancellationToken);

        Assert.False(repair);
        Assert.Equal(Endpoints, probes);
        Assert.Equal(2, charged);
    }

    /// <summary>Either stored zero extent denotes the existing one positive-zero endpoint rather than duplicate probes.</summary>
    /// <param name="stopBits">The positive or negative zero encoding accepted as a numeric-zero extent.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(int.MinValue)]
    public void ZeroDurationHasOneEndpoint(int stopBits)
    {
        var probes = new List<float>();
        var charged = 0;
        Assert.False(ModelGltfGranny2RefinementDiscovery.Preflight(BitConverter.Int32BitsToSingle(stopBits), null,
            seconds =>
            {
                probes.Add(seconds);
                return false;
            }, count => charged += count,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, BitConverter.SingleToInt32Bits(Assert.Single(probes)));
        Assert.Equal(1, charged);
    }

    /// <summary>Only exact duplicate repaired keys are skipped; adjacent Float32 instants keep independent certificates.</summary>
    [Fact]
    public void RepairedBatchKeepsExactTimeIdentityWithoutRepeatingEndpoints()
    {
        var probes = new List<float>();
        var charged = 0;
        Assert.False(ModelGltfGranny2RefinementDiscovery.Preflight(1, PriorRequests,
            seconds =>
            {
                probes.Add(seconds);
                return false;
            }, count => charged += count,
            TestContext.Current.CancellationToken));
        Assert.Equal(UniqueRequests, probes);
        Assert.Equal(UniqueRequests.Length, charged);
    }

    /// <summary>The same callback can request an absent source or normal sample, returning before later preflight work.</summary>
    [Fact]
    public void RepairableFailureReturnsImmediately()
    {
        var probes = new List<float>();
        var charged = 0;
        Assert.True(ModelGltfGranny2RefinementDiscovery.Preflight(2, null, seconds =>
        {
            probes.Add(seconds);
            return true;
        }, count => charged += count, TestContext.Current.CancellationToken));
        Assert.Equal(0, Assert.Single(probes));
        Assert.Equal(1, charged);
    }

    /// <summary>An initial or previously repaired key's original refusal propagates before another nearby probe can execute.</summary>
    /// <param name="initial">Whether the first probe is the initial zero endpoint or a represented repair request.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RepresentedFailurePreservesOriginalRefusal(bool initial)
    {
        var failure = new NotSupportedException("No absent native or normal sample remains.");
        var probes = new List<float>();
        var charged = 0;
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => ModelGltfGranny2RefinementDiscovery.Preflight(
            1, initial ? null : RepresentedPoint, seconds =>
            {
                probes.Add(seconds);
                throw failure;
            },
            count => charged += count, TestContext.Current.CancellationToken)));
        Assert.Equal(initial ? 0 : .25f, Assert.Single(probes));
        Assert.Equal(1, charged);
    }

    /// <summary>Previous requests retain the original complete-time domain instead of passing malformed times to a proof.</summary>
    /// <param name="value">A nonfinite, negative or out-of-window previous request.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-1f)]
    [InlineData(2f)]
    public void InvalidRequestsNeverExecuteCertificate(float value)
    {
        float[] requests = [value];
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfGranny2RefinementDiscovery.Preflight(1, requests,
            static _ => throw new InvalidOperationException("Invalid request reached its certificate."),
            static _ => throw new InvalidOperationException("Invalid request was charged as a probe."),
            TestContext.Current.CancellationToken));
    }

    /// <summary>The prior batch cannot bypass its fixed size or source key sign-bit admission.</summary>
    [Fact]
    public void OversizedAndNegativeZeroRequestsAreRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var oversized = new float[ModelGltfGranny2RefinementDiscovery.MaximumRequests + 1];
        Assert.Throws<NotSupportedException>(() => ModelGltfGranny2RefinementDiscovery.Preflight(1, oversized,
            static _ => throw new InvalidOperationException("Oversized batch reached its certificate."),
            static _ => throw new InvalidOperationException("Oversized batch reached probe accounting."), token));
        float[] signedZero = [BitConverter.Int32BitsToSingle(int.MinValue)];
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfGranny2RefinementDiscovery.Preflight(1, signedZero,
            static _ => throw new InvalidOperationException("Signed request reached its certificate."),
            static _ => throw new InvalidOperationException("Signed request was charged as a probe."), token));
    }

    /// <summary>Persistent budget failure precedes proof execution, and cancellation after a proof prevents further work.</summary>
    [Fact]
    public void WorkFailuresAndCancellationRemainTerminal()
    {
        var failure = new NotSupportedException("Existing cumulative work allowance.");
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => ModelGltfGranny2RefinementDiscovery.Preflight(
            1, null, static _ => throw new InvalidOperationException("Budget must run first."), _ => throw failure,
            TestContext.Current.CancellationToken)));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfGranny2RefinementDiscovery.Preflight(1, null,
            static _ => throw new InvalidOperationException("Canceled proof ran."),
            static _ => throw new InvalidOperationException("Canceled probe was charged."), canceled.Token));
        using var duringProof = new CancellationTokenSource();
        var visits = 0;
        var charged = 0;
        var error = Assert.Throws<OperationCanceledException>(() => ModelGltfGranny2RefinementDiscovery.Preflight(1,
            null, _ =>
            {
                visits++;
                duringProof.Cancel();
                return false;
            }, count => charged += count, duringProof.Token));
        Assert.Equal(duringProof.Token, error.CancellationToken);
        Assert.Equal(1, visits);
        Assert.Equal(1, charged);
    }
}
