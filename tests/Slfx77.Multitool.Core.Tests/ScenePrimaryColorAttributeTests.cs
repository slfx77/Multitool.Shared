using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicit primary-color identity without deriving interpretation from source labels.</summary>
public sealed class ScenePrimaryColorAttributeTests
{
    /// <summary>Duplicate attribute labels remain distinct and morph-list replacement preserves the selected exact ordinal.</summary>
    [Fact]
    public void PrimaryOrdinalSurvivesCloneAndRequiresExplicitLegacyLowering()
    {
        var first = Attribute();
        var second = Attribute();
        var primitive = new ScenePrimitive("primitive", Vertices(), [0, 1, 2])
            { Attributes = [first, second], PrimaryColorAttributeIndex = 1 };
        var clone = primitive.WithMorphTargets([]);

        SceneValidation.ValidateStructure(Document(primitive), TestContext.Current.CancellationToken);
        Assert.Equal(1, clone.PrimaryColorAttributeIndex);
        Assert.Same(primitive.Attributes, clone.Attributes);
        Assert.Same(second, clone.Attributes[clone.PrimaryColorAttributeIndex!.Value]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(primitive), TestContext.Current.CancellationToken));
    }

    /// <summary>Primary color selection cannot identify a missing ordinal, even when a matching semantic label exists.</summary>
    /// <param name="index">An ordinal outside the one-entry attribute list.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void OutOfRangePrimaryIndexIsStructurallyInvalid(int index)
    {
        var primitive = new ScenePrimitive("primitive", Vertices(), [0, 1, 2])
            { Attributes = [Attribute()], PrimaryColorAttributeIndex = index };
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(primitive), TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Primary color tuples require RGB/RGBA components, an applicable domain and an explicitly supported numeric
    ///     interpretation.
    /// </summary>
    /// <param name="kind">The otherwise well-formed source attribute feature that is unsuitable for primary colors.</param>
    [Theory]
    [InlineData("face")]
    [InlineData("corner")]
    [InlineData("two-components")]
    [InlineData("five-components")]
    [InlineData("unnormalized")]
    [InlineData("float64")]
    public void UnsuitablePrimaryTupleRepresentationIsRejected(string kind)
    {
        var domain = kind == "face" ? SceneAttributeDomain.Face :
            kind == "corner" ? SceneAttributeDomain.FaceCorner : SceneAttributeDomain.Vertex;
        var components = kind == "two-components" ? 2 : kind == "five-components" ? 5 : 4;
        var count = kind == "face" ? 1 : 3;
        var type = kind == "float64" ? SceneAttributeComponentType.Float64 : SceneAttributeComponentType.UInt8;
        var stream = new SceneAttributeStream("duplicate", "arbitrary", domain, type, components, count,
            new byte[count * components * (type == SceneAttributeComponentType.Float64 ? 8 : 1)],
            kind is not ("unnormalized" or "float64"));
        var primitive = new ScenePrimitive("primitive", Vertices(), [0, 1, 2])
        {
            Faces = new SceneFaceList([3], [0, 1, 2]), Attributes = [stream], PrimaryColorAttributeIndex = 0
        };

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(primitive), TestContext.Current.CancellationToken));
    }

    /// <summary>Primary point colors use the explicit point-count and vertex mapping rather than welding positions or names.</summary>
    [Fact]
    public void PointColorsRequireTheExplicitParallelMapping()
    {
        var stream = Attribute(SceneAttributeDomain.Point);
        var valid = new ScenePrimitive("mapped", Vertices(), [0, 1, 2])
        {
            PointIndices = new ScenePointIndices(3, [2, 0, 1]), Attributes = [stream], PrimaryColorAttributeIndex = 0
        };
        var missing = new ScenePrimitive("unmapped", Vertices(), [0, 1, 2])
            { Attributes = [stream], PrimaryColorAttributeIndex = 0 };

        SceneValidation.ValidateStructure(Document(valid), TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(missing), TestContext.Current.CancellationToken));
    }

    /// <summary>Tuple access retains owned source bytes, skips trailing padding and checks both ends of the tuple domain.</summary>
    [Fact]
    public void TupleAccessIsReadOnlyBoundedAndExcludesPadding()
    {
        byte[] bytes = [1, 2, 3, 99, 98, 4, 5, 6, 97, 96];
        var stream = new SceneAttributeStream("color", "arbitrary", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 3, 2, bytes, true, byteStride: 5);
        bytes[5] = 200;

        Assert.Equal(new byte[] { 1, 2, 3 }, stream.GetTupleBytes(0).ToArray());
        Assert.Equal(new byte[] { 4, 5, 6 }, stream.GetTupleBytes(1).ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => { stream.GetTupleBytes(-1); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { stream.GetTupleBytes(2); });
    }

    /// <summary>The optional binding leaves existing source-free primitive validation and encoding behavior unchanged.</summary>
    [Fact]
    public void LegacyPrimitiveKeepsNullPrimaryBinding()
    {
        var primitive = new ScenePrimitive("legacy", Vertices(), [0, 1, 2],
            colorEncoding: SceneColorEncoding.UnsignedByteNormalized);
        Assert.Null(primitive.PrimaryColorAttributeIndex);
        SceneValidation.Validate(Document(primitive), TestContext.Current.CancellationToken);
    }

    /// <summary>Creates one well-formed normalized RGBA stream with intentionally uninformative duplicate labels.</summary>
    /// <param name="domain">The explicit vertex or point tuple domain.</param>
    /// <returns>An immutable three-tuple stream whose interpretation is selected by ordinal.</returns>
    private static SceneAttributeStream Attribute(SceneAttributeDomain domain = SceneAttributeDomain.Vertex)
    {
        return new SceneAttributeStream("duplicate", "arbitrary", domain, SceneAttributeComponentType.UInt8, 4, 3,
            new byte[12], true, SceneColorSpace.Srgb);
    }

    /// <summary>Supplies one complete triangle with unit normals and ordinary legacy linear colors.</summary>
    /// <returns>Three independent source vertices.</returns>
    private static SceneVertex[] Vertices()
    {
        return
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
    }

    /// <summary>Places one source primitive in an otherwise valid indexed document for structural and legacy validation.</summary>
    /// <param name="primitive">The exact source primitive under test.</param>
    /// <returns>A complete single-mesh document without game-specific records.</returns>
    private static ModelDocument Document(ScenePrimitive primitive)
    {
        return new ModelDocument("synthetic", "color binding", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])]);
    }
}
