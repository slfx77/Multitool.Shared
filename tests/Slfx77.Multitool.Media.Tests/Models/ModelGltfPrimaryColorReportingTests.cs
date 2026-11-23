// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Distinguishes carried primary colors from omitted native layouts and unrelated source attributes.</summary>
public sealed class ModelGltfPrimaryColorReportingTests
{
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 0, 0);

    /// <summary>
    ///     A padded selected stream supplies real FLOAT COLOR_0 while its native layout and a misleadingly named decoy
    ///     stay omitted. The decoy uses UInt32 storage, which has no custom-accessor representation, so it stays an
    ///     omission rather than auxiliary data.
    /// </summary>
    [Fact]
    public void ConvertedPrimaryValuesAreNotReportedAsDropped()
    {
        byte[] encoded =
        [
            128, 0, 255, 64, 0xde, 0xad, 0xbe, 0xef,
            255, 64, 0, 128, 0xde, 0xad, 0xbe, 0xef, 0, 255, 128, 255, 0xde, 0xad, 0xbe, 0xef
        ];
        var selected = new SceneAttributeStream("unrelated", "opaque", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 3, encoded, true, SceneColorSpace.Srgb, byteStride: 8);
        var decoy = new SceneAttributeStream("COLOR_0", "color", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt32, 4, 3, new byte[48], true, SceneColorSpace.Srgb);
        var source = Primitive([decoy, selected], 1);
        var token = TestContext.Current.CancellationToken;
        var planned = ModelGltfPrimitives.Plan(source, Target, 1, token);
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 1, token),
            planned.Where(static row => !row.FeatureId.StartsWith("vertex-colors/", StringComparison.Ordinal)));
        var result = ModelGltfPrimitives.Apply(source, Target, 1, token);
        Assert.Equal(planned, result.Fidelity);
        AssertMatchesStorage(result.Fidelity, 1);
        Assert.Equal(ModelFidelityOutcome.Converted, Row(result.Fidelity, "geometry/source-attributes/1").Outcome);
        Assert.Equal(ModelFidelityOutcome.Dropped, Row(result.Fidelity, "geometry/source-attributes/0").Outcome);
        var omitted = Row(result.Fidelity, "geometry/source-attributes/1/native-layout");
        Assert.Equal(ModelFidelityOutcome.Dropped, omitted.Outcome);
        Assert.Contains("tuple padding", omitted.Description, StringComparison.Ordinal);
        Assert.True(Row(result.Fidelity, ModelGltfVertexColors.ShadingFeatureId).IsPending);

        var graph = SceneGltfBuilder.BuildForModelWriter(Document(result.Primitive), GltfExportIntent.Interchange,
            token);
        var restored = ModelRoot.ParseGLB(GltfExporter.Encode(graph, token));
        var primitive = Assert.Single(Assert.Single(restored.LogicalMeshes).Primitives);
        var accessor = primitive.GetVertexAccessor("COLOR_0");
        Assert.Equal(EncodingType.FLOAT, accessor.Encoding);
        Assert.InRange(Vector4.Distance(new Vector4(0.21586050f, 0, 1, 64 / 255f), accessor.AsVector4Array()[0]), 0,
            0.0000001f);
        Assert.DoesNotContain(primitive.VertexAccessors.Keys, static name => name.StartsWith('_'));
        Assert.Empty(result.Primitive.Attributes);
        Assert.Null(result.Primitive.PrimaryColorAttributeIndex);
        Assert.Equal(encoded, selected.CopyContent());
        Assert.All(source.Vertices, static vertex => Assert.Equal(Vector4.One, vertex.Color));
    }

    /// <summary>
    ///     Mapped point colors retain visible values while unused tuples and original point identities remain genuine
    ///     omissions.
    /// </summary>
    [Fact]
    public void PointExpansionRetainsValuesButDoesNotClaimNativeDomainRetention()
    {
        var attribute = new SceneAttributeStream("points", "unrelated", SceneAttributeDomain.Point,
            SceneAttributeComponentType.UInt8, 3, 4,
            new byte[] { 255, 0, 0, 12, 34, 56, 0, 0, 255, 65, 43, 21 }, true, SceneColorSpace.Linear);
        var source = Primitive([attribute], 0, new ScenePointIndices(4, [2, 0, 2]));
        var result = ModelGltfPrimitives.Apply(source, Target, 1, TestContext.Current.CancellationToken);
        AssertMatchesStorage(result.Fidelity, 0);
        Assert.Equal(ModelFidelityOutcome.Converted, Row(result.Fidelity, "geometry/source-attributes/0").Outcome);
        Assert.Equal(new Vector4(0, 0, 1, 1), result.Primitive.Vertices[0].Color);
        Assert.Equal(new Vector4(1, 0, 0, 1), result.Primitive.Vertices[1].Color);
        Assert.Equal(result.Primitive.Vertices[0].Color, result.Primitive.Vertices[2].Color);
        Assert.Equal(ModelFidelityOutcome.Dropped, Row(result.Fidelity, "geometry/source-points").Outcome);
        var native = Row(result.Fidelity, "geometry/source-attributes/0/native-layout");
        Assert.Equal(ModelFidelityOutcome.Dropped, native.Outcome);
        Assert.Contains("unused point-domain tuples", native.Description, StringComparison.Ordinal);
        Assert.Null(result.Primitive.PointIndices);
        Assert.Equal(4, source.Attributes[0].Count);
    }

    /// <summary>
    ///     Unsupported primary interpretation reports the actual color limitation and cannot fall back to legacy white
    ///     placeholders.
    /// </summary>
    /// <param name="unknownSpace">
    ///     Whether the failure is missing transfer-function information or a nonfinite visible
    ///     component.
    /// </param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnsupportedPrimaryMirrorsActualStorageFailure(bool unknownSpace)
    {
        var bytes = new byte[3 * 4 * sizeof(float)];
        for (var tuple = 0; tuple < 3; tuple++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(tuple * 16), unknownSpace ? 0.5f : float.NaN);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(tuple * 16 + 12), 1);
        }

        var source = Primitive([
            new SceneAttributeStream("selected", "opaque", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.Float32, 4, 3, bytes,
                colorSpace: unknownSpace ? SceneColorSpace.Unknown : SceneColorSpace.Linear)
        ], 0);
        var token = TestContext.Current.CancellationToken;
        var plan = ModelGltfPrimitives.PlanDetailed(source, Target, 1, token);
        Assert.False(plan.IsSupported);
        AssertMatchesStorage(plan.Fidelity, 0);
        var mapped = Row(plan.Fidelity, "geometry/source-attributes/0");
        Assert.Equal(ModelFidelityOutcome.Degraded, mapped.Outcome);
        Assert.Equal(unknownSpace ? "colors.space-unknown" : "colors.nonfinite", mapped.ReasonCode);
        Assert.Contains(Row(plan.Fidelity, ModelGltfVertexColors.StorageFeatureId).Description, mapped.Description,
            StringComparison.Ordinal);
        Assert.Throws<NotSupportedException>(() => ModelGltfPrimitives.Apply(source, Target, 1, token));
    }

    /// <summary>
    ///     An attribute name alone never consumes a source stream or changes the legacy vertex-color path. UInt32
    ///     storage has no custom-accessor representation, so the stream is omitted rather than kept as auxiliary data.
    /// </summary>
    [Fact]
    public void UnselectedColorNameRemainsAnExplicitOmission()
    {
        var named = new SceneAttributeStream("COLOR_0", "color", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt32, 4, 3, new byte[48], true, SceneColorSpace.Linear);
        var result =
            ModelGltfPrimitives.Apply(Primitive([named], null), Target, 1, TestContext.Current.CancellationToken);
        Assert.Equal(ModelFidelityOutcome.Dropped, Row(result.Fidelity, "geometry/source-attributes/0").Outcome);
        Assert.DoesNotContain(result.Fidelity,
            static row => row.FeatureId.EndsWith("/native-layout", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Fidelity, static row => row.FeatureId == ModelGltfVertexColors.StorageFeatureId);
        Assert.All(result.Primitive.Vertices, static vertex => Assert.Equal(Vector4.One, vertex.Color));
    }

    /// <summary>Requires selected-attribute reporting to copy the authoritative storage classification, reason and any bound.</summary>
    /// <param name="rows">The composed planned or applied fidelity rows.</param>
    /// <param name="ordinal">The explicit selected source attribute index.</param>
    private static void AssertMatchesStorage(IReadOnlyList<ModelFidelityRow> rows, int ordinal)
    {
        var storage = Row(rows, ModelGltfVertexColors.StorageFeatureId);
        var attribute = Row(rows, $"geometry/source-attributes/{ordinal}");
        Assert.Equal(storage.Outcome, attribute.Outcome);
        Assert.Equal(storage.ReasonCode, attribute.ReasonCode);
        Assert.Equal(storage.Bounds, attribute.Bounds);
        Assert.Equal(storage.IsPending, attribute.IsPending);
        Assert.Equal(Target, attribute.Target);
    }

    /// <summary>Finds one exact feature key without accepting duplicate or name-derived matches.</summary>
    /// <param name="rows">The immutable fidelity sequence.</param>
    /// <param name="feature">The expected invariant feature identity.</param>
    /// <returns>The sole matching row.</returns>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, string feature)
    {
        return Assert.Single(rows, row => row.FeatureId == feature);
    }

    /// <summary>Creates a triangle whose explicit primary stream differs from its legacy white vertex placeholders.</summary>
    /// <param name="attributes">Ordered source streams, including any decoys.</param>
    /// <param name="primary">The explicit source index, or null to keep legacy values.</param>
    /// <param name="points">Optional exact point-to-vertex correspondence.</param>
    /// <returns>An owned source primitive without materials or application dependencies.</returns>
    private static ScenePrimitive Primitive(IReadOnlyList<SceneAttributeStream> attributes, int? primary,
        ScenePointIndices? points = null)
    {
        return new ScenePrimitive("triangle", new SceneVertex[]
        {
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        }, [0, 1, 2]) { Attributes = attributes, PrimaryColorAttributeIndex = primary, PointIndices = points };
    }

    /// <summary>Places one lowered primitive in a complete scene for actual GLB serialization.</summary>
    /// <param name="primitive">The source-independent lowered geometry.</param>
    /// <returns>A minimal indexed scene with no custom payload carriers.</returns>
    private static ModelDocument Document(ScenePrimitive primitive)
    {
        return new ModelDocument("synthetic", "G2",
            [new SceneDefinition("main", [0])], [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])]);
    }
}
