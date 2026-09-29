// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks ideal billboard geometry independently of source mode numbers and destination renderer arithmetic.</summary>
public sealed class SceneBillboardEvaluatorTests
{
    /// <summary>Camera-plane framing replaces authored rotation but retains nonuniform scale and the sampled origin.</summary>
    [Fact]
    public void CameraPlanePreservesScaleAndTranslation()
    {
        var declaration = Billboard(SceneBillboardAim.CameraPlane, true, SceneBillboardRoll.Camera);
        var origin = new Vector3(10, 20, 30);
        var source = Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateRotationY(.7f) *
                     Matrix4x4.CreateTranslation(origin);
        var result = SceneBillboardEvaluator.Evaluate(declaration, source, Camera(new Vector3(10, 20, 40)));

        AssertVector(new Vector3(2, 0, 0), Vector3.TransformNormal(Vector3.UnitX, result));
        AssertVector(new Vector3(0, 3, 0), Vector3.TransformNormal(Vector3.UnitY, result));
        AssertVector(new Vector3(0, 0, 4), Vector3.TransformNormal(Vector3.UnitZ, result));
        Assert.Equal(origin, result.Translation);
        Assert.Equal(source,
            Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateRotationY(.7f) * Matrix4x4.CreateTranslation(origin));
    }

    /// <summary>NodeUp keeps animated node roll; CameraSwung keeps camera roll and discards that node rotation.</summary>
    [Fact]
    public void NodeUpAndSwungCameraUseDifferentRollReferences()
    {
        var source = Matrix4x4.CreateRotationZ(MathF.PI / 2);
        var camera = Camera(new Vector3(0, 0, 10));
        var node = SceneBillboardEvaluator.Evaluate(
            Billboard(SceneBillboardAim.CameraPosition, true, SceneBillboardRoll.NodeUp), source, camera);
        var swung = SceneBillboardEvaluator.Evaluate(
            Billboard(SceneBillboardAim.CameraPosition, true, SceneBillboardRoll.CameraSwung), source, camera);

        AssertVector(-Vector3.UnitX, Vector3.TransformNormal(Vector3.UnitY, node));
        AssertVector(Vector3.UnitY, Vector3.TransformNormal(Vector3.UnitY, swung));
        AssertVector(Vector3.UnitZ, Vector3.TransformNormal(Vector3.UnitZ, node));
        AssertVector(Vector3.UnitZ, Vector3.TransformNormal(Vector3.UnitZ, swung));
    }

    /// <summary>The camera basis swings by the shortest arc to an off-axis eye, without inheriting authored reflection.</summary>
    [Fact]
    public void SwungCameraFacesOffAxisPositionWithProperOrientation()
    {
        var result = SceneBillboardEvaluator.Evaluate(
            Billboard(SceneBillboardAim.CameraPosition, true, SceneBillboardRoll.CameraSwung),
            Matrix4x4.CreateScale(-2, 3, 4), Camera(new Vector3(10, 0, 0)));

        AssertVector(new Vector3(0, 0, -2), Vector3.TransformNormal(Vector3.UnitX, result));
        AssertVector(new Vector3(0, 3, 0), Vector3.TransformNormal(Vector3.UnitY, result));
        AssertVector(new Vector3(4, 0, 0), Vector3.TransformNormal(Vector3.UnitZ, result));
        Assert.True(result.GetDeterminant() > 0);
    }

    /// <summary>Minimum-arc rotation retains the handedness of a reflected orthogonal pre-facing transform.</summary>
    [Fact]
    public void MinimumArcRetainsReflectedOrientation()
    {
        var origin = new Vector3(1, 2, 3);
        var source = Matrix4x4.CreateScale(-2, 3, 4) * Matrix4x4.CreateTranslation(origin);
        var result = SceneBillboardEvaluator.Evaluate(Billboard(SceneBillboardAim.CameraPosition, false, null),
            source, Camera(origin + new Vector3(10, 0, 0)));

        AssertVector(new Vector3(0, 0, 2), Vector3.TransformNormal(Vector3.UnitX, result));
        AssertVector(new Vector3(0, 3, 0), Vector3.TransformNormal(Vector3.UnitY, result));
        AssertVector(new Vector3(4, 0, 0), Vector3.TransformNormal(Vector3.UnitZ, result));
        Assert.Equal(origin, result.Translation);
        Assert.True(result.GetDeterminant() < 0);
    }

