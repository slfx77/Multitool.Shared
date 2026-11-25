// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reads the saved-pose receipt: its structure report, its mesh index and one time block at a time.</summary>
/// <remarks>
///     <para>
///         The JSON index carries the structure report and the mesh objects; the binary positions stream holds an
///         identity section (each object's stored rest co, then its evaluated mt_point_index values when they were
///         read) followed by one block per sampled time: for each clip in request order, for each of its times, every
///         object in index order: its world positions, three little-endian Float32 values per vertex, then, for an
///         object whose corner normals were read (normalsRead), its evaluated corner vertex indices as little-endian
///         Int32 values and its world corner normals, three little-endian Float32 values per corner.
///     </para>
///     <para>
///         The layout is computed here from the request and the object counts and must equal the index's declared
///         sizes and the stream length. The whole receipt is bounded by <see cref="MaximumReceiptBytes" /> (times x
///         block bytes plus at most 16 bytes per vertex of identity), and that bound is checked before the first byte
///         of the positions stream is read. Only the identity section and one time block are ever held.
///     </para>
///     <para>
///         Corner normals are read only when the request asks for them, and only for an unwelded mesh whose normal
///         mode is Vertex; the script reports each object's corner count either way.
///     </para>
///     <para>
///         The index also states the version and build of the Blender that measured the file (blenderVersion,
///         buildHash, <see cref="Runtime" />). Any Blender at or above 5.0 may measure it; the measured rows name it.
///     </para>
/// </remarks>
internal sealed class BlendSavedPoseReceipt
{
    /// <summary>The receipt protocol version the script writes; version 3 adds the measuring build.</summary>
    internal const int Version = 3;

    /// <summary>The largest positions stream accepted: identity plus times x block bytes.</summary>
    /// <remarks>
    ///     One GiB is fifteen times the 68.6 MB a 4,097-time clip of 1,395 vertices needs (lane-c plan, section 3);
    ///     the stream is read one time block at a time, so this bounds disk use and sampling work, not memory.
    /// </remarks>
    internal const long MaximumReceiptBytes = 1L << 30;

    /// <summary>The most mesh vertices sampled at one time, bounding their part of a time block to 48 MiB.</summary>
    internal const int MaximumVertices = 1 << 22;

    /// <summary>The most corner normals read at one time, bounding their part of a time block to 128 MiB.</summary>
    internal const int MaximumCorners = 1 << 23;

    /// <summary>The largest JSON index accepted.</summary>
    internal const int MaximumIndexBytes = 16 * 1024 * 1024;

    private const int ListedProblems = 4;

    private readonly Stream _positions;
    private readonly byte[] _block;
    private long _blocksRead;

    private BlendSavedPoseReceipt(BlendSavedPoseRequest request, BlendRuntimeIdentity runtime, Stream positions,
        SavedObject[] objects, int[] rigSkins, int vertexCount, int cornerCount)
    {
        Request = request;
        Runtime = runtime;
        _positions = positions;
        Objects = Array.AsReadOnly(objects);
        RigSkinIndices = Array.AsReadOnly(rigSkins);
        VertexCount = vertexCount;
        CornerCount = cornerCount;
        _block = new byte[checked(vertexCount * 12 + cornerCount * 16)];
    }

    /// <summary>The request this receipt answers.</summary>
    internal BlendSavedPoseRequest Request { get; }

    /// <summary>The version and build of the Blender that opened and sampled the file.</summary>
    internal BlendRuntimeIdentity Runtime { get; }

    /// <summary>The sampled mesh objects in block order.</summary>
    internal IReadOnlyList<SavedObject> Objects { get; }

    /// <summary>The original skin index of every rig of the route the script found, in ascending order.</summary>
    internal IReadOnlyList<int> RigSkinIndices { get; }

    /// <summary>The number of vertices in one time block.</summary>
    internal int VertexCount { get; }

