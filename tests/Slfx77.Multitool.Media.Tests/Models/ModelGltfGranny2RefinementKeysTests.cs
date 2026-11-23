// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks bounded affected-interval sampling independently of factor interpolation or geometry proof.</summary>
public sealed class ModelGltfGranny2RefinementKeysTests
{
    private static readonly float[] NativeTimes = [0, .5f, 1];
    private static readonly float[] HelperTimes = [0, .125f, .25f, .375f, .5f, .625f, .75f, .875f, 1];
    private static readonly float[] ExistingTimes = [0, .5f, 1, 0];

    /// <summary>Exact helper hits and other requests promote every helper key only in their original native interval.</summary>
    /// <param name="request">The new native request.</param>
    /// <param name="left">Affected native interval start.</param>
    /// <param name="right">Affected native interval end.</param>
    [Theory]
    [InlineData(.25f, 0, .5f)]
    [InlineData(.2f, 0, .5f)]
    [InlineData(.01f, 0, .5f)]
    [InlineData(.99f, .5f, 1)]
    public void NewRequestsRetainOnlyAffectedNativeInterval(float request, float left, float right)
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        float[] requests = [request];
        var expected = NativeTimes.Concat(HelperTimes.Where(time => time >= left && time <= right))
            .Append(request).Distinct().Order().ToArray();

        var actual = ModelGltfGranny2RefinementKeys.Merge(prior, requests, 0, null, token);