    /// <summary>Node locks follow the sampled orientation while document locks replace it with a fixed document axis.</summary>
    [Fact]
    public void LockedAxisFrameDistinguishesAnimatedNodeFromDocument()
    {
        var node = new SceneBillboard(SceneBillboardAim.CameraPosition, Vector3.UnitY, false, Vector3.Zero,
            Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, null, SceneBillboardAxisFrame.Node);
        var document = new SceneBillboard(SceneBillboardAim.CameraPosition, Vector3.UnitY, true, Vector3.Zero,
            Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, null, SceneBillboardAxisFrame.Document);
        var source = Matrix4x4.CreateRotationZ(MathF.PI / 2);
        var camera = Camera(new Vector3(10, 10, 10));
        var nodeResult = SceneBillboardEvaluator.Evaluate(node, source, camera);
        var documentResult = SceneBillboardEvaluator.Evaluate(document, source, camera);
        var diagonal = MathF.Sqrt(.5f);

        AssertVector(-Vector3.UnitX, Vector3.TransformNormal(Vector3.UnitY, nodeResult));
        AssertVector(new Vector3(0, diagonal, diagonal), Vector3.TransformNormal(Vector3.UnitZ, nodeResult));
        AssertVector(Vector3.UnitY, Vector3.TransformNormal(Vector3.UnitY, documentResult));
        AssertVector(new Vector3(diagonal, 0, diagonal), Vector3.TransformNormal(Vector3.UnitZ, documentResult));
    }

    /// <summary>A local reflection follows facing, preserving each scale magnitude and placing the local pivot at its anchor.</summary>
    [Fact]
    public void ReflectionPivotAndAnchorComposeInNodeCoordinates()
    {
        var pivot = new Vector3(1, 2, 3);
        var anchor = new Vector3(5, 6, 7);
        var origin = new Vector3(10, 20, 30);
        var declaration = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, pivot, anchor, null,
            Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null, new Vector3(7, 7, 0));
        var source = Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateTranslation(origin);
        var result = SceneBillboardEvaluator.Evaluate(declaration, source, Camera(new Vector3(0, 0, 10)));

