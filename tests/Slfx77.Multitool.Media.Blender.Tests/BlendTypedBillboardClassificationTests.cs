// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks construction admission independently of Blender, including incomplete contracts and schema boundaries.</summary>
public sealed class BlendTypedBillboardClassificationTests
{
    /// <summary>Each implemented declaration maps to its own portable construction name.</summary>
    /// <param name="kind">The literal construction name shared with the importer.</param>
    [Theory]
    [InlineData("NodeLocked")]
    [InlineData("DocumentLocked")]
    [InlineData("PlaneNodeUp")]
    [InlineData("PositionNodeUp")]
    [InlineData("PlaneCamera")]
    [InlineData("PositionCameraSwung")]
    [InlineData("PlaneFixedUp")]
    [InlineData("PositionFixedUp")]
    [InlineData("PlaneMinimumArc")]
    [InlineData("PositionMinimumArc")]
    public void DeclaredRulesSelectTheirOwnConstruction(string kind)
    {
        var source = Declaration(kind);
        Assert.Equal(kind, BlendBillboardConstraints.ExtendedKind(source).ToString());
        Assert.True(BlendBillboardConstraints.EmitsConstraint(new SceneNode("node", Matrix4x4.Identity)
            { Billboard = source }, Matrix4x4.Identity));
    }

    /// <summary>A node lock needs no up axis; a document lock retains an oblique document direction without rest mapping.</summary>
    [Fact]
    public void LocksUseTheirDeclaredFrames()
    {
        var nodeLock = Declaration("NodeLocked");
        Assert.Null(nodeLock.Up);
        Assert.True(BlendBillboardConstraints.MayLockTrack(nodeLock, Matrix4x4.Identity));
        Assert.True(BlendBillboardConstraints.MayLockTrack(nodeLock, Matrix4x4.CreateRotationZ(.9f)));
        var documentLock = Declaration("DocumentLocked");
        Assert.Equal(new Vector3(1, 2, 3), documentLock.LockedAxis);
        Assert.False(BlendBillboardConstraints.MayLockTrack(documentLock, Matrix4x4.Identity));
    }

    /// <summary>Oblique, missing and unspecified inputs do not acquire an implemented extended construction.</summary>
    [Fact]
    public void UnsupportedDeclarationsStayExplicit()
    {
        SceneBillboard[] unsupported =
        [
            new(null, null, null, Vector3.Zero, Vector3.Zero, 67),
            new(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
                front: new Vector3(1, 0, 1), up: Vector3.UnitY, roll: SceneBillboardRoll.Camera),
            new(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
                front: Vector3.UnitZ, up: new Vector3(1, 1, 0), roll: SceneBillboardRoll.Camera),
            new(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
                null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null, new Vector3(1, 1, 0)),
            new(SceneBillboardAim.CameraPosition, Vector3.UnitY, false, Vector3.Zero, Vector3.Zero,
                front: Vector3.UnitZ),
            new(SceneBillboardAim.CameraPosition, new Vector3(1, 1, 0), false, Vector3.Zero, Vector3.Zero,
                null, Vector3.UnitZ, null, null, SceneBillboardAxisFrame.Node),
            new(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
                front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.Camera),
            new(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
                front: Vector3.UnitZ, up: Vector3.UnitY)
        ];
        foreach (var source in unsupported)
        {
            Assert.Equal(BlendTypedBillboardKind.None, BlendBillboardConstraints.ExtendedKind(source));
        }
    }