        Assert.Equal(expected.Select(BitConverter.SingleToInt32Bits), actual.Select(BitConverter.SingleToInt32Bits));
        Assert.All(HelperTimes.Except(expected), time => Assert.DoesNotContain(time, actual));
        Assert.Equal(NativeTimes, prior.Input.Times);
        Assert.Equal(HelperTimes, prior.Times);
    }

    /// <summary>Already sampled edge and interior requests never add helper keys while request lookups remain charged.</summary>
    [Fact]
    public void ExistingNativeEdgesDoNotExpandHelpers()
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        var baselineWork = 0;
        var requestedWork = 0;
        var baseline = ModelGltfGranny2RefinementKeys.Merge(prior, [], 0, count => baselineWork += count, token);

        var actual =
            ModelGltfGranny2RefinementKeys.Merge(prior, ExistingTimes, 0, count => requestedWork += count, token);

        Assert.Equal(NativeTimes, actual);
        Assert.Equal(baseline, actual);
        Assert.True(requestedWork >= baselineWork + ExistingTimes.Length * 2);
    }

    /// <summary>Duplicate requests share bounded union storage but retain their independent request and binary-lookup visits.</summary>
    [Fact]
    public void DuplicateRequestsDoNotInflateStorageOrEraseWork()
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        float[] once = [.25f];
        float[] repeated = [.25f, .25f, .25f];
        var oneWork = 0;
        var repeatWork = 0;
        var retained = ModelGltfAnimatedAffineConversion.MaximumWorkingBytes - 7 * 128L;
        var expected = ModelGltfGranny2RefinementKeys.Merge(prior, once, retained, count => oneWork += count, token);

        var actual =
            ModelGltfGranny2RefinementKeys.Merge(prior, repeated, retained, count => repeatWork += count, token);

        Assert.Equal(expected, actual);
        Assert.Equal(6, actual.Length);
        // Each extra .25 request visits itself and two native binary-search entries, never its helper interval again.
        Assert.Equal(6, repeatWork - oneWork);
    }

    /// <summary>
    ///     Different requests in the same original interval scan helper keys once even after the first scan promotes the
    ///     second key.
    /// </summary>
    [Fact]
    public void DistinctRequestsShareOneAffectedIntervalScan()
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        float[] once = [.125f];
        float[] combined = [.125f, .375f];
        var oneWork = 0;
        var combinedWork = 0;
        var retained = ModelGltfAnimatedAffineConversion.MaximumWorkingBytes - 7 * 128L;
        var expected = ModelGltfGranny2RefinementKeys.Merge(prior, once, retained, count => oneWork += count, token);

        var actual =
            ModelGltfGranny2RefinementKeys.Merge(prior, combined, retained, count => combinedWork += count, token);

        Assert.Equal(expected, actual);
        Assert.Equal(3, combinedWork - oneWork);
        Assert.DoesNotContain(.625f, actual);
        Assert.DoesNotContain(.875f, actual);
    }

    /// <summary>Nonfinite, signed and out-of-window requests remain invalid even when no repair could be published.</summary>
    /// <param name="request">An invalid requested output instant.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-.1f)]
    [InlineData(1.1f)]
    public void InvalidRequestDoesNotPublish(float request)
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        float[] requests = [request];
        float[]? actual = null;
        Assert.Throws<ArgumentOutOfRangeException>(() => actual =
            ModelGltfGranny2RefinementKeys.Merge(prior, requests, 0, null, token));
        Assert.Null(actual);
        Assert.Equal(NativeTimes, prior.Input.Times);
    }

    /// <summary>The sign-bit-set zero request retains the original native request-domain refusal.</summary>
    [Fact]
    public void NegativeZeroRequestRemainsInvalid()
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        float[] requests = [BitConverter.Int32BitsToSingle(int.MinValue)];
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ModelGltfGranny2RefinementKeys.Merge(prior, requests, 0, null, token));
    }

    /// <summary>Interval tracking and helper growth both refuse before crossing the unchanged working allowance.</summary>
    /// <param name="reservedUnits">
    ///     Room in 128-byte reservations, insufficient either for the interval set or final helper
    ///     union.
    /// </param>
    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void IntervalBudgetFailurePreservesSourcesAndCharges(int reservedUnits)
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        float[] requests = [.25f];
        var charged = 0;
        float[]? actual = null;

        var failure = Assert.Throws<NotSupportedException>(() => actual = ModelGltfGranny2RefinementKeys.Merge(prior,
            requests, ModelGltfAnimatedAffineConversion.MaximumWorkingBytes - reservedUnits * 128L,
            count => charged += count, token));

        Assert.Contains("128 MiB", failure.Message, StringComparison.Ordinal);
        Assert.Null(actual);
        Assert.True(charged > NativeTimes.Length + requests.Length);
        Assert.Equal(NativeTimes, prior.Input.Times);
        Assert.Equal(HelperTimes, prior.Times);
    }

    /// <summary>
    ///     Failure and cancellation immediately after interval reservation prevent helper scanning and partial
    ///     publication.
    /// </summary>
    [Fact]
    public void LookupFailureAndCancellationRetainCallbackIdentity()
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        float[] requests = [.25f];
        var failure = new NotSupportedException("fixture source work exhausted");
        var visits = 0;
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => ModelGltfGranny2RefinementKeys.Merge(prior,
            requests, 0, _ =>
            {
                if (++visits == 7)
                {
                    throw failure;
                }
            }, token)));
        Assert.Equal(7, visits);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        visits = 0;
        var cancellation = Assert.Throws<OperationCanceledException>(() => ModelGltfGranny2RefinementKeys.Merge(prior,
            requests, 0, _ =>
            {
                if (++visits == 7)
                {
                    canceled.Cancel();
                }
            }, canceled.Token));
        Assert.Equal(canceled.Token, cancellation.CancellationToken);
        Assert.Equal(7, visits);
        Assert.Equal(NativeTimes, prior.Input.Times);
    }

    /// <summary>Builds an exact constant candidate with deliberately overspecified but valid synthetic helper subdivisions.</summary>
    /// <param name="token">Cancels native source/input preparation.</param>
    /// <returns>Complete identity factors whose extra helper keys carry no new native samples.</returns>
    private static ModelGltfAnimatedAffineResult ConstantFactors(CancellationToken token)
    {
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("constant", [], matrixTracks: [track], durationSeconds: 1);
        var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, NativeTimes, token);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        var identityTrs = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var point = new ModelGltfAnimatedAffineSegment(0, 0, -1, SceneInterpolation.Linear,
            0, 0, 0, 0, 1, identity.ToArray(), identity.ToArray(), false);
        var segments = new ModelGltfAnimatedAffineSegment[HelperTimes.Length - 1];
        for (var index = 0; index < segments.Length; index++)
        {
            segments[index] = new ModelGltfAnimatedAffineSegment(HelperTimes[index], HelperTimes[index + 1], -1,
                SceneInterpolation.Linear, 0, 0, 0, 0, 1, identity.ToArray(), identity.ToArray(), false);
        }

        return new ModelGltfAnimatedAffineResult(input, HelperTimes.ToArray(),
            Enumerable.Repeat(identityTrs, HelperTimes.Length).ToArray(),
            Enumerable.Repeat(identityTrs, HelperTimes.Length).ToArray(), point, segments);
    }
}
