using System.Numerics;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises exact post-TRS bases through the production GLB writer, native reader and pose evaluator.</summary>
public sealed class SceneTransformBasisRoundTripTests
{
    /// <summary>Duplicate labels, matrix associations and basis-only clips preserve order and nonlinear rotation.</summary>
    /// <param name="intent">The explicit native-metadata-capable export policy.</param>
    [Theory]
    [InlineData(GltfExportIntent.Viewer)]
    [InlineData(GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void IndexedClipsAndBetweenKeyRotationSurviveRepeatedRoundTrips(GltfExportIntent intent)
    {
        var source = Scene();
        var token = TestContext.Current.CancellationToken;
        var first = SceneGlbImporter.Read(Encode(source, intent), "first", cancellationToken: token);
        var second = SceneGlbImporter.Read(Encode(first, intent), "second", cancellationToken: token);
        foreach (var actual in new[] { first, second })
        {
            Assert.Equal(source.Animations.Count, actual.Animations.Count);
            for (var index = 0; index < source.Animations.Count; index++)
            {
                var expected = source.Animations[index];
                var clip = actual.Animations[index];
                Assert.Equal(expected.Name, clip.Name);
                Assert.Equal(expected.DurationSeconds, clip.DurationSeconds);
                Assert.Equal(expected.TransformTracks.Count, clip.TransformTracks.Count);
                Assert.Equal(expected.MatrixTracks.Count, clip.MatrixTracks.Count);
                Assert.Equal(expected.TransformBases.Count, clip.TransformBases.Count);
                for (var basis = 0; basis < expected.TransformBases.Count; basis++)
                {
                    Assert.Equal(expected.TransformBases[basis].NodeIndex, clip.TransformBases[basis].NodeIndex);
                    Assert.Equal(expected.TransformBases[basis].PostTransform,
                        clip.TransformBases[basis].PostTransform);
                }

                for (var track = 0; track < expected.TransformTracks.Count; track++)
                {
                    Assert.Equal(expected.TransformTracks[track].Times, clip.TransformTracks[track].Times);
                    Assert.Equal(expected.TransformTracks[track].Values, clip.TransformTracks[track].Values);
                }
            }

            var evaluator = new ScenePoseEvaluator(actual, token);
            var pose = evaluator.CreateWorkspace(0, token);
            evaluator.EvaluateClip(pose, 0, .5f, token);
            var expectedRotation = Matrix4x4.CreateRotationZ(MathF.PI / 4) * Bind().ToMatrix() * Basis();
            AssertPoints(expectedRotation, pose.WorldMatrices.Span[0]);
            evaluator.EvaluateClip(pose, 2, 0, token);
            Assert.NotNull(actual.Nodes[2].LocalTrs);
            AssertPoints(Bind().ToMatrix() * Basis(), pose.WorldMatrices.Span[2]);
            evaluator.EvaluateRest(pose, token);
            AssertPoints(Bind().ToMatrix(), pose.WorldMatrices.Span[0]);

            evaluator.EvaluateLayers(pose,
                [new SceneAnimationLayer(0, .5f, .5f), new SceneAnimationLayer(3, .5f, .25f)], 0, token);
            var plain = Matrix4x4.CreateTranslation(5, 2, 0);
            var weighted = expectedRotation * .5f + plain * .25f + Bind().ToMatrix() * .25f;
            AssertPoints(weighted, pose.WorldMatrices.Span[0]);
        }
    }

    /// <summary>Ordinary interchange cannot silently omit a sampled affine post-transform.</summary>
    [Fact]
    public void StrictInterchangeRejectsTransformBases()
    {
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(Scene(), GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Malformed identities, affine matrices and redundant associations fail before scene publication.</summary>
    /// <param name="fault">One invalid version-one declaration to inject into a valid exported GLB.</param>
    [Theory]
    [InlineData("negative-clip")]
    [InlineData("clip-gap")]
    [InlineData("duplicate-clip")]
    [InlineData("wrong-animation")]
    [InlineData("duplicate-basis")]
    [InlineData("missing-node")]
    [InlineData("fractional-node")]
    [InlineData("missing-matrix")]
    [InlineData("short-matrix")]
    [InlineData("nonnumeric")]
    [InlineData("nonfinite")]
    [InlineData("projective")]
    [InlineData("empty-bases")]
    [InlineData("matrix-track-conflict")]
    [InlineData("standard-matrix-conflict")]
    [InlineData("matrix-header-conflict")]
    [InlineData("name-conflict")]
    [InlineData("duration-conflict")]
    [InlineData("misplaced")]
    public void InvalidNativeBasisMetadataIsRejected(string fault)
    {
        var bytes = GlbImportFixture.Edit(Encode(Scene()), root =>
        {
            var protocol = root["extras"]!["multitoolTransformBases"]!;
            var clips = protocol["clips"]!.AsArray();
            var entries = clips[0]!["bases"]!.AsArray();
            var basis = entries[0]!;
            switch (fault)
            {
                case "negative-clip": clips[0]!["clip"] = -1; break;
                case "clip-gap": clips[0]!["clip"] = 99; break;
                case "duplicate-clip": clips.Add(clips[0]!.DeepClone()); break;
                case "wrong-animation": clips[0]!["animation"] = 1; break;
                case "duplicate-basis": entries.Add(basis.DeepClone()); break;
                case "missing-node": basis["node"] = 99; break;
                case "fractional-node": basis["node"] = .5; break;
                case "missing-matrix": basis.AsObject().Remove("postTransform"); break;
                case "short-matrix": basis["postTransform"] = new JsonArray(1); break;
                case "nonnumeric": basis["postTransform"]![0] = "1"; break;
                case "nonfinite": basis["postTransform"]![0] = double.MaxValue; break;
                case "projective": basis["postTransform"]![3] = .001; break;
                case "empty-bases": entries.Clear(); break;
                case "matrix-track-conflict": clips[1]!["bases"]![0]!["node"] = 1; break;
                case "standard-matrix-conflict":
                    root["nodes"]![0]!["matrix"] = new JsonArray(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 1, 2, 0, 1); break;
                case "matrix-header-conflict": clips[1]!["duration"] = 8; break;
                case "name-conflict": clips[0]!["name"] = "different"; break;
                case "duration-conflict": clips[0]!["duration"] = 8; break;
                case "misplaced":
                    root["nodes"]![0]!["extras"] = new JsonObject
                        { ["multitoolTransformBases"] = protocol.DeepClone() }; break;
                default: throw new ArgumentOutOfRangeException(nameof(fault));
            }
        });
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, fault,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Unsupported revisions and semantic fields remain explicit capability failures.</summary>
    /// <param name="fault">The future protocol declaration to inject.</param>
    [Theory]
    [InlineData("version")]
    [InlineData("clip-field")]
    [InlineData("basis-field")]
    public void UnknownBasisSemanticsAreNotSupported(string fault)
    {
        var bytes = GlbImportFixture.Edit(Encode(Scene()), root =>
        {
            var protocol = root["extras"]!["multitoolTransformBases"]!;
            switch (fault)
            {
                case "version": protocol["version"] = 2; break;
                case "clip-field": protocol["clips"]![0]!["composition"] = "pre"; break;
                case "basis-field": protocol["clips"]![0]!["bases"]![0]!["blend"] = "components"; break;
                default: throw new ArgumentOutOfRangeException(nameof(fault));
            }
        });
        Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(bytes, fault,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Creates overlapping standard/native clip kinds with identical labels and stable indices.</summary>
    /// <returns>A source scene whose clip identities cannot be reconstructed by matching names.</returns>
    private static ModelDocument Scene()
    {
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        var turn = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1],
            [0, 0, 0, 1, rotation.X, rotation.Y, rotation.Z, rotation.W]);
        var move = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [4, 2, 0, 6, 2, 0]);
        var matrix = new SceneMatrixTrack(1, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(2, 3, 0)],
            SceneMatrixInterpolation.LinearClamped);
        var basis = new SceneTransformBasis(0, Basis());
        return new ModelDocument("fixture", "basis", [new SceneDefinition("scene", [0, 1, 2])],
            [
                new SceneNode("same", Bind(), meshIndex: 0), new SceneNode("same", Matrix4x4.Identity),
                new SceneNode("basis only", Bind(), meshIndex: 0)
            ],
            [GlbImportFixture.Mesh()], [new SceneMaterial("surface", Vector4.One)], animations:
            [
                new SceneAnimation("same", [], transformTracks: [turn], durationSeconds: 1, transformBases: [basis]),
                new SceneAnimation("same", [], matrixTracks: [matrix], durationSeconds: 1, transformBases: [basis]),
                new SceneAnimation("same", [], durationSeconds: 0,
                    transformBases: [new SceneTransformBasis(2, Basis())]),
                new SceneAnimation("same", [], transformTracks: [move], durationSeconds: 1),
                new SceneAnimation("same", [], transformTracks: [turn], matrixTracks: [matrix], durationSeconds: 1,
                    transformBases: [basis])
            ]);
    }

    /// <summary>Provides nonzero bind components for basis-only and partial-channel sampling.</summary>
    private static SceneTrs Bind()
    {
        return new SceneTrs(new Vector3(1, 2, 0), Quaternion.Identity, Vector3.One);
    }

    /// <summary>Provides a sheared post-transform that cannot be folded into a rigid root channel.</summary>
    private static Matrix4x4 Basis()
    {
        return new Matrix4x4(1, 2, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 3, 4, 5, 1);
    }

    /// <summary>Builds and encodes the production graph without substituting an independent fixture exporter.</summary>
    /// <param name="source">The authored normalized scene.</param>
    /// <param name="intent">The explicit policy admitting native animation metadata.</param>
    /// <returns>A complete binary GLB retaining standard channels and the basis protocol.</returns>
    private static byte[] Encode(ModelDocument source, GltfExportIntent intent = GltfExportIntent.Viewer)
    {
        return GltfExporter.Encode(SceneGltfBuilder.Build(source, intent, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Checks independently chosen points with a small tolerance for standard quaternion serialization.</summary>
    /// <param name="expected">The independently composed row-vector transform.</param>
    /// <param name="actual">The transform sampled after GLB roundtrip.</param>
    private static void AssertPoints(Matrix4x4 expected, Matrix4x4 actual)
    {
        foreach (var point in new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY, new Vector3(2, -3, 4) })
        {
            Assert.InRange(Vector3.Distance(Vector3.Transform(point, expected), Vector3.Transform(point, actual)), 0,
                0.00002f);
        }
    }
}
