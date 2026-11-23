// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks the public certified-animation bridge without replacing the viewer and native-sidecar graph profile.</summary>
public sealed class SceneGltfGrannyBridgeTests
{
    /// <summary>
    ///     Duplicate clip identities, native matrix controls, presentation extras and ordinary channels survive numeric
    ///     lowering.
    /// </summary>
    /// <param name="intent">An existing matrix-capable viewer or interchange intent.</param>
    [Theory]
    [InlineData(GltfExportIntent.Viewer)]
    [InlineData(GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void CertifiedNumericPlaybackRetainsNativeSidecars(GltfExportIntent intent)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var curve = source.Animations[1].TransformTracks[0].GrannyCurve!;
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, intent, token));
        var graph = SceneGltfBuilder.BuildWithGrannyAnimation(source, intent, token);
        Assert.Equal(intent, graph.Intent);
        var report = Assert.IsType<ModelFidelityReport>(graph.AnimationFidelity);
        var row = Assert.Single(report.Rows, item => item.ReasonCode == "animation.granny-converted");
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 1), row.Target);
        Assert.True(row.Bounds!.IsWithinLimit);
        var encoded = GltfExporter.Encode(graph, token);
        var serialized = ModelRoot.ParseGLB(encoded);
        Assert.Equal(2, serialized.LogicalNodes.Count);
        Assert.Single(serialized.LogicalMeshes);
        Assert.Equal("fixture", serialized.Extras!["owner"]!.GetValue<string>());
        Assert.True(serialized.LogicalNodes[0].Extras!["multitoolNodePresentation"]!["isSky"]!.GetValue<bool>());
        var matrices = serialized.Extras["multitoolMatrixAnimations"]!["clips"]!.AsArray();
        Assert.Equal(2, matrices.Count);
        Assert.Equal(0, matrices[0]!["clip"]!.GetValue<int>());
        Assert.Null(matrices[0]!["animation"]);
        Assert.Equal(1, matrices[1]!["clip"]!.GetValue<int>());
        Assert.Equal(0, matrices[1]!["animation"]!.GetValue<int>());
        var metadata = Assert.Single(serialized.Extras["multitoolAnimationMetadata"]!["clips"]!.AsArray())!;
        Assert.Equal(1, metadata["sourceAnimation"]!.GetValue<int>());
        Assert.Equal(0, metadata["outputAnimation"]!.GetValue<int>());
        Assert.Equal(curve.ControlPoints, metadata["transformTracks"]![0]!["grannyCurve"]!["controlPoints"]!
            .AsArray().Select(value => value!.GetValue<float>()));
        var carrier = serialized.Extras["multitoolAnimationFidelity"]!;
        Assert.Equal("GrannyNumericAnimation", carrier["scope"]!.GetValue<string>());
        Assert.Equal(report.Rows.Count, carrier["rows"]!.AsArray().Count);
        var carriedRow = Assert.Single(carrier["rows"]!.AsArray(),
            item => item!["reasonCode"]!.GetValue<string>() == row.ReasonCode)!;
        Assert.Equal(row.Bounds.ObservedError!.Value, carriedRow["bounds"]!["observedError"]!.GetValue<double>());
        var readback = SceneGlbImporter.Read(encoded, "readback", cancellationToken: token);
        Assert.Equal(2, readback.Animations.Count);
        for (var index = 0; index < 2; index++)
        {
            var original = Assert.Single(source.Animations[index].MatrixTracks);
            var imported = Assert.Single(readback.Animations[index].MatrixTracks);
            Assert.Equal(original.Times, imported.Times);
            Assert.Equal(original.Matrices, imported.Matrices);
            Assert.Equal(original.CurveDurationSeconds, imported.CurveDurationSeconds);
        }

        var numeric = serialized.LogicalAnimations[0].FindTranslationChannel(serialized.LogicalNodes[0])
            .GetTranslationSampler();
        var keys = numeric.GetCubicKeys().ToArray();
        var expected = new float[3];
        curve.Sample(0.5f, expected, token);
        Assert.InRange(Vector3.Distance(new Vector3(expected), SerializedGlbVectorSampler.SampleCubic(keys, 0.5f)), 0,
            0.0005f);
        Assert.Same(curve, source.Animations[1].TransformTracks[0].GrannyCurve);
        Assert.Empty(source.Animations[1].TransformTracks[0].Times);
        Assert.Equal("{\"owner\":\"fixture\"}", source.ExtrasJson);
        Assert.Equal(source.Animations[1].TransformTracks[1].Values,
            readback.Animations[1].TransformTracks.Single(track => track.Property == SceneTransformProperty.Rotation)
                .Values);
    }

    /// <summary>Certified numeric lowering does not relax strict interchange's existing matrix-sidecar refusal.</summary>
    [Fact]
    public void StrictInterchangeStillRejectsNativeMatrixChannels()
    {
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.BuildWithGrannyAnimation(Document(),
            GltfExportIntent.Interchange, TestContext.Current.CancellationToken));
    }

    /// <summary>A whole-clip clock cannot be removed from unchanged native matrix or ordinary channels.</summary>
    [Fact]
    public void SharedClipClockRefusesBeforeGraphPublication()
    {
        var source = Document(clock: new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp));
        var failure = Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.BuildWithGrannyAnimation(source,
            GltfExportIntent.Viewer, TestContext.Current.CancellationToken));
        Assert.Contains("whole-clip", failure.Message, StringComparison.Ordinal);
        Assert.NotNull(source.Animations[1].Clock);
        Assert.Single(source.Animations[1].MatrixTracks);
    }

    /// <summary>Reserved conversion carriers never overwrite source-owned extras.</summary>
    [Fact]
    public void CarrierCollisionPreservesOriginalSource()
    {
        const string extras = "{\"multitoolAnimationMetadata\":null,\"owner\":\"fixture\"}";
        var source = Document(extras);
        Assert.Throws<InvalidDataException>(() => SceneGltfBuilder.BuildWithGrannyAnimation(source,
            GltfExportIntent.Viewer, TestContext.Current.CancellationToken));
        Assert.Equal(extras, source.ExtrasJson);
    }

    /// <summary>The new entry point observes cancellation without returning an incomplete graph or changing source controls.</summary>
    [Fact]
    public void CancellationRetainsSource()
    {
        var source = Document();
        var curve = source.Animations[1].TransformTracks[0].GrannyCurve;
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneGltfBuilder.BuildWithGrannyAnimation(source,
            GltfExportIntent.Viewer, cancellation.Token));
        Assert.Same(curve, source.Animations[1].TransformTracks[0].GrannyCurve);
    }

    /// <summary>Creates a matrix-only clip before an equal-name mixed clip, keeping all original source indices observable.</summary>
    private static ModelDocument Document(string extras = "{\"owner\":\"fixture\"}", SceneAnimationClock? clock = null)
    {
        var matrix = new SceneMatrixTrack(1, [0, 1, 2],
            [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 2, 3), Matrix4x4.CreateScale(2)],
            SceneMatrixInterpolation.QuadraticGranny2, 4);
        var curve = new SceneGrannyCurve(2, 3, [0, 1, 2], [0, 0, 0, 1, 2, 3, 4, 5, 6], 3);
        return new ModelDocument("fixture", "mixed source", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("numeric", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                    presentation: new SceneNodePresentation(true)),
                new SceneNode("matrix", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)
            ],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2])
                ])
            ],
            animations:
            [
                new SceneAnimation("same", [], matrixTracks: [matrix], durationSeconds: 2),
                new SceneAnimation("same", [], transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
                            SceneInterpolation.Granny, grannyCurve: curve),
                        new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2], [0, 0, 0, 1, 0, 0, 0, 1])
                    ],
                    matrixTracks: [matrix], durationSeconds: clock is null ? 2 : null, clock: clock)
            ],
            extrasJson: extras, units: new SceneUnits(1, SceneValueProvenance.Authored));
    }
}
