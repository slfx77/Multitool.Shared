// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks that a tangent basis glTF cannot store is omitted, with Dropped rows, only when the consuming material
///     samples no normal texture, and that every normal-mapped or material-unaware path still refuses.
/// </summary>
/// <remarks>
///     glTF reads TANGENT only for normal mapping, so omitting it under a material without a normal texture leaves the
///     drawn result unchanged. Seven gate-2 samples carry referenced zero tangents only on such materials; the eighth,
///     a Fallout 3 static collection, has them on normal-mapped primitives and must keep refusing.
/// </remarks>
public sealed class ModelGltfUnreadTangentTests
{
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 0, 0);

    /// <summary>
    ///     A referenced zero tangent under a material without a normal texture is omitted: the derived primitive has no
    ///     tangents, the morph tangent deltas go with them, the rows are Dropped, and planned and applied rows agree.
    ///     Control: the material-unaware overloads, which the old writer used, still refuse the same primitive.
    /// </summary>
    [Fact]
    public void UnreadZeroTangentsAreOmittedWithTheirMorphDeltas()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive(true);
        var document = Document(source, false);

        var planned = ModelGltfPrimitives.PlanDetailed(document, source, Target, 1, false, null, token);
        var applied = ModelGltfPrimitives.Apply(document, source, Target, 1, false, null, token);

        Assert.True(planned.IsSupported, planned.Limitation);
        Assert.Equal(planned.Fidelity, applied.Fidelity);
        var row = Row(applied.Fidelity, Target, "geometry/tangents");
        Assert.Equal(ModelFidelityOutcome.Dropped, row.Outcome);
        Assert.Equal("geometry.unread-tangents-omitted", row.ReasonCode);
        Assert.Contains("1 of 3 tangents", row.Description, StringComparison.Ordinal);
        Assert.Null(applied.Primitive.Tangents);
        Assert.Null(applied.Primitive.MorphTargets[0].TangentDeltas);
        Assert.Equal(source.MorphTargets[0].PositionDeltas, applied.Primitive.MorphTargets[0].PositionDeltas);
        Assert.Equal(source.MorphTargets[0].NormalDeltas, applied.Primitive.MorphTargets[0].NormalDeltas);
        var morph = new SceneElementRef(SceneElementKind.MorphTarget, 0, 0, 0);
        var deltas = Row(applied.Fidelity, morph, "geometry/morph-tangent-deltas");
        Assert.Equal(ModelFidelityOutcome.Dropped, deltas.Outcome);
        Assert.Equal("geometry.unread-morph-tangents-omitted", deltas.ReasonCode);
        Assert.Contains("tangent deltas", Row(applied.Fidelity, morph, "geometry/morph-positions").Description,
            StringComparison.Ordinal);
        Assert.NotNull(source.Tangents);
        Assert.NotNull(source.MorphTargets[0].TangentDeltas);

        var legacy = ModelGltfPrimitives.PlanDetailed(source, Target, 1, token);
        Assert.False(legacy.IsSupported);
        Assert.Equal("geometry.tangent-basis-unsupported",
            Row(legacy.Fidelity, Target, "geometry/tangents").ReasonCode);
        Assert.Throws<InvalidDataException>(() => ModelGltfPrimitives.Apply(source, Target, 1, token));
    }

    /// <summary>
    ///     The omitted primitive serializes as valid strict geometry: no TANGENT accessor and no morph TANGENT accessor,
    ///     while positions, normals and the morph position deltas survive. Scene validation refuses tangent deltas without
    ///     a base basis, so this also fails if the deltas were kept.
    /// </summary>
    [Fact]
    public void OmittedTangentsSerializeWithoutTangentAccessors()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive(true);
        var applied = ModelGltfPrimitives.Apply(Document(source, false), source, Target, 1, false, null, token);
        var output = new ModelDocument("synthetic", "omitted tangents", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [applied.Primitive])],
            [new SceneMaterial("lowered", Vector4.One)]);

        SceneValidation.Validate(output, token);
        var graph = SceneGltfBuilder.BuildForModelWriter(output, GltfExportIntent.Interchange, token);
        var restored = ModelRoot.ParseGLB(GltfExporter.Encode(graph, token));
        var primitive = restored.LogicalMeshes[0].Primitives[0];

        Assert.DoesNotContain("TANGENT", primitive.VertexAccessors.Keys);
        Assert.DoesNotContain("TANGENT", primitive.GetMorphTargetAccessors(0).Keys);
        Assert.Equal(source.MorphTargets[0].PositionDeltas,
            primitive.GetMorphTargetAccessors(0)["POSITION"].AsVector3Array());
        Assert.Equal(source.Vertices.Select(vertex => vertex.Normal),
            primitive.GetVertexAccessor("NORMAL").AsVector3Array());
    }

    /// <summary>
    ///     The same primitive under a material with a resolved normal texture still refuses, because the normal map would
    ///     read the invented or missing basis.
    /// </summary>
    [Fact]
    public void NormalMappedZeroTangentsStillRefuse()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive(true);
        var document = Document(source, true);

        Assert.True(ModelGltfMaterials.ReadsTangents(document, 0));
        var planned = ModelGltfPrimitives.PlanDetailed(document, source, Target, 1, false, null, token);
        Assert.False(planned.IsSupported);
        Assert.Equal("geometry.tangent-basis-unsupported",
            Row(planned.Fidelity, Target, "geometry/tangents").ReasonCode);
        Assert.Throws<InvalidDataException>(() =>
            ModelGltfPrimitives.Apply(document, source, Target, 1, false, null, token));
    }

    /// <summary>
    ///     A storable basis is kept even when no normal texture reads it, because the target can hold the data exactly.
    ///     Control: omitting every tangent of an unread material would fail this test.
    /// </summary>
    [Fact]
    public void StorableTangentsAreKeptWithoutANormalTexture()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive(false);
        var document = Document(source, false);

        Assert.False(ModelGltfMaterials.ReadsTangents(document, 0));
        var applied = ModelGltfPrimitives.Apply(document, source, Target, 1, false, null, token);

        Assert.Same(source.Tangents, applied.Primitive.Tangents);
        Assert.Equal(source.MorphTargets[0].TangentDeltas, applied.Primitive.MorphTargets[0].TangentDeltas);
        Assert.Equal("geometry.tangents-preserved", Row(applied.Fidelity, Target, "geometry/tangents").ReasonCode);
        Assert.DoesNotContain(applied.Fidelity, row => row.FeatureId == "geometry/morph-tangent-deltas");
    }

    /// <summary>
    ///     A normal binding whose image content does not exist is omitted by material planning, so nothing reads the
    ///     tangents; a primitive without a material uses the glTF default material, which has no normal texture.
    /// </summary>
    [Fact]
    public void TangentReadersFollowTheAdmittedNormalBinding()
    {
        var source = Primitive(true);
        var unresolved = Document(source, true, true);

        Assert.False(ModelGltfMaterials.ReadsTangents(unresolved, 0));
        Assert.False(ModelGltfMaterials.ReadsTangents(unresolved, null));
        Assert.True(ModelGltfMaterials.ReadsTangents(Document(source, true), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfMaterials.ReadsTangents(unresolved, 1));
        Assert.True(ModelGltfPrimitives.PlanDetailed(unresolved, source, Target, 1, false, null,
            TestContext.Current.CancellationToken).IsSupported);
    }

    /// <summary>Creates a triangle with an optional referenced zero tangent and one relative morph target.</summary>
    /// <param name="zeroReferenced">Whether referenced vertex 1 carries a zero tangent direction.</param>
    /// <returns>A source primitive whose morph target carries position, normal and tangent deltas.</returns>
    private static ScenePrimitive Primitive(bool zeroReferenced)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        Vector4[] tangents =
        [
            new(1, 0, 0, 1), zeroReferenced ? new Vector4(0, 0, 0, 1) : new Vector4(0, 1, 0, -1), new(1, 0, 0, -1)
        ];
        var morph = new SceneMorphTarget("lift", [new Vector3(0, 0, .5f), Vector3.Zero, new Vector3(0, 0, .25f)],
            [Vector3.Zero, new Vector3(.125f, 0, 0), Vector3.Zero],
            [new Vector3(0, .25f, 0), Vector3.Zero, Vector3.Zero]);
        return new ScenePrimitive("tangents", vertices, [0, 1, 2], 0, morphTargets: [morph],
            tangents: new SceneTangents(tangents));
    }

    /// <summary>Creates the consuming document whose only material optionally samples a normal texture.</summary>
    /// <param name="primitive">The primitive drawn by the document's node.</param>
    /// <param name="normalMapped">Whether the material binds a normal texture.</param>
    /// <param name="unresolvedNormal">Whether that normal image's content is unresolved.</param>
    /// <returns>A document with one ordinary lit material, two images and one sampler.</returns>
    private static ModelDocument Document(ScenePrimitive primitive, bool normalMapped, bool unresolvedNormal = false)
    {
        var material = new SceneMaterial("surface", Vector4.One, unlit: false)
        {
            NormalTexture = normalMapped ? new SceneTextureBinding(1, 0) : null
        };
        var normal = unresolvedNormal
            ? new SceneImage("normal", new SceneImageSource("dds", new SceneTextureDescriptor(), null,
                origin: SceneImageOrigin.SourceReference, missingReason: "no companion matches 'normal.dds'"))
            : new SceneImage("normal", new byte[] { 1 });
        return new ModelDocument("synthetic", "tangent readers", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [material], [new SceneImage("base", new byte[] { 0 }), normal],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }

    /// <summary>Selects one feature row of one exact element, failing on omission or duplication.</summary>
    /// <param name="rows">The planned or applied rows.</param>
    /// <param name="target">The exact element.</param>
    /// <param name="feature">The exact feature identifier.</param>
    /// <returns>The unique row.</returns>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, SceneElementRef target, string feature)
    {
        return Assert.Single(rows, row => row.Target == target && row.FeatureId == feature);
    }
}
