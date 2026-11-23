// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks rigid palette lowering against unchanged source worlds and all existing destination matrix consumers.</summary>
public sealed class BlendRigidSkinBindingTests
{
    private const int RigidNode = 3;
    private const int DescendantNode = 4;

    private static readonly Matrix4x4 InverseBind = new(1, .25f, 0, 0,
        0, 2, -.125f, 0, 0, 0, .5f, 0, -3, 2, 1, 1);

    private static readonly Matrix4x4 DescendantLocal = new(.5f, 0, 0, 0,
        0, 1, 0, 0, 0, 0, 2, 0, -2, 4, 1, 1);

    /// <summary>
    ///     All destination mappings use the selected palette entry while source storage and unskinned geometry survive
    ///     verbatim.
    /// </summary>
    /// <param name="bindStorage">Inverse bind, empty joint-local storage, or explicitly stored joint-local identities.</param>
    /// <param name="nativeJoint">Whether the selected joint uses qualified Granny 2 source arithmetic.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public async Task DestinationMappingsRetainBindingAndExactSource(int bindStorage, bool nativeJoint)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(bindStorage, nativeJoint);
        SceneValidation.ValidateStructure(source, token);
        var before = Snapshot(source);
        var layout = Assert.IsType<BlendNativeHierarchyLayout>(BlendNativeAdmission.TryCreateLayout(source, token));
        Assert.Same(source, layout.Source);
        Assert.True(layout.IsDirectMatrix(RigidNode));
        var expected = bindStorage == 0 ? InverseBind : Matrix4x4.Identity;
        Assert.Equal(expected, layout.GetDestinationRestMatrix(RigidNode));
        Assert.Equal(DescendantLocal, layout.GetDestinationRestMatrix(DescendantNode));

        using var requestBytes = new MemoryStream();
        using (var writer = new Utf8JsonWriter(requestBytes))
        {
            writer.WriteStartObject();
            BlendArmatureNativePreparation.WriteRestNodes(writer, layout, token);
            writer.WriteEndObject();
        }

        using var nativeRequest = JsonDocument.Parse(requestBytes.ToArray());
        var nativeNodes = nativeRequest.RootElement.GetProperty("nodes");
        Assert.True(nativeNodes[RigidNode].GetProperty("directMatrix").GetBoolean());
        Assert.Equal(2, nativeNodes[RigidNode].GetProperty("parent").GetInt32());