    /// <summary>The number of corner normals in one time block, over every object whose normals were read.</summary>
    internal int CornerCount { get; }

    /// <summary>Returns the receipt size for a layout, or <see cref="long.MaxValue" /> when it overflows.</summary>
    /// <param name="times">The number of sampled times over all clips.</param>
    /// <param name="vertices">The number of mesh vertices sampled at each time.</param>
    /// <param name="identityBytes">The identity section's length.</param>
    /// <returns>identityBytes + times x vertices x 12.</returns>
    internal static long ReceiptBytes(long times, long vertices, long identityBytes)
    {
        try
        {
            return LayoutBytes(times, checked(vertices * 12), identityBytes);
        }
        catch (OverflowException)
        {
            return long.MaxValue;
        }
    }

    /// <summary>Returns the receipt size for a block length, or <see cref="long.MaxValue" /> on overflow.</summary>
    /// <param name="times">The number of sampled times.</param>
    /// <param name="blockBytes">The length of one time block.</param>
    /// <param name="identityBytes">The identity section's length.</param>
    /// <returns>identityBytes + times x blockBytes.</returns>
    internal static long LayoutBytes(long times, long blockBytes, long identityBytes)
    {
        try
        {
            return checked(identityBytes + times * blockBytes);
        }
        catch (OverflowException)
        {
            return long.MaxValue;
        }
    }

    /// <summary>Parses and checks the index against the request, then reads the identity section.</summary>
    /// <param name="index">The complete JSON index.</param>
    /// <param name="positions">The seekable positions stream, borrowed for the receipt's lifetime.</param>
    /// <param name="request">The request the script answered.</param>
    /// <param name="token">Cancels parsing and the identity read.</param>
    /// <returns>A receipt positioned at the first time block.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The saved file does not have one editable pose action per rig and clip, or an F-curve is not on a pose bone.
    /// </exception>
    /// <exception cref="InvalidDataException">
    ///     The index is malformed, answers another request, reports a malformed Blender version or build, or
    ///     describes a layout beyond the bound or unlike the stream.
    /// </exception>
    internal static BlendSavedPoseReceipt Open(ReadOnlyMemory<byte> index, Stream positions,
        BlendSavedPoseRequest request, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(request);
        token.ThrowIfCancellationRequested();
        if (index.Length is <= 0 or > MaximumIndexBytes)
        {
            throw new InvalidDataException("The saved-pose receipt index exceeds its byte allowance.");
        }

        var objects = Array.Empty<SavedObject>();
        BlendRuntimeIdentity runtime;
        int[] rigs;
        string? problems;
        var vertices = 0;
        var corners = 0;
        try
        {
            using var json = JsonDocument.Parse(index,
                new JsonDocumentOptions { MaxDepth = 8, AllowDuplicateProperties = false });
            var root = json.RootElement;
            if (root.GetProperty("version").GetInt32() != Version ||
                root.GetProperty("requestHash").GetString() != request.Hash ||
                root.GetProperty("framesPerSecond").GetInt32() != request.FramesPerSecond)
            {
                throw new InvalidDataException("The saved-pose receipt answers a different request or frame rate.");
            }

            // Stated in the measured rows; any Blender at or above 5.0 may sample, so it is not compared with a pin.
            runtime = BlendRuntimeIdentity.Read(root.GetProperty("blenderVersion"), root.GetProperty("buildHash"));
            (rigs, problems) = ReadStructure(root.GetProperty("structure"), request.Route, token);
            if (problems is null)
            {
                (objects, vertices, corners) = ReadLayout(root, positions, request, token);
            }
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or FormatException or
                                          OverflowException or InvalidOperationException)
        {
            throw new InvalidDataException("The saved-pose receipt index is malformed.", error);
        }

        if (problems is not null)
        {
            throw new InvalidOperationException(request.Route switch
            {
                BlendExportRoute.DirectActions =>
                    "The saved file does not hold exactly one editable pose action per rig and clip:" + problems,
                BlendExportRoute.MatrixControllers =>
                    "The saved file does not hold exactly one stashed controller action per animated object and " +
                    "clip:" + problems,
                _ => "The saved file does not hold exactly one stashed action per animated object or shape-key " +
                     "owner and clip:" + problems
            });
        }

        var receipt = new BlendSavedPoseReceipt(request, runtime, positions, objects, rigs, vertices, corners);
        receipt.ReadIdentity(token);
        return receipt;
    }

