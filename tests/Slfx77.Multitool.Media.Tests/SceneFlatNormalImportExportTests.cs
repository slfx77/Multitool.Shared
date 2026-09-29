using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks real glTF normal omission, ignored tangent preservation and posed geometry at the portable
///     import/export boundary.
/// </summary>
public sealed class SceneFlatNormalImportExportTests
{
    /// <summary>
    ///     Removing NORMAL from an independently serialized attributed source imports flat shading without changing any
    ///     other vertex domain.
    /// </summary>
    [Fact]
    public void MissingNormalImportPreservesTopologySkinMorphsAndIgnoredTangents()
    {
        var source = SceneFlatNormalTestScenes.Create(SceneNormalMode.Vertex);
        var encoded = GlbImportFixture.Edit(GlbImportFixture.Encode(source), static root =>
            root["meshes"]![0]!["primitives"]![0]!["attributes"]!.AsObject().Remove("NORMAL"));
        var imported = SceneGlbImporter.Read(encoded, "flat", "source:37",
            cancellationToken: TestContext.Current.CancellationToken);
        var original = source.Meshes[0].Primitives[0];
        var primitive = imported.Meshes[0].Primitives[0];
        Assert.Equal(SceneNormalMode.Flat, primitive.NormalMode);
        Assert.Equal("source:37", imported.SourceIdentity);
        Assert.All(primitive.Vertices, static vertex => Assert.Equal(Vector3.Zero, vertex.Normal));
        Assert.Equal(original.Indices, primitive.Indices);
        Assert.Equal(original.Vertices.Select(static vertex => vertex.Position),
            primitive.Vertices.Select(static vertex => vertex.Position));
        Assert.Equal(original.Vertices.Select(static vertex => vertex.Color),
            primitive.Vertices.Select(static vertex => vertex.Color));
        Assert.Equal(original.Vertices.Select(static vertex => vertex.TexCoord),
            primitive.Vertices.Select(static vertex => vertex.TexCoord));
        Assert.Equal(original.ColorEncoding, primitive.ColorEncoding);
        Assert.Equal(original.AdditionalTextureCoordinates[0].Values, primitive.AdditionalTextureCoordinates[0].Values);
        Assert.Equal(original.Tangents!.Values, primitive.Tangents!.Values);
        Assert.Equal(original.SkinInfluences!.JointIndices, primitive.SkinInfluences!.JointIndices);
        Assert.Equal(original.SkinInfluences.Weights, primitive.SkinInfluences.Weights);
        Assert.Equal(original.MorphTargets[0].PositionDeltas, primitive.MorphTargets[0].PositionDeltas);
        Assert.Equal(original.MorphTargets[0].TangentDeltas, primitive.MorphTargets[0].TangentDeltas);
        Assert.Null(primitive.MorphTargets[0].NormalDeltas);
        Assert.Equal(source.Skins[0].InverseBindMatrices, imported.Skins[0].InverseBindMatrices);
        Assert.Equal(source.Animations[0].MorphTracks[0].Weights, imported.Animations[0].MorphTracks[0].Weights);
        Assert.Contains("placementSource", primitive.ExtrasJson, StringComparison.Ordinal);
        AssertPoses(imported);
    }

    /// <summary>
    ///     Flat export omits NORMAL while preserving ignored tangent channels, complete topology and animated source
    ///     attributes.
    /// </summary>
    [Fact]
    public void FlatExportKeepsTheNormalAbsentAndOtherAttributesExact()
    {
        var source = SceneFlatNormalTestScenes.Create();
        var bytes = GlbImportFixture.Encode(source);
        var model = ModelRoot.ParseGLB(bytes);
        var output = model.LogicalMeshes[0].Primitives[0];
        var original = source.Meshes[0].Primitives[0];
        Assert.Null(output.GetVertexAccessor("NORMAL"));
        Assert.Equal(original.Tangents!.Values, output.GetVertexAccessor("TANGENT").AsVector4Array());
        Assert.Equal(original.Indices.Select(static index => (uint)index), output.IndexAccessor.AsIndexArray());
        Assert.Equal(original.Vertices.Select(static vertex => vertex.Position),
            output.GetVertexAccessor("POSITION").AsVector3Array());
        Assert.Equal(original.AdditionalTextureCoordinates[0].Values,
            output.GetVertexAccessor("TEXCOORD_1").AsVector2Array());
        var target = output.GetMorphTargetAccessors(0);
        Assert.False(target.ContainsKey("NORMAL"));
        Assert.Equal(original.MorphTargets[0].TangentDeltas, target["TANGENT"].AsVector3Array());
        Assert.Equal(original.MorphTargets[0].PositionDeltas, target["POSITION"].AsVector3Array());
        var restored =
            SceneGlbImporter.Read(bytes, "roundtrip", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(SceneNormalMode.Flat, restored.Meshes[0].Primitives[0].NormalMode);
        AssertPoses(restored);
    }

    /// <summary>
    ///     Malformed normal morph channels cannot be silently accepted and then lost when their base normal attribute is
    ///     absent.
    /// </summary>
    [Fact]
    public void MissingBaseNormalWithNormalMorphDeltasIsRejected()
    {
        var encoded = GlbImportFixture.Edit(
            GlbImportFixture.Encode(SceneFlatNormalTestScenes.Create(SceneNormalMode.Vertex)), static root =>
            {
                var primitive = root["meshes"]![0]!["primitives"]![0]!;
                var target = primitive["targets"]![0]!;
                target["NORMAL"] = target["POSITION"]!.DeepClone();
                primitive["attributes"]!.AsObject().Remove("NORMAL");
            });
        Assert.Throws<InvalidDataException>(() =>
            SceneGlbImporter.Read(encoded, "invalid", cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Authored normal primitives keep their NORMAL accessor and unchanged authored values.</summary>
    [Fact]
    public void VertexNormalExportRetainsItsAuthoredAccessor()
    {
        var source = SceneFlatNormalTestScenes.Create(SceneNormalMode.Vertex);
        var model = ModelRoot.ParseGLB(GlbImportFixture.Encode(source));
        Assert.Equal(source.Meshes[0].Primitives[0].Vertices.Select(static vertex => vertex.Normal),
            model.LogicalMeshes[0].Primitives[0].GetVertexAccessor("NORMAL").AsVector3Array());
    }

    /// <summary>
    ///     Checks independent position expectations across forward and backward morph samples and singular per-vertex
    ///     skinning.
    /// </summary>
    /// <param name="document">An actual imported scene whose source identity and primitive order are retained.</param>
    private static void AssertPoses(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        foreach (var time in new[] { 0f, 1f, .5f, 0f })
        {
            evaluator.EvaluateClip(sample, 0, time, token);
            Assert.Equal(SceneNormalStatus.SurfaceDerived, sample.Normals.GetStatus(0));
            Assert.Equal(Vector3.Zero, sample.Pose.GetWorldPositions(0).Span[0]);
            Assert.Equal(new Vector3(1, 0, 2), sample.Pose.GetWorldPositions(0).Span[1]);
            Assert.Equal(new Vector3(0, 1, 3 * time), sample.Pose.GetWorldPositions(0).Span[2]);
            Assert.Equal(sample.Pose.Version, sample.Normals.PoseVersion);
        }
    }
}
