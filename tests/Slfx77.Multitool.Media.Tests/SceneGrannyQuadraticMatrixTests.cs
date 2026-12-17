using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks exact Granny quadratic controls and endpoint intervals in the existing matrix sidecar.</summary>
public sealed class SceneGrannyQuadraticMatrixTests
{
    private const string Protocol = "multitoolMatrixAnimations";
    private const string Policy = "GRANNY2_QUADRATIC";
    private static readonly float[] SampleTimes = [-2, -.5f, 0, .5f, 1.5f, 2, 3];

    /// <summary>The source interval remains independent of playback duration, including explicit final-knot fallback.</summary>
    /// <param name="curveDuration">Zero for final-knot fallback or an authored source interval.</param>
    /// <param name="intent">An existing matrix-capable export intent.</param>
    [Theory]
    [InlineData(0f, GltfExportIntent.Viewer)]
    [InlineData(4f, GltfExportIntent.Viewer)]
    [InlineData(0f, GltfExportIntent.InterchangeWithMatrixSidecar)]
    [InlineData(4f, GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void RawControlsAndCurveDurationSurviveRepeatedRoundTrips(float curveDuration, GltfExportIntent intent)
    {
        float[] times = [-1, .5f, .5f, 2];
        Matrix4x4[] controls = [Matrix(0), Matrix(1), Matrix(2), Matrix(3)];
        var track = new SceneMatrixTrack(0, times, controls, SceneMatrixInterpolation.QuadraticGranny2, curveDuration);
        var source = Document(track);
        Array.Fill(times, 99f);
        Array.Fill(controls, Matrix4x4.Identity);
        var bytes = Encode(source, intent);
        var graph = ModelRoot.ParseGLB(bytes);
        Assert.Equal(1, graph.Extras![Protocol]!["version"]!.GetValue<int>());
        var clip = Assert.Single(graph.Extras[Protocol]!["clips"]!.AsArray())!;
        Assert.Equal(.75f, clip["duration"]!.GetValue<float>());
        var declaration = Assert.Single(clip["tracks"]!.AsArray())!;
        Assert.Equal(Policy, declaration["interpolation"]!.GetValue<string>());
        Assert.Equal(curveDuration, declaration["curveDuration"]!.GetValue<float>());
        Assert.Equal(track.Times, graph.LogicalAccessors[declaration["input"]!.GetValue<int>()].AsScalarArray());
        Assert.Equal(track.Matrices, graph.LogicalAccessors[declaration["output"]!.GetValue<int>()].AsMatrix4x4Array());
        var restored = Import(bytes);
        Array.Fill(bytes, (byte)0);
        AssertTrack(track, restored.Animations[0].MatrixTracks[0]);
        Assert.Equal(.75f, restored.Animations[0].DurationSeconds);
        Assert.Equal("source-identity", restored.SourceIdentity);
        var second = Import(Encode(restored, intent));
        AssertTrack(track, second.Animations[0].MatrixTracks[0]);
        Assert.Equal(.75f, second.Animations[0].DurationSeconds);
    }

    /// <summary>A one-control source remains a constant matrix while retaining its explicit source duration.</summary>
    [Fact]
    public void SingleControlRetainsItsConstantAndDuration()
    {
        var track = new SceneMatrixTrack(0, [-1], [Matrix(2)], SceneMatrixInterpolation.QuadraticGranny2, 7);
        var actual = Import(Encode(Document(track))).Animations[0].MatrixTracks[0];
        AssertTrack(track, actual);
        Assert.Equal(Matrix(2), new SceneMatrixCurve(actual).Sample(99, TestContext.Current.CancellationToken));
    }

    /// <summary>Endpoint duration affects the curve even inside playback, so import cannot replace it with the clip interval.</summary>
    [Fact]
    public void EndpointDurationIsNotReplacedByPlaybackOrFinalKnot()
    {
        var source = new SceneMatrixTrack(0, [0, 1, 2], [Matrix(0), Matrix(1), Matrix(2)],
            SceneMatrixInterpolation.QuadraticGranny2, 4);
        var fallback =
            new SceneMatrixTrack(0, source.Times, source.Matrices, SceneMatrixInterpolation.QuadraticGranny2);
        var actual = Import(Encode(Document(source, 9))).Animations[0];
        Assert.Equal(9f, actual.DurationSeconds);
        Assert.Equal(4f, actual.MatrixTracks[0].CurveDurationSeconds);
        var expected = new SceneMatrixCurve(source).Sample(1.5f, TestContext.Current.CancellationToken);
        Assert.NotEqual(new SceneMatrixCurve(fallback).Sample(1.5f, TestContext.Current.CancellationToken), expected);
        Assert.Equal(expected,
            new SceneMatrixCurve(actual.MatrixTracks[0]).Sample(1.5f, TestContext.Current.CancellationToken));
    }

    /// <summary>Previous policies keep their four-field version-one track declarations and default curve duration.</summary>
    /// <param name="interpolation">An existing policy whose output must remain unchanged.</param>
    /// <param name="identifier">Its established serialized identifier.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.PreviousKey, "STEP_PREVIOUS")]
    [InlineData(SceneMatrixInterpolation.NextKey, "STEP_NEXT")]
    [InlineData(SceneMatrixInterpolation.LinearClamped, "LINEAR_CLAMPED")]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, "LINEAR_EXTRAPOLATED_END")]
    public void ExistingPoliciesDoNotAcquireCurveMetadata(SceneMatrixInterpolation interpolation, string identifier)
    {
        var source = new SceneMatrixTrack(0, [0, 1], [Matrix(0), Matrix(1)], interpolation);
        var bytes = Encode(Document(source, 2));
        var graph = ModelRoot.ParseGLB(bytes);
        var track = graph.Extras![Protocol]!["clips"]![0]!["tracks"]![0]!.AsObject();
        Assert.Equal(4, track.Count);
        Assert.Equal(identifier, track["interpolation"]!.GetValue<string>());
        Assert.False(track.ContainsKey("curveDuration"));
        AssertTrack(source, Import(bytes).Animations[0].MatrixTracks[0]);
    }

