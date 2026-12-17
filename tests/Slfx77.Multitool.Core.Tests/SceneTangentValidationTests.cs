using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises the authored tangent basis independently of any output encoder.</summary>
/// <remarks>
///     The tangent channel exists so a source that authors a basis keeps exactly that basis instead of
///     having a consumer rebuild a different one from UVs. These cases pin the domains that make that claim
///     true: a tangent per vertex, unit directions, and the glTF handedness convention in w.
/// </remarks>
public sealed class SceneTangentValidationTests
{
    /// <summary>No malformed tangent buffer is repaired by renormalizing, padding or dropping a vertex.</summary>
    [Theory]
    [InlineData("short-buffer")]
    [InlineData("long-buffer")]
    [InlineData("nan-direction")]
    [InlineData("infinite-direction")]
    [InlineData("nan-handedness")]
    [InlineData("zero-direction")]
    [InlineData("unnormalized-direction")]
    [InlineData("zero-handedness")]
    [InlineData("scaled-handedness")]
    [InlineData("negated-nonunit-handedness")]
    public void InvalidTangentDomainsFailWithoutChangingAuthoredBuffers(string fault)
    {
        Vector4[] values =
        [
            new(1, 0, 0, 1),
            new(1, 0, 0, -1),
            new(0, 1, 0, 1)
        ];
        values = fault switch
        {
            "short-buffer" => values[..2],
            "long-buffer" => [.. values, new Vector4(0, 0, 1, 1)],
            "nan-direction" => [new Vector4(float.NaN, 0, 0, 1), values[1], values[2]],
            "infinite-direction" => [new Vector4(float.PositiveInfinity, 0, 0, 1), values[1], values[2]],
            "nan-handedness" => [new Vector4(1, 0, 0, float.NaN), values[1], values[2]],
            "zero-direction" => [new Vector4(0, 0, 0, 1), values[1], values[2]],
            "unnormalized-direction" => [new Vector4(2, 0, 0, 1), values[1], values[2]],
            "zero-handedness" => [new Vector4(1, 0, 0, 0), values[1], values[2]],
            "scaled-handedness" => [new Vector4(1, 0, 0, 2), values[1], values[2]],
            "negated-nonunit-handedness" => [new Vector4(1, 0, 0, -0.5f), values[1], values[2]],
            _ => values
        };
        var authored = (Vector4[])values.Clone();
        var tangents = new SceneTangents(values);
        var scene = Document(tangents);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(scene, TestContext.Current.CancellationToken));
        Assert.Equal(authored, tangents.Values);
    }

    /// <summary>A source that authors no basis stays valid and reports no tangents rather than a derived one.</summary>
    [Fact]
    public void AbsentTangentsRemainAbsentRatherThanDerived()
    {
        var scene = Document(null);
        SceneValidation.Validate(scene, TestContext.Current.CancellationToken);
        Assert.Null(scene.Meshes[0].Primitives[0].Tangents);
    }

    /// <summary>Both handedness signs are authored values, not a normalization the model may choose.</summary>
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void BothHandednessSignsSurviveValidationExactly(float handedness)
    {
        Vector4[] values =
        [
            new(1, 0, 0, handedness),
            new(1, 0, 0, handedness),
            new(1, 0, 0, handedness)
        ];
        var tangents = new SceneTangents(values);
        var scene = Document(tangents);
        SceneValidation.Validate(scene, TestContext.Current.CancellationToken);
        Assert.All(scene.Meshes[0].Primitives[0].Tangents!.Values,
            tangent => Assert.Equal(handedness, tangent.W));
    }

    /// <summary>The buffer is copied at construction, so a later caller mutation cannot reach the document.</summary>
    [Fact]
    public void AuthoredBufferIsOwnedAtConstruction()
    {
        Vector4[] values = [new(1, 0, 0, 1), new(1, 0, 0, 1), new(1, 0, 0, 1)];
        var tangents = new SceneTangents(values);
        values[0] = new Vector4(0, 0, 1, -1);
        var scene = Document(tangents);
        SceneValidation.Validate(scene, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector4(1, 0, 0, 1), tangents.Values[0]);
    }

    /// <summary>A direction at the edge of the normal tolerance is accepted rather than rescaled.</summary>
    /// <remarks>
    ///     Mirrors the vertex-normal rule exactly: single-precision roundoff passes, authored
    ///     data is never rewritten, and a direction outside the tolerance fails instead of being fixed.
    /// </remarks>
    [Theory]
    [InlineData(0.00004f, false)]
    [InlineData(0.001f, true)]
    public void UnitToleranceMatchesTheVertexNormalRule(float excess, bool shouldFail)
    {
        var length = MathF.Sqrt(1 + excess);
        Vector4[] values =
        [
            new(length, 0, 0, 1),
            new(1, 0, 0, 1),
            new(1, 0, 0, 1)
        ];
        var scene = Document(new SceneTangents(values));
        if (shouldFail)
        {
            Assert.Throws<InvalidDataException>(() =>
                SceneValidation.Validate(scene, TestContext.Current.CancellationToken));
            return;
        }

        SceneValidation.Validate(scene, TestContext.Current.CancellationToken);
        Assert.Equal(length, scene.Meshes[0].Primitives[0].Tangents!.Values[0].X);
    }

    /// <summary>Wraps the tangent fixture triangle in a one-scene, one-node model.</summary>
    /// <param name="tangents">The optional tangent declaration passed to the primitive.</param>
    /// <returns>The model to validate without modifying the supplied tangent values.</returns>
    private static ModelDocument Document(SceneTangents? tangents)
    {
        return new ModelDocument("fixture", "tangents", [new SceneDefinition("scene", [0])],
            [new SceneNode("instance", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [Triangle(tangents)])]);
    }

    /// <summary>
    ///     Creates an XY triangle with unit-Z normals, white vertex colors, UV coordinates and the supplied optional
    ///     tangents.
    /// </summary>
    /// <param name="tangents">The tangent data being admitted or refused.</param>
    /// <returns>The triangle primitive with fixed geometry and source tangent declaration.</returns>
    private static ScenePrimitive Triangle(SceneTangents? tangents)
    {
        return new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2],
            tangents: tangents);
    }
}