    /// <summary>Reads the next time block of a receipt without corner normals.</summary>
    /// <param name="destination">Receives the block's world positions in object order.</param>
    /// <param name="token">Cancels before reading.</param>
    /// <exception cref="ArgumentException">The receipt holds normals, or the buffer is not one block.</exception>
    /// <exception cref="InvalidDataException">Every time block was already read, or the stream ends early.</exception>
    internal void ReadBlock(Span<Vector3> destination, CancellationToken token)
    {
        if (CornerCount != 0)
        {
            throw new ArgumentException("This receipt holds corner normals, which need their own buffers.",
                nameof(destination));
        }

        ReadBlock(destination, [], [], token);
    }

    /// <summary>Reads the next time block into caller buffers.</summary>
    /// <param name="positions">Receives the <see cref="VertexCount" /> world positions in object order.</param>
    /// <param name="corners">
    ///     Receives the <see cref="CornerCount" /> evaluated corner vertex indices, object by object, each within its
    ///     object.
    /// </param>
    /// <param name="normals">Receives the <see cref="CornerCount" /> world corner normals in the same order.</param>
    /// <param name="token">Cancels before reading.</param>
    /// <exception cref="ArgumentException">A buffer does not hold one complete time block.</exception>
    /// <exception cref="InvalidDataException">Every time block was already read, or the stream ends early.</exception>
    internal void ReadBlock(Span<Vector3> positions, Span<int> corners, Span<Vector3> normals,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (positions.Length != VertexCount || corners.Length != CornerCount || normals.Length != CornerCount)
        {
            throw new ArgumentException("The buffers must hold one complete time block.", nameof(positions));
        }

        if (_blocksRead >= Request.TimeCount)
        {
            throw new InvalidDataException("The saved-pose receipt has no further time block.");
        }

        ReadExactly(_block);
        var at = 0;
        foreach (var saved in Objects)
        {
            Decode(_block.AsSpan(at, saved.VertexCount * 12), positions.Slice(saved.Offset, saved.VertexCount));
            at += saved.VertexCount * 12;
            if (!saved.NormalsRead)
            {
                continue;
            }

            for (var corner = 0; corner < saved.CornerCount; corner++)
            {
                corners[saved.CornerOffset + corner] =
                    BinaryPrimitives.ReadInt32LittleEndian(_block.AsSpan(at + corner * 4));
            }

            at += saved.CornerCount * 4;
            Decode(_block.AsSpan(at, saved.CornerCount * 12), normals.Slice(saved.CornerOffset, saved.CornerCount));
            at += saved.CornerCount * 12;
        }

        _blocksRead++;
    }

    /// <summary>Requires that every time block was read and nothing follows.</summary>
    /// <exception cref="InvalidDataException">A block was not read or bytes remain.</exception>
    internal void RequireEnd()
    {
        if (_blocksRead != Request.TimeCount || _positions.Position != _positions.Length)
        {
            throw new InvalidDataException("The saved-pose receipt was not read to its end.");
        }
    }

