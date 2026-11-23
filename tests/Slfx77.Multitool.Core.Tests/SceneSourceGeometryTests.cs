using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks original polygon, point and attribute identity through the structural and legacy boundaries.</summary>
public sealed class SceneSourceGeometryTests
{
    private static readonly int[] TriangleIndices = [0, 1, 2];
    private static readonly int[] SparsePointIndices = [1, 3, 4];

    /// <summary>Each source stream keeps its own explicit domain, including unused points and duplicate names.</summary>
    [Fact]
    public void SourceDomainsAndImmutableListsRemainIndependent()
    {
        var face = new SceneFaceList([3, 3], [0, 1, 2, 2, 1, 0]);
        var points = new ScenePointIndices(5, SparsePointIndices);
        SceneAttributeStream[] streams =
        [
            Attribute(SceneAttributeDomain.Vertex, 3), Attribute(SceneAttributeDomain.Point, 5),
            Attribute(SceneAttributeDomain.Face, 2), Attribute(SceneAttributeDomain.FaceCorner, 6)
        ];
        var original = streams[0];
        var primitive = new ScenePrimitive("source", Vertices(), TriangleIndices)
        {
            Faces = face,
            PointIndices = points,
            Attributes = streams,
            NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
        };
        streams[0] = Attribute(SceneAttributeDomain.Vertex, 1);
        Assert.Same(original, primitive.Attributes[0]);
        Assert.Equal(4, primitive.Attributes.Count);
        Assert.Equal(2, primitive.Faces.FaceCount);
        Assert.Equal(5, primitive.PointIndices.PointCount);
        Assert.Equal(TriangleIndices, primitive.Indices);
        SceneValidation.ValidateStructure(Document(primitive), TestContext.Current.CancellationToken);
        Assert.Throws<NotSupportedException>(() => ((IList<SceneAttributeStream>)primitive.Attributes)[0] = streams[0]);
    }

