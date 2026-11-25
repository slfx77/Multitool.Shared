// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the ordinary route's saved-file sampling against synthetic receipts, without Blender.</summary>
/// <remarks>
///     The source is the saved-pose fixture: a skinned quad (+Z normals, two triangles, six corners) on one joint that
///     moves one unit along X over one second, with units of 0.5 m, an option scale of 2 and a Y-up basis, so the
///     saved file's world is the source rotated +90 degrees about X: a position (x, y, z) becomes (x, -z, y) and the +Z
///     normal becomes -Y. The source translation and the written curve are both linear, so the one span is
///     low-degree: the schedule has the two key times and 3 steps between them, 5 times at quarter seconds.
/// </remarks>
public sealed class BlendOrdinarySavedPoseTests
{
    private const double OptionScale = 2;
    private const string Body = "Skinned.000";
    private static readonly int[] Corners = [0, 1, 2, 0, 2, 3];

    /// <summary>
    ///     An animated ordinary document is scheduled at planning with corner normals, and plans the rest rows as not
    ///     measured and each clip's position and normal rows pending the sample, with the limit as observed error.
    /// </summary>
    [Fact]
    public void AnimatedOrdinaryDocumentPlansItsSampleAndRows()
    {
        var source = Source();
        var sampling = Assert.IsType<BlendOrdinarySampling>(Plan(source));
        Assert.Null(sampling.Unmeasured);
        var request = Assert.IsType<BlendSavedPoseRequest>(sampling.Request);
        Assert.Equal((BlendExportRoute.Ordinary, true, 5L), (request.Route, request.Normals, request.TimeCount));
        Assert.Equal([0f, .25f, .5f, .75f, 1f], request.Clips[0].Times);
        var rows = Rows(sampling, source);
        const string position = BlendOrdinarySampling.PositionFeature;
        const string normal = BlendOrdinarySampling.NormalFeature;
        Assert.Equal(new[]
        {
            (BlendOrdinarySampling.RestPositionFeature, SceneElementKind.Document,
                "ordinary-geometry-rest-position-unmeasured"),
            (BlendOrdinarySampling.RestNormalFeature, SceneElementKind.Document, "ordinary-geometry-normal-unmeasured"),
            (position, SceneElementKind.Animation, "ordinary-geometry-position-sample-pending"),
            (normal, SceneElementKind.Animation, "ordinary-geometry-normal-sample-pending")
        }, rows.Rows.Select(static row => (row.FeatureId, row.Target.Kind, row.ReasonCode)));
        foreach (var rest in rows.Rows.Take(2))
        {
            Assert.Equal(ModelFidelityOutcome.Metadata, rest.Outcome);
            Assert.Null(rest.Bounds);
            Assert.StartsWith("Not measured: the saved file holds no rest pose to play", rest.Description,
                StringComparison.Ordinal);
        }

        var planned = rows.Rows[2];
        Assert.Equal(ModelFidelityOutcome.Approximated, planned.Outcome);
        Assert.Equal((.001, .001), (planned.Bounds!.MaximumError, planned.Bounds.ObservedError!.Value));
        var angle = rows.Rows[3];
        Assert.Equal(ModelFidelityOutcome.Approximated, angle.Outcome);
        Assert.Equal((.1, .1), (angle.Bounds!.MaximumError, angle.Bounds.ObservedError!.Value));
        Assert.Null(Plan(Source(animated: false)));
        Assert.Equal(0, rows.PendingCount);
    }

