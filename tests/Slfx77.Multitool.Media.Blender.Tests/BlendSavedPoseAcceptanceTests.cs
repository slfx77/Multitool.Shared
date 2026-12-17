// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the saved-pose acceptance against small synthetic receipts, without starting Blender.</summary>
/// <remarks>
///     The source is a skinned quad on one joint that moves one unit along X over one second, with units of 0.5 m,
///     an option scale of 2 and a Y-up basis, so the saved file's world is the source rotated +90 degrees about X:
///     (x, y, z) becomes (x, -z, y). The schedule has the two key times and 31 steps between them: 33 times. The
///     direct request also reads corner normals, so an unwelded quad's receipt carries its six corners, each with the
///     source +Z normal moved to -Y.
/// </remarks>
public sealed class BlendSavedPoseAcceptanceTests
{
    private const double OptionScale = 2;
    private const string Body = "Skinned.000";
    private static readonly int[] Corners = [0, 1, 2, 0, 2, 3];

    /// <summary>
    ///     Saved positions equal to the converted source are within the limit; every vertex is compared at every time,
    ///     the clip's pending position row becomes Approximated with the measured distance, and there is no reason.
    /// </summary>
    [Fact]
    public void MatchingSavedPositionsPass()
    {
        var token = TestContext.Current.CancellationToken;
        var check = BlendSavedPoseAcceptance.Create(Source(), OptionScale, null, token);
        var rest = Quad().Vertices.Select(static vertex => vertex.Position).ToArray();
        var measured = Measure(check, new SavedMesh(Body, 0, rest, null), null, token);
        Assert.Equal(33L, check.Request.TimeCount);
        Assert.Equal(BlendExportRoute.DirectActions, check.Route);
        Assert.True(check.Request.Normals);
        Assert.False(measured.ExceedsLimit);
        Assert.False(measured.NormalsExceedLimit);
        Assert.Equal(4 * 33L, measured.PairCount);
        var clip = Assert.Single(measured.Clips);
        var scan = clip.Scan;
        Assert.True(scan.WorstDistance < 1e-6, "Worst distance " + scan.WorstDistance);
        Assert.Equal(Corners.Length * 33L, Assert.IsType<BlendSavedNormalScan>(clip.Normals).ComparedCount);
        var report = Report();
        var resolved = measured.Resolve(report, token);
        Assert.Equal(report.Rows[0], resolved.Rows[0]);
        var row = resolved.Rows[1];
        Assert.Equal((ModelFidelityOutcome.Approximated, "direct-geometry-position-sampled"),
            (row.Outcome!.Value, row.ReasonCode));
        Assert.True(row.Bounds!.IsWithinLimit);
        Assert.Contains("Within 0.5 mm: the worst vertex is instance 0", row.Description, StringComparison.Ordinal);
        // Any Blender at or above 5.0 may sample; the receipt names it and the measured row states it.
        Assert.Equal(new BlendRuntimeIdentity(new Version(5, 3, 0), "02f0899d78e3"), measured.Runtime);
        Assert.EndsWith(" Measured in Blender 5.3.0 (build 02f0899d78e3).", row.Description, StringComparison.Ordinal);
        Assert.Null(measured.Degradation);
    }

