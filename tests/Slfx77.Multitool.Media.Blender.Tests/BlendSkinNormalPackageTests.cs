// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks original normal-slot packaging independently of the position lanes chosen for welded vertices.</summary>
public sealed class BlendSkinNormalPackageTests
{
    private static readonly int[] Roots = [3];
    private static readonly int[] RootChildren = [0, 1, 2];
    private static readonly int[] Palette = [0, 1];
    private static readonly int[] DirectMesh = [2];
    private static readonly int[] Slots = [0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1];
    private static readonly int[] QuadTriangles = [0, 1, 2, 0, 2, 3];
    private static readonly int[] SeamCorners = [0, 1, 2, 3, 2, 1];
    private static readonly int[] SeamSizes = [3, 3];
    private static readonly int[] SeamPoints = [0, 1, 2, 0];
    private static readonly float[] Times = [0, .25f, .5f, 1];
    private static readonly float[] OrdinaryWeights = [1, 0, 0, 0, .25f, .75f, 0, 0, .6f, .4f, 0, 0, 0, 1, 0, 0];

    private static readonly float[] SeamWeights =
    [
        .5f, .5f, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0,
        .499755859375f, .500244140625f, 0, 0
    ];

    private static readonly byte[] RawWeights = [255, 0, 0, 0, 64, 191, 0, 0, 15, 10, 35, 40, 0, 0, 0, 0];
    private static readonly Vector3[] Normals = [new(1, 0, 0), new(1, 1, 0), new(.2f, -.3f, .8f), new(0, 1, 1)];
    private static readonly Matrix4x4[] Binds = [Matrix4x4.Identity, Matrix4x4.Identity];

