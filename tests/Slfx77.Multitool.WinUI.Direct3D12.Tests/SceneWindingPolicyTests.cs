// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>
///     Checks reflected presentation, source front-face policy and final-world inspection filters independently of a
///     GPU.
/// </summary>
public sealed class SceneWindingPolicyTests
{
    /// <summary>Facing reflections compose with pre-facing reflection instead of ignoring either or counting both twice.</summary>
    /// <param name="poseReflection">Whether the pre-facing transform reverses orientation.</param>
    /// <param name="facingReflection">Whether presentation reverses orientation.</param>
    /// <param name="expected">The final geometric orientation.</param>
    [Theory]
    [InlineData(false, false, 1)]
    [InlineData(false, true, -1)]
    [InlineData(true, false, -1)]
    [InlineData(true, true, 1)]
    public void RigidSignIncludesThePresentationCorrection(bool poseReflection, bool facingReflection, int expected)
    {
        var pose = Matrix4x4.CreateScale(poseReflection ? -2 : 2, 3, 4) * Matrix4x4.CreateRotationY(.7f);
        var correction = Matrix4x4.CreateScale(facingReflection ? -1 : 1, 1, 1) *
                         Matrix4x4.CreateRotationX(.4f) * Matrix4x4.CreateTranslation(8, 9, 10);
        var sign = SceneWindingPolicy.RigidSign(pose, correction);
        Assert.Equal(expected, sign);
        Assert.Equal(expected < 0, SceneWindingPolicy.CompensatesReflection(null, false, sign));
        Assert.Equal(expected < 0,
            SceneWindingPolicy.CompensatesReflection(new SceneReflectedFaces(SceneReflectedFaceRule.AuthoredFront),
                false, sign));
        Assert.False(
            SceneWindingPolicy.CompensatesReflection(new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding),
                false, sign));
        Assert.Equal(expected < 0, SceneWindingPolicy.CompensatesReflection(null, false, sign, true));
        Assert.Equal(expected < 0, SceneWindingPolicy.CompensatesReflection(
            new SceneReflectedFaces(SceneReflectedFaceRule.AuthoredFront),
            false, sign, true));
        Assert.False(SceneWindingPolicy.CompensatesReflection(
            new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding),
            false, sign, true));
    }

    /// <summary>A determinant too small for float storage remains oriented, while exact singularity remains singular.</summary>
    [Fact]
    public void TinyRigidReflectionsAndSingularTransformsStayDistinct()
    {
        var tiny = Matrix4x4.CreateScale(-float.Epsilon, float.Epsilon, float.Epsilon);
        Assert.Equal(-1, SceneWindingPolicy.RigidSign(tiny, Matrix4x4.Identity));
        Assert.Equal(1, SceneWindingPolicy.RigidSign(tiny, Matrix4x4.CreateScale(-1, 1, 1)));
        var singular = SceneWindingPolicy.RigidSign(Matrix4x4.CreateScale(0, 1, 1), Matrix4x4.CreateScale(-1, 1, 1));
        Assert.Equal(0, singular);
        Assert.False(SceneWindingPolicy.CompensatesReflection(null, false, singular));
    }

    /// <summary>The shader query selects actual drawn front/back faces regardless of the source material's front convention.</summary>
    /// <param name="compensated">Whether the source rule inverted the pipeline's front convention.</param>
    /// <param name="drawnFront">Whether the final rasterized triangle is geometrically front-facing.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void InspectionFiltersUseFinalGeometryRatherThanTheSourceFrontConvention(bool compensated, bool drawnFront)
    {
        var shaderFront = drawnFront != compensated;
        foreach (var requested in Enum.GetValues<InspectionTriangleFaces>())
        {
            var filter = SceneWindingPolicy.RasterFaces(requested, compensated);
            var shaderAdmits = filter == InspectionTriangleFaces.Both ||
                               (filter == InspectionTriangleFaces.Front ? shaderFront : !shaderFront);
            var geometricAdmits = requested == InspectionTriangleFaces.Both ||
                                  (requested == InspectionTriangleFaces.Front ? drawnFront : !drawnFront);
            Assert.Equal(geometricAdmits, shaderAdmits);
        }
    }

    /// <summary>
    ///     Single-sided skinning retains its existing authored-front boundary; two-sided draws need no culling
    ///     compensation.
    /// </summary>
    [Fact]
    public void SkinnedWindingDoesNotInventPerTriangleOrientation()
    {
        Assert.False(SceneWindingPolicy.CompensatesReflection(null, true, -1));
        Assert.False(
            SceneWindingPolicy.CompensatesReflection(new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding), true,
                -1));
        Assert.Throws<NotSupportedException>(() =>
            SceneWindingPolicy.CompensatesReflection(new SceneReflectedFaces(SceneReflectedFaceRule.AuthoredFront),
                true, -1));
        Assert.Throws<NotSupportedException>(() =>
            SceneWindingPolicy.CompensatesReflection(new SceneReflectedFaces(SceneReflectedFaceRule.AuthoredFront),
                true, -1));
        Assert.False(SceneWindingPolicy.CompensatesReflection(null, true, -1, true));
        Assert.False(SceneWindingPolicy.CompensatesReflection(
            new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding),
            true, -1, true));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneWindingPolicy.RasterFaces((InspectionTriangleFaces)99, false));
    }

    /// <summary>Two-sided authored-front skins expose their final drawn side to both shading and front/back inspection.</summary>
    /// <param name="geometricSign">An instance-level orientation, which cannot describe every skin-deformed triangle.</param>
    /// <param name="drawnFront">The actual rasterized face of the selected deformed triangle.</param>
    [Theory]
    [InlineData(-1, false)]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void TwoSidedSkinsKeepInspectionOnFinalGeometricFaces(int geometricSign, bool drawnFront)
    {
        var compensated = SceneWindingPolicy.CompensatesReflection(
            new SceneReflectedFaces(SceneReflectedFaceRule.AuthoredFront),
            true, geometricSign, true);

        Assert.False(compensated);
        var shaderFront = drawnFront != compensated;
        Assert.Equal(drawnFront, shaderFront);
        foreach (var requested in Enum.GetValues<InspectionTriangleFaces>())
        {
            var filter = SceneWindingPolicy.RasterFaces(requested, compensated);
            Assert.Equal(requested, filter);
            var shaderAdmits = filter == InspectionTriangleFaces.Both ||
                               (filter == InspectionTriangleFaces.Front ? shaderFront : !shaderFront);
            var geometricAdmits = requested == InspectionTriangleFaces.Both ||
                                  (requested == InspectionTriangleFaces.Front ? drawnFront : !drawnFront);
            Assert.Equal(geometricAdmits, shaderAdmits);
        }
    }
}
