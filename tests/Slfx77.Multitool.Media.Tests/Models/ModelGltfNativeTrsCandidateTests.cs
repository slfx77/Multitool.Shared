// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Separates native endpoint candidates from matrix-chord fitting.</summary>
public sealed class ModelGltfNativeTrsCandidateTests
{
    /// <summary>A rotating native frame need not reproduce the artificial shear inside its endpoint matrix chord.</summary>
    [Fact]
    public void NativeRotationRetainsSampleKeysWithoutFittingTheShearedMatrixChord()
    {
        var token = TestContext.Current.CancellationToken;
        var track = RotationTrack(token);
        var curve = track.Granny2Srt!;
        var controls = curve.Rotation!.ControlPoints.ToArray();
        var input = SampleInput(track, [0, 1], token);
        var first = curve.SampleFrame(0, token).ComposeWorld(Matrix4x4.Identity, token);
        var last = curve.SampleFrame(1, token).ComposeWorld(Matrix4x4.Identity, token);
        var nativeMiddle = curve.SampleFrame(.5, token).ComposeWorld(Matrix4x4.Identity, token);
        var chordMiddle = Matrix4x4.Lerp(first, last, .5f);
        Assert.InRange(Math.Abs(RowDot(nativeMiddle)), 0, .00001);
        Assert.True(Math.Abs(RowDot(chordMiddle)) > .2,
            "The matrix chord must contain shear absent from the sampled native rotation.");

        var result = ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input, 0, null, token);

