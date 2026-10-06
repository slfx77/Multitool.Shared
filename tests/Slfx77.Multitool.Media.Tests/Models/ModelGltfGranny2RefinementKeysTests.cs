// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks bounded native repair neighborhoods independently of factor interpolation or geometry proof.</summary>
public sealed class ModelGltfGranny2RefinementKeysTests
{
    private static readonly float[] NativeTimes = [0, 1];
    private static readonly float[] HelperTimes = [0, .125f, .25f, .375f, .5f, .625f, .75f, .875f, 1];
    private static readonly float[] ExistingTimes = [0, 1, 0];

    /// <summary>An exact helper hit adds both strict neighbors; an interior request adds its enclosing helper endpoints.</summary>
    /// <param name="request">The new native request.</param><param name="left">Expected preceding helper key.</param>
    /// <param name="right">Expected following helper key.</param>
    [Theory]
    [InlineData(.5f, .375f, .625f)]
    [InlineData(.2f, .125f, .25f)]
    [InlineData(.01f, 0, .125f)]
    [InlineData(.99f, .875f, 1)]
    public void NewRequestsRetainOnlyImmediateHelperNeighborhood(float request, float left, float right)
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        float[] requests = [request];
        var expected = new[] { 0f, left, request, right, 1f }.Distinct().Order().ToArray();

        var actual = ModelGltfGranny2RefinementKeys.Merge(prior, requests, 0, null, token);

        Assert.Equal(expected.Select(BitConverter.SingleToInt32Bits), actual.Select(BitConverter.SingleToInt32Bits));
        Assert.All(HelperTimes.Except(expected), time => Assert.DoesNotContain(time, actual));
        Assert.Equal(NativeTimes, prior.Input.Times);
        Assert.Equal(HelperTimes, prior.Times);
    }

    /// <summary>Already sampled edge requests never add neighboring helper keys while every request lookup remains charged.</summary>
    [Fact]
    public void ExistingNativeEdgesDoNotExpandHelpers()
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        var baselineWork = 0;
        var requestedWork = 0;
        var baseline = ModelGltfGranny2RefinementKeys.Merge(prior, [], 0, count => baselineWork += count, token);

        var actual = ModelGltfGranny2RefinementKeys.Merge(prior, ExistingTimes, 0, count => requestedWork += count, token);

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
        float[] once = [.5f];
        float[] repeated = [.5f, .5f, .5f];
        var oneWork = 0;
        var repeatWork = 0;
        var retained = ModelGltfAnimatedAffineConversion.MaximumWorkingBytes - 5 * 128L;
        var expected = ModelGltfGranny2RefinementKeys.Merge(prior, once, retained, count => oneWork += count, token);

        var actual = ModelGltfGranny2RefinementKeys.Merge(prior, repeated, retained, count => repeatWork += count, token);

        Assert.Equal(expected, actual);
        Assert.Equal(5, actual.Length);
        Assert.True(repeatWork > oneWork);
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

    /// <summary>New neighbor allocation refuses before crossing the unchanged working allowance and retains old owners.</summary>
    [Fact]
    public void NeighborBudgetFailurePreservesSourcesAndCharges()
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        float[] requests = [.5f];
        var charged = 0;
        float[]? actual = null;

        var failure = Assert.Throws<NotSupportedException>(() => actual = ModelGltfGranny2RefinementKeys.Merge(prior,
            requests, ModelGltfAnimatedAffineConversion.MaximumWorkingBytes - 4 * 128L,
            count => charged += count, token));

        Assert.Contains("128 MiB", failure.Message, StringComparison.Ordinal);
        Assert.Null(actual);
        Assert.True(charged > NativeTimes.Length + requests.Length);
        Assert.Equal(NativeTimes, prior.Input.Times);
        Assert.Equal(HelperTimes, prior.Times);
    }

    /// <summary>Callback failures and cancellation during binary helper lookup propagate without returning a partial key union.</summary>
    [Fact]
    public void LookupFailureAndCancellationRetainCallbackIdentity()
    {
        var token = TestContext.Current.CancellationToken;
        var prior = ConstantFactors(token);
        float[] requests = [.5f];
        var failure = new NotSupportedException("fixture source work exhausted");
        var visits = 0;
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => ModelGltfGranny2RefinementKeys.Merge(prior,
            requests, 0, _ =>
            {
                if (++visits == 6) throw failure;
            }, token)));
        Assert.Equal(6, visits);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        visits = 0;
        var cancellation = Assert.Throws<OperationCanceledException>(() => ModelGltfGranny2RefinementKeys.Merge(prior,
            requests, 0, _ =>
            {
                if (++visits == 6) canceled.Cancel();
            }, canceled.Token));
        Assert.Equal(canceled.Token, cancellation.CancellationToken);
        Assert.Equal(6, visits);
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
        var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, null, token);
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