        var unprepared = new BlenderPackageRequest(source, BlendTestWriter.Options(), new ModelFidelityReport([]),
            [], null, null, nativeHierarchyLayout: layout);
        Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(unprepared, token));
        // Exercise production mapping through its existing diagnostic seam without manufacturing completed armature evidence.
        var request = new BlenderPackageRequest(source, BlendTestWriter.Options(), new ModelFidelityReport([]),
            [], null, null, nativeHierarchyLayout: layout)
        {
            UnverifiedRefusal = "Test-only mapping inspection; no complete export admission is asserted."
        };
        var package = BlenderPackageManifestBuilder.Build(request, token);
        var manifest = package.Manifest;
        Assert.Equal(BlenderPackageManifest.NativeHierarchyLayoutPackageVersion, manifest.PackageVersion);
        Assert.Equal(new SceneRigidSkinBinding(1, 1), manifest.Nodes[RigidNode].RigidSkinBinding);
        Assert.Equal(2, manifest.Nodes[RigidNode].Parent);
        Assert.Equal(DescendantNode, Assert.Single(manifest.Nodes[RigidNode].Children));
        Assert.Null(manifest.Nodes[RigidNode].Skin);
        Assert.Null(manifest.Nodes[RigidNode].Trs);
        Assert.Null(Assert.Single(Assert.Single(manifest.Meshes).Primitives).Influences);
        Assert.Null(Assert.Single(Assert.Single(source.Meshes).Primitives).SkinInfluences);
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            var local = node == RigidNode ? expected : source.Nodes[node].LocalTransform;
            AssertMatrixBits(local, manifest.Nodes[node].LocalMatrix);
            AssertMatrixBits(local, nativeNodes[node].GetProperty("localMatrix").EnumerateArray()
                .Select(static value => value.GetSingle()).ToArray());
        }

        for (var skin = 0; skin < source.Skins.Count; skin++)
        {
            Assert.Equal(source.Skins[skin].JointNodeIndices, manifest.Skins[skin].Joints);
            Assert.Equal(source.Skins[skin].InverseBindMatrices.Count, manifest.Skins[skin].InverseBinds.Count);
            for (var joint = 0; joint < source.Skins[skin].InverseBindMatrices.Count; joint++)
            {
                AssertMatrixBits(source.Skins[skin].InverseBindMatrices[joint],
                    manifest.Skins[skin].InverseBinds[joint]);
            }
        }

        var serialized =
            JsonSerializer.SerializeToUtf8Bytes(manifest, BlenderPackageJsonContext.Default.BlenderPackageManifest);
        using var json = JsonDocument.Parse(serialized);
        var binding = json.RootElement.GetProperty("nodes")[RigidNode].GetProperty("rigidSkinBinding");
        Assert.Equal(1, binding.GetProperty("skinIndex").GetInt32());
        Assert.Equal(1, binding.GetProperty("jointIndex").GetInt32());
        using var retained = new MemoryStream();
        await Assert.Single(package.Streams, static entry => entry.Path == BlenderPackageSourceSnapshot.EntryName)
            .Write(retained, token);
        Assert.Equal(before, retained.ToArray());
        Assert.Equal(before, Snapshot(source));
        Assert.Equal(Matrix4x4.Identity, source.Nodes[RigidNode].LocalTransform);
        Assert.Equal(new SceneRigidSkinBinding(1, 1), source.Nodes[RigidNode].RigidSkinBinding);
    }

    /// <summary>
    ///     Actual phase certificates enclose independently derived palette worlds and descendants, including rigid
    ///     positions and normals.
    /// </summary>
    /// <param name="bindStorage">The three valid inverse-bind storage forms.</param>
    /// <param name="nativeJoint">Whether the selected parent carries a qualified native frame.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public void RestPhasePreservesPaletteWorldAndDescendantInheritance(int bindStorage, bool nativeJoint)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(bindStorage, nativeJoint);
        var layout = Assert.IsType<BlendNativeHierarchyLayout>(BlendNativeAdmission.TryCreateLayout(source, token));
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var phase = BlendNativeHierarchyPhase.Prepare(evaluator, layout, null, new BlendGrannySrtPreparation(), 1,
            token);
        var window = phase.Enclose(0, 0, token);
        // Dyadic inputs make this independently specified translation/palette product exactly representable in both source policies.
        var jointWorld = Matrix4x4.CreateTranslation(5, 5, 6);
        var rigidWorld = bindStorage == 0 ? InverseBind * jointWorld : jointWorld;
        var childWorld = DescendantLocal * rigidWorld;
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(rigidWorld, pose.WorldMatrices.Span[RigidNode]);
        Assert.Equal(childWorld, pose.WorldMatrices.Span[DescendantNode]);
        Assert.Equal(rigidWorld, pose.GetSkinMatrices(1).Span[1]);
        Assert.Equal(Matrix4x4.Identity, pose.LocalMatrices.Span[RigidNode]);
        AssertWorld(window, RigidNode, rigidWorld);
        AssertWorld(window, DescendantNode, childWorld);
        foreach (var node in new[] { RigidNode, DescendantNode })
        {
            var geometry = BlendNativePlacementGeometry.Enclose(window, node, 0, static _ => { }, token);
            Assert.Equal(3, geometry.VertexCount);
            Assert.InRange(geometry.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
            Assert.InRange(geometry.MaximumNormalErrorDegrees, 0, BlendFidelityBounds.AngleMaximumDegrees);
        }
    }

    /// <summary>Joint-local mode keeps the existing structural refusal of nonidentity stored inverse binds.</summary>
    [Fact]
    public void JointLocalNonidentityStorageRemainsInvalid()
    {
        var source = Document(3, false);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            ScenePoseEvaluator.CreateSourceSpace(source, TestContext.Current.CancellationToken));
        Assert.Equal(InverseBind, source.Skins[1].InverseBindMatrices[1]);
        Assert.Equal(new SceneRigidSkinBinding(1, 1), source.Nodes[RigidNode].RigidSkinBinding);
    }

    /// <summary>
    ///     Uses distinct skin, palette-ordinal and node identities, a nonidentity affine bind, and an unskinned
    ///     descendant placement.
    /// </summary>
    /// <param name="bindStorage">
    ///     Zero selects inverse bind, one empty identities, two stored identities, and three invalid
    ///     nonidentity identities.
    /// </param>
    /// <param name="nativeJoint">Whether source palette composition must dispatch through the selected joint's native frame.</param>
    private static ModelDocument Document(int bindStorage, bool nativeJoint)
    {
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ], [0, 1, 2]);
        var joint = nativeJoint
            ? new SceneNode("selected joint", new SceneGranny2Frame(
                new SceneGrannySrt(new Vector3(3, 5, 7), Quaternion.Identity, Matrix4x4.Identity),
                SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc53), [RigidNode])
            : new SceneNode("selected joint", Matrix4x4.CreateTranslation(3, 5, 7), [RigidNode]);
        Matrix4x4[] inverses = bindStorage switch
        {
            1 => [],
            2 => [Matrix4x4.Identity, Matrix4x4.Identity],
            _ => [Matrix4x4.CreateScale(3), InverseBind]
        };
        var selected = new SceneSkin("selected palette", [1, 2], inverses, 0)
        {
            BindMode = bindStorage == 0 ? SceneSkinBindMode.InverseBind : SceneSkinBindMode.JointLocalIdentity
        };
        return new ModelDocument("fixture", "rigid palette", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("root", Matrix4x4.CreateTranslation(2, 0, -1), [1, 2]),
                new SceneNode("decoy joint", Matrix4x4.CreateTranslation(99, 0, 0)), joint,
                new SceneNode("rigid mesh", Matrix4x4.Identity, [DescendantNode], 0)
                    { RigidSkinBinding = new SceneRigidSkinBinding(1, 1) },
                new SceneNode("descendant mesh", DescendantLocal, meshIndex: 0)
            ],
            [new SceneMesh("shared mesh", [primitive])],
            skins: [new SceneSkin("unselected palette", [1], [Matrix4x4.Identity], 0), selected],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }

    /// <summary>Checks the source owner and actual destination enclosure against an independently derived stored world.</summary>
    /// <param name="window">The real rest-phase certificate.</param>
    /// <param name="node">Original placement index.</param>
    /// <param name="expected">The independent finite source world, with an identity output basis.</param>
    private static void AssertWorld(BlendNativeHierarchyWindow window, int node, Matrix4x4 expected)
    {
        Assert.Same(window.SourcePose.WorldMatrices[node], window.Hierarchy[node].SourceDocumentWorld);
        Contains(window.SourcePose.WorldMatrices[node], expected);
        Contains(window.Hierarchy[node].DestinationRuntimeWorld, expected);
        Assert.InRange(window.Hierarchy[node].MaximumAbsoluteComponentError, 0, .001);
    }

    /// <summary>Checks every inclusive matrix component without reducing the assertion to translations alone.</summary>
    /// <param name="bounds">Source or destination runtime envelope.</param>
    /// <param name="expected">Independent stored matrix.</param>
    private static void Contains(SceneAffineMatrixEnvelope bounds, Matrix4x4 expected)
    {
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            var interval = bounds.Components[row * 4 + column];
            Assert.InRange(expected[row, column], interval.Low, interval.High);
        }
    }

    /// <summary>Compares exact stored Float32 components across independent request and final-package serializers.</summary>
    /// <param name="expected">Selected source bind or unchanged local matrix.</param>
    /// <param name="actual">The complete row-major destination matrix.</param>
    private static void AssertMatrixBits(Matrix4x4 expected, IReadOnlyList<float> actual)
    {
        Assert.Equal(16, actual.Count);
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(expected[row, column]),
                BitConverter.SingleToInt32Bits(actual[row * 4 + column]));
        }
    }

    /// <summary>Captures the original complete model through the package's maintained source serializer.</summary>
    /// <param name="source">The immutable original source.</param>
    private static byte[] Snapshot(ModelDocument source)
    {
        using var stream = new MemoryStream();
        ModelDocumentJsonWriter.Write(stream, source, TestContext.Current.CancellationToken);
        return stream.ToArray();
    }
}