    private static readonly SceneAffineMatrixEnvelope[] Identities =
    [
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity),
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)
    ];

    /// <summary>A real ZIP retains seam-specific normal slots while the existing position stream chooses the first point copy.</summary>
    [Fact]
    public async Task GuardedPackageRetainsOriginalNormalLanesAcrossWeldedSeams()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(true);
        var layout = Layout(source);
        var conditions = BlendArmatureStaticBounds.Create(source, 0, 1, Identities, Identities, token);
        var request = Request(source, layout, [conditions]);
        using var tree = new BlendTestTree();
        var path = Path.Combine(tree.OutputDirectory, "normal-seam.zip");
        await BlenderPackageWriter.WriteAsync(request, path, cancellationToken: token);
        using var package = new BlendTestPackage(path);
        Assert.Equal(BlenderPackageManifest.NormalTransportPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(15, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(4, package.Root.GetProperty("evaluationVersion").GetInt32());
        var primitive = package.Root.GetProperty("meshes")[0].GetProperty("primitives")[0];
        var normal = primitive.GetProperty("normalInfluences");
        Assert.Equal(4, normal.GetProperty("influencesPerVertex").GetInt32());
        Assert.Equal("Int32", normal.GetProperty("joints").GetProperty("componentType").GetString());
        Assert.Equal("Float32", normal.GetProperty("weights").GetProperty("componentType").GetString());
        Assert.Equal(4, normal.GetProperty("weights").GetProperty("count").GetInt32());
        Assert.False(normal.TryGetProperty("granny2FourWeightBytes", out _));
        Assert.Equal(Slots, package.Ints(normal.GetProperty("joints").GetProperty("path").GetString()!));
        Assert.Equal(SeamWeights, package.Floats(normal.GetProperty("weights").GetProperty("path").GetString()!));
        var positionWeights = package.Floats(primitive.GetProperty("influences").GetProperty("weights")
            .GetProperty("path").GetString()!);
        Assert.Equal(positionWeights.Take(4), positionWeights.Skip(12).Take(4));
        Assert.NotEqual(SeamWeights[12], positionWeights[12]);
        Assert.NotEqual(normal.GetProperty("weights").GetProperty("path").GetString(),
            primitive.GetProperty("influences").GetProperty("weights").GetProperty("path").GetString());
        Assert.Equal(SeamCorners,
            package.Ints(primitive.GetProperty("faces").GetProperty("corners").GetProperty("path").GetString()!));
        Assert.Equal(SeamWeights, source.Meshes[0].Primitives[0].SkinInfluences!.Weights);
        Assert.Equal(SeamPoints, source.Meshes[0].Primitives[0].PointIndices!.Values);
    }

    /// <summary>Historical packages omit both normal-slot declarations and streams, including guarded flat shading.</summary>
    /// <param name="version">The existing protocol selected by this construction.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(13)]
    [InlineData(14)]
    public async Task OlderProtocolsDoNotAcquireNormalTransport(int version)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(normalMode: version == 14 ? SceneNormalMode.Flat : SceneNormalMode.Vertex);
        var layout = Layout(source);
        var conditions = version == 14
            ? new[] { BlendArmatureStaticBounds.Create(source, 0, 1, Identities, Identities, token) }
            : null;
        var request = version == 2
            ? new BlenderPackageRequest(source, BlendTestWriter.Options(), new ModelFidelityReport([], token), [])
            : Request(source, layout, conditions);
        using var tree = new BlendTestTree();
        var path = Path.Combine(tree.OutputDirectory, "legacy.zip");
        await BlenderPackageWriter.WriteAsync(request, path, cancellationToken: token);
        using var package = new BlendTestPackage(path);
        Assert.Equal(version, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.False(package.Root.GetProperty("meshes")[0].GetProperty("primitives")[0]
            .TryGetProperty("normalInfluences", out _));
        Assert.DoesNotContain(package.Names, static name => name.Contains("normal.skin.", StringComparison.Ordinal));
    }

    /// <summary>
    ///     The isolated mapper preserves raw four-byte metadata without admitting a raw Granny source to production
    ///     export.
    /// </summary>
    [Fact]
    public async Task RawNormalMetadataPreservesEveryByteAndDecodedFloatLane()
    {
        var token = TestContext.Current.CancellationToken;
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(Slots, RawWeights);
        var primitive = new ScenePrimitive("raw metadata only", Source().Meshes[0].Primitives[0].Vertices,
            QuadTriangles, skinInfluences: influences);
        var entries = new List<BlenderPackageEntry>();
        var manifest = BlenderPackageNormalInfluencesMapper.Map(primitive, 2, 0, 0, entries, token);
        Assert.NotNull(manifest);
        var rawStream = Assert.IsType<BlenderPackageStreamManifest>(manifest.Granny2FourWeightBytes);
        Assert.Equal("UInt8", rawStream.ComponentType);
        using var raw = new MemoryStream();
        await Assert.Single(entries, entry => entry.Path == rawStream.Path).Write(raw, token);
        Assert.Equal(RawWeights, raw.ToArray());
        using var floats = new MemoryStream();
        await Assert.Single(entries, entry => entry.Path == manifest.Weights.Path).Write(floats, token);
        var bytes = floats.ToArray();
        Assert.Equal(RawWeights.Length * sizeof(float), bytes.Length);
        for (var lane = 0; lane < influences.Weights.Count; lane++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(influences.Weights[lane]),
                BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(lane * sizeof(float))));
        }

        Assert.Equal(RawWeights, influences.Granny2FourWeightBytes);
        Assert.Equal(Slots, influences.JointIndices);
    }

    /// <summary>Creates one original-node layout with ordinary animated joints and an explicit matrix mesh owner.</summary>
    internal static BlendNativeHierarchyLayout Layout(ModelDocument source)
    {
        return BlendNativeHierarchyLayout.Create(source, DirectMesh, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Supplies conditional hierarchy rows for static package-format tests without claiming numerical hierarchy or
    ///     geometry proof.
    /// </summary>
    internal static BlenderPackageRequest Request(ModelDocument source, BlendNativeHierarchyLayout layout,
        IReadOnlyList<BlendArmatureStaticBounds>? conditions)
    {
        var token = TestContext.Current.CancellationToken;
        var report = new ModelFidelityReport(Enumerable.Range(0, source.Nodes.Count).Select(static index =>
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index), "transform/world-composition",
                ModelFidelityOutcome.Approximated, BlendReasonCodes.NodeWorldCompositionBounded,
                "Conditional package test input; no numerical hierarchy proof.",
                new ModelFidelityBounds("conditional test world", "matrix-component", 0, 0))), token);
        return new BlenderPackageRequest(source, BlendTestWriter.Options(), report, [], null, null,
            nativeHierarchyLayout: layout, staticArmatureBounds: conditions);
    }

    /// <summary>Builds original slots and optional welded copies; the animated pose fixture uses required unit normals.</summary>
    internal static ModelDocument Source(bool seam = false, bool animated = false,
        SceneNormalMode normalMode = SceneNormalMode.Vertex)
    {
        Vector3[] positions = [Vector3.Zero, Vector3.UnitX, new(1, 1, 0), seam ? Vector3.Zero : Vector3.UnitY];
        var primitive = new ScenePrimitive("original normal slots", positions.Select((position, index) =>
                new SceneVertex(position, animated ? Vector3.Normalize(Normals[index]) : Normals[index], Vector4.One,
                    Vector2.Zero)), seam ? SeamCorners : QuadTriangles,
            skinInfluences: new SceneSkinInfluences(4, Slots, seam ? SeamWeights : OrdinaryWeights),
            normalMode: normalMode)
        {
            Faces = seam ? new SceneFaceList(SeamSizes, SeamCorners) : null,
            PointIndices = seam ? new ScenePointIndices(3, SeamPoints) : null
        };
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        return new ModelDocument("fixture", "packaged skin normals", [new SceneDefinition("scene", Roots)],
            [
                new SceneNode("joint_z", identity), new SceneNode("joint_y", identity),
                new SceneNode("mesh", identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("root", identity, RootChildren)
            ], [new SceneMesh("mesh", [primitive])],
            skins: [new SceneSkin("skin", Palette, Binds, 3)],
            animations: animated
                ?
                [
                    new SceneAnimation("turn", [], transformTracks:
                        [Rotation(0, Vector3.UnitZ, 1), Rotation(1, Vector3.UnitY, -1)], durationSeconds: 1)
                ]
                : null,
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }

    /// <summary>Places exact source keys at the native readback times, avoiding an unclaimed between-key slerp approximation.</summary>
    private static SceneTransformTrack Rotation(int node, Vector3 axis, float sign)
    {
        var values = new List<float>();
        foreach (var time in Times)
        {
            var rotation = Quaternion.CreateFromAxisAngle(axis, sign * time * MathF.PI / 2);
            values.AddRange([rotation.X, rotation.Y, rotation.Z, rotation.W]);
        }

        return new SceneTransformTrack(node, SceneTransformProperty.Rotation, Times, values);
    }
}
