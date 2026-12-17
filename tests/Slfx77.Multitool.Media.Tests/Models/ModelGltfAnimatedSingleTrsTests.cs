// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks complete native-candidate single-TRS attempts and their certified two-factor fallback.</summary>
public sealed class ModelGltfAnimatedSingleTrsTests
{
    /// <summary>Nearly isotropic native rotation avoids arbitrary child rotations without acquiring source evidence.</summary>
    [Fact]
    public void NearlyIsotropicNativeRotationRetainsIdentityChildrenAndOriginalEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var axis = Vector3.Normalize(new Vector3(1, 2, 3));
        var first = Quaternion.CreateFromAxisAngle(axis, .73f) * 1.0000001f;
        var last = Quaternion.CreateFromAxisAngle(axis, .7301f) * 1.0000001f;
        float[] controls = [first.X, first.Y, first.Z, first.W, last.X, last.Y, last.Z, last.W];
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(1, 4, [0, 1], controls), null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, token);
        var track = new SceneMatrixTrack(0, curve);
        float[] times = [0, .5f, 1];
        var values = Values(times.Select(time => curve.SampleFrame(time, token)
            .ComposeWorld(Matrix4x4.Identity, token)).ToArray());
        var input = new ModelGltfAnimatedAffineInput(track, times, values, token);

        var result = ModelGltfAnimatedAffineConversion.Lower(input, token);

        Assert.All(result.Children, child => Assert.Equal(Identity(), child));
        Assert.Same(input, result.Input);
        Assert.Same(track, input.CandidateSource);
        Assert.False(input.HasSourceEvidence);
        Assert.Throws<InvalidOperationException>(() => _ = input.MaximumAbsoluteComponentError);
        Assert.All(result.Segments.Prepend(result.FirstPoint), segment => Assert.False(segment.HasSourceEvidence));
        Assert.Equal(controls, curve.Rotation!.ControlPoints);
        Assert.Equal(times, input.Times);
        Assert.Equal(values, input.Values);
        AssertPointBounds(result, token);
    }

    /// <summary>TRS endpoints whose chord develops shear discard the earlier direct endpoint before SVD fallback.</summary>
    [Fact]
    public void InteriorShearRestartsTheWholeAttemptWithSvdFactors()
    {
        var token = TestContext.Current.CancellationToken;
        var axis = Vector3.Normalize(new Vector3(1, 2, 3));
        var first = Matrix4x4.CreateScale(1, 2, 3) *
                    Matrix4x4.CreateFromAxisAngle(axis, .35f);
        var last = Matrix4x4.CreateScale(1, 2, 3) *
                   Matrix4x4.CreateFromAxisAngle(axis, 1.55f);
        Assert.True(Matrix4x4.Decompose(first, out _, out _, out _));
        Assert.True(Matrix4x4.Decompose(last, out _, out _, out _));
        var middle = Matrix4x4.Lerp(first, last, .5f);
        var rowDot = (double)middle.M11 * middle.M21 + (double)middle.M12 * middle.M22 +
                     (double)middle.M13 * middle.M23;
        Assert.True(Math.Abs(rowDot) > .01, "The interior must require shear even though both endpoints are TRS.");
        var input = Candidate(token, first, last);
        Assert.True(ModelGltfAffineFactorization.TryFactorAnimated(first, out var svdChild, out var svdParent, out _));
        Assert.NotEqual(Quaternion.Identity, svdChild.Rotation);

        var result = ModelGltfAnimatedAffineConversion.Lower(input, token);

        // A per-key fallback would leave the already accepted identity child at the first key.
        Assert.Equal(svdChild, result.Children[0]);
        Assert.Equal(svdParent, result.Parents[0]);
        Assert.True(result.Times.Count > input.Times.Count);
        Assert.Same(input, result.Input);
        Assert.Equal(Values(first, last), input.Values);
        AssertPointBounds(result, token);
    }

    /// <summary>A genuinely sheared native candidate preserves the established two-factor reconstruction.</summary>
    [Fact]
    public void GenuineShearKeepsItsSvdReconstruction()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null,
            [
                new SceneGrannyCurve(0, 3, [0], [2, .125f, 0]), new SceneGrannyCurve(0, 3, [0], [0, 3, 0]),
                new SceneGrannyCurve(0, 3, [0], [0, 0, 4])
            ],
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, token);
        var matrix = curve.SampleFrame(0, token).ComposeWorld(Matrix4x4.Identity, token);
        var track = new SceneMatrixTrack(0, curve);
        var values = Values(matrix, matrix);
        var input = new ModelGltfAnimatedAffineInput(track, [0, 1], values, token);
        Assert.True(ModelGltfAffineFactorization.TryFactorAnimated(matrix, out var child, out var parent, out _));

        var result = ModelGltfAnimatedAffineConversion.Lower(input, token);

        Assert.NotEqual(Quaternion.Identity, child.Rotation);
        Assert.Equal(child, result.Children[0]);
        Assert.Equal(parent, result.Parents[0]);
        Assert.Same(track, result.Input.CandidateSource);
        Assert.Equal(values, result.Input.Values);
        Assert.False(result.Input.HasSourceEvidence);
        AssertPointBounds(result, token);
    }

    /// <summary>A caller-owned resource failure propagates unchanged from initial and adaptive direct-factor work.</summary>
    /// <param name="throwOnCall">The bounded work callback invocation that refuses the attempt.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void WorkCallbackFailureCannotBeSwallowedBySvdFallback(int throwOnCall)
    {
        var token = TestContext.Current.CancellationToken;
        var input = Candidate(token, Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 2, 3));
        var failure = new NotSupportedException("Caller-owned work reservation exhausted.");
        var calls = 0;

        // <summary>Checks a nonnegative work charge and throws the captured resource failure at the chosen callback invocation.</summary>
        // <param name="count">The reported work quantity; this fixture counts invocations rather than accumulating the quantity.</param>
        // <remarks>The exact exception instance lets the test detect accidental fallback or failure replacement.</remarks>
        void Charge(int count)
        {
            Assert.True(count >= 0);
            if (++calls == throwOnCall)
            {
                throw failure;
            }
        }

        Assert.Same(failure, Assert.Throws<NotSupportedException>(() =>
            ModelGltfAnimatedAffineConversion.Lower(input, 0, Charge, token)));
        Assert.Equal(throwOnCall, calls);
    }

    /// <summary>Cancellation inside direct work and exhausted retained storage do not return an alternative result.</summary>
    [Fact]
    public void CancellationAndRetainedMemoryFailureRejectTheCompleteAttempt()
    {
        var token = TestContext.Current.CancellationToken;
        var input = Candidate(token, Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 2, 3));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var calls = 0;

        // <summary>Checks a nonnegative work charge and cancels the captured operation on its third callback invocation.</summary>
        // <param name="count">The reported work quantity; only callback count determines the cancellation point.</param>
        void Charge(int count)
        {
            Assert.True(count >= 0);
            if (++calls == 3)
            {
                cancellation.Cancel();
            }
        }

        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            ModelGltfAnimatedAffineConversion.Lower(input, 0, Charge, cancellation.Token)).CancellationToken);
        Assert.Equal(3, calls);
        Assert.Throws<NotSupportedException>(() => ModelGltfAnimatedAffineConversion.Lower(input,
            ModelGltfAnimatedAffineConversion.MaximumWorkingBytes, token));
        Assert.Equal(Values(Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 2, 3)), input.Values);
    }

    /// <summary>Creates explicitly unqualified native matrix chords without claiming source playback equality.</summary>
    private static ModelGltfAnimatedAffineInput Candidate(CancellationToken token, params Matrix4x4[] matrices)
    {
        var source = new SceneMatrixTrack(0, new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, token));
        return new ModelGltfAnimatedAffineInput(source,
            Enumerable.Range(0, matrices.Length).Select(index => (float)index).ToArray(), Values(matrices), token);
    }

    /// <summary>Copies complete candidate matrices in the existing row-major input layout.</summary>
    private static float[] Values(params Matrix4x4[] matrices)
    {
        return matrices.SelectMany(matrix =>
            Enumerable.Range(0, 16).Select(lane => matrix[lane / 4, lane % 4])).ToArray();
    }

    /// <summary>The exact child identity allowed by the existing two-factor representation.</summary>
    private static SceneTrs Identity()
    {
        return new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
    }

    /// <summary>Checks independent point playback against every retained matrix chord and its component certificate.</summary>
    private static void AssertPointBounds(ModelGltfAnimatedAffineResult result, CancellationToken token)
    {
        double[] point = [1.25, -2.5, .75];
        var pointMagnitude = 1 + point.Sum(Math.Abs);
        var input = result.Input;
        Assert.Equal(input.Times[0], result.Times[0]);
        Assert.Equal(input.Times[^1], result.Times[^1]);
        Assert.Equal(result.Times.Count - 1, result.Segments.Count);
        for (var leaf = 0; leaf < result.Segments.Count; leaf++)
        {
            token.ThrowIfCancellationRequested();
            var segment = result.Segments[leaf];
            Assert.InRange(segment.MaximumAbsoluteFactorError, 0,
                ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * segment.ReferenceMagnitude);
            var original = 0;
            while (original + 1 < input.Segments.Count && segment.StartSeconds >= input.Times[original + 1])
            {
                original++;
            }

            for (var sample = 0; sample <= 4; sample++)
            {
                var u = sample / 4d;
                var seconds = (1 - u) * segment.StartSeconds + u * segment.StopSeconds;
                var sourceU = (seconds - input.Times[original]) /
                              ((double)input.Times[original + 1] - input.Times[original]);
                var actual = Apply(Apply(point, result.Children[leaf], result.Children[leaf + 1], u),
                    result.Parents[leaf], result.Parents[leaf + 1], u);
                for (var axis = 0; axis < 3; axis++)
                {
                    var expected = 0d;
                    for (var row = 0; row < 4; row++)
                    {
                        var lane = row * 4 + axis;
                        var component = (1 - sourceU) * input.Values[original * 16 + lane] +
                                        sourceU * input.Values[(original + 1) * 16 + lane];
                        expected += (row == 3 ? 1 : point[row]) * component;
                    }

                    Assert.InRange(Math.Abs(actual[axis] - expected), 0,
                        pointMagnitude * segment.MaximumAbsoluteFactorError);
                }
            }
        }
    }

    /// <summary>Evaluates ideal normalized SLERP and SRT in binary64 independently of the production interval proof.</summary>
    private static double[] Apply(double[] point, SceneTrs first, SceneTrs last, double u)
    {
        var a = Unit(first.Rotation);
        var b = Unit(last.Rotation);
        var dot = a.Zip(b, static (left, right) => left * right).Sum();
        if (dot < 0)
        {
            for (var lane = 0; lane < 4; lane++)
            {
                b[lane] = -b[lane];
            }

            dot = -dot;
        }

        var angle = Math.Acos(Math.Clamp(dot, 0, 1));
        var leftWeight = angle < 1e-12 ? 1 - u : Math.Sin((1 - u) * angle) / Math.Sin(angle);
        var rightWeight = angle < 1e-12 ? u : Math.Sin(u * angle) / Math.Sin(angle);
        var q = a.Zip(b, (left, right) => leftWeight * left + rightWeight * right).ToArray();
        var norm = Math.Sqrt(q.Sum(static value => value * value));
        for (var lane = 0; lane < 4; lane++)
        {
            q[lane] /= norm;
        }

        var x = q[0];
        var y = q[1];
        var z = q[2];
        var w = q[3];
        double[] rotation =
        [
            1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w),
            2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w),
            2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y)
        ];
        var result = new double[3];
        for (var axis = 0; axis < 3; axis++)
        {
            result[axis] = (1 - u) * first.Translation[axis] + u * last.Translation[axis];
            for (var row = 0; row < 3; row++)
            {
                result[axis] += point[row] * ((1 - u) * first.Scale[row] + u * last.Scale[row]) *
                                rotation[row * 3 + axis];
            }
        }

        return result;
    }

    /// <summary>Normalizes emitted stored quaternion components without changing original native controls.</summary>
    private static double[] Unit(Quaternion rotation)
    {
        double[] values = [rotation.X, rotation.Y, rotation.Z, rotation.W];
        var norm = Math.Sqrt(values.Sum(static value => value * value));
        for (var lane = 0; lane < values.Length; lane++)
        {
            values[lane] /= norm;
        }

        return values;
    }
}
