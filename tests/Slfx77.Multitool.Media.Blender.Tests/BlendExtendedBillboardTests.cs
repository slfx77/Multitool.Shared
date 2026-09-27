// SPDX-License-Identifier: 0BSD
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks typed-facing construction selection and exact package carriers without claiming Blender runtime parity.</summary>
public sealed class BlendExtendedBillboardTests
{
    /// <summary>Supported extended rules acquire their typed construction, with numerical limits reported separately.</summary>
    /// <param name="kind">The independent extended rule supplied by the adapter.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void ExtendedRulesAcquireTypedConstraintsWithExplicitLimits(int kind)
    {
        var source = Extended(kind);
        var document = Document([source]);
        var plan = Plan(document);
        var row = Assert.Single(plan.Fidelity.Rows, candidate => candidate.FeatureId == "billboard");
        Assert.Equal(BlendBillboardConstraintKind.None, BlendBillboardConstraints.Typed(source, Matrix4x4.Identity));
        Assert.NotEqual(BlendTypedBillboardKind.None, BlendBillboardConstraints.ExtendedKind(source));
        Assert.True(BlendBillboardConstraints.EmitsConstraint(document.Nodes[0], Matrix4x4.Identity));
        Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome);
        Assert.Equal(BlendReasonCodes.BillboardConstraint, row.ReasonCode);
        Assert.Null(row.Bounds);
        var limits = Assert.Single(plan.Fidelity.Rows, candidate => candidate.FeatureId == "billboard/evaluation");
        Assert.Equal(ModelFidelityOutcome.Degraded, limits.Outcome);
        Assert.Equal(BlendReasonCodes.BillboardEvaluationLimits, limits.ReasonCode);
        Assert.Equal("degrees", limits.Bounds!.Unit);
        Assert.Equal(180, limits.Bounds.MaximumError);
        Assert.Equal(180, limits.Bounds.ObservedError);
        Assert.DoesNotContain(plan.Fidelity.Rows, candidate => candidate.FeatureId == "presentation/animation-order");
    }

    /// <summary>Written packages preserve node identity, non-unit directions, threshold precision and verbatim evidence alongside explicit losses.</summary>
    [Fact]
    public async Task PackageRetainsExtendedFacingAndReflectedFaces()
    {
        const string facing = "  source rule\r\ncamera premise: κ ≤ 4u  ";
        const string schedule = "\tanimated locals → facing → descendants\n";
        const string culling = " renderer draw state\nreflection evidence ";
        var position = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true,
            new(1, 2, 3), new(4, 5, 6), ulong.MaxValue, 2 * Vector3.UnitZ, 3 * Vector3.UnitY,
            SceneBillboardRoll.CameraSwung, null, -7 * Vector3.UnitX, .75, .03125, Math.Acos(.75),
            SceneValueProvenance.ReverseEngineered, facing, SceneValueProvenance.Authored, schedule);
        var document = Document([Extended(0), position, Legacy()],
            new(SceneReflectedFaceRule.DrawnWinding, SceneValueProvenance.ReverseEngineered, culling));
        var plan = Plan(document);
        AssertUnloweredFaces(Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "reflectedFaces"));

        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(6, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(2, package.Root.GetProperty("evaluationVersion").GetInt32());
        var nodes = package.Root.GetProperty("nodes");
        Assert.Equal(3, nodes.GetArrayLength());
        var locked = nodes[0].GetProperty("billboard");
        Assert.Equal("Node", locked.GetProperty("lockedAxisFrame").GetString());
        AssertVector(5 * Vector3.UnitY, locked.GetProperty("lockedAxis"));
        var stored = nodes[1].GetProperty("billboard");
        Assert.Equal(ulong.MaxValue, stored.GetProperty("rawMode").GetUInt64());
        Assert.Equal("CameraSwung", stored.GetProperty("roll").GetString());
        AssertVector(new(1, 2, 3), stored.GetProperty("pivot"));
        AssertVector(new(4, 5, 6), stored.GetProperty("anchor"));
        AssertVector(2 * Vector3.UnitZ, stored.GetProperty("front"));
        AssertVector(3 * Vector3.UnitY, stored.GetProperty("up"));
        AssertVector(-7 * Vector3.UnitX, stored.GetProperty("reflection"));
        Assert.Equal(.75, stored.GetProperty("planeFallbackCosine").GetDouble());
        Assert.Equal(.03125, stored.GetProperty("unfacedDistanceSquared").GetDouble());
        Assert.Equal(Math.Acos(.75), stored.GetProperty("planeFallbackEdge").GetDouble());
        Assert.Equal("ReverseEngineered", stored.GetProperty("facingProvenance").GetString());
        Assert.Equal(facing, stored.GetProperty("facingEvidence").GetString());
        Assert.Equal("Authored", stored.GetProperty("scheduleProvenance").GetString());
        Assert.Equal(schedule, stored.GetProperty("scheduleEvidence").GetString());
        var faces = package.Root.GetProperty("reflectedFaces");
        Assert.Equal("DrawnWinding", faces.GetProperty("rule").GetString());
        Assert.Equal("ReverseEngineered", faces.GetProperty("provenance").GetString());
        Assert.Equal(culling, faces.GetProperty("evidence").GetString());
        Assert.Equal(ModelFidelityOutcome.Converted,
            Assert.Single(plan.Fidelity.Rows, row => row.Target == new SceneElementRef(SceneElementKind.Node, 2)
                && row.FeatureId == "billboard").Outcome);
        AssertLegacyFieldsAbsent(nodes[2].GetProperty("billboard"));
    }

    /// <summary>A newly written supported typed declaration selects the new construction version without inventing source fields.</summary>
    [Fact]
    public async Task ExistingBillboardPackageDoesNotInventNewDeclarations()
    {
        var document = Document([Legacy()]);
        var plan = Plan(document);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.FeatureId == "reflectedFaces");
        Assert.Equal(BlendBillboardConstraintKind.CopyRotation,
            BlendBillboardConstraints.Typed(document.Nodes[0].Billboard!, Matrix4x4.Identity));
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(6, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(2, package.Root.GetProperty("evaluationVersion").GetInt32());
        Assert.False(package.Root.TryGetProperty("reflectedFaces", out _));
        AssertLegacyFieldsAbsent(package.Root.GetProperty("nodes")[0].GetProperty("billboard"));
    }

    /// <summary>Creates one isolated extended declaration without unrelated source rules.</summary>
    /// <param name="kind">The extended rule to retain.</param><returns>A valid source declaration requiring explicit lowering.</returns>
    private static SceneBillboard Extended(int kind) => kind switch
    {
        0 => new(SceneBillboardAim.CameraPosition, 5 * Vector3.UnitY, false, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, null, SceneBillboardAxisFrame.Node),
        1 => new(SceneBillboardAim.CameraPosition, Vector3.UnitY, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, null, SceneBillboardAxisFrame.Document),
        2 => new(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null, reflection: Vector3.UnitX),
        3 => new(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.FixedUp, null, planeFallbackCosine: .75),
        4 => new(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.FixedUp, null, unfacedDistanceSquared: 0),
        5 => new(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.FixedUp, null, planeFallbackCosine: 1, planeFallbackEdge: 0),
        6 => new(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.NodeUp),
        _ => new(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.CameraSwung)
    };

    /// <summary>Creates the exact previously supported camera-plane declaration.</summary>
    /// <returns>A source billboard represented by the existing copy-rotation route.</returns>
    private static SceneBillboard Legacy() => new(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
        front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.Camera);

    /// <summary>Builds duplicate-labeled indexed instances over one unchanged triangle with optional document-wide culling evidence.</summary>
    /// <param name="billboards">The source rules in stable node order.</param><param name="faces">Optional source reflection-culling declaration.</param>
    /// <returns>A structurally complete portable fixture.</returns>
    private static ModelDocument Document(SceneBillboard[] billboards, SceneReflectedFaces? faces = null) =>
        new("fixture", "extended billboards", [new SceneDefinition("scene", Enumerable.Range(0, billboards.Length))],
            billboards.Select(billboard => new SceneNode("same", Matrix4x4.Identity, meshIndex: 0) { Billboard = billboard }),
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2])])],
            units: new(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp) { ReflectedFaces = faces };

    /// <summary>Uses the actual portable admission path without resolving or launching Blender.</summary>
    /// <param name="document">The fixture to validate and plan.</param><returns>The writer's admission and fidelity report.</returns>
    private static BlendWritePlan Plan(ModelDocument document)
    {
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        return BlendAdmission.Plan(document, BlendTestDocuments.UnlocatedEnvironment(),
            BlendTestDocuments.Options(), TestContext.Current.CancellationToken);
    }

    /// <summary>Checks the unimplemented culling route's explicit whole-visibility loss without claiming a rendered measurement.</summary>
    /// <param name="row">The writer's document-level fidelity row.</param>
    private static void AssertUnloweredFaces(ModelFidelityRow row)
    {
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("reflected-face-unlowered", row.ReasonCode);
        Assert.Contains("not implemented", row.Description, StringComparison.Ordinal);
        Assert.Contains("not a rendered measurement", row.Description, StringComparison.Ordinal);
        Assert.Equal("reflected single-sided visibility mismatch", row.Bounds!.Domain);
        Assert.Equal("fraction", row.Bounds.Unit);
        Assert.Equal(0, row.Bounds.MaximumError);
        Assert.Equal(1, row.Bounds.ObservedError);
        Assert.False(row.Bounds.IsWithinLimit);
    }

    /// <summary>Checks undeclared additions stay absent rather than acquiring inferred metadata defaults.</summary>
    /// <param name="billboard">The legacy source declaration in a written manifest.</param>
    private static void AssertLegacyFieldsAbsent(JsonElement billboard)
    {
        foreach (var name in new[] { "lockedAxisFrame", "reflection", "planeFallbackCosine", "unfacedDistanceSquared",
            "planeFallbackEdge", "facingProvenance", "facingEvidence", "scheduleProvenance", "scheduleEvidence" })
            Assert.False(billboard.TryGetProperty(name, out _), name);
    }

    /// <summary>Checks source vector magnitudes and components survive JSON serialization unchanged.</summary>
    /// <param name="expected">The original source vector.</param><param name="actual">The serialized components.</param>
    private static void AssertVector(Vector3 expected, JsonElement actual)
    {
        Assert.Equal(3, actual.GetArrayLength());
        Assert.Equal(expected.X, actual[0].GetSingle());
        Assert.Equal(expected.Y, actual[1].GetSingle());
        Assert.Equal(expected.Z, actual[2].GetSingle());
    }
}