        AssertVector(new Vector3(0, -2, 0), Vector3.TransformNormal(Vector3.UnitX, result));
        AssertVector(new Vector3(-3, 0, 0), Vector3.TransformNormal(Vector3.UnitY, result));
        AssertVector(new Vector3(0, 0, 4), Vector3.TransformNormal(Vector3.UnitZ, result));
        AssertVector(origin + anchor, Vector3.Transform(pivot, result));
        AssertVector(new Vector3(21, 28, 25), result.Translation);
        Assert.True(result.GetDeterminant() < 0);
        Assert.Equal(new Vector3(7, 7, 0), declaration.Reflection);
    }

    /// <summary>The unfaced ball is tested strictly before resolving axes or applying reflection.</summary>
    [Fact]
    public void UnfacedBallReturnsOriginalTransformBeforeFacingAndReflection()
    {
        var source = Matrix4x4.CreateRotationX(.3f) * Matrix4x4.CreateTranslation(2, 3, 4);
        var unresolved = new SceneBillboard(SceneBillboardAim.CameraPosition, null, null, new Vector3(9, 8, 7),
            new Vector3(1, 0, 0),
            null, null, null, null, null, Vector3.UnitX, unfacedDistanceSquared: 1);
        var near = Camera(new Vector3(3, 3, 4.5f));
        Assert.Equal(source, SceneBillboardEvaluator.Evaluate(unresolved, source, near));

        var declaration = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.CameraSwung, null,
            Vector3.UnitX, unfacedDistanceSquared: 1);
        Assert.Equal(Matrix4x4.Identity,
            SceneBillboardEvaluator.Evaluate(declaration, Matrix4x4.Identity, Camera(new Vector3(0, 0, .5f))));
        AssertVector(-Vector3.UnitX, Vector3.TransformNormal(Vector3.UnitX,
            SceneBillboardEvaluator.Evaluate(declaration, Matrix4x4.Identity, Camera(new Vector3(0, 0, 1)))));
    }

    /// <summary>The cone includes its cosine boundary; reader error evidence does not change ideal branch selection.</summary>
    [Fact]
    public void PlaneFallbackUsesInclusiveCosineAndIgnoresEvidenceEdge()
    {
        var declaration = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.CameraSwung, null, planeFallbackCosine: .8);
        var withEvidence = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.CameraSwung, null,
            planeFallbackCosine: .8, planeFallbackEdge: 1.4);
        var boundary = SceneBillboardEvaluator.Evaluate(declaration, Matrix4x4.Identity, Camera(new Vector3(3, 0, 4)));
        var outside = SceneBillboardEvaluator.Evaluate(declaration, Matrix4x4.Identity, Camera(new Vector3(4, 0, 3)));

        AssertVector(Vector3.UnitZ, Vector3.TransformNormal(Vector3.UnitZ, boundary));
        AssertVector(new Vector3(.8f, 0, .6f), Vector3.TransformNormal(Vector3.UnitZ, outside));
        Assert.Equal(outside,
            SceneBillboardEvaluator.Evaluate(withEvidence, Matrix4x4.Identity, Camera(new Vector3(4, 0, 3))));
    }

    /// <summary>Undefined aims, roll references and minimum arcs return explicit failures instead of arbitrary axes.</summary>
    [Fact]
    public void DegenerateFacingIsRejected()
    {
        var minimum = Billboard(SceneBillboardAim.CameraPosition, false, null);
        Assert.Contains("camera-position aim", Assert.Throws<NotSupportedException>(() =>
            SceneBillboardEvaluator.Evaluate(minimum, Matrix4x4.Identity, Camera(Vector3.Zero))).Message);
        Assert.Contains("antiparallel", Assert.Throws<NotSupportedException>(() =>
            SceneBillboardEvaluator.Evaluate(minimum, Matrix4x4.Identity, Camera(new Vector3(0, 0, -10)))).Message);
        var nodeUp = Billboard(SceneBillboardAim.CameraPosition, true, SceneBillboardRoll.NodeUp);
        Assert.Contains("up projection", Assert.Throws<NotSupportedException>(() =>
            SceneBillboardEvaluator.Evaluate(nodeUp, Matrix4x4.Identity, Camera(new Vector3(0, 10, 0)))).Message);
        var locked = new SceneBillboard(SceneBillboardAim.CameraPosition, Vector3.UnitY, false, Vector3.Zero,
            Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, null, SceneBillboardAxisFrame.Node);
        Assert.Contains("aim projection", Assert.Throws<NotSupportedException>(() =>
            SceneBillboardEvaluator.Evaluate(locked, Matrix4x4.Identity, Camera(new Vector3(0, 10, 0)))).Message);
    }

    /// <summary>Unsupported transform and unresolved declaration states never silently become camera-facing defaults.</summary>
    [Fact]
    public void UnsupportedInputsHaveDiagnosticFailures()
    {
        var camera = Camera(new Vector3(0, 0, 10));
        var declaration = Billboard(SceneBillboardAim.CameraPlane, true, SceneBillboardRoll.Camera);
        var shear = Matrix4x4.Identity;
        shear.M12 = .1f;
        Assert.Contains("shear", Assert.Throws<NotSupportedException>(() =>
            SceneBillboardEvaluator.Evaluate(declaration, shear, camera)).Message);
        Assert.Contains("axis", Assert.Throws<NotSupportedException>(() =>
            SceneBillboardEvaluator.Evaluate(declaration, Matrix4x4.CreateScale(0, 1, 1), camera)).Message);
        var unframed = new SceneBillboard(SceneBillboardAim.CameraPosition, Vector3.UnitY, true,
            Vector3.Zero, Vector3.Zero, front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.FixedUp);
        Assert.Contains("lock frame", Assert.Throws<NotSupportedException>(() =>
            SceneBillboardEvaluator.Evaluate(unframed, Matrix4x4.Identity, camera)).Message);
        var unknown = new SceneBillboard(null, null, null, Vector3.Zero, Vector3.Zero, 999);
        Assert.Contains("unresolved", Assert.Throws<NotSupportedException>(() =>
            SceneBillboardEvaluator.Evaluate(unknown, Matrix4x4.Identity, camera)).Message);
        var obliqueAxes = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: new Vector3(0, 1, 1), roll: SceneBillboardRoll.Camera);
        Assert.Contains("perpendicular", Assert.Throws<NotSupportedException>(() =>
            SceneBillboardEvaluator.Evaluate(obliqueAxes, Matrix4x4.Identity, camera)).Message);
    }

    /// <summary>Creates a source-neutral +Z-front/+Y-up declaration through the compatible constructor.</summary>
    private static SceneBillboard Billboard(SceneBillboardAim aim, bool rigid, SceneBillboardRoll? roll)
    {
        return new SceneBillboard(aim, null, rigid, Vector3.Zero, Vector3.Zero, front: Vector3.UnitZ, up: Vector3.UnitY,
            roll: roll);
    }

    /// <summary>Creates a right-handed camera looking along document -Z with document +Y up.</summary>
    private static CameraPose Camera(Vector3 position)
    {
        return new CameraPose(position, -Vector3.UnitZ, Vector3.UnitY);
    }

    /// <summary>Compares geometric expectations within Float32 matrix storage roundoff.</summary>
    private static void AssertVector(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Math.Abs(actual.X - expected.X), 0, .00002f);
        Assert.InRange(Math.Abs(actual.Y - expected.Y), 0, .00002f);
        Assert.InRange(Math.Abs(actual.Z - expected.Z), 0, .00002f);
    }
}
