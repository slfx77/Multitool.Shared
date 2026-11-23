using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks Shared's native animation protocol through real builder, binary exporter and owned importer calls.</summary>
public sealed class SceneGlbNativeAnimationTests
{
    private static readonly string[] ProtocolNames = ["multitoolMatrixAnimations", "multitoolPresentationAnimations"];

    /// <summary>Equal names, standalone clocks, matrix-only clips and mixed channels retain source order and sampled geometry.</summary>
    /// <param name="intent">The explicit policy permitting embedded matrix animation.</param>
    [Theory]
    [InlineData(GltfExportIntent.Viewer)]
    [InlineData(GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void InterleavedDuplicateNamesPreserveFullCurvesAndPosesAcrossTwoRoundTrips(GltfExportIntent intent)
    {
        var source = Interleaved(intent != GltfExportIntent.Viewer);
        var bytes = Encode(source, intent);
        var imported =
            SceneGlbImporter.Read(bytes, "imported", cancellationToken: TestContext.Current.CancellationToken);
        Array.Fill(bytes, (byte)0);
        AssertClips(source, imported);
        AssertPoses(source, imported);
        Assert.Null(imported.Nodes[0].LocalTrs);
        Assert.Equal(source.Nodes[0].LocalTransform, imported.Nodes[0].LocalTransform);
        using var first = JsonDocument.Parse(imported.Animations[2].ExtrasJson!);
        Assert.Equal(2, first.RootElement.GetProperty("glTFIndex").GetInt32());
        Assert.Equal(2, first.RootElement.GetProperty("glTFExtras").GetProperty("sourceClip").GetInt32());
        using var mixed = JsonDocument.Parse(imported.Animations[3].ExtrasJson!);
        Assert.Equal(1, mixed.RootElement.GetProperty("glTFIndex").GetInt32());
        Assert.Equal(3, mixed.RootElement.GetProperty("glTFExtras").GetProperty("sourceClip").GetInt32());
        var again = SceneGlbImporter.Read(Encode(imported, intent), "again",
            cancellationToken: TestContext.Current.CancellationToken);
        AssertClips(source, again);
        AssertPoses(source, again);
    }

    /// <summary>Sidecar list order does not supersede the explicit original clip and standard animation references.</summary>
    [Fact]
    public void ShuffledSidecarRecordsRetainOriginalClipOrder()
    {
        var source = Interleaved();
        var bytes = GlbImportFixture.Edit(Encode(source), root =>
        {
            foreach (var key in ProtocolNames)
            {
                var clips = root["extras"]![key]!["clips"]!.AsArray();
                root["extras"]![key]!["clips"] =
                    new JsonArray(clips.Reverse().Select(static clip => clip!.DeepClone()).ToArray());
            }
        });
        var imported =
            SceneGlbImporter.Read(bytes, "shuffled", cancellationToken: TestContext.Current.CancellationToken);
        AssertClips(source, imported);
        AssertPoses(source, imported);
    }

    /// <summary>Matrix animation in another clip cannot erase a standard channel's authored base components.</summary>
    [Fact]
    public void VersionOneCrossClipMatrixTargetsRetainAuthoredComponentsWithoutDecomposingRawRest()
    {
        var authored = new SceneTrs(new Vector3(4, 5, 6), Quaternion.Identity, new Vector3(2, -3, 4));
        var source = new ModelDocument("fixture", "cross-clip rest", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("same", authored, meshIndex: 0), new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)],
            [GlbImportFixture.Mesh()], [new SceneMaterial("surface", Vector4.One)], animations:
            [
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [4, 5, 6, 7, 8, 9])]),
                new SceneAnimation("same", [], matrixTracks:
                [
                    new SceneMatrixTrack(0, [0, 1], [authored.ToMatrix(), Shear(1)],
                        SceneMatrixInterpolation.LinearClamped),
                    new SceneMatrixTrack(1, [0, 1], [Matrix4x4.Identity, Shear(2)],
                        SceneMatrixInterpolation.LinearClamped)
                ])
            ]);
        var bytes = Encode(source);
        var graph = ModelRoot.ParseGLB(bytes);
        Assert.Equal(1, graph.Extras!["multitoolMatrixAnimations"]!["version"]!.GetValue<int>());
        var imported =
            SceneGlbImporter.Read(bytes, "cross-clip", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(authored, imported.Nodes[0].LocalTrs);
        Assert.Equal(source.Nodes[0].LocalTransform, imported.Nodes[0].LocalTransform);
        Assert.Null(imported.Nodes[1].LocalTrs);
        Assert.Equal(Matrix4x4.Identity, imported.Nodes[1].LocalTransform);
        AssertPoses(source, imported);
        var second = SceneGlbImporter.Read(Encode(imported), "again",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(authored, second.Nodes[0].LocalTrs);
        Assert.Null(second.Nodes[1].LocalTrs);
        AssertPoses(source, second);
    }

    /// <summary>A basis-only clip retains authored components even when another clip supplies full matrix motion.</summary>
    /// <param name="identity">Whether all authored components equal the omitted glTF defaults.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BasisOnlyCrossClipTargetsRetainAuthoredComponents(bool identity)
    {
        var authored = identity
            ? new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One)
            : new SceneTrs(new Vector3(4, 5, 6), Quaternion.Identity, new Vector3(2, -3, 4));
        var source = new ModelDocument("fixture", "basis cross-clip rest", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("same", authored, meshIndex: 0), new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)],
            [GlbImportFixture.Mesh()], [new SceneMaterial("surface", Vector4.One)], animations:
            [
                new SceneAnimation("same", [], durationSeconds: 1,
                    transformBases: [new SceneTransformBasis(0, Shear(3))]),
                new SceneAnimation("same", [], matrixTracks:
                [
                    new SceneMatrixTrack(0, [0, 1], [authored.ToMatrix(), Shear(1)],
                        SceneMatrixInterpolation.LinearClamped),
                    new SceneMatrixTrack(1, [0, 1], [Matrix4x4.Identity, Shear(2)],
                        SceneMatrixInterpolation.LinearClamped)
                ])
            ]);
        var bytes = Encode(source);
        using (var json = JsonDocument.Parse(GlbSourceAdmission.JsonChunk(bytes, new SceneGlbImportLimits())))
        {
            var node = json.RootElement.GetProperty("nodes")[0];
            if (identity)
            {
                Assert.False(node.TryGetProperty("translation", out _));
                Assert.False(node.TryGetProperty("rotation", out _));
                Assert.False(node.TryGetProperty("scale", out _));
            }
        }

        var imported = SceneGlbImporter.Read(bytes, "basis cross-clip",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(authored, imported.Nodes[0].LocalTrs);
        Assert.Equal(Shear(3), Assert.Single(imported.Animations[0].TransformBases).PostTransform);
        Assert.Null(imported.Nodes[1].LocalTrs);
        AssertPoses(source, imported);
        var again = SceneGlbImporter.Read(Encode(imported), "again",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(authored, again.Nodes[0].LocalTrs);
        Assert.Null(again.Nodes[1].LocalTrs);
        AssertPoses(source, again);
    }

    /// <summary>All four encoded matrix policies retain exact repeated or endpoint-domain keys when their policy permits them.</summary>
    /// <param name="policy">The exact source matrix interpolation policy.</param>
    /// <param name="intent">Viewer or explicit matrix-sidecar interchange policy.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.PreviousKey, GltfExportIntent.Viewer)]
    [InlineData(SceneMatrixInterpolation.NextKey, GltfExportIntent.Viewer)]
    [InlineData(SceneMatrixInterpolation.LinearClamped, GltfExportIntent.Viewer)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, GltfExportIntent.Viewer)]
    [InlineData(SceneMatrixInterpolation.PreviousKey, GltfExportIntent.InterchangeWithMatrixSidecar)]
    [InlineData(SceneMatrixInterpolation.NextKey, GltfExportIntent.InterchangeWithMatrixSidecar)]
    [InlineData(SceneMatrixInterpolation.LinearClamped, GltfExportIntent.InterchangeWithMatrixSidecar)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void MatrixOnlyPoliciesPreserveAuthoredDurationAndOriginalKeys(SceneMatrixInterpolation policy,
        GltfExportIntent intent)
    {
        var native = policy is SceneMatrixInterpolation.NextKey or SceneMatrixInterpolation.LinearExtrapolatedEnd;
        float[] times = native ? [-2, .5f, .5f, 3] : [.5f, 1, 2, 3];
        var track = new SceneMatrixTrack(0, times, [Shear(0), Shear(1), Shear(2), Shear(3)], policy);
        var source = MatrixScene(track, 1.25f, intent != GltfExportIntent.Viewer);
        var imported = SceneGlbImporter.Read(Encode(source, intent), "matrix",
            cancellationToken: TestContext.Current.CancellationToken);
        var clip = Assert.Single(imported.Animations);
        Assert.Equal(1.25f, clip.DurationSeconds);
        var restored = Assert.Single(clip.MatrixTracks);
        Assert.Equal(policy, restored.Interpolation);
        Assert.Equal(times, restored.Times);
        Assert.Equal(track.Matrices, restored.Matrices);
        AssertPoses(source, imported);
    }

    /// <summary>Malformed source identities, binary references and redundant clip metadata fail before publication.</summary>
    [Theory]
    [InlineData("negative-clip")]
    [InlineData("huge-clip")]
    [InlineData("gap")]
    [InlineData("collision")]
    [InlineData("wrong-association")]
    [InlineData("missing-animation")]
    [InlineData("fractional-animation")]
    [InlineData("presentation-association")]
    [InlineData("negative-duration")]
    [InlineData("duration-conflict")]
    [InlineData("inferred-duration-conflict")]
    [InlineData("zero-presentation")]
    [InlineData("name-conflict")]
    [InlineData("extras-conflict")]
    [InlineData("bad-node")]
    [InlineData("bad-input")]
    [InlineData("wrong-output-shape")]
    [InlineData("mismatched-key-count")]
    [InlineData("strict-key-domain")]
    [InlineData("duplicate-track")]
    [InlineData("trs-matrix-conflict")]
    public void MalformedReferencesAndConflictingAssociationsAreInvalidData(string fault)
    {
        var bytes = GlbImportFixture.Edit(Encode(Interleaved()), root =>
        {
            var matrices = root["extras"]!["multitoolMatrixAnimations"]!["clips"]!.AsArray();
            var presentation = root["extras"]!["multitoolPresentationAnimations"]!["clips"]!.AsArray();
            var track = matrices[0]!["tracks"]![0]!;
            switch (fault)
            {
                case "negative-clip": matrices[0]!["clip"] = -1; break;
                case "huge-clip": matrices[0]!["clip"] = int.MaxValue; break;
                case "gap": matrices[3]!["clip"] = 7; break;
                case "collision": matrices[0]!["clip"] = 0; break;
                case "wrong-association": matrices[1]!["animation"] = 0; break;
                case "missing-animation": matrices[1]!["animation"] = 99; break;
                case "fractional-animation": matrices[1]!["animation"] = .5; break;
                case "presentation-association": presentation[0]!["animation"] = 0; break;
                case "negative-duration": matrices[0]!["duration"] = -1; break;
                case "duration-conflict": matrices[1]!["duration"] = 99; break;
                case "inferred-duration-conflict": matrices[3]!["duration"] = 99; break;
                case "zero-presentation": presentation[0]!["duration"] = 0; break;
                case "name-conflict": matrices[1]!["name"] = "different"; break;
                case "extras-conflict": matrices[1]!["extras"]!["sourceClip"] = 99; break;
                case "bad-node": track["node"] = 99; break;
                case "bad-input": track["input"] = int.MaxValue; break;
                case "wrong-output-shape": track["output"] = track["input"]!.DeepClone(); break;
                case "mismatched-key-count": track["input"] = matrices[2]!["tracks"]![0]!["input"]!.DeepClone(); break;
                case "strict-key-domain": track["interpolation"] = "STEP_PREVIOUS"; break;
                case "duplicate-track": matrices[0]!["tracks"]!.AsArray().Add(track.DeepClone()); break;
                case "trs-matrix-conflict": matrices[1]!["tracks"]![0]!["node"] = 1; break;
                default: throw new ArgumentOutOfRangeException(nameof(fault));
            }
        });
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, fault,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Future protocol revisions and unknown matrix interpolation semantics are explicit capability failures.</summary>
    [Theory]
    [InlineData("matrix-version")]
    [InlineData("presentation-version")]
    [InlineData("interpolation")]
    [InlineData("semantic-field")]
    public void UnknownNativeSemanticsAreNotSupported(string fault)
    {
        var bytes = GlbImportFixture.Edit(Encode(Interleaved()), root =>
        {
            var matrices = root["extras"]!["multitoolMatrixAnimations"]!;
            switch (fault)
            {
                case "matrix-version": matrices["version"] = 3; break;
                case "presentation-version": root["extras"]!["multitoolPresentationAnimations"]!["version"] = 2; break;
                case "interpolation": matrices["clips"]![0]!["tracks"]![0]!["interpolation"] = "LINEAR_REBASED"; break;
                case "semantic-field": matrices["clips"]![0]!["frameRate"] = 30; break;
                default: throw new ArgumentOutOfRangeException(nameof(fault));
            }
        });
        Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(bytes, fault,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>The native numeric allocation requires both construction arrays and their immutable copies to fit.</summary>
    [Fact]
    public void MatrixPayloadBudgetIncludesTemporaryAndImmutableCopies()
    {
        const int keyCount = 4096;
        var track = new SceneMatrixTrack(0, Enumerable.Range(0, keyCount).Select(static index => (float)index),
            Enumerable.Repeat(Shear(1), keyCount), SceneMatrixInterpolation.PreviousKey);
        var bytes = Encode(MatrixScene(track, keyCount));
        var error = Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, "bounded",
            limits: new SceneGlbImportLimits { MaximumDecodedBytes = keyCount * 68L + 50_000 },
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("decoded-payload", error.Message);
        var admitted = SceneGlbImporter.Read(bytes, "admitted",
            limits: new SceneGlbImportLimits { MaximumDecodedBytes = 2_000_000 },
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(keyCount, Assert.Single(Assert.Single(admitted.Animations).MatrixTracks).Times.Count);
    }

    /// <summary>Cancellation reaches both the public importer and the native reader with an already admitted schema graph.</summary>
    [Fact]
    public void CancellationStopsBeforePublishingNativeClips()
    {
        var bytes = Encode(Interleaved());
        var model = ModelRoot.ParseGLB(bytes);
        using var stream = new MemoryStream(bytes, false);
        using var json = JsonDocument.Parse(ReadContext.ReadJson(stream));
        using var canceled = new CancellationTokenSource();
        var limits = new SceneGlbImportLimits();
        var context = new GlbImportContext(model, json.RootElement, limits,
            new GlbImportBudget(limits.MaximumDecodedBytes), canceled.Token);
        var standard = GlbAnimationReader.Read(context);
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => GlbNativeAnimationReader.Read(context, standard));
        Assert.Throws<OperationCanceledException>(() =>
            SceneGlbImporter.Read(bytes, "canceled", cancellationToken: canceled.Token));
    }

    /// <summary>Builds seven equal-name clips whose source identities differ from their three standard animation indices.</summary>
    /// <param name="portableRest">Whether the matrix target uses a standard bind pose instead of the viewer-only sheared rest.</param>
    /// <returns>The source-ordered native and standard animation fixture.</returns>
    private static ModelDocument Interleaved(bool portableRest = false)
    {
        var transform = new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 4], [2, 0, 0, 6, 0, 0]);
        var morph = new SceneMorphTrack(0, 2, [0, 2], [0, 0, 1, .5f]);
        var next = new SceneMatrixTrack(0, [-1, .5f, .5f, 2.5f], [Shear(0), Shear(1), Shear(2), Shear(3)],
            SceneMatrixInterpolation.NextKey);
        var extrapolated = new SceneMatrixTrack(0, [-.5f, 1, 1, 4], [Shear(1), Shear(2), Shear(3), Shear(4)],
            SceneMatrixInterpolation.LinearExtrapolatedEnd);
        var previous = new SceneMatrixTrack(0, [0, 2], [Shear(3), Shear(4)], SceneMatrixInterpolation.PreviousKey);
        var linear = new SceneMatrixTrack(0, [0, 2], [Shear(2), Shear(3)], SceneMatrixInterpolation.LinearClamped);
        return new ModelDocument("fixture", "native clips", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", portableRest ? Matrix4x4.CreateTranslation(7, -3, 2) : Shear(0), meshIndex: 0),
                new SceneNode("same", new SceneTrs(new Vector3(2, 0, 0), Quaternion.Identity, Vector3.One),
                    meshIndex: 0,
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("group", 0, 1, 2.125)))
            ],
            [GlbImportFixture.Mesh()], [new SceneMaterial("surface", Vector4.One)], animations:
            [
                new SceneAnimation("same", [], "{\"sourceClip\":0}", durationSeconds: 3),
                new SceneAnimation("same", [], "{\"sourceClip\":1}", [transform], durationSeconds: 9),
                new SceneAnimation("same", [], "{\"sourceClip\":2}", matrixTracks: [next], durationSeconds: 1.25f),
                new SceneAnimation("same", [morph], "{\"sourceClip\":3}", [transform], [extrapolated], 5),
                new SceneAnimation("same", [], "{\"sourceClip\":4}", durationSeconds: 2),
                new SceneAnimation("same", [], "{\"sourceClip\":5}", matrixTracks: [previous], durationSeconds: 3),
                new SceneAnimation("same", [morph], "{\"sourceClip\":6}", [transform], [linear])
            ]);
    }

    /// <summary>Supplies a matrix-only source with an explicit bind pose and no lossy animation fallback.</summary>
    /// <param name="track">The full-matrix source channel.</param>
    /// <param name="duration">The authored duration, independent of the last key time.</param>
    /// <param name="portableRest">Whether the bind pose fits standard glTF for matrix-sidecar interchange.</param>
    /// <returns>A scene whose matrix channel is preserved through the embedded protocol.</returns>
    private static ModelDocument MatrixScene(SceneMatrixTrack track, float duration, bool portableRest = false)
    {
        return new ModelDocument("fixture", "matrix",
            [new SceneDefinition("scene", [0])],
            [new SceneNode("same", portableRest ? Matrix4x4.CreateTranslation(7, -3, 2) : Shear(0), meshIndex: 0)],
            [GlbImportFixture.Mesh()],
            [new SceneMaterial("surface", Vector4.One)],
            animations: [new SceneAnimation("same", [], matrixTracks: [track], durationSeconds: duration)]);
    }

    /// <summary>Provides exact affine components including shear, negative scale and one singular key.</summary>
    private static Matrix4x4 Shear(int key)
    {
        return new Matrix4x4(1 - key, 3 + key, 0, 0,
            0, 1, 0, 0, 0, 0, -1, 0, 7 + key, key, 0, 1);
    }

    /// <summary>Uses the real embedded protocol writer and binary exporter for every fixture.</summary>
    /// <param name="source">The authored source snapshot.</param>
    /// <param name="intent">The explicit matrix-capable policy; existing viewer fixtures retain their original behavior.</param>
    /// <returns>A complete GLB containing the versioned sidecar and its binary accessors.</returns>
    private static byte[] Encode(ModelDocument source, GltfExportIntent intent = GltfExportIntent.Viewer)
    {
        return GltfExporter.Encode(
            SceneGltfBuilder.Build(source, intent, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Compares exact channel order, target identities, durations and authored binary data.</summary>
    private static void AssertClips(ModelDocument source, ModelDocument imported)
    {
        Assert.Equal(source.Animations.Count, imported.Animations.Count);
        for (var index = 0; index < source.Animations.Count; index++)
        {
            var expected = source.Animations[index];
            var actual = imported.Animations[index];
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.DurationSeconds ?? 4, actual.DurationSeconds);
            Assert.Equal(expected.TransformTracks.Count, actual.TransformTracks.Count);
            Assert.Equal(expected.MorphTracks.Count, actual.MorphTracks.Count);
            Assert.Equal(expected.MatrixTracks.Count, actual.MatrixTracks.Count);
            for (var track = 0; track < expected.MatrixTracks.Count; track++)
            {
                Assert.Equal(expected.MatrixTracks[track].NodeIndex, actual.MatrixTracks[track].NodeIndex);
                Assert.Equal(expected.MatrixTracks[track].Interpolation, actual.MatrixTracks[track].Interpolation);
                Assert.Equal(expected.MatrixTracks[track].Times, actual.MatrixTracks[track].Times);
                Assert.Equal(expected.MatrixTracks[track].Matrices, actual.MatrixTracks[track].Matrices);
            }

            for (var track = 0; track < expected.TransformTracks.Count; track++)
            {
                Assert.Equal(expected.TransformTracks[track].NodeIndex, actual.TransformTracks[track].NodeIndex);
                Assert.Equal(expected.TransformTracks[track].Times, actual.TransformTracks[track].Times);
                Assert.Equal(expected.TransformTracks[track].Values, actual.TransformTracks[track].Values);
            }

            for (var track = 0; track < expected.MorphTracks.Count; track++)
            {
                Assert.Equal(expected.MorphTracks[track].NodeIndex, actual.MorphTracks[track].NodeIndex);
                Assert.Equal(expected.MorphTracks[track].Times, actual.MorphTracks[track].Times);
                Assert.Equal(expected.MorphTracks[track].Weights, actual.MorphTracks[track].Weights);
            }
        }
    }

    /// <summary>Compares rest and clip deformation before, at, between and after the original key domains.</summary>
    private static void AssertPoses(ModelDocument source, ModelDocument imported)
    {
        var expected = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var actual = new ScenePoseEvaluator(imported, TestContext.Current.CancellationToken);
        var first = expected.CreateWorkspace(0, TestContext.Current.CancellationToken);
        var second = actual.CreateWorkspace(0, TestContext.Current.CancellationToken);
        expected.EvaluateRest(first, TestContext.Current.CancellationToken);
        actual.EvaluateRest(second, TestContext.Current.CancellationToken);
        Assert.Equal(first.WorldMatrices.ToArray(), second.WorldMatrices.ToArray());
        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            foreach (var time in new[] { 0f, .5f, 1f, 1.25f, 2f, 3f, 5f })
            {
                expected.EvaluateClip(first, clip, time, TestContext.Current.CancellationToken);
                actual.EvaluateClip(second, clip, time, TestContext.Current.CancellationToken);
                Assert.Equal(first.WorldMatrices.ToArray(), second.WorldMatrices.ToArray());
                for (var node = 0; node < source.Nodes.Count; node++)
                {
                    Assert.Equal(first.GetMorphWeights(node).ToArray(), second.GetMorphWeights(node).ToArray());
                    Assert.Equal(first.GetWorldPositions(node).ToArray(), second.GetWorldPositions(node).ToArray());
                }
            }
        }
    }
}
