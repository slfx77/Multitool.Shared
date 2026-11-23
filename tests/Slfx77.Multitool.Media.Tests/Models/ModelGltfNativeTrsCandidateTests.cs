// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Separates native endpoint candidates from matrix-chord fitting and mandatory source geometry admission.</summary>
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

    /// <summary>Native nlerp differs from destination slerp between keys; original geometry rejects and repairs that residual.</summary>
    [Fact]
    public void SourceGeometryRejectsTheInteriorCandidateAndAcceptsANativeResample()
    {
        var token = TestContext.Current.CancellationToken;
        var (source, plan, written, map) = PrepareGeometry(token);
        var original = Assert.Single(plan.GrannySrt.Tracks);
        var oldTimes = original.Factors.Input.Times.ToArray();
        var oldValues = original.Factors.Input.Values.ToArray();
        var oldControls = original.Source.Granny2Srt!.Rotation!.ControlPoints.ToArray();
        Assert.DoesNotContain(.25f, oldTimes);
        Assert.Equal(original.Factors.Input.Times, original.Factors.Times);
        Assert.All(original.Factors.Children, static child => Assert.Equal(Identity(), child));
        var evidence = new ModelGltfGranny2StaticEvidence(plan, written, token);
        Assert.NotNull(evidence.MeasureWindowForAdmission(written, map, 0, 0, 0, 0, token));
        Assert.NotNull(evidence.MeasureWindowForAdmission(written, map, 0, 1, 1, 0, token));
        var interior = evidence.MeasureWindow(written, map, 0, .25f, .25f, token);
        Assert.True(interior.MaximumPositionError > .0005,
            "Matching native endpoints cannot qualify the incorrect interior rotation.");
        Assert.Null(evidence.MeasureWindowForAdmission(written, map, 0, .25f, .25f, 0, token));

        var refined = ModelGltfGrannySrtAnimation.Refine(plan.GrannySrt, source, 0, [.25f], token);
        var repaired = ModelGltfLowering.WithAnimation(plan, written, refined, map, 0, token);
        var replacement = Assert.Single(refined.Tracks);
        var accepted = Assert.IsType<ModelGltfGranny2GeometryWindow>(
            evidence.MeasureWindowForAdmission(repaired, map, 0, .25f, .25f, 0, token));

        Assert.InRange(accepted.MaximumPositionError, 0, .0005);
        Assert.InRange(accepted.MaximumNormalErrorDegrees, 0, .1);
        Assert.Contains(.25f, replacement.Factors.Input.Times);
        Assert.All(oldTimes, time => Assert.Contains(time, replacement.Factors.Input.Times));
        Assert.Equal(replacement.Factors.Input.Times, replacement.Factors.Times);
        Assert.All(replacement.Factors.Children, static child => Assert.Equal(Identity(), child));
        Assert.Same(original.Source, replacement.Source);
        Assert.Same(source, plan.Document);
        Assert.NotNull(refined.SourceAnimations);
        Assert.Same(Assert.Single(source.Animations), Assert.Single(refined.SourceAnimations));
        Assert.Same(original.Source, source.Animations[0].MatrixTracks[0]);
        Assert.Equal(oldControls, original.Source.Granny2Srt.Rotation.ControlPoints);
        Assert.Equal(oldTimes, original.Factors.Input.Times);
        Assert.Equal(oldValues, original.Factors.Input.Values);
        Assert.False(replacement.HasSourceEvidence);
        AssertEndpointReconstructions(replacement.Factors);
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

    /// <summary>Builds the actual writer plan and ordinary helper graph while leaving geometry acceptance to each test.</summary>
    /// <param name="token">Cancels source validation, planning and shared channel lowering.</param>
    /// <returns>The unchanged native document, production plan, written candidate and exact clip map.</returns>
    private static (ModelDocument Source, ModelGlbPlan Plan, ModelDocument Written, ModelGltfAnimationMap Map)
        PrepareGeometry(CancellationToken token)
    {
        var track = RotationTrack(token);
        var normal = Vector3.Normalize(Vector3.One);
        var primitive = new ScenePrimitive("oblique triangle",
        [
            new SceneVertex(Vector3.UnitX, normal, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitY, normal, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitZ, normal, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2]);
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.Rotation, SceneGranny2Precision.Pc24);
        var source = new ModelDocument("granny2", "native rotation candidate", [new SceneDefinition("scene", [0])],
            [new SceneNode("native rotation", frame, meshIndex: 0)], [new SceneMesh("triangle", [primitive])],
            animations: [new SceneAnimation("native rotation", [], matrixTracks: [track], durationSeconds: 1)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
        SceneValidation.ValidateStructure(source, token);
        var writer = new ModelGlbWriter();
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, new ModelGlbEnvironment(writer, 1_048_576),
            new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var rest = Assert.IsType<ModelDocument>(plan.Granny2StaticDestination);
        var channels = ModelGltfGrannySrtAnimation.Channels(source, 0, plan.GrannySrt, [], token);
        var preparedPrimitive = new ScenePrimitive(primitive.Name, primitive.Vertices.Select(vertex =>
                new SceneVertex(vertex.Position, ModelGltfDirectionStorage.Normal(vertex.Normal), vertex.Color,
                    vertex.TexCoord)),
            primitive.Indices);
        var ordinary = new ModelDocument(rest.SourceFormat, rest.Name, rest.Scenes, rest.Nodes,
            [new SceneMesh("triangle", [preparedPrimitive])],
            animations:
            [
                new SceneAnimation(source.Animations[0].Name, [], transformTracks: channels, durationSeconds: 1)
            ],
            units: rest.Units, sourceBasis: rest.SourceBasis);
        var written = ModelGltfCoordinates.Apply(ModelGltfAffineLowering.Apply(ordinary, plan.AffineNodes, token),
            plan.Coordinates, token);
        SceneValidation.ValidateStructure(written, token);
        return (source, plan, written, ModelGltfAnimationMap.Create(1, [0], [], token));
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