    /// <summary>Matrix-only and mixed clips retain source indices independently of equal names and standard animation indices.</summary>
    [Fact]
    public void DuplicateClipNamesRetainTheirOwnCurveDurations()
    {
        var first = new SceneMatrixTrack(0, [0, 1, 2], [Matrix(0), Matrix(1), Matrix(2)],
            SceneMatrixInterpolation.QuadraticGranny2, 4);
        var second = new SceneMatrixTrack(0, first.Times, first.Matrices, SceneMatrixInterpolation.QuadraticGranny2, 7);
        var scene = new ModelDocument("fixture", "source", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))
            ], [GlbImportFixture.Mesh()],
            [new SceneMaterial("surface", Vector4.One)], animations:
            [
                new SceneAnimation("same", [], "{\"sourceClip\":0}", matrixTracks: [first], durationSeconds: .75f),
                new SceneAnimation("same", [], "{\"sourceClip\":1}",
                    [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 2, 0, 0])],
                    [second], 9)
            ]);
        var bytes = Encode(scene);
        var graph = ModelRoot.ParseGLB(bytes);
        var clips = graph.Extras![Protocol]!["clips"]!.AsArray();
        Assert.Equal(0, clips[0]!["clip"]!.GetValue<int>());
        Assert.Null(clips[0]!["animation"]);
        Assert.Equal(1, clips[1]!["clip"]!.GetValue<int>());
        Assert.Equal(0, clips[1]!["animation"]!.GetValue<int>());
        var actual = Import(bytes);
        Assert.Equal(2, actual.Animations.Count);
        Assert.Empty(actual.Animations[0].TransformTracks);
        Assert.Single(actual.Animations[1].TransformTracks);
        AssertTrack(first, actual.Animations[0].MatrixTracks[0]);
        AssertTrack(second, actual.Animations[1].MatrixTracks[0]);
        Assert.Equal(.75f, actual.Animations[0].DurationSeconds);
        Assert.Equal(9f, actual.Animations[1].DurationSeconds);
    }

    /// <summary>Absent duration cannot silently adopt playback duration or the final-knot convention.</summary>
    [Fact]
    public void QuadraticRequiresExplicitCurveDuration()
    {
        var bytes = EditTrack(track => track.Remove("curveDuration"));
        var error = Assert.Throws<InvalidDataException>(() => Import(bytes));
        Assert.Contains("curveDuration", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Curve duration must be a nonnegative finite numeric scalar in the supported precision.</summary>
    /// <param name="literal">A malformed or out-of-domain JSON value.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("\"4\"")]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("-1")]
    [InlineData("-1e-50")]
    [InlineData("1e40")]
    [InlineData("1e999")]
    public void InvalidCurveDurationFailsExplicitly(string literal)
    {
        var bytes = EditTrack(track => track["curveDuration"] = JsonNode.Parse(literal));
        var error = Assert.Throws<InvalidDataException>(() => Import(bytes));
        Assert.Contains("curveDuration", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Older policies cannot carry even a default-valued field with different sampling semantics.</summary>
    /// <param name="identifier">An existing interpolation policy.</param>
    [Theory]
    [InlineData("STEP_PREVIOUS")]
    [InlineData("STEP_NEXT")]
    [InlineData("LINEAR_CLAMPED")]
    [InlineData("LINEAR_EXTRAPOLATED_END")]
    public void CurveDurationOnAnotherPolicyIsRejected(string identifier)
    {
        var bytes = EditTrack(track =>
        {
            track["interpolation"] = identifier;
            track["curveDuration"] = 0;
        });
        var error = Assert.Throws<InvalidDataException>(() => Import(bytes));
        Assert.Contains("only defined for", error.Message, StringComparison.Ordinal);
    }

    /// <summary>An unrecognized quadratic algorithm remains unsupported instead of being approximated.</summary>
    [Fact]
    public void UnknownQuadraticPolicyIsNotSubstituted()
    {
        var bytes = EditTrack(track => track["interpolation"] = "QUADRATIC_CLAMPED");
        Assert.Throws<NotSupportedException>(() => Import(bytes));
    }

    /// <summary>Cancellation prevents publication through both existing matrix-capable entry points.</summary>
    [Fact]
    public void CancellationRemainsExplicit()
    {
        var document = Document(new SceneMatrixTrack(0, [0, 1, 2], [Matrix(0), Matrix(1), Matrix(2)],
            SceneMatrixInterpolation.QuadraticGranny2, 4));
        var bytes = Encode(document);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneGltfBuilder.Build(document,
            GltfExportIntent.Viewer, canceled.Token));
        Assert.Throws<OperationCanceledException>(() =>
            SceneGlbImporter.Read(bytes, "source", cancellationToken: canceled.Token));
    }

    /// <summary>Creates independently editable protocol metadata while leaving valid binary accessors untouched.</summary>
    private static byte[] EditTrack(Action<JsonObject> edit)
    {
        return GlbImportFixture.Edit(Encode(Document(
                new SceneMatrixTrack(0, [0, 1, 2], [Matrix(0), Matrix(1), Matrix(2)],
                    SceneMatrixInterpolation.QuadraticGranny2, 4))),
            root => edit(root["extras"]![Protocol]!["clips"]![0]!["tracks"]![0]!.AsObject()));
    }

    /// <summary>Compares original controls and sampled results without treating stored controls as interpolated keys.</summary>
    private static void AssertTrack(SceneMatrixTrack expected, SceneMatrixTrack actual)
    {
        Assert.Equal(expected.NodeIndex, actual.NodeIndex);
        Assert.Equal(expected.Interpolation, actual.Interpolation);
        Assert.Equal(expected.CurveDurationSeconds, actual.CurveDurationSeconds);
        Assert.Equal(expected.Times, actual.Times);
        Assert.Equal(expected.Matrices, actual.Matrices);
        var sourceCurve = new SceneMatrixCurve(expected, TestContext.Current.CancellationToken);
        var restoredCurve = new SceneMatrixCurve(actual, TestContext.Current.CancellationToken);
        foreach (var time in SampleTimes)
        {
            Assert.Equal(sourceCurve.Sample(time), restoredCurve.Sample(time));
        }
    }

    /// <summary>Uses an explicit matrix-capable intent and the maintained binary writer.</summary>
    private static byte[] Encode(ModelDocument source, GltfExportIntent intent = GltfExportIntent.Viewer)
    {
        return GltfExporter.Encode(
            SceneGltfBuilder.Build(source, intent, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Reads actual GLB bytes into owned scene data with an independent caller identity.</summary>
    private static ModelDocument Import(byte[] bytes)
    {
        return SceneGlbImporter.Read(bytes, "source", "source-identity",
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Supplies one visible triangle whose playback duration deliberately differs from its matrix knots.</summary>
    private static ModelDocument Document(SceneMatrixTrack track, float playbackDuration = .75f)
    {
        return new ModelDocument("fixture", "source",
            [new SceneDefinition("scene", [0])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [GlbImportFixture.Mesh()], [new SceneMaterial("surface", Vector4.One)],
            animations:
            [
                new SceneAnimation("same", [], "{\"sourceClip\":17}", matrixTracks: [track],
                    durationSeconds: playbackDuration)
            ]);
    }

    /// <summary>Preserves all affine components, including shear, translation, reflection and a singular control.</summary>
    private static Matrix4x4 Matrix(int control)
    {
        return new Matrix4x4(1 - control, control * 8, .25f, 0,
            .5f, 1, .75f, 0, 1.25f, 1.5f, -1, 0, control * 2, -control, 3, 1);
    }
}
