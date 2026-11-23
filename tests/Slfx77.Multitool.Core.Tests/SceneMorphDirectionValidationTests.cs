using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks owned authored morph directions against their actual primitive domains.</summary>
public sealed class SceneMorphDirectionValidationTests
{
    /// <summary>Direction sequences are copied and legacy position-only construction keeps optional channels absent.</summary>
    [Fact]
    public void DirectionDeltasAreOwnedWithoutInventingMissingChannels()
    {
        Vector3[] normals = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
        Vector3[] tangents = [-Vector3.UnitX, -Vector3.UnitY, -Vector3.UnitZ];
        var target = new SceneMorphTarget("face", new Vector3[3], normals, tangents);
        normals[0] = Vector3.Zero;
        tangents[0] = Vector3.Zero;
        Assert.Equal(Vector3.UnitX, target.NormalDeltas![0]);
        Assert.Equal(-Vector3.UnitX, target.TangentDeltas![0]);
        SceneValidation.Validate(Document(target), TestContext.Current.CancellationToken);
        var legacy = new SceneMorphTarget("position", new Vector3[3]);
        Assert.Null(legacy.NormalDeltas);
        Assert.Null(legacy.TangentDeltas);
        SceneValidation.Validate(Document(legacy, false), TestContext.Current.CancellationToken);
    }

    /// <summary>Optional directions cannot have a different vertex count, nonfinite values or missing base tangent data.</summary>
    /// <param name="fault">The independently malformed source channel.</param>
    [Theory]
    [InlineData("normal-count")]
    [InlineData("normal-nonfinite")]
    [InlineData("tangent-count")]
    [InlineData("tangent-nonfinite")]
    [InlineData("missing-base")]
    public void InvalidDirectionDomainsAreRejected(string fault)
    {
        var normals = new Vector3[fault == "normal-count" ? 2 : 3];
        var tangents = new Vector3[fault == "tangent-count" ? 2 : 3];
        if (fault == "normal-nonfinite")
        {
            normals[1] = new Vector3(float.NaN, 0, 0);
        }

        if (fault == "tangent-nonfinite")
        {
            tangents[1] = new Vector3(0, float.PositiveInfinity, 0);
        }

        var target = new SceneMorphTarget("face", new Vector3[3], normals, tangents);
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(target, fault != "missing-base"), TestContext.Current.CancellationToken));
    }

    /// <summary>Creates a real triangle carrying the supplied authored target and optional base tangents.</summary>
    /// <param name="target">Owned source target under validation.</param>
    /// <param name="tangents">Whether the source authors a tangent basis.</param>
    /// <returns>A complete normalized document with one source target.</returns>
    private static ModelDocument Document(SceneMorphTarget target, bool tangents = true)
    {
        return new ModelDocument(
            "fixture", "directions", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                        [
                            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                        ], [0, 1, 2], morphTargets: [target],
                        tangents: tangents ? new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, 1), 3)) : null)
                ])
            ]);
    }
}
