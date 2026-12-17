using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises authored tangent export against the written accessors rather than the builder's internals.</summary>
/// <remarks>
///     The reason the tangent channel exists is that a source authoring a basis must keep exactly that
///     basis. These cases pin the two halves of that: what is authored reaches TANGENT unchanged, and a
///     primitive authoring none produces an output indistinguishable from before the channel existed.
/// </remarks>
public sealed class SceneGltfTangentTests
{
    private static readonly Vector4[] Authored =
    [
        new(1, 0, 0, 1),
        new(0, 1, 0, -1),
        new(0, 0, 1, 1)
    ];

    /// <summary>Every authored component, including handedness, survives to the written accessor exactly.</summary>
    [Theory]
    [InlineData(SceneColorEncoding.FloatingPoint)]
    [InlineData(SceneColorEncoding.UnsignedByteNormalized)]
    [InlineData(SceneColorEncoding.UnsignedShortNormalized)]
    public void AuthoredTangentsReachTheAccessorUnchanged(SceneColorEncoding encoding)
    {
        var primitive = Primitive(new SceneTangents(Authored), encoding);
        var accessor = primitive.GetVertexAccessor("TANGENT");
        Assert.NotNull(accessor);
        Assert.Equal(DimensionType.VEC4, accessor.Dimensions);
        Assert.Equal(EncodingType.FLOAT, accessor.Encoding);
        Assert.Equal(Authored.Length, accessor.Count);
        Assert.Equal(Authored, accessor.AsVector4Array());
    }

    /// <summary>The other attributes keep their own values when a tangent joins the interleaved vertex.</summary>
    [Fact]
    public void TangentExportLeavesTheOtherAttributesAlone()
    {
        var primitive = Primitive(new SceneTangents(Authored), SceneColorEncoding.FloatingPoint);
        Assert.Equal([Vector3.Zero, Vector3.UnitX, Vector3.UnitY],
            primitive.GetVertexAccessor("POSITION").AsVector3Array());
        Assert.Equal([Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            primitive.GetVertexAccessor("NORMAL").AsVector3Array());
        Assert.Equal([Vector2.Zero, Vector2.UnitX, Vector2.UnitY],
            primitive.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
    }

    /// <summary>A source authoring no basis writes no TANGENT, rather than a derived or zeroed one.</summary>
    [Theory]
    [InlineData(SceneColorEncoding.FloatingPoint)]
    [InlineData(SceneColorEncoding.UnsignedByteNormalized)]
    [InlineData(SceneColorEncoding.UnsignedShortNormalized)]
    public void AbsentTangentsWriteNoAccessor(SceneColorEncoding encoding)
    {
        var primitive = Primitive(null, encoding);
        Assert.Null(primitive.GetVertexAccessor("TANGENT"));
        Assert.NotNull(primitive.GetVertexAccessor("POSITION"));
    }

    /// <summary>A tangent-free primitive keeps the exact vertex stride it had before the channel existed.</summary>
    /// <remarks>
    ///     The interleaved stride is the thing at risk: appending an attribute must not widen or
    ///     reorder the vertex for sources that author none. Asserting the buffer view's stride and total
    ///     length checks the encoding itself rather than the accessor's interpretation of it.
    /// </remarks>
    [Theory]
    [InlineData(SceneColorEncoding.FloatingPoint, 48)]
    [InlineData(SceneColorEncoding.UnsignedByteNormalized, 36)]
    [InlineData(SceneColorEncoding.UnsignedShortNormalized, 40)]
    public void TangentFreeVerticesKeepTheirOriginalStride(SceneColorEncoding encoding, int expectedStride)
    {
        var view = Primitive(null, encoding).GetVertexAccessor("POSITION").SourceBufferView;
        Assert.Equal(expectedStride, view.ByteStride);
        Assert.Equal(expectedStride * Authored.Length, view.Content.Count);
    }

    /// <summary>An authored basis widens the stride by exactly one VEC4 and appends it after the others.</summary>
    [Theory]
    [InlineData(SceneColorEncoding.FloatingPoint, 48)]
    [InlineData(SceneColorEncoding.UnsignedByteNormalized, 36)]
    [InlineData(SceneColorEncoding.UnsignedShortNormalized, 40)]
    public void AuthoredTangentsAppendExactlyOneVector(SceneColorEncoding encoding, int baseStride)
    {
        var primitive = Primitive(new SceneTangents(Authored), encoding);
        var tangent = primitive.GetVertexAccessor("TANGENT");
        Assert.Equal(baseStride + 16, tangent.SourceBufferView.ByteStride);
        Assert.Equal(baseStride, tangent.ByteOffset);
        Assert.Equal(primitive.GetVertexAccessor("POSITION").SourceBufferView.LogicalIndex,
            tangent.SourceBufferView.LogicalIndex);
    }

    /// <summary>A tangent buffer that disagrees with the vertex domain fails before any output is allocated.</summary>
    [Fact]
    public void MismatchedTangentBufferFailsInsteadOfTruncating()
    {
        var scene = Document(new SceneTangents(Authored[..2]), SceneColorEncoding.FloatingPoint);
        Assert.Throws<InvalidDataException>(() =>
            SceneGltfBuilder.Build(scene, GltfExportIntent.Viewer, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Builds the triangle through the actual viewer glTF route and returns its first written primitive for accessor
    ///     assertions.
    /// </summary>
    /// <param name="tangents">The authored tangent domain, or null to exercise tangent-free output.</param>
    /// <param name="encoding">The source vertex-color encoding used to distinguish interleaved strides.</param>
    /// <returns>The resulting glTF primitive; source validation failures propagate.</returns>
    private static MeshPrimitive Primitive(SceneTangents? tangents, SceneColorEncoding encoding)
    {
        return SceneGltfBuilder.Build(Document(tangents, encoding), GltfExportIntent.Viewer,
            TestContext.Current.CancellationToken).Model.LogicalMeshes[0].Primitives[0];
    }

    /// <summary>
    ///     Creates an indexed identity-placed triangle with fixed positions, normals and UVs and caller-selected tangent
    ///     and color domains.
    /// </summary>
    /// <param name="tangents">The optional authored tangent data, including deliberate length mismatches.</param>
    /// <param name="encoding">The requested vertex-color storage encoding.</param>
    /// <returns>The source fixture, without running export validation.</returns>
    private static ModelDocument Document(SceneTangents? tangents, SceneColorEncoding encoding)
    {
        return new ModelDocument("fixture", "tangents", [new SceneDefinition("scene", [0])],
            [new SceneNode("instance", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                        [
                            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                        ],
                        [0, 1, 2], colorEncoding: encoding, tangents: tangents)
                ])
            ]);
    }
}