    /// <summary>Checks the object rows, clips, bound and declared sizes, all before the stream is read.</summary>
    /// <returns>The object rows and the numbers of vertices and corner normals in one time block.</returns>
    /// <exception cref="InvalidDataException">The layout exceeds the bound or differs from the stream.</exception>
    private static (SavedObject[] Objects, int Vertices, int Corners) ReadLayout(JsonElement root, Stream positions,
        BlendSavedPoseRequest request, CancellationToken token)
    {
        if (!root.GetProperty("sampled").GetBoolean())
        {
            throw new InvalidDataException("The saved-pose script reported a valid structure but sampled nothing.");
        }

        var (objects, vertices, corners, identityBytes) = ReadObjects(root.GetProperty("objects"), request, token);
        RequireClips(root.GetProperty("clips"), request, token);
        var block = vertices * 12L + corners * 16L;
        var length = LayoutBytes(request.TimeCount, block, identityBytes);
        if (length > MaximumReceiptBytes)
        {
            throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
                "The saved-pose receipt of {0} times x {1} block bytes exceeds its bound of {2} bytes.",
                request.TimeCount, block, MaximumReceiptBytes));
        }

        if (root.GetProperty("identityBytes").GetInt64() != identityBytes ||
            root.GetProperty("blockBytes").GetInt64() != block ||
            root.GetProperty("length").GetInt64() != length || positions.Length != length)
        {
            throw new InvalidDataException("The saved-pose receipt layout differs from its positions stream.");
        }

        return (objects, vertices, corners);
    }

    /// <summary>Reads the structure report: the found rig skin indices and a problem text, null when valid.</summary>
    /// <remarks>
    ///     A direct-route file must hold a direct rig. A matrix-controller file may hold none (an unskinned native
    ///     document); its rigs are then checked against the source's skins by <see cref="BlendSavedPoseAcceptance" />.
    ///     On the matrix-controller route an action's owner is the animated node, not a skin.
    /// </remarks>
    private static (int[] Rigs, string? Problems) ReadStructure(JsonElement structure, BlendExportRoute route,
        CancellationToken token)
    {
        var problems = new StringBuilder();
        var rigs = new List<int>();
        foreach (var rig in structure.GetProperty("rigs").EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            rigs.Add(rig.GetProperty("skinIndex").GetInt32());
        }

        var direct = route == BlendExportRoute.DirectActions;
        if (direct && rigs.Count == 0)
        {
            problems.Append(" No direct rig was found.");
        }

        var owner = direct ? "skin" : "node";
        Problem(problems, structure, "repeatedRigs", null, "rigs without a distinct skin index");
        Problem(problems, structure, "missing", "missingCount", "missing actions (" + owner + ", clip)");
        Problem(problems, structure, "duplicated", "duplicatedCount", "repeated actions (" + owner + ", clip)");
        Problem(problems, structure, "extraActions", "extraActionCount",
            direct ? "actions of no requested rig and clip" : "actions of no requested node and clip");
        Problem(problems, structure, "foreignCurves", "foreignCurveCount", "F-curves not on a pose-bone channel");
        Problem(problems, structure, "slotProblems", "slotProblemCount", "actions without exactly one slot");
        Problem(problems, structure, "unmutedTracks", "unmutedTrackCount",
            direct ? "unmuted NLA tracks on rigs" : "unmuted NLA tracks on animated objects");
        rigs.Sort();
        return (rigs.ToArray(), problems.Length == 0 ? null : problems.ToString());
    }

    /// <summary>Appends one reported problem with its count and first entries.</summary>
    private static void Problem(StringBuilder problems, JsonElement structure, string list, string? count,
        string label)
    {
        var entries = structure.GetProperty(list);
        var total = count is null ? entries.GetArrayLength() : structure.GetProperty(count).GetInt32();
        if (total <= 0 && entries.GetArrayLength() == 0)
        {
            return;
        }

        var shown = entries.EnumerateArray().Take(ListedProblems).Select(static entry => entry.GetRawText());
        problems.Append(CultureInfo.InvariantCulture, $" {Math.Max(total, 1)} {label}: ")
            .Append(string.Join(", ", shown)).Append('.');
    }

    /// <summary>Reads the object rows and computes the identity section's length.</summary>
    /// <exception cref="InvalidDataException">
    ///     A mesh is empty, a count exceeds its bound, or corner normals were read although the request did not ask.
    /// </exception>
    private static (SavedObject[] Objects, int Vertices, int Corners, long IdentityBytes) ReadObjects(JsonElement rows,
        BlendSavedPoseRequest request, CancellationToken token)
    {
        var objects = new SavedObject[rows.GetArrayLength()];
        long vertices = 0;
        long corners = 0;
        long identity = 0;
        var index = 0;
        foreach (var row in rows.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            var count = row.GetProperty("vertexCount").GetInt32();
            var pointsRead = row.GetProperty("pointsRead").GetBoolean();
            var normalsRead = row.GetProperty("normalsRead").GetBoolean();
            var cornerCount = row.GetProperty("cornerCount").GetInt32();
            vertices += count;
            if (count <= 0 || vertices > MaximumVertices)
            {
                throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
                    "The saved-pose receipt holds an empty mesh or more than {0} vertices per time.",
                    MaximumVertices));
            }

            if (cornerCount < 0 || (normalsRead && !request.Normals))
            {
                throw new InvalidDataException(
                    "The saved-pose receipt reports a negative corner count or normals the request did not ask for.");
            }

            var cornerOffset = (int)corners;
            if (normalsRead)
            {
                corners += cornerCount;
                if (corners > MaximumCorners)
                {
                    throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
                        "The saved-pose receipt holds more than {0} corner normals per time.", MaximumCorners));
                }
            }

            objects[index] = new SavedObject(row.GetProperty("name").GetString() ?? string.Empty,
                Optional(row, "nodeIndex"), Optional(row, "meshIndex"), Optional(row, "primitiveIndex"),
                Optional(row, "dataMeshIndex"), Optional(row, "dataPrimitiveIndex"), Optional(row, "rigSkinIndex"),
                count, row.GetProperty("welded").GetBoolean(), pointsRead, (int)(vertices - count))
            {
                NormalsRead = normalsRead,
                CornerCount = cornerCount,
                CornerOffset = cornerOffset
            };
            identity += count * (pointsRead ? 16L : 12L);
            index++;
        }

        return (objects, (int)vertices, (int)corners, identity);
    }

    /// <summary>Reads an integer or null.</summary>
    private static int? Optional(JsonElement row, string name)
    {
        var value = row.GetProperty(name);
        return value.ValueKind == JsonValueKind.Null ? null : value.GetInt32();
    }

    /// <summary>Requires the receipt's clips to be the request's clips with the same time counts.</summary>
    private static void RequireClips(JsonElement clips, BlendSavedPoseRequest request, CancellationToken token)
    {
        if (clips.GetArrayLength() != request.Clips.Count)
        {
            throw new InvalidDataException("The saved-pose receipt sampled other clips than requested.");
        }

        var index = 0;
        foreach (var clip in clips.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            var expected = request.Clips[index++];
            if (clip.GetProperty("clipIndex").GetInt32() != expected.ClipIndex ||
                clip.GetProperty("timeCount").GetInt32() != expected.Times.Length)
            {
                throw new InvalidDataException("The saved-pose receipt sampled other clips than requested.");
            }
        }
    }

    /// <summary>Reads every object's rest positions and point identities from the identity section.</summary>
    private void ReadIdentity(CancellationToken token)
    {
        foreach (var saved in Objects)
        {
            token.ThrowIfCancellationRequested();
            var bytes = new byte[saved.VertexCount * 12];
            ReadExactly(bytes);
            saved.Rest = new Vector3[saved.VertexCount];
            Decode(bytes, saved.Rest);
            if (saved.PointsRead)
            {
                var points = new int[saved.VertexCount];
                saved.Points = points;
                var raw = new byte[saved.VertexCount * 4];
                ReadExactly(raw);
                for (var vertex = 0; vertex < points.Length; vertex++)
                {
                    points[vertex] = BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(vertex * 4));
                }
            }
        }
    }

    /// <summary>Fills a buffer from the positions stream or reports a short receipt.</summary>
    private void ReadExactly(byte[] buffer)
    {
        try
        {
            _positions.ReadExactly(buffer);
        }
        catch (EndOfStreamException error)
        {
            throw new InvalidDataException("The saved-pose receipt ends before its declared layout.", error);
        }
    }

    /// <summary>Decodes little-endian Float32 triples.</summary>
    private static void Decode(ReadOnlySpan<byte> bytes, Span<Vector3> destination)
    {
        for (var vertex = 0; vertex < destination.Length; vertex++)
        {
            var at = bytes.Slice(vertex * 12, 12);
            destination[vertex] = new Vector3(BinaryPrimitives.ReadSingleLittleEndian(at),
                BinaryPrimitives.ReadSingleLittleEndian(at[4..]), BinaryPrimitives.ReadSingleLittleEndian(at[8..]));
        }
    }

    /// <summary>One saved mesh object, its reported identities and its identity-section values.</summary>
    internal sealed class SavedObject
    {
        /// <summary>Copies the reported row; the identity values are read after the layout is accepted.</summary>
        internal SavedObject(string name, int? nodeIndex, int? meshIndex, int? primitiveIndex, int? dataMeshIndex,
            int? dataPrimitiveIndex, int? rigSkinIndex, int vertexCount, bool welded, bool pointsRead, int offset)
        {
            Name = name;
            NodeIndex = nodeIndex;
            MeshIndex = meshIndex;
            PrimitiveIndex = primitiveIndex;
            DataMeshIndex = dataMeshIndex;
            DataPrimitiveIndex = dataPrimitiveIndex;
            RigSkinIndex = rigSkinIndex;
            VertexCount = vertexCount;
            Welded = welded;
            PointsRead = pointsRead;
            Offset = offset;
        }

        /// <summary>The Blender object name.</summary>
        internal string Name { get; }

        /// <summary>The object's mt_node_index, or null when absent.</summary>
        internal int? NodeIndex { get; }

        /// <summary>The object's mt_mesh_index, or null when absent.</summary>
        internal int? MeshIndex { get; }

        /// <summary>The object's mt_primitive_index, or null when absent.</summary>
        internal int? PrimitiveIndex { get; }

        /// <summary>The mesh datablock's mt_mesh_index, or null when absent.</summary>
        internal int? DataMeshIndex { get; }

        /// <summary>The mesh datablock's mt_primitive_index, or null when absent.</summary>
        internal int? DataPrimitiveIndex { get; }

        /// <summary>The skin index of the rig named by mt_source_rig, or null when absent.</summary>
        internal int? RigSkinIndex { get; }

        /// <summary>The number of Blender vertices, original and evaluated alike.</summary>
        internal int VertexCount { get; }

        /// <summary>Whether the stored mesh carries the mt_point_index attribute.</summary>
        internal bool Welded { get; }

        /// <summary>Whether the script read the evaluated mt_point_index values into the identity section.</summary>
        internal bool PointsRead { get; }

        /// <summary>The object's first vertex within a time block.</summary>
        internal int Offset { get; }

        /// <summary>Whether the script read the evaluated corner normals of this object at every time.</summary>
        internal bool NormalsRead { get; init; }

        /// <summary>The number of corners of the stored mesh, reported whether or not normals were read.</summary>
        internal int CornerCount { get; init; }

        /// <summary>The object's first corner within a time block's corner buffers, when normals were read.</summary>
        internal int CornerOffset { get; init; }

        /// <summary>The stored rest co of every Blender vertex, in mesh space, once the identity is read.</summary>
        internal Vector3[] Rest { get; set; } = [];

        /// <summary>The evaluated mt_point_index of every Blender vertex, or null when it was not read.</summary>
        internal int[]? Points { get; set; }
    }
}