    /// <summary>
    ///     Only a clip the package writes is sampled and receives saved-pose rows: a dropped clip (no driven channel)
    ///     keeps only its own rows, and a document whose every clip is dropped plans no saved-pose row at all.
    /// </summary>
    [Fact]
    public void DroppedClipReceivesNoSavedPoseRow()
    {
        var empty = new SceneAnimation("Idle", [],
            transformTracks:
            [
                new SceneTransformTrack(1, SceneTransformProperty.Translation, [], [],
                    state: SceneAnimationChannelState.NotDriven)
            ]);
        var source = Source(extra: empty);
        var sampling = Assert.IsType<BlendOrdinarySampling>(Plan(source));
        var request = Assert.IsType<BlendSavedPoseRequest>(sampling.Request);
        Assert.Equal(0, Assert.Single(request.Clips).ClipIndex);
        var rows = Rows(sampling, source).Rows;
        Assert.Equal(4, rows.Count);
        Assert.DoesNotContain(rows, static row => row.Target == new SceneElementRef(SceneElementKind.Animation, 1));
        Assert.Equal(2, rows.Count(static row => row.Target == new SceneElementRef(SceneElementKind.Animation, 0)));
        var dropped = Source(animated: false, extra: empty);
        Assert.Null(Plan(dropped));
    }

    /// <summary>
    ///     A mesh the default scene does not reach cannot be paired with a source pose, so the file is planned as not
    ///     measured, with the reason in every clip row, and is never refused for it.
    /// </summary>
    [Fact]
    public void MeshOutsideTheDefaultSceneIsPublishedNotMeasured()
    {
        var source = Source(roots: [1]);
        var sampling = Assert.IsType<BlendOrdinarySampling>(Plan(source));
        Assert.Null(sampling.Request);
        Assert.Contains("node 0 draws a mesh outside the default scene", sampling.Unmeasured, StringComparison.Ordinal);
        var rows = Rows(sampling, source).Rows;
        var clip = Assert.Single(rows, static row => row.Target.Kind == SceneElementKind.Animation &&
                                                     row.FeatureId == BlendOrdinarySampling.PositionFeature);
        Assert.Equal((ModelFidelityOutcome.Metadata, "ordinary-geometry-position-unmeasured"),
            (clip.Outcome!.Value, clip.ReasonCode));
        Assert.Null(clip.Bounds);
        Assert.StartsWith("Not measured: ", clip.Description, StringComparison.Ordinal);
        Assert.Contains("Node 0 draws a mesh outside the default scene", clip.Description, StringComparison.Ordinal);
        Assert.All(rows, static row => Assert.NotEqual(ModelFidelityOutcome.Approximated, row.Outcome));
    }