    /// <summary>
    ///     One saved vertex 1 mm away at one time between keys is published as degraded: the clip's position row
    ///     becomes Degraded with the measured distance above the limit and names the vertex, clip, time and Blender
    ///     object, every other row keeps its identity and content, and the reason states the miss.
    /// </summary>
    [Fact]
    public void OneVertexMovedOneMillimetreBetweenKeysDegradesItsClipRow()
    {
        var token = TestContext.Current.CancellationToken;
        var check = BlendSavedPoseAcceptance.Create(Source(), OptionScale, null, token);
        var rest = Quad().Vertices.Select(static vertex => vertex.Position).ToArray();
        // 1 mm is 0.002 saved units at option scale 2; 5/32 s lies between the keys at 0 and 1 s.
        Vector3 Move(float seconds, int vertex, Vector3 position) =>
            seconds.Equals(5f / 32) && vertex == 2 ? position + new Vector3(0, .002f, 0) : position;

        var measured = Measure(check, new SavedMesh(Body, 0, rest, null), Move, token);
        var report = Report();
        var degraded = measured.Resolve(report, token);

        Assert.True(measured.ExceedsLimit);
        Assert.Equal(4 * 33L, measured.PairCount);
        Assert.Equal(report.Rows.Select(static row => (row.Target, row.FeatureId)),
            degraded.Rows.Select(static row => (row.Target, row.FeatureId)));
        Assert.Equal(report.Rows[0], degraded.Rows[0]);
        var row = degraded.Rows[1];
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendSavedPoseMeasurement.ExceededReason, row.ReasonCode);
        Assert.Equal(.001, row.Bounds!.MaximumError, 12);
        Assert.InRange(row.Bounds.ObservedError!.Value, .0019, .0021);
        Assert.False(row.Bounds.IsWithinLimit);
        const string place = "Saved file exceeds 0.5 mm at instance 0, vertex 2, clip 0 'Walk', t = 0.15625 s: ";
        Assert.Contains(place, row.Description, StringComparison.Ordinal);
        Assert.Contains("(Blender mesh object '" + Body + "'; source node 0, mesh 0, primitive 0)",
            row.Description, StringComparison.Ordinal);
        Assert.Contains("published as degraded, not refused", row.Description, StringComparison.Ordinal);
        // The rest-phase row is not measured (Metadata without bounds) before and after sampling, so the clip row
        // that missed the limit is the only Degraded row.
        Assert.Equal(ModelFidelityOutcome.Metadata, degraded.Rows[0].Outcome);
        Assert.Null(degraded.Rows[0].Bounds);
        Assert.Same(row, Assert.Single(degraded.Rows, static item => item.Outcome == ModelFidelityOutcome.Degraded));
        Assert.NotNull(measured.Degradation);
        Assert.StartsWith(place, measured.Degradation, StringComparison.Ordinal);
        Assert.Contains("1 of 1 clip(s) exceed the limit", measured.Degradation, StringComparison.Ordinal);
    }

    /// <summary>A pending position row of a clip that was not sampled is a defect, not a skip.</summary>
    [Fact]
    public void PendingRowOfAnUnsampledClipIsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var check = BlendSavedPoseAcceptance.Create(Source(), OptionScale, null, token);
        var rest = Quad().Vertices.Select(static vertex => vertex.Position).ToArray();
        var measured = Measure(check, new SavedMesh(Body, 0, rest, null), null, token);
        var rows = Report().Rows.Append(BlendSavedPoseRows.Phase(
            BlendNativeFidelity.Pending(new SceneElementRef(SceneElementKind.Animation, 1),
                BlendSavedPoseRows.PositionFeature, "Pending fixture."), BlendExportRoute.DirectActions,
            OptionScale));
        Assert.Throws<InvalidDataException>(() => measured.Resolve(new ModelFidelityReport(rows, token), token));
    }

    /// <summary>
    ///     A NaN saved position is refused, not published as degraded, with its side, place and Blender object,
    ///     because it is not a distance a row could state.
    /// </summary>
    [Fact]
    public void NonFiniteSavedPositionIsRefusedWithItsPlace()
    {
        var token = TestContext.Current.CancellationToken;
        var check = BlendSavedPoseAcceptance.Create(Source(), OptionScale, null, token);
        var rest = Quad().Vertices.Select(static vertex => vertex.Position).ToArray();
        Vector3 Move(float seconds, int vertex, Vector3 position) =>
            seconds.Equals(5f / 32) && vertex == 1 ? new Vector3(float.NaN, position.Y, position.Z) : position;

        var error = Assert.Throws<InvalidOperationException>(() =>
            Measure(check, new SavedMesh(Body, 0, rest, null), Move, token));

        Assert.StartsWith(
            "The saved file has a non-finite position at instance 0, vertex 1, clip 0 'Walk', t = 0.15625 s.",
            error.Message, StringComparison.Ordinal);
        Assert.Contains("(Blender mesh object '" + Body + "')", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A saved file with no sampled clip compared no vertex, so it is refused as unmeasured.</summary>
    [Fact]
    public void NoSampledClipIsRefusedAsUnmeasured()
    {
        var token = TestContext.Current.CancellationToken;
        var check = BlendSavedPoseAcceptance.Create(Source(animated: false), OptionScale, null, token);
        var rest = Quad().Vertices.Select(static vertex => vertex.Position).ToArray();
        Assert.Equal(0L, check.Request.TimeCount);

        var error = Assert.Throws<InvalidOperationException>(() =>
            Measure(check, new SavedMesh(Body, 0, rest, null), null, token));

        Assert.Contains("no vertex was compared", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A welded Blender vertex is compared with each source vertex of its point, in any order.</summary>
    [Fact]
    public void WeldedPointIsComparedWithEverySourceVertexOfThePoint()
    {
        var token = TestContext.Current.CancellationToken;
        var check = BlendSavedPoseAcceptance.Create(Source(Welded()), OptionScale, null, token);
        // Blender vertices hold points 2, 0 and 1; source vertices 1 and 2 share point 1.
        Vector3[] rest = [new(0, 1, 0), new(0, 0, 0), new(1, 0, 0)];
        var measured = Measure(check, new SavedMesh(Body, 0, rest, [2, 0, 1]), null, token);
        Assert.False(measured.ExceedsLimit);
        Assert.Equal(4 * 33L, measured.PairCount);
    }

    /// <summary>A mesh object without correspondence attributes is refused by name, never skipped.</summary>
    [Fact]
    public void MeshWithoutCorrespondenceAttributesIsRefusedByName()
    {
        var token = TestContext.Current.CancellationToken;
        var check = BlendSavedPoseAcceptance.Create(Source(), OptionScale, null, token);
        var rest = Quad().Vertices.Select(static vertex => vertex.Position).ToArray();
        var error = Assert.Throws<InvalidDataException>(() =>
            Measure(check, new SavedMesh("Loose.000", null, rest, null), null, token));
        Assert.Contains("'Loose.000'", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A reported structure problem (an extra action, a repeated action, or an F-curve that is not on a pose
    ///     bone) refuses the file before any position is compared; it is never published as degraded.
    /// </summary>
    /// <param name="problem">The structure list the script reports one entry in.</param>
    /// <param name="label">The refusal's description of that list.</param>
    [Theory]
    [InlineData("extraActions", "actions of no requested rig and clip")]
    [InlineData("duplicated", "repeated actions (skin, clip)")]
    [InlineData("foreignCurves", "F-curves not on a pose-bone channel")]
    public void ReportedStructureProblemIsRefused(string problem, string label)
    {
        var token = TestContext.Current.CancellationToken;
        var check = BlendSavedPoseAcceptance.Create(Source(), OptionScale, null, token);
        var index = Index(check.Request, Body, 0, 4, false, 0, 0, 0, problem);
        using var empty = new MemoryStream();
        var error = Assert.Throws<InvalidOperationException>(() =>
            BlendSavedPoseReceipt.Open(index, empty, check.Request, token));
        Assert.Contains("1 " + label, error.Message, StringComparison.Ordinal);
    }

    /// <summary>A receipt must name the Blender that sampled it; a malformed version or build is refused.</summary>
    /// <param name="build">The reported build text, or null for a version that is not three integers.</param>
    [Theory]
    [InlineData("not a hash")]
    [InlineData("")]
    [InlineData(null)]
    public void ReceiptWithAMalformedRuntimeIsRefused(string? build)
    {
        var token = TestContext.Current.CancellationToken;
        var check = BlendSavedPoseAcceptance.Create(Source(), OptionScale, null, token);
        var index = build is null
            ? Index(check.Request, Body, 0, 4, false, 0, 0, 0, version: [5, 3])
            : Index(check.Request, Body, 0, 4, false, 0, 0, 0, build: build);
        using var empty = new MemoryStream();
        Assert.Throws<InvalidDataException>(() => BlendSavedPoseReceipt.Open(index, empty, check.Request, token));
    }

    /// <summary>A receipt whose layout exceeds the bound is refused before a byte of it is read.</summary>
    [Fact]
    public void ReceiptLargerThanTheBoundIsRefusedBeforeItIsRead()
    {
        var token = TestContext.Current.CancellationToken;
        var times = Enumerable.Range(0, 22).Select(static step => step / 32f).ToArray();
        var request = new BlendSavedPoseRequest([new BlendSavedPoseRequest.Clip(0, times)], token);
        const int vertices = BlendSavedPoseReceipt.MaximumVertices;
        var block = vertices * 12L;
        var length = block + times.Length * block;
        Assert.True(length > BlendSavedPoseReceipt.MaximumReceiptBytes);
        var stream = new UnreadableStream(length);
        var index = Index(request, Body, 0, vertices, false, block, block, length);
        Assert.Throws<InvalidDataException>(() => BlendSavedPoseReceipt.Open(index, stream, request, token));
        Assert.Equal(0, stream.Reads);
    }

    /// <summary>Builds a receipt of one saved mesh object at every requested time and measures it.</summary>
    /// <param name="check">The check under test.</param>
    /// <param name="mesh">The saved mesh object's identity and rest positions.</param>
    /// <param name="move">Optionally changes one saved position at one time.</param>
    /// <param name="token">Cancels reading.</param>
    /// <returns>The measurement of every requested clip.</returns>
    private static BlendSavedPoseMeasurement Measure(BlendSavedPoseAcceptance check, SavedMesh mesh,
        Func<float, int, Vector3, Vector3>? move, CancellationToken token)
    {
        var request = check.Request;
        var positions = new MemoryStream();
        var welded = mesh.Points is not null;
        // The script reads corner normals of an unwelded Vertex-normal object whenever the request asks.
        var normals = request.Normals && !welded;
        var bytes = new byte[4];
        Write(positions, mesh.Rest);
        if (mesh.Points is { } points)
        {
            foreach (var point in points)
            {
                BinaryPrimitives.WriteInt32LittleEndian(bytes, point);
                positions.Write(bytes);
            }
        }

        var identity = positions.Length;
        foreach (var clip in request.Clips)
        {
            foreach (var seconds in clip.Times)
            {
                var block = new Vector3[mesh.Rest.Length];
                for (var vertex = 0; vertex < block.Length; vertex++)
                {
                    var rest = mesh.Rest[vertex];
                    var saved = new Vector3(rest.X + seconds, -rest.Z, rest.Y);
                    block[vertex] = move?.Invoke(seconds, vertex, saved) ?? saved;
                }

                Write(positions, block);
                if (!normals)
                {
                    continue;
                }

                foreach (var corner in Corners)
                {
                    BinaryPrimitives.WriteInt32LittleEndian(bytes, corner);
                    positions.Write(bytes);
                }

                Write(positions, Corners.Select(static _ => -Vector3.UnitY));
            }
        }

        positions.Position = 0;
        var index = Index(request, mesh.Name, mesh.Node, mesh.Rest.Length, welded, identity,
            mesh.Rest.Length * 12L + (normals ? Corners.Length * 16L : 0), positions.Length, normals: normals);
        var receipt = BlendSavedPoseReceipt.Open(index, positions, request, token);
        return check.Measure(receipt, token);
    }

    /// <summary>
    ///     Builds the pre-sampling report the direct route packages for this source: the unmeasured rest-phase position
    ///     row on the document and the position row of clip 0 pending its sample, at option scale 2.
    /// </summary>
    private static ModelFidelityReport Report()
    {
        ModelFidelityRow Prepared(SceneElementRef target) =>
            BlendSavedPoseRows.Phase(BlendNativeFidelity.Pending(target, BlendSavedPoseMeasurement.PositionFeature,
                "Pending fixture."), BlendExportRoute.DirectActions, OptionScale);
        return new ModelFidelityReport(
        [
            Prepared(new SceneElementRef(SceneElementKind.Document)),
            Prepared(new SceneElementRef(SceneElementKind.Animation, 0))
        ]);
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

    /// <summary>
    ///     Writes the receipt index for one saved mesh object, optionally reporting one structure problem.
    /// </summary>
    /// <param name="request">The request the receipt answers.</param>
    /// <param name="name">The mesh object's name.</param>
    /// <param name="node">Its node index, or null for an object without correspondence attributes.</param>
    /// <param name="vertices">Its vertex count.</param>
    /// <param name="welded">Whether it carries point identities.</param>
    /// <param name="identity">The identity section's length in bytes.</param>
    /// <param name="block">One time block's length in bytes.</param>
    /// <param name="length">The positions stream's length in bytes.</param>
    /// <param name="problem">The structure list that reports one entry, or null for a valid structure.</param>
    /// <param name="version">The measuring Blender's reported version parts, 5.3.0 by default.</param>
    /// <param name="build">The measuring Blender's reported build hash.</param>
    /// <param name="normals">Whether the object's corner normals were read.</param>
    /// <returns>The UTF-8 JSON index.</returns>
    private static byte[] Index(BlendSavedPoseRequest request, string name, int? node, int vertices, bool welded,
        long identity, long block, long length, string? problem = null, int[]? version = null,
        string build = "02f0899d78e3", bool normals = false)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", BlendSavedPoseReceipt.Version);
            writer.WriteString("requestHash", request.Hash);
            writer.WriteStartArray("blenderVersion");
            foreach (var part in version ?? new[] { 5, 3, 0 })
            {
                writer.WriteNumberValue(part);
            }

            writer.WriteEndArray();
            writer.WriteString("buildHash", build);
            writer.WriteNumber("framesPerSecond", 32);
            writer.WriteStartObject("structure");
            writer.WriteBoolean("valid", problem is null);
            writer.WriteStartArray("rigs");
            writer.WriteStartObject();
            writer.WriteString("name", "Rig");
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
                var reported = list == problem ? 1 : 0;
                writer.WriteStartArray(list);
                for (var entry = 0; entry < reported; entry++)
                {
                    writer.WriteStringValue("Problem");
                }

                writer.WriteEndArray();
                writer.WriteNumber(count, reported);
            }

            writer.WriteEndObject();
            writer.WriteBoolean("sampled", problem is null);
            writer.WriteStartArray("objects");
            writer.WriteStartObject();
            writer.WriteString("name", name);
            foreach (var (field, value) in new (string Field, int? Value)[]
                     {
                         ("nodeIndex", node), ("meshIndex", 0), ("primitiveIndex", 0), ("dataMeshIndex", 0),
                         ("dataPrimitiveIndex", 0), ("rigSkinIndex", 0)
                     })
            {
                if (node is null || value is null)
                {
                    writer.WriteNull(field);
                }
                else
                {
                    writer.WriteNumber(field, value.Value);
                }
            }

            writer.WriteNumber("vertexCount", vertices);
            writer.WriteBoolean("welded", welded);
            writer.WriteBoolean("pointsRead", welded);
            // The script reports the stored corner count whether or not it read the corner normals.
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

    /// <summary>Builds the one-joint skinned source, with its one clip unless told otherwise.</summary>
    /// <param name="primitive">The skinned primitive, the quad by default.</param>
    /// <param name="animated">Whether the source has its clip.</param>
    /// <returns>The source document.</returns>
    private static ModelDocument Source(ScenePrimitive? primitive = null, bool animated = true)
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
        return new ModelDocument("test", "saved-pose", [new SceneDefinition("scene", [0, 1])], nodes,
            [new SceneMesh("skinned", [primitive ?? Quad()])],
            animations: animated ? [clip] : Array.Empty<SceneAnimation>(),
            skins: [new SceneSkin("skin", [1], [Matrix4x4.Identity])],
            units: new SceneUnits(.5, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    private static ScenePrimitive Quad()
    {
        return BlendTestScenes.Quad(faces: false, skinInfluences: Influences(), name: "skinned");
    }

    private static ScenePrimitive Welded()
    {
        static SceneVertex Vertex(float x, float y) =>
            new(new Vector3(x, y, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero);
        return new ScenePrimitive("welded", [Vertex(0, 0), Vertex(1, 0), Vertex(1, 0), Vertex(0, 1)],
            [0, 1, 3, 2, 3, 0], skinInfluences: Influences())
        {
            PointIndices = new ScenePointIndices(3, [0, 1, 1, 2])
        };
    }

    private static SceneSkinInfluences Influences()
    {
        return new SceneSkinInfluences(1, [0, 0, 0, 0], [1f, 1f, 1f, 1f]);
    }

    /// <summary>One synthetic saved mesh object: its identity, stored rest co and optional point identities.</summary>
    private sealed record SavedMesh(string Name, int? Node, Vector3[] Rest, int[]? Points);

    /// <summary>A positions stream that reports a length and counts reads, which it refuses.</summary>
    private sealed class UnreadableStream(long length) : Stream
    {
        public int Reads { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => length;

        public override long Position { get; set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            Reads++;
            throw new InvalidOperationException("The receipt was read.");
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