        Assert.Same(input, result.Input);
        Assert.Equal(input.Times, result.Times);
        Assert.All(result.Children, static child => Assert.Equal(Identity(), child));
        var segment = Assert.Single(result.Segments);
        Assert.True(double.IsFinite(segment.MaximumAbsoluteFactorError));
        Assert.True(segment.MaximumAbsoluteFactorError >
                    ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * segment.ReferenceMagnitude);
        Assert.False(segment.HasSourceEvidence);
        Assert.False(result.FirstPoint.HasSourceEvidence);
        Assert.Throws<InvalidOperationException>(() => _ = segment.MaximumAbsoluteComponentError);
        Assert.Throws<NotSupportedException>(() => ModelGltfTrsDestinationCertificate.Analyze(result, token));
        AssertEndpointReconstructions(result);
        Assert.Equal(controls, curve.Rotation.ControlPoints);
        Assert.Equal(SampleInput(track, [0, 1], token).Values, input.Values);
    }

    /// <summary>Actual endpoint shear still uses the complete established two-factor conversion.</summary>
    [Fact]
    public void GenuineNativeShearRetainsTheExistingFallback()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null,
            [
                new SceneGrannyCurve(0, 3, [0], [2, .125f, 0]), new SceneGrannyCurve(0, 3, [0], [0, 3, 0]),
                new SceneGrannyCurve(0, 3, [0], [0, 0, 4])
            ],
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, token);
        var input = SampleInput(new SceneMatrixTrack(0, curve), [0, 1], token);
        var expected = ModelGltfAnimatedAffineConversion.Lower(input, token);

        var actual = ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input, 0, null, token);

        Assert.Equal(expected.Times, actual.Times);
        Assert.Equal(expected.Children, actual.Children);
        Assert.Equal(expected.Parents, actual.Parents);
        Assert.Contains(actual.Children, static child => child.Rotation != Quaternion.Identity);
        Assert.Same(input, actual.Input);
        Assert.False(actual.Input.HasSourceEvidence);
        AssertEndpointReconstructions(actual);
        Assert.All(actual.Segments, static segment => Assert.InRange(segment.MaximumAbsoluteFactorError, 0,
            ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * segment.ReferenceMagnitude));
    }

    /// <summary>The candidate-only route cannot replace source-qualified ordinary matrix conversion.</summary>
    [Fact]
    public void OrdinarySingletonInputCannotUseTheNativeCandidateRoute()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneMatrixTrack(0, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.LinearClamped);
        var ordinary = new ModelGltfAnimatedAffineInput(track, 1, token);

        Assert.Throws<ArgumentException>(() =>
            ModelGltfAnimatedAffineConversion.LowerNativeCandidate(ordinary, 0, null, token));
        Assert.True(ordinary.HasSourceEvidence);
        Assert.Same(track, ordinary.OrdinaryMatrix);
    }

    /// <summary>A caller's work refusal remains the original failure during admission or endpoint preparation.</summary>
    /// <param name="throwOnCall">The charged stage at which the caller exhausts its allowance.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void WorkAdmissionFailureCannotBeSwallowedByFallback(int throwOnCall)
    {
        var token = TestContext.Current.CancellationToken;
        var input = SampleInput(RotationTrack(token), [0, 1], token);
        var failure = new NotSupportedException("The caller's native candidate work allowance is exhausted.");
        var charged = 0;
        var calls = 0;

        // <summary>Records admitted work and refuses with the caller-owned exception identity.</summary>
        // <param name="count">New work charged before the candidate stage executes.</param>
        void Refuse(int count)
        {
            charged += count;
            if (++calls == throwOnCall)
            {
                throw failure;
            }
        }

        Assert.Same(failure, Assert.Throws<NotSupportedException>(() =>
            ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input, 0, Refuse, token)));
        Assert.True(charged > 0);
        Assert.Equal(throwOnCall, calls);
    }

    /// <summary>Cancellation during charged work and retained storage exhaustion prevent candidate publication.</summary>
    [Fact]
    public void CancellationAndRetainedMemoryAdmissionRemainMandatory()
    {
        var token = TestContext.Current.CancellationToken;
        var input = SampleInput(RotationTrack(token), [0, 1], token);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var charged = 0;

        // <summary>Cancels after work admission so subsequent numeric preparation must preserve the original token.</summary>
        // <param name="count">New work charged before the candidate stage executes.</param>
        void Cancel(int count)
        {
            charged += count;
            cancellation.Cancel();
        }

        var failure = Assert.Throws<OperationCanceledException>(() =>
            ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input, 0, Cancel, cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.True(charged > 0);
        Assert.Throws<NotSupportedException>(() => ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input,
            ModelGltfAnimatedAffineConversion.MaximumWorkingBytes, null, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input, -1, null, token));
    }

    /// <summary>Creates a unit-endpoint oblique rotation with native normalized interpolation between the controls.</summary>
    /// <param name="token">Cancels native binding preparation.</param>
    /// <returns>The exact original rotation-only native track targeting node zero.</returns>
    private static SceneMatrixTrack RotationTrack(CancellationToken token)
    {
        return new SceneMatrixTrack(0,
            new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
                new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, .5f, .5f, .5f, .5f]), null,
                SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, token));
    }

    /// <summary>Retains direct native samples without claiming that their matrix chord follows native interpolation.</summary>
    /// <param name="track">Original native track.</param>
    /// <param name="times">Exact requested sample seconds.</param>
    /// <param name="token">Cancels native sampling and immutable input preparation.</param>
    /// <returns>Owned endpoint matrices and their unchanged native source.</returns>
    private static ModelGltfAnimatedAffineInput SampleInput(SceneMatrixTrack track, float[] times,
        CancellationToken token)
    {
        var values = new float[times.Length * 16];
        for (var key = 0; key < times.Length; key++)
        {
            var matrix = track.Granny2Srt!.SampleFrame(times[key], token).ComposeWorld(Matrix4x4.Identity, token);
            for (var lane = 0; lane < 16; lane++)
            {
                values[key * 16 + lane] = matrix[lane / 4, lane % 4];
            }
        }

        return new ModelGltfAnimatedAffineInput(track, times, values, token);
    }

    /// <summary>Checks the unchanged outward endpoint reconstruction allowance against the actual native sample buffers.</summary>
    /// <param name="result">Complete factors retaining every original native sample key.</param>
    private static void AssertEndpointReconstructions(ModelGltfAnimatedAffineResult result)
    {
        for (var key = 0; key < result.Input.Times.Count; key++)
        {
            var factor = Enumerable.Range(0, result.Times.Count).Single(index =>
                BitConverter.SingleToInt32Bits(result.Times[index]) ==
                BitConverter.SingleToInt32Bits(result.Input.Times[key]));
            var reference = Enumerable.Range(0, 16).Select(lane =>
                SceneClockInterval.Exact(result.Input.Values[key * 16 + lane])).ToArray();
            var error = ModelGltfAnimatedAffineCertificate.EndpointError(result.Children[factor],
                result.Parents[factor], reference);
            Assert.InRange(error, 0,
                ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * result.Input.Magnitude);
        }
    }

    /// <summary>Measures row nonorthogonality without normalizing away an actual matrix shear residual.</summary>
    /// <param name="matrix">Stored matrix in the fixture's row-vector convention.</param>
    /// <returns>The binary64 dot product of the first two linear rows.</returns>
    private static double RowDot(Matrix4x4 matrix)
    {
        return (double)matrix.M11 * matrix.M21 + (double)matrix.M12 * matrix.M22 + (double)matrix.M13 * matrix.M23;
    }

    /// <summary>Returns the exact identity child used by the native single-TRS representation.</summary>
    private static SceneTrs Identity()
    {
        return new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
    }
}