    /// <summary>
    ///     Saved positions and corner normals equal to the converted source are within their limits: both clip rows
    ///     become Approximated with their measured values, and there is no reason.
    /// </summary>
    [Fact]
    public void MatchingSavedPositionsAndNormalsPass()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var check = Check(source);
        Assert.Equal(1, check.Runs.Count);
        var measured = check.Measure(Receipt(check.Request, SceneNormalMode.Vertex, null), token);
        var clip = Assert.Single(measured.Clips);
        var normals = Assert.IsType<BlendSavedNormalScan>(clip.Normals);
        Assert.Equal(6 * 5L, normals.ComparedCount);
        Assert.InRange(normals.WorstDegrees, 0, 1e-4);
        var resolved = measured.Resolve(Rows(Plan(source)!, source), token);
        var position = resolved.Rows[2];
        Assert.Equal((ModelFidelityOutcome.Approximated, "ordinary-geometry-position-sampled"),
            (position.Outcome!.Value, position.ReasonCode));
        var normal = resolved.Rows[3];
        Assert.Equal((ModelFidelityOutcome.Approximated, "ordinary-geometry-normal-sampled"),
            (normal.Outcome!.Value, normal.ReasonCode));
        Assert.Equal(.1, normal.Bounds!.MaximumError);
        Assert.True(normal.Bounds.IsWithinLimit);
        Assert.Contains("Within 0.1 degrees: the worst normal is at instance 0", normal.Description,
            StringComparison.Ordinal);
        Assert.Contains("Normals are compared on 1 of 1 draws", normal.Description, StringComparison.Ordinal);
        Assert.Null(measured.Degradation);
    }

    /// <summary>
    ///     One corner normal tilted one degree at one time between keys (t = 0.25 s, a quarter step of the low-degree
    ///     span) degrades the clip's normal row only: the row
    ///     states the corner, its source vertex, the clip, the time and the angle, and the reason states the miss.
    /// </summary>
    [Fact]
    public void NormalTiltedOneDegreeBetweenKeysIsPublishedAsDegraded()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var check = Check(source);
        var radians = Math.PI / 180;
        Vector3 Tilt(float seconds, int corner, Vector3 normal) => seconds.Equals(.25f) && corner == 4
            ? new Vector3(0, (float)-Math.Cos(radians), (float)Math.Sin(radians))
            : normal;

        var measured = check.Measure(Receipt(check.Request, SceneNormalMode.Vertex, Tilt), token);
        var degraded = measured.Resolve(Rows(Plan(source)!, source), token);
        var normal = degraded.Rows[3];
        Assert.Equal((ModelFidelityOutcome.Degraded, "ordinary-geometry-saved-normal-exceeded"),
            (normal.Outcome!.Value, normal.ReasonCode));
        Assert.Equal(.1, normal.Bounds!.MaximumError);
        Assert.InRange(normal.Bounds.ObservedError!.Value, .999, 1.001);
        const string place =
            "Saved file normals exceed 0.1 degrees at instance 0, Blender corner 4 (source vertex 2), clip 0 'Walk', " +
            "t = 0.25 s: ";
        Assert.Contains(place, normal.Description, StringComparison.Ordinal);
        Assert.Contains("published as degraded, not refused", normal.Description, StringComparison.Ordinal);
        Assert.Equal(ModelFidelityOutcome.Approximated, degraded.Rows[2].Outcome);
        Assert.Same(normal, Assert.Single(degraded.Rows, static row => row.Outcome == ModelFidelityOutcome.Degraded));
        Assert.NotNull(measured.Degradation);
        Assert.StartsWith(place, measured.Degradation, StringComparison.Ordinal);
        Assert.Contains("1 of 1 clip(s) exceed the normal limit", measured.Degradation, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A flat-shaded draw has no corner normals to compare, so the clip's normal row becomes Metadata "Not
    ///     measured", naming the flat draw, while its position row is measured.
    /// </summary>
    [Fact]
    public void FlatDrawLeavesTheNormalRowNotMeasured()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(SceneNormalMode.Flat);
        var check = Check(source);
        var measured = check.Measure(Receipt(check.Request, SceneNormalMode.Flat, null), token);
        var resolved = measured.Resolve(Rows(Plan(source)!, source), token);
        Assert.Equal(ModelFidelityOutcome.Approximated, resolved.Rows[2].Outcome);
        var normal = resolved.Rows[3];
        Assert.Equal((ModelFidelityOutcome.Metadata, "ordinary-geometry-normal-unmeasured"),
            (normal.Outcome!.Value, normal.ReasonCode));
        Assert.Null(normal.Bounds);
        Assert.StartsWith("Not measured: no saved corner normal of this clip was compared", normal.Description,
            StringComparison.Ordinal);
        Assert.Contains("1 flat-shaded draw(s)", normal.Description, StringComparison.Ordinal);
    }

    /// <summary>A receipt reporting corner normals its request did not ask for is refused before it is read.</summary>
    [Fact]
    public void CornerNormalsTheRequestDidNotAskForAreRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var request = new BlendSavedPoseRequest(BlendExportRoute.MatrixControllers,
            [new BlendSavedPoseRequest.Clip(0, [0f])], token);
        var index = Index(request, true, 48, 144, 192);
        using var empty = new MemoryStream(new byte[192]);
        Assert.Throws<InvalidDataException>(() => BlendSavedPoseReceipt.Open(index, empty, request, token));
    }

    /// <summary>
    ///     A request beyond one run's bound is divided into consecutive runs that keep every clip and time in order,
    ///     and sampling it run by run measures exactly what one run measures.
    /// </summary>
    [Fact]
    public void SplitRunsKeepTheirOrderAndMeasureLikeOneRun()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var check = Check(source);
        // Identity 4 x 16 bytes, one block 4 x 12 + 6 x 16 = 144 bytes: room for 2 of the 5 times per run.
        var runs = BlendSavedPoseRuns.Split(check.Request, 64, 144, 64 + 144 * 2, token);
        Assert.Equal(new[] { 2, 2, 1 }, runs.Select(static run => (int)run.TimeCount));
        Assert.All(runs, run => Assert.Equal((BlendExportRoute.Ordinary, true), (run.Route, run.Normals)));
        Assert.Equal(check.Request.Clips[0].Times, runs.SelectMany(static run => run.Clips[0].Times));
        Assert.Same(check.Request,
            Assert.Single(BlendSavedPoseRuns.Split(check.Request, 64, 144, 64 + 144 * 5, token)));

        var matrix = BlenderPackageRootManifest.FromDocument(source, OptionScale).Matrix;
        var root = Enumerable.Range(0, 16).Select(index => (double)matrix[index]).ToArray();
        var session = new BlendSavedPoseSession(source, OptionScale, root, check.Request, token);
        foreach (var run in runs)
        {
            session.Consume(Receipt(run, SceneNormalMode.Vertex, null), token);
        }

        var finished = session.Finish(token);
        var split = Assert.Single(finished.Clips);
        // Every run named the same Blender, so the measured rows name it once.
        Assert.Equal(new BlendRuntimeIdentity(new Version(5, 3, 0), "02f0899d78e3"), finished.Runtime);
        var whole = Assert.Single(check.Measure(Receipt(check.Request, SceneNormalMode.Vertex, null), token).Clips);
        Assert.Equal(whole.Scan.PairCount, split.Scan.PairCount);
        Assert.Equal(whole.Scan.WorstDistance, split.Scan.WorstDistance);
        Assert.Equal(whole.Normals!.ComparedCount, split.Normals!.ComparedCount);
        Assert.Equal(whole.Normals.WorstDegrees, split.Normals.WorstDegrees);
    }

    /// <summary>A run that does not continue the requested times is refused, never merged out of order.</summary>
    [Fact]
    public void RunOutOfOrderIsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var check = Check(source);
        var runs = BlendSavedPoseRuns.Split(check.Request, 64, 144, 64 + 144 * 2, token);
        var matrix = BlenderPackageRootManifest.FromDocument(source, OptionScale).Matrix;
        var root = Enumerable.Range(0, 16).Select(index => (double)matrix[index]).ToArray();
        var session = new BlendSavedPoseSession(source, OptionScale, root, check.Request, token);
        Assert.Throws<InvalidOperationException>(() =>
            session.Consume(Receipt(runs[1], SceneNormalMode.Vertex, null), token));
    }

    /// <summary>
    ///     After the saved file was measured, a planning-time hierarchy certificate row becomes a plain Metadata
    ///     statement of its number, keeping its identity; other rows are kept as they are.
    /// </summary>
    [Fact]
    public void MeasuredFileRestatesItsWorldCertificate()
    {
        var token = TestContext.Current.CancellationToken;
        var node = new SceneElementRef(SceneElementKind.Node, 1);
        var certificate = new ModelFidelityRow(node, "transform/world-composition", ModelFidelityOutcome.Approximated,
            BlendReasonCodes.NodeWorldCompositionBounded, "Certificate fixture.",
            new ModelFidelityBounds(
                "maximum absolute output-space world matrix-component error over rest and every clip",
                "matrix-component", 2e-6, 2e-6));
        var other = new ModelFidelityRow(node, "transform", ModelFidelityOutcome.Converted, BlendReasonCodes.NodeTrs,
            "Kept fixture.");
        var restated = BlendOrdinarySampling.Restate(new ModelFidelityReport([certificate, other], token), token);
        var row = restated.Rows[0];
        Assert.Equal((node, "transform/world-composition"), (row.Target, row.FeatureId));
        Assert.Equal((ModelFidelityOutcome.Metadata, BlendOrdinarySampling.WorldStatementReason),
            (row.Outcome!.Value, row.ReasonCode));
        Assert.Null(row.Bounds);
        Assert.StartsWith("Planning statement, not a bound: the Blender hierarchy certificate bounded this node's " +
                          "maximum absolute output-space world matrix-component error over rest and every clip by " +
                          "2E-06 matrix-component", row.Description, StringComparison.Ordinal);
        Assert.Same(other, restated.Rows[1]);
    }

    /// <summary>Plans the ordinary sampling of a source with a fresh candidate owner.</summary>
    private static BlendOrdinarySampling? Plan(ModelDocument source)
    {
        return BlendOrdinarySampling.Plan(source, new BlendGrannySrtPreparation(),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Builds the ordinary check the write would run for a source.</summary>
    private static BlendSavedPoseAcceptance Check(ModelDocument source)
    {
        var request = Assert.IsType<BlendSavedPoseRequest>(Plan(source)!.Request);
        return BlendSavedPoseAcceptance.CreateForOrdinary(source, OptionScale, request,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Builds the planned ordinary rows of a source as a report.</summary>
    private static ModelFidelityReport Rows(BlendOrdinarySampling sampling, ModelDocument source)
    {
        var rows = new List<ModelFidelityRow>();
        sampling.AddRows(source, OptionScale, rows);
        return new ModelFidelityReport(rows, TestContext.Current.CancellationToken);
    }

    /// <summary>Builds the quad object's receipt at every requested time, optionally changing one normal.</summary>
    /// <param name="request">The request (or run) the receipt answers.</param>
    /// <param name="mode">The source primitive's normal mode; Flat reads no corner normals.</param>
    /// <param name="tilt">Optionally changes one saved corner normal at one time.</param>
    /// <returns>A receipt positioned at its first time block.</returns>
    private static BlendSavedPoseReceipt Receipt(BlendSavedPoseRequest request, SceneNormalMode mode,
        Func<float, int, Vector3, Vector3>? tilt)
    {
        var normals = mode == SceneNormalMode.Vertex;
        var rest = BlendTestScenes.QuadVertices().Select(static vertex => vertex.Position).ToArray();
        var positions = new MemoryStream();
        Write(positions, rest);
        var identity = positions.Length;
        var bytes = new byte[4];
        foreach (var clip in request.Clips)
        {
            foreach (var seconds in clip.Times)
            {
                Write(positions, rest.Select(vertex => new Vector3(vertex.X + seconds, -vertex.Z, vertex.Y)));
                if (!normals)
                {
                    continue;
                }

                foreach (var corner in Corners)
                {
                    BinaryPrimitives.WriteInt32LittleEndian(bytes, corner);
                    positions.Write(bytes);
                }

                Write(positions, Corners.Select((_, corner) =>
                    tilt?.Invoke(seconds, corner, -Vector3.UnitY) ?? -Vector3.UnitY));
            }
        }

        positions.Position = 0;
        var block = rest.Length * 12L + (normals ? Corners.Length * 16L : 0);
        var index = Index(request, normals, identity, block, positions.Length);
        return BlendSavedPoseReceipt.Open(index, positions, request, TestContext.Current.CancellationToken);
    }

    private static void Write(Stream stream, IEnumerable<Vector3> values)
    {
        Span<byte> bytes = stackalloc byte[12];
        foreach (var value in values)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes, value.X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes[4..], value.Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes[8..], value.Z);
            stream.Write(bytes);
        }
    }

    /// <summary>Writes the receipt index of the one quad object, with a valid stashed-route structure.</summary>
    private static byte[] Index(BlendSavedPoseRequest request, bool normals, long identity, long block, long length)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", BlendSavedPoseReceipt.Version);
            writer.WriteString("requestHash", request.Hash);
            writer.WriteStartArray("blenderVersion");
            writer.WriteNumberValue(5);
            writer.WriteNumberValue(3);
            writer.WriteNumberValue(0);
            writer.WriteEndArray();
            writer.WriteString("buildHash", "02f0899d78e3");
            writer.WriteNumber("framesPerSecond", 32);
            writer.WriteStartObject("structure");
            writer.WriteBoolean("valid", true);
            writer.WriteStartArray("rigs");
            writer.WriteStartObject();
            writer.WriteString("name", "skin");
            writer.WriteNumber("skinIndex", 0);
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteStartArray("repeatedRigs");
            writer.WriteEndArray();
            foreach (var (list, count) in new[]
                     {
                         ("missing", "missingCount"), ("duplicated", "duplicatedCount"),
                         ("extraActions", "extraActionCount"), ("foreignCurves", "foreignCurveCount"),
                         ("slotProblems", "slotProblemCount"), ("unmutedTracks", "unmutedTrackCount")
                     })
            {
                writer.WriteStartArray(list);
                writer.WriteEndArray();
                writer.WriteNumber(count, 0);
            }

            writer.WriteEndObject();
            writer.WriteBoolean("sampled", true);
            writer.WriteStartArray("objects");
            writer.WriteStartObject();
            writer.WriteString("name", Body);
            foreach (var field in new[]
                     {
                         "nodeIndex", "meshIndex", "primitiveIndex", "dataMeshIndex", "dataPrimitiveIndex",
                         "rigSkinIndex"
                     })
            {
                writer.WriteNumber(field, 0);
            }

            writer.WriteNumber("vertexCount", 4);
            writer.WriteBoolean("welded", false);
            writer.WriteBoolean("pointsRead", false);
            writer.WriteBoolean("normalsRead", normals);
            writer.WriteNumber("cornerCount", Corners.Length);
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteStartArray("clips");
            foreach (var clip in request.Clips)
            {
                writer.WriteStartObject();
                writer.WriteNumber("clipIndex", clip.ClipIndex);
                writer.WriteNumber("timeCount", clip.Times.Length);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteNumber("identityBytes", identity);
            writer.WriteNumber("blockBytes", block);
            writer.WriteNumber("length", length);
            writer.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>Builds the one-joint skinned source of the saved-pose fixture.</summary>
    /// <param name="mode">The quad's normal mode.</param>
    /// <param name="animated">Whether the source has its clip.</param>
    /// <param name="roots">The default scene's root nodes; both nodes by default.</param>
    /// <param name="extra">An optional clip after the fixture's own.</param>
    /// <returns>The source document.</returns>
    private static ModelDocument Source(SceneNormalMode mode = SceneNormalMode.Vertex, bool animated = true,
        int[]? roots = null, SceneAnimation? extra = null)
    {
        SceneNode[] nodes =
        [
            new("skinned", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
            new("joint", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))
        ];
        var clip = new SceneAnimation("Walk", [],
            transformTracks:
            [
                new SceneTransformTrack(1, SceneTransformProperty.Translation, [0f, 1f], [0f, 0f, 0f, 1f, 0f, 0f])
            ], durationSeconds: 1);
        var quad = BlendTestScenes.Quad(faces: false, normalMode: mode,
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0, 0], [1f, 1f, 1f, 1f]), name: "skinned");
        SceneAnimation[] animations = (animated, extra) switch
        {
            (true, null) => [clip],
            (true, { } more) => [clip, more],
            (false, { } only) => [only],
            _ => []
        };
        return new ModelDocument("test", "ordinary saved pose", [new SceneDefinition("scene", roots ?? [0, 1])], nodes,
            [new SceneMesh("skinned", [quad])], animations: animations,
            skins: [new SceneSkin("skin", [1], [Matrix4x4.Identity])],
            units: new SceneUnits(.5, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }
}
