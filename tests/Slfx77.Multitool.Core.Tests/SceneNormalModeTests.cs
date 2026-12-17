using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicit surface-derived shading without weakening the authored vertex-normal contract.</summary>
public sealed class SceneNormalModeTests
{
    /// <summary>Existing callers continue to require authored unit normals, while flat primitives accept finite placeholders.</summary>
    [Fact]
    public void DefaultModeRetainsAuthoredNormalValidation()
    {
        var authored = Primitive(Vector3.UnitZ);
        Assert.Equal(SceneNormalMode.Vertex, authored.NormalMode);
        SceneValidation.Validate(Document(authored), TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Document(Primitive(Vector3.Zero)),
            TestContext.Current.CancellationToken));
        SceneValidation.Validate(Document(Primitive(Vector3.Zero, SceneNormalMode.Flat)),
            TestContext.Current.CancellationToken);
        SceneValidation.Validate(Document(Primitive(new Vector3(2, 3, 4), SceneNormalMode.Flat)),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Flat shading never admits nonfinite storage or unknown normal policies.</summary>
    [Fact]
    public void FlatModeRetainsFiniteStorageAndEnumValidation()
    {
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(Primitive(new Vector3(float.NaN, 0, 0), SceneNormalMode.Flat)),
            TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(Primitive(Vector3.UnitZ, (SceneNormalMode)int.MaxValue)), TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     A flat primitive cannot carry normal morph deltas without an authored base domain that interchange can
    ///     preserve.
    /// </summary>
    [Fact]
    public void FlatNormalMorphDeltasAreRejectedRatherThanSilentlyDropped()
    {
        var primitive = Primitive(Vector3.Zero, SceneNormalMode.Flat,
            [new SceneMorphTarget("invalid", new Vector3[3], new Vector3[3])]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(primitive), TestContext.Current.CancellationToken));
    }

    /// <summary>Completing mesh-wide target ordinals retains flat shading, exact topology and ignored authored tangents.</summary>
    [Fact]
    public void MorphDomainCompletionRetainsTheNormalModeAndAllSourceBuffers()
    {
        var flat = Primitive(Vector3.Zero, SceneNormalMode.Flat);
        var full = Primitive(Vector3.UnitZ, morphs: [new SceneMorphTarget("target", new Vector3[3])]);
        var result = SceneMorphDomains.CompleteTrailingTargets(new SceneMesh("mixed", [flat, full]),
            TestContext.Current.CancellationToken);
        var completed = result.Primitives[0];
        Assert.NotSame(flat, completed);
        Assert.Equal(SceneNormalMode.Flat, completed.NormalMode);
        Assert.Same(flat.Vertices, completed.Vertices);
        Assert.Same(flat.Indices, completed.Indices);
        Assert.Same(flat.Tangents, completed.Tangents);
        Assert.Null(Assert.Single(completed.MorphTargets).NormalDeltas);
        SceneValidation.Validate(Document(completed), TestContext.Current.CancellationToken);
    }

    /// <summary>Creates immutable geometry with explicit normal storage and a valid retained tangent basis.</summary>
    /// <param name="normal">Stored direction or flat-shading placeholder.</param>
    /// <param name="mode">The requested shading policy; omitted to exercise the compatibility default.</param>
    /// <param name="morphs">Optional ordered target domain.</param>
    /// <returns>One primitive retaining its authored source vertex order.</returns>
    private static ScenePrimitive Primitive(Vector3 normal, SceneNormalMode mode = SceneNormalMode.Vertex,
        IEnumerable<SceneMorphTarget>? morphs = null)
    {
        return new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, normal, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, normal, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, normal, Vector4.One, Vector2.UnitY)
            ], [2, 0, 1], morphTargets: morphs,
            tangents: new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, -1), 3)), normalMode: mode);
    }

    /// <summary>Places one supplied primitive in a minimal complete scene for actual cross-reference validation.</summary>
    /// <param name="primitive">The immutable geometry being checked.</param>
    /// <returns>A document with one root placement and no unrelated material requirements.</returns>
    private static ModelDocument Document(ScenePrimitive primitive)
    {
        return new ModelDocument("fixture", "normal-mode",
            [new SceneDefinition("scene", [0])], [new SceneNode("placement", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])]);
    }
}