    /// <summary>No source field silently passes through a triangle-only writer or pose evaluator.</summary>
    /// <param name="field">The exact source form requiring explicit lowering.</param>
    [Theory]
    [InlineData("faces")]
    [InlineData("points")]
    [InlineData("attributes")]
    [InlineData("purpose")]
    [InlineData("normal-provenance")]
    public void LegacyConsumersRejectUnloweredSourceGeometry(string field)
    {
        var primitive = new ScenePrimitive("source", Vertices(), TriangleIndices)
        {
            Faces = field == "faces" ? new SceneFaceList([3], TriangleIndices) : null,
            PointIndices = field == "points" ? new ScenePointIndices(3, TriangleIndices) : null,
            Attributes = field == "attributes" ? [Attribute(SceneAttributeDomain.Vertex, 3)] : [],
            Purpose = field == "purpose" ? ScenePrimitivePurpose.Collision : ScenePrimitivePurpose.Render,
            NormalProvenance = field == "normal-provenance"
                ? new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
                : null
        };
        var document = Document(primitive);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new ScenePoseEvaluator(document, TestContext.Current.CancellationToken));
    }

    /// <summary>A stream cannot infer missing domains or conceal mismatched tuple counts.</summary>
    /// <param name="domain">The declared source element domain.</param>
    [Theory]
    [InlineData(SceneAttributeDomain.Vertex)]
    [InlineData(SceneAttributeDomain.Point)]
    [InlineData(SceneAttributeDomain.Face)]
    [InlineData(SceneAttributeDomain.FaceCorner)]
    public void AttributeCountsRequireAnExplicitMatchingDomain(SceneAttributeDomain domain)
    {
        var missing = new ScenePrimitive("missing", Vertices(), TriangleIndices)
            { Attributes = [Attribute(domain, 2)] };
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(missing), TestContext.Current.CancellationToken));
        var mismatch = new ScenePrimitive("mismatch", Vertices(), TriangleIndices)
        {
            Faces = new SceneFaceList([3], TriangleIndices),
            PointIndices = new ScenePointIndices(3, TriangleIndices),
            Attributes = [Attribute(domain, 2)]
        };
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(mismatch), TestContext.Current.CancellationToken));
    }

    /// <summary>Face indices, parallel point mappings and aliased point positions are checked without rewriting them.</summary>
    [Fact]
    public void MalformedTopologyAndPointMappingsAreRejected()
    {
        ScenePrimitive[] invalid =
        [
            new("face", Vertices(), TriangleIndices) { Faces = new SceneFaceList([3], [0, 1, 3]) },
            new("points", Vertices(), TriangleIndices) { PointIndices = new ScenePointIndices(3, [0, 1]) },
            new("alias", Vertices(), TriangleIndices) { PointIndices = new ScenePointIndices(3, [0, 0, 1]) },
            new("purpose", Vertices(), TriangleIndices) { Purpose = (ScenePrimitivePurpose)int.MaxValue },
            new("normal", Vertices(), TriangleIndices)
                { NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Flat) }
        ];
        foreach (var primitive in invalid)
        {
            Assert.Throws<InvalidDataException>(() =>
                SceneValidation.ValidateStructure(Document(primitive), TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Point storage owns caller values and retains sparse identities without allocating the point domain.</summary>
    [Fact]
    public void PointIdentityIsBoundedAndDoesNotWeldCoincidentVertices()
    {
        int[] ids = [1, 3, int.MaxValue - 1];
        var points = new ScenePointIndices(int.MaxValue, ids, 3);
        ids[0] = 0;
        Assert.Equal(1, points.Values[0]);
        Assert.Equal(int.MaxValue, points.PointCount);
        Assert.Throws<NotSupportedException>(() => ((IList<int>)points.Values)[0] = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePointIndices(3, [-1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePointIndices(3, [3]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePointIndices(3, TriangleIndices, 2));
        var vertices = Vertices();
        vertices[1] = vertices[0] with { TexCoord = Vector2.One };
        var primitive = new ScenePrimitive("seam", vertices, TriangleIndices)
            { PointIndices = new ScenePointIndices(2, [0, 0, 1]) };
        SceneValidation.ValidateStructure(Document(primitive), TestContext.Current.CancellationToken);
        Assert.Equal(3, primitive.Vertices.Count);
        Assert.NotEqual(primitive.Vertices[0].TexCoord, primitive.Vertices[1].TexCoord);
    }

    /// <summary>Point and attribute collection limits stop lazy producers and dispose their iterators on failure.</summary>
    [Fact]
    public void BoundedCopiesRetireSourceEnumerators()
    {
        var pointDisposed = false;
        var pointReads = 0;
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePointIndices(1,
            RepeatedPoints(() => pointReads++, () => pointDisposed = true), 2));
        Assert.Equal(3, pointReads);
        Assert.True(pointDisposed);
        var stream = Attribute(SceneAttributeDomain.Vertex, 3);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePrimitive("too many", Vertices(), TriangleIndices)
            { Attributes = Enumerable.Repeat(stream, 257).ToArray() });
        Assert.Throws<ArgumentException>(() => new ScenePrimitive("null", Vertices(), TriangleIndices)
            { Attributes = [null!] });
    }

    /// <summary>Source colors, lengths and tangent values remain exact while legacy range checks stay in force.</summary>
    /// <param name="field">The finite source value that needs interpretation before legacy use.</param>
    [Theory]
    [InlineData("color")]
    [InlineData("normal")]
    [InlineData("tangent")]
    public void SourceNumericValuesAreNotClampedOrNormalized(string field)
    {
        var vertices = Vertices();
        vertices[0] = field switch
        {
            "color" => vertices[0] with { Color = new Vector4(2, -1, .5f, 3) },
            "normal" => vertices[0] with { Normal = Vector3.UnitZ * 2 },
            _ => vertices[0]
        };
        var tangents = field == "tangent" ? new SceneTangents(Enumerable.Repeat(new Vector4(2, 0, 0, .5f), 3)) : null;
        var primitive = new ScenePrimitive("source", vertices, TriangleIndices, tangents: tangents);
        var document = Document(primitive);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Equal(vertices[0], primitive.Vertices[0]);
        Assert.Same(tangents, primitive.Tangents);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new ScenePoseEvaluator(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Structural validation still rejects nonfinite vertex values and observes cancellation before traversal.</summary>
    [Fact]
    public void SourceNumericFinitenessAndCancellationRemainRequired()
    {
        var vertices = Vertices();
        vertices[0] = vertices[0] with { Color = new Vector4(float.NaN, 0, 0, 1) };
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(
            Document(new ScenePrimitive("bad", vertices, TriangleIndices)),
            TestContext.Current.CancellationToken));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneValidation.ValidateStructure(Document(new ScenePrimitive("valid", Vertices(), TriangleIndices)),
                canceled.Token));
    }

    /// <summary>Typed float components must be finite even though storage preserves exact NaN payloads and padding.</summary>
    [Fact]
    public void FloatingAttributesAreValidatedWithoutInterpretingPadding()
    {
        byte[] bytes = [0, 0, 0x80, 0x3f, 0x45, 0x23, 0xa1, 0x7f];
        var padded = new SceneAttributeStream("opaque padding", "source.scalar", SceneAttributeDomain.Face,
            SceneAttributeComponentType.Float32, 1, 1, bytes, byteStride: 8);
        var valid = new ScenePrimitive("valid", Vertices(), TriangleIndices)
            { Faces = new SceneFaceList([3], TriangleIndices), Attributes = [padded] };
        SceneValidation.ValidateStructure(Document(valid), TestContext.Current.CancellationToken);
        var nan = new SceneAttributeStream("nan", "source.scalar", SceneAttributeDomain.Face,
            SceneAttributeComponentType.Float32, 1, 1, bytes.AsSpan(4));
        var invalid = new ScenePrimitive("invalid", Vertices(), TriangleIndices)
            { Faces = new SceneFaceList([3], TriangleIndices), Attributes = [nan] };
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(invalid), TestContext.Current.CancellationToken));
        Assert.Equal(bytes.AsSpan(4).ToArray(), nan.CopyContent());
    }

    /// <summary>Normal recipes are explicit, compatible with shading mode, and never inferred from directions.</summary>
    [Fact]
    public void NormalProvenanceRequiresAnApplicableRecipe()
    {
        Assert.ThrowsAny<ArgumentException>(() => new SceneNormalProvenance(SceneNormalProvenanceKind.DerivedSmooth));
        Assert.Throws<ArgumentException>(() => new SceneNormalProvenance(SceneNormalProvenanceKind.Authored, "newell"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneNormalProvenance((SceneNormalProvenanceKind)99));
        var smooth = new SceneNormalProvenance(SceneNormalProvenanceKind.DerivedSmooth, "newell");
        var primitive = new ScenePrimitive("smooth", Vertices(), TriangleIndices) { NormalProvenance = smooth };
        SceneValidation.ValidateStructure(Document(primitive), TestContext.Current.CancellationToken);
        Assert.Equal("newell", primitive.NormalProvenance.RuleId);
        var flat = new ScenePrimitive("flat", Vertices(), TriangleIndices, normalMode: SceneNormalMode.Flat)
            { NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Flat) };
        SceneValidation.ValidateStructure(Document(flat), TestContext.Current.CancellationToken);
    }

    /// <summary>Completing a morph domain preserves every source geometry field while sharing owned buffers.</summary>
    [Fact]
    public void MorphCompletionRetainsExactSourceGeometry()
    {
        var shorter = new ScenePrimitive("short", Vertices(), TriangleIndices)
        {
            Faces = new SceneFaceList([3], TriangleIndices), PointIndices = new ScenePointIndices(3, TriangleIndices),
            Attributes = [Attribute(SceneAttributeDomain.Vertex, 3)], Purpose = ScenePrimitivePurpose.Helper,
            NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
        };
        var full = new ScenePrimitive("full", Vertices(), TriangleIndices,
            morphTargets: [new SceneMorphTarget("target", Enumerable.Repeat(Vector3.Zero, 3))]);
        var completed = SceneMorphDomains.CompleteTrailingTargets(new SceneMesh("mesh", [shorter, full]),
            TestContext.Current.CancellationToken);
        var copied = completed.Primitives[0];
        Assert.Same(shorter.Faces, copied.Faces);
        Assert.Same(shorter.PointIndices, copied.PointIndices);
        Assert.Same(shorter.Attributes, copied.Attributes);
        Assert.Same(shorter.NormalProvenance, copied.NormalProvenance);
        Assert.Equal(shorter.Purpose, copied.Purpose);
        Assert.Single(copied.MorphTargets);
        SceneValidation.ValidateStructure(Document(copied), TestContext.Current.CancellationToken);
    }

    /// <summary>The unchanged constructor and default interpretation remain valid for existing consumers.</summary>
    [Fact]
    public void LegacyDefaultsRemainAdmitted()
    {
        var primitive = new ScenePrimitive("legacy", Vertices(), TriangleIndices);
        Assert.Null(primitive.Faces);
        Assert.Null(primitive.PointIndices);
        Assert.Empty(primitive.Attributes);
        Assert.Null(primitive.NormalProvenance);
        Assert.Equal(ScenePrimitivePurpose.Render, primitive.Purpose);
        SceneValidation.Validate(Document(primitive), TestContext.Current.CancellationToken);
    }

    /// <summary>Creates opaque byte tuples without assigning semantic meaning to a duplicate label.</summary>
    /// <param name="domain">The element domain checked by primitive validation.</param>
    /// <param name="count">The explicit tuple count.</param>
    /// <returns>An owned stream with exactly one byte per element.</returns>
    private static SceneAttributeStream Attribute(SceneAttributeDomain domain, int count)
    {
        return new SceneAttributeStream("same label", "source.value", domain, SceneAttributeComponentType.UInt8, 1,
            count, new byte[count]);
    }

    /// <summary>Produces an unbounded point sequence while observing every read and final iterator disposal.</summary>
    /// <param name="onRead">Records each requested point.</param>
    /// <param name="onDispose">Records retirement after the bounded constructor rejects the producer.</param>
    /// <returns>A lazy stream of valid zero point indices.</returns>
    private static IEnumerable<int> RepeatedPoints(Action onRead, Action onDispose)
    {
        try
        {
            while (true)
            {
                onRead();
                yield return 0;
            }
        }
        finally
        {
            onDispose();
        }
    }

    /// <summary>Creates a complete finite triangle with portable default colors and normals.</summary>
    /// <returns>Three independent source-ordered vertices.</returns>
    private static SceneVertex[] Vertices()
    {
        return
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
    }

    /// <summary>Places one primitive in an otherwise empty valid document.</summary>
    /// <param name="primitive">The source geometry to validate.</param>
    /// <returns>A complete indexed model with no material or image interpretation.</returns>
    private static ModelDocument Document(ScenePrimitive primitive)
    {
        return new ModelDocument("fixture", "source", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])], [], [], []);
    }
}