    /// <summary>Near-camera preservation prevents the report from saying that every evaluation replaces source rotation.</summary>
    [Fact]
    public void UnfacedBranchRetainsRotation()
    {
        var source = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.CameraSwung, null,
            -Vector3.UnitY, .25, .5);
        Assert.Equal(BlendTypedBillboardKind.PositionCameraSwung, BlendBillboardConstraints.ExtendedKind(source));
        Assert.False(BlendBillboardConstraints.ReplacesRotation(new SceneNode("node", Matrix4x4.Identity)
            { Billboard = source }, Matrix4x4.Identity));
    }

    /// <summary>An unsupported extended declaration remains a version-five carrier and reports that it stays unfaced.</summary>
    [Fact]
    public async Task UnsupportedExtendedDeclarationKeepsVersionFive()
    {
        var source = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null, new Vector3(1, 1, 0));
        var document = Document(source);
        var plan = BlendAdmission.Plan(document, BlendTestDocuments.UnlocatedEnvironment(),
            BlendTestDocuments.Options(),
            TestContext.Current.CancellationToken);
        Assert.Equal(BlendReasonCodes.BillboardUnresolved,
            Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "billboard").ReasonCode);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.FeatureId == "billboard/evaluation");
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(5, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(2, package.Root.GetProperty("evaluationVersion").GetInt32());
    }

    /// <summary>Legacy presentation-only nodes preserve their existing package and construction contract.</summary>
    [Fact]
    public async Task LegacyPresentationKeepsVersionTwo()
    {
        var document = Document(null);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(2, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.False(package.Root.TryGetProperty("evaluationVersion", out _));
    }

    /// <summary>Scheduling evidence supplied by an adapter survives the order report without obsolete engine inference text.</summary>
    [Fact]
    public void ExplicitEvidenceDoesNotAcquireAnUnestablishedSchedule()
    {
        const string facing = "  measured facing\nsource evidence  ";
        const string schedule = "\tdraw pass: locals, world, facing, descendants\r\n";
        var source = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null,
            facingProvenance: SceneValueProvenance.ReverseEngineered, facingEvidence: facing,
            scheduleProvenance: SceneValueProvenance.ReverseEngineered, scheduleEvidence: schedule);
        var document = Document(source, [
            new SceneAnimation("move", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0])],
                durationSeconds: 1)
        ]);
        var plan = BlendAdmission.Plan(document, BlendTestDocuments.UnlocatedEnvironment(),
            BlendTestDocuments.Options(),
            TestContext.Current.CancellationToken);
        var order = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "presentation/animation-order");
        Assert.Contains(schedule, order.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("not established", order.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("RE-25", order.Description, StringComparison.Ordinal);
        var limits = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "billboard/evaluation");
        Assert.Contains(facing, limits.Description, StringComparison.Ordinal);
        Assert.Equal(ModelFidelityOutcome.Degraded, limits.Outcome);
    }

    /// <summary>Creates one declaration for every implemented kind, without unrelated thresholds or source assumptions.</summary>
    /// <param name="kind">The case's literal expected construction.</param>
    /// <returns>The corresponding valid declaration.</returns>
    private static SceneBillboard Declaration(string kind)
    {
        if (kind == "NodeLocked")
        {
            return new SceneBillboard(SceneBillboardAim.CameraPosition, -Vector3.UnitY, false,
                Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ, null, null, SceneBillboardAxisFrame.Node);
        }

        if (kind == "DocumentLocked")
        {
            return new SceneBillboard(SceneBillboardAim.CameraPosition, new Vector3(1, 2, 3), true,
                Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ, -Vector3.UnitY, null,
                SceneBillboardAxisFrame.Document);
        }

        var plane = kind.StartsWith("Plane", StringComparison.Ordinal);
        var minimumArc = kind.EndsWith("MinimumArc", StringComparison.Ordinal);
        var roll = minimumArc
            ? (SceneBillboardRoll?)null
            : kind.EndsWith("NodeUp", StringComparison.Ordinal)
                ? SceneBillboardRoll.NodeUp
                : kind.EndsWith("FixedUp", StringComparison.Ordinal)
                    ? SceneBillboardRoll.FixedUp
                    : plane
                        ? SceneBillboardRoll.Camera
                        : SceneBillboardRoll.CameraSwung;
        return new SceneBillboard(plane ? SceneBillboardAim.CameraPlane : SceneBillboardAim.CameraPosition, null,
            !minimumArc,
            Vector3.Zero, Vector3.Zero, front: -3 * Vector3.UnitX, up: minimumArc ? null : 2 * Vector3.UnitZ,
            roll: roll);
    }

    /// <summary>Builds a portable triangle fixture with optional animation and either typed or legacy presentation.</summary>
    /// <param name="billboard">The typed rule; null selects the legacy camera-plane presentation.</param>
    /// <param name="animations">Optional source clips.</param>
    /// <returns>A structurally complete document.</returns>
    private static ModelDocument Document(SceneBillboard? billboard, SceneAnimation[]? animations = null)
    {
        return new ModelDocument("fixture", "typed billboards", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                        presentation: billboard is null
                            ? new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane)
                            : null)
                    { Billboard = billboard }
            ],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2])])],
            animations: animations, units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: BlendTestScenes.YUp);
    }
}
