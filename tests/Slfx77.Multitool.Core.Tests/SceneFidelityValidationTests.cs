using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises indexed skin and animation domains independently of any output encoder.</summary>
public sealed class SceneFidelityValidationTests
{
    /// <summary>No malformed skin is repaired by clamping, renormalizing or dropping a joint.</summary>
    [Theory]
    [InlineData("sum")]
    [InlineData("negative-weight")]
    [InlineData("nan-weight")]
    [InlineData("duplicate-weighted-joint")]
    [InlineData("zero-weight-out-of-domain")]
    [InlineData("negative-joint")]
    [InlineData("short-buffer")]
    [InlineData("zero-stride")]
    [InlineData("missing-bind")]
    [InlineData("duplicate-palette-node")]
    [InlineData("bad-palette-node")]
    [InlineData("wrong-skeleton-root")]
    [InlineData("joints-outside-scene")]
    public void InvalidSkinDomainsFailWithoutChangingAuthoredBuffers(string fault)
    {
        int[] joints = [0, 1, 0, 1, 0, 1];
        float[] weights = [.25f, .75f, .25f, .75f, .25f, .75f];
        if (fault == "sum")
        {
            weights[0] = .5f;
        }

        if (fault == "negative-weight")
        {
            weights[0] = -.25f;
        }

        if (fault == "nan-weight")
        {
            weights[0] = float.NaN;
        }

        if (fault == "duplicate-weighted-joint")
        {
            joints[1] = 0;
        }

        if (fault == "zero-weight-out-of-domain")
        {
            joints[0] = 2;
            weights[0] = 0;
            weights[1] = 1;
        }

        if (fault == "negative-joint")
        {
            joints[0] = -1;
        }

        var influences = new SceneSkinInfluences(fault == "zero-stride" ? 0 : 2,
            fault == "short-buffer" ? joints[..5] : joints, weights);
        int[] palette = fault switch { "duplicate-palette-node" => [0, 0], "bad-palette-node" => [0, 99], _ => [1, 0] };
        Matrix4x4[] binds = fault == "missing-bind" ? [Matrix4x4.Identity] : [Matrix4x4.Identity, Matrix4x4.Identity];
        var skin = new SceneSkin("duplicate", palette, binds, fault == "wrong-skeleton-root" ? 0 : 2);
        int[] roots = fault == "joints-outside-scene" ? [3] : [2, 3];
        var scene = new ModelDocument("fixture", "invalid-skin", [new SceneDefinition("scene", roots)],
            [
                new SceneNode("duplicate", Matrix4x4.Identity), new SceneNode("duplicate", Matrix4x4.Identity),
                new SceneNode("armature", Matrix4x4.Identity, [0, 1]),
                new SceneNode("instance", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("mesh", [Triangle(influences)])], skins: [skin]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(scene, TestContext.Current.CancellationToken));
        Assert.Equal(weights, influences.Weights);
        Assert.Equal(palette, skin.JointNodeIndices);
    }

    /// <summary>A valid two-joint palette is deliberately reversed relative to scene node order.</summary>
    [Fact]
    public void SkinOwnsAuthoredOrderAndAllowsDuplicateDisplayNames()
    {
        int[] palette = [1, 0];
        Matrix4x4[] binds = [Matrix4x4.CreateTranslation(-7, 0, 0), Matrix4x4.Identity];
        int[] joints = [0, 1, 0, 1, 0, 1];
        float[] weights = [.25f, .75f, .25f, .75f, .25f, .75f];
        var skin = new SceneSkin("same", palette, binds, 2);
        var influences = new SceneSkinInfluences(2, joints, weights);
        palette[0] = 99;
        binds[0] = Matrix4x4.Identity;
        joints[0] = 99;
        weights[0] = 99;
        var scene = new ModelDocument("fixture", "owned", [new SceneDefinition("same", [2, 3])],
            [
                new SceneNode("same", Matrix4x4.Identity), new SceneNode("same", Matrix4x4.Identity),
                new SceneNode("same", Matrix4x4.Identity, [0, 1]),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("same", [Triangle(influences)])], skins: [skin]);
        SceneValidation.Validate(scene, TestContext.Current.CancellationToken);
        Assert.Equal(1, skin.JointNodeIndices[0]);
        Assert.Equal(-7, skin.InverseBindMatrices[0].M41);
        Assert.Equal(0, influences.JointIndices[0]);
        Assert.Equal(.25f, influences.Weights[0]);
    }

    /// <summary>Conflicting targets and incomplete authored vectors never become a lossy fallback clip.</summary>
    [Theory]
    [InlineData("duplicate-component")]
    [InlineData("matrix-and-component")]
    [InlineData("duplicate-matrix")]
    [InlineData("matrix-only-base")]
    [InlineData("short-cubic")]
    [InlineData("nonunit-rotation")]
    [InlineData("invalid-target")]
    [InlineData("nan-tangent")]
    public void InvalidAnimationDomainsFailBeforeSampling(string fault)
    {
        var trs = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var node = fault == "matrix-only-base" ? new SceneNode("same", Matrix4x4.Identity) : new SceneNode("same", trs);
        var property = fault == "nonunit-rotation"
            ? SceneTransformProperty.Rotation
            : SceneTransformProperty.Translation;
        float[] values = fault == "nonunit-rotation" ? [0, 0, 0, 2, 0, 0, 0, 2] : [0, 0, 0, 2, 0, 0];
        var cubic = fault is "short-cubic" or "nan-tangent";
        if (fault == "nan-tangent")
        {
            values = new float[18];
            values[0] = float.NaN;
        }

        var track = new SceneTransformTrack(fault == "invalid-target" ? 99 : 0, property, [0, 2], values,
            cubic ? SceneInterpolation.CubicSpline : SceneInterpolation.Linear);
        var matrix = new SceneMatrixTrack(0, [0, 2], [Matrix4x4.Identity, Matrix4x4.Identity],
            SceneMatrixInterpolation.NextKey);
        SceneTransformTrack[] transforms = fault == "duplicate-component" ? [track, track] :
            fault == "duplicate-matrix" ? [] : [track];
        SceneMatrixTrack[] matrices = fault switch
        {
            "matrix-and-component" => [matrix], "duplicate-matrix" => [matrix, matrix], _ => []
        };
        var scene = new ModelDocument("fixture", "invalid-animation", [new SceneDefinition("scene", [0])], [node], [],
            animations: [new SceneAnimation("same", [], transformTracks: transforms, matrixTracks: matrices)]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(scene, TestContext.Current.CancellationToken));
    }

    /// <summary>Cubic quaternion tangents are derivatives, not rotations that must have unit length.</summary>
    [Fact]
    public void NonunitQuaternionTangentsRemainValidAuthoredDerivatives()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2],
        [
            0, 0, 4, 0, 0, 0, 0, 1, 0, 0, 2, 0,
            0, 0, -3, 0, 0, 0, 1, 0, 0, 0, 5, 0
        ], SceneInterpolation.CubicSpline);
        var scene = new ModelDocument("fixture", "tangents", [new SceneDefinition("scene", [0])],
            [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))], [],
            animations: [new SceneAnimation("same", [], transformTracks: [track])]);
        SceneValidation.Validate(scene, TestContext.Current.CancellationToken);
        Assert.Equal(4, track.Values[2]);
        Assert.Equal(-3, track.Values[14]);
    }

    /// <summary>Geometry is independent of the skin failures under test.</summary>
    private static ScenePrimitive Triangle(SceneSkinInfluences influences)
    {
        return new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], skinInfluences: influences);
    }
}
