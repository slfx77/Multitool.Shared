// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks exact native key-load motion without treating a varying fuzzy-key hull as a constant.</summary>
public sealed class BlendMatrixConstantMotionTests
{
    private static readonly float[] Times = [0, 1, 2];
    private static readonly float[] DenseTimes = [0, .999997f, .999998f, 1, 1.000002f, 1.000003f, 2];

    /// <summary>A complete native key load uses its actual value even when nominal chords or STEP policies differ.</summary>
    /// <param name="interpolation">The unreachable interpolation policy outside the matching key's neighborhood.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.Step)]
    public void CertainStoredLoadsDoNotInheritUnreachableChordErrors(SceneInterpolation interpolation)
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Prepare(Times, [1234567, 7654321, -3456789], interpolation);
        var first = MathF.BitDecrement(1);
        var last = MathF.BitIncrement(1);
        var constant = Assert.IsType<SceneAffineMatrixEnvelope>(
            BlendNumericDestinationWindow.TryEncloseConstantAffine(matrix, first, last, static _ => { }, token));
        Assert.Equal(7654321d, constant.Components[12].Low);
        Assert.Equal(7654321d, constant.Components[12].High);
        Assert.Equal(matrix.Enclose(first, last, token).Components, constant.Components);
        Assert.NotNull(matrix.TryCreateMotion(first, last, static _ => { }, token));
        // The original nominal-chord path cannot cross this key. The new witness is the native load itself.
        Assert.Null(matrix.TryEncloseMotionErrors(first, last, static _ => { }, token, out _));
        if (interpolation == SceneInterpolation.Linear)
        {
            Assert.True(matrix.NativeErrors[12] > 0);
        }
    }

    /// <summary>All reachable keys participate, including a differing off-diagonal lane and mixed STEP boundaries.</summary>
    /// <param name="mixedStep">Makes the densely overlapping keys use alternating native policies.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DifferingDenseKeysNeverBecomeConstantMotion(bool mixedStep)
    {
        var token = TestContext.Current.CancellationToken;
        SceneInterpolation[]? segments = mixedStep
            ?
            [
                SceneInterpolation.Linear, SceneInterpolation.Step, SceneInterpolation.Linear,
                SceneInterpolation.Step, SceneInterpolation.Linear, SceneInterpolation.Step
            ]
            : null;
        var matrix = Prepare(DenseTimes, [10000000, -30, 11, 9, 20, -10, -10000000],
            SceneInterpolation.Linear, 1, segments);
        const float first = .9999995f;
        const float last = 1.0000005f;
        var runtime = matrix.Enclose(first, last, token);
        Assert.Equal(-30d, runtime.Components[1].Low);
        Assert.Equal(20d, runtime.Components[1].High);
        Assert.Null(
            BlendNumericDestinationWindow.TryEncloseConstantAffine(matrix, first, last, static _ => { }, token));
        Assert.Null(matrix.TryCreateMotion(first, last, static _ => { }, token));
    }

    /// <summary>Several possible key selections are safe only when they all execute the same complete matrix.</summary>
    [Fact]
    public void IdenticalDenseKeysPermitConstantMotionAcrossKeyBoundaries()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Prepare(DenseTimes, [10000000, 9, 9, 9, 9, 9, -10000000], SceneInterpolation.Step);
        const float first = .9999995f;
        const float last = 1.0000005f;
        var constant = Assert.IsType<SceneAffineMatrixEnvelope>(
            BlendNumericDestinationWindow.TryEncloseConstantAffine(matrix, first, last, static _ => { }, token));
        Assert.Equal(9d, constant.Components[12].Low);
        Assert.Equal(9d, constant.Components[12].High);
        Assert.NotNull(matrix.TryCreateMotion(first, last, static _ => { }, token));
        Assert.Equal(matrix.Enclose(first, last, token).Components, constant.Components);
    }

    /// <summary>A direct subnormal load may flush on each evaluation and therefore is not one constant runtime value.</summary>
    /// <param name="negative">Uses the negative subnormal flushing interval.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SubnormalLoadsRetainTheirOriginalFallback(bool negative)
    {
        var token = TestContext.Current.CancellationToken;
        var value = negative ? -float.Epsilon : float.Epsilon;
        var matrix = Prepare(Times, [10, value, -20], SceneInterpolation.Step);
        var first = MathF.BitDecrement(1);
        var last = MathF.BitIncrement(1);
        var runtime = matrix.Enclose(first, last, token).Components[12];
        Assert.Equal(Math.Min(0d, value), runtime.Low);
        Assert.Equal(Math.Max(0d, value), runtime.High);
        Assert.Null(
            BlendNumericDestinationWindow.TryEncloseConstantAffine(matrix, first, last, static _ => { }, token));
        Assert.Null(matrix.TryCreateMotion(first, last, static _ => { }, token));
    }

    /// <summary>A possibly matching key does not prove that every frame in the window executes a stored load.</summary>
    /// <param name="interpolation">LINEAR retains its general witness; STEP retains its original unavailable result.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.Step)]
    public void PartialMatchesRetainTheGeneralMotionDecision(SceneInterpolation interpolation)
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Prepare(Times, [0, 10, -20], interpolation);
        const float first = .999996f;
        var last = MathF.BitDecrement(1);
        Assert.Null(
            BlendNumericDestinationWindow.TryEncloseConstantAffine(matrix, first, last, static _ => { }, token));
        var original = matrix.TryEncloseMotionErrors(first, last, static _ => { }, token, out _);
        var motion = matrix.TryCreateMotion(first, last, static _ => { }, token);
        Assert.Equal(interpolation == SceneInterpolation.Step, original is null);
        Assert.Equal(original is null, motion is null);
    }

    /// <summary>The common wide-window path incurs no extra charged key visits or changed admission decision.</summary>
    [Fact]
    public void BroadWindowsKeepTheOriginalChargedWork()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Prepare(Times, [0, 1, 10001], SceneInterpolation.Linear);
        var originalWork = 0;
        Assert.NotNull(matrix.TryEncloseMotionErrors(.25f, .75f, count => originalWork += count, token, out _));
        var motionWork = 0;
        Assert.NotNull(matrix.TryCreateMotion(.25f, .75f, count => motionWork += count, token));
        Assert.Equal(originalWork + 16, motionWork); // The existing sixteen-lane motion publication charge.
    }

    /// <summary>Every actual search, key and publication charge preserves cancellation or the exact budget refusal.</summary>
    /// <param name="cancel">Cancels from the callback instead of throwing its original refusal instance.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConstantLoadWorkFailurePublishesNoMotion(bool cancel)
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Prepare(Times, [1234567, 7654321, -3456789], SceneInterpolation.Linear);
        var first = MathF.BitDecrement(1);
        var last = MathF.BitIncrement(1);
        var charges = new List<int>();
        Assert.NotNull(matrix.TryCreateMotion(first, last, charges.Add, token));
        Assert.NotEmpty(charges);
        for (var stop = 0; stop < charges.Count; stop++)
        {
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            var refusal = SceneBoundResourceFailure.Create("Fixture constant-load allowance exhausted.");
            var visits = 0;
            var spent = 0;
            SceneTrsLocalMotion? published = null;
            var failure = Record.Exception(() => published = matrix.TryCreateMotion(first, last, count =>
            {
                if (visits++ == stop)
                {
                    if (cancel)
                    {
                        cancellation.Cancel();
                    }
                    else
                    {
                        throw refusal;
                    }
                }

                spent += count;
            }, cancellation.Token));
            Assert.Null(published);
            Assert.Equal(stop + 1, visits);
            Assert.Equal(charges.Take(stop + (cancel ? 1 : 0)).Sum(), spent);
            if (cancel)
            {
                Assert.Equal(cancellation.Token, Assert.IsType<OperationCanceledException>(failure).CancellationToken);
            }
            else
            {
                Assert.Same(refusal, failure);
            }
        }

        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        canceled.Cancel();
        var preCanceledWork = 0;
        Assert.Throws<OperationCanceledException>(() => matrix.TryCreateMotion(first, last,
            count => preCanceledWork += count, canceled.Token));
        Assert.Equal(0, preCanceledWork);
    }

    /// <summary>
    ///     Actual native refinement can change a nominal chord without changing an already proved constant key-load
    ///     window.
    /// </summary>
    [Fact]
    public void NativeKeyInsertionPreservesTheConstantLoadWitness()
    {
        var token = TestContext.Current.CancellationToken;
        var native = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(1, 4, [0, 2], [0, 0, 0, 1, 0, 0, 1, 0]), null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var clip = new SceneAnimation("native refinement", [], matrixTracks: [new SceneMatrixTrack(0, native)],
            durationSeconds: 1);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(clip));
        var preparation = new BlendGrannySrtPreparation();
        var previous = preparation.GetGranny2(curve, token);
        var first = BitConverter.Int32BitsToSingle(814701610);
        var last = BitConverter.Int32BitsToSingle(815149002);
        var inserted = BitConverter.Int32BitsToSingle(979006479);
        Assert.DoesNotContain(inserted, previous.Destination.Times);
        var before = Assert.IsType<SceneAffineMatrixEnvelope>(BlendNumericDestinationWindow.TryEncloseConstantAffine(
            previous.Destination, first, last, static _ => { }, token));
        var revision = preparation.NativeRevision;
        var replacement = preparation.RefineGranny2(curve, [inserted], token);
        Assert.Equal(revision + 1, preparation.NativeRevision);
        Assert.Contains(inserted, replacement.Destination.Times);
        var after = Assert.IsType<SceneAffineMatrixEnvelope>(BlendNumericDestinationWindow.TryEncloseConstantAffine(
            replacement.Destination, first, last, static _ => { }, token));
        Assert.Equal(before.Components, after.Components);
        Assert.Equal(before.Components, previous.Destination.Enclose(first, last, token).Components);
        Assert.Equal(after.Components, replacement.Destination.Enclose(first, last, token).Components);
        Assert.NotNull(previous.Destination.TryCreateMotion(first, last, static _ => { }, token));
        Assert.NotNull(replacement.Destination.TryCreateMotion(first, last, static _ => { }, token));
        var replacementTimes = replacement.Destination.Times.ToArray();
        for (var key = 0; key < previous.Destination.Times.Count; key++)
        {
            var newKey = Array.IndexOf(replacementTimes, previous.Destination.Times[key]);
            Assert.True(newKey >= 0);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.Equal(BitConverter.SingleToInt32Bits(previous.Destination.Values[key * 16 + lane]),
                    BitConverter.SingleToInt32Bits(replacement.Destination.Values[newKey * 16 + lane]));
            }
        }
    }

    /// <summary>Prepares independent affine controls with one deliberately varied nonstructural component.</summary>
    private static BlendMatrixDestinationResult Prepare(IReadOnlyList<float> times, IReadOnlyList<float> controls,
        SceneInterpolation interpolation, int lane = 12, IReadOnlyList<SceneInterpolation>? segments = null)
    {
        var values = new float[times.Count * 16];
        for (var key = 0; key < times.Count; key++)
        {
            values[key * 16] = values[key * 16 + 5] = values[key * 16 + 10] = values[key * 16 + 15] = 1;
            values[key * 16 + lane] = controls[key];
        }

        return BlendMatrixDestinationCertificate.Prepare(times, values, interpolation, segments,
            TestContext.Current.CancellationToken);
    }
}
