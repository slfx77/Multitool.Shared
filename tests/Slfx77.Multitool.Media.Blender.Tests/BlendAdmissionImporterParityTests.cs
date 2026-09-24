// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Admission claims only what <c>Python/import_model.py</c> builds: each rule is pinned with a case that
/// triggers it and a control that must not.</summary>
public sealed class BlendAdmissionImporterParityTests
{
    private static readonly SceneBlendTerm SourceColor = Term(0, 1, SceneBlendInput.SourceColor);
    private static readonly SceneBlendTerm SourceAlpha = Term(0, 1, SceneBlendInput.SourceAlpha);
    private static readonly SceneBlendTerm InverseSourceAlpha = Term(1, -1, SceneBlendInput.SourceAlpha);
    private static readonly SceneBlendTerm One = Term(1, 0, SceneBlendInput.Zero);

    /// <summary>A repeated triangle still loses its topology and corner data when omitted; zero area does not erase that loss.</summary>
    [Fact]
    public void RepeatedVertexTriangleIsOmittedAndReported()
    {
        var degenerate = Plan(Single(new ScenePrimitive("prim", Triangle(), [0, 1, 1])));
        var row = degenerate.Fidelity.Rows.Single(r => r.FeatureId == "topology/degenerate");
        Assert.Equal(ModelFidelityOutcome.Dropped, row.Outcome);
        Assert.Equal(BlendReasonCodes.FacesRepeatVertex, row.ReasonCode);
        Assert.Null(row.Bounds);

        var clean = Plan(Single(new ScenePrimitive("prim", Triangle(), [0, 1, 2])));
        Assert.DoesNotContain(clean.Fidelity.Rows, r => r.FeatureId == "topology/degenerate");
    }

    /// <summary>Partially known typed billboards cannot acquire default axes or an inferred roll rule.</summary>
    /// <param name="frontKnown">Whether the source front is established.</param>
    /// <param name="upKnown">Whether the source up is established.</param>
    /// <param name="rollKnown">Whether the non-minimized roll rule is established.</param>
    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void UnresolvedBillboardDirectionsAreDegraded(bool frontKnown, bool upKnown, bool rollKnown)
    {
        var billboard = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
            front: frontKnown ? Vector3.UnitZ : null, up: upKnown ? Vector3.UnitY : null,
            roll: rollKnown ? SceneBillboardRoll.FixedUp : null);
        var node = new SceneNode("billboard", Matrix4x4.Identity, meshIndex: 0) { Billboard = billboard };
        Assert.Equal(ModelFidelityOutcome.Degraded, Row(Plan(Single(nodes: [node])), SceneElementKind.Node, "billboard").Outcome);
    }

    /// <summary>A small matrix-scale deviation can move distant vertices beyond the position budget and is not an exact bind.</summary>
    [Fact]
    public void NearRigidBindIsNotExact()
    {
        var primitive = new ScenePrimitive("far", [
            new SceneVertex(new Vector3(1000, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(new Vector3(1000, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(new Vector3(1000, 0, 1), Vector3.UnitZ, Vector4.One, Vector2.Zero)], [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]));
        var node = new SceneNode("node", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0);
        var plan = Plan(Single(primitive, nodes: [node], skins: [new SceneSkin("skin", [0], [Matrix4x4.CreateScale(1.000004f)])]));
        var row = Row(plan, SceneElementKind.Skin, "bind");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendReasonCodes.BindHelperEmpty, row.ReasonCode);
        Assert.Null(row.Bounds!.ObservedError);
    }

    /// <summary>A lit surface under SRC_COLOR/ONE cannot keep its lighting (the source term is not the lit color
    /// scaled by one factor), so a Degraded lighting row appears; SRC_ALPHA/INV_SRC_ALPHA keeps lighting and gets none.</summary>
    [Fact]
    public void LitBlendFallsBackOnlyWhereTheImporterDoes()
    {
        var fallback = Plan(Single(materials: [Lit(Pair(SourceColor, One))]));
        var row = fallback.Fidelity.Rows.Single(r => r.FeatureId == "renderState/blend/lighting");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendReasonCodes.BlendLitFallback, row.ReasonCode);

        var kept = Plan(Single(materials: [Lit(Pair(SourceAlpha, InverseSourceAlpha))]));
        Assert.DoesNotContain(kept.Fidelity.Rows, r => r.FeatureId == "renderState/blend/lighting");

        var unlit = new SceneMaterial("unlit", Vector4.One, unlit: true)
        {
            RenderState = new SceneRenderState(blend: Pair(SourceColor, One))
        };
        Assert.DoesNotContain(Plan(Single(materials: [unlit])).Fidelity.Rows, r => r.FeatureId == "renderState/blend/lighting");
    }

    /// <summary>A lit material (the constructor defaults to unlit) whose only declared state is the blend.</summary>
    private static SceneMaterial Lit(SceneBlendState blend) =>
        new("lit", Vector4.One, unlit: false) { RenderState = new SceneRenderState(blend: blend) };

    /// <summary>Billboards the importer only approximates (damped or locked track it cannot make exact) are Degraded,
    /// never Converted.</summary>
    /// <param name="aim">The aim.</param>
    /// <param name="rigid">Whether rotation is non-minimized.</param>
    /// <param name="frontIsX">Use a +X front instead of the default +Z.</param>
    /// <param name="lockZ">Lock the +Z axis (the default front).</param>
    /// <param name="cameraRoll">Take the roll from the camera (minimum-arc rotation declares no roll rule).</param>
    [Theory]
    [InlineData(SceneBillboardAim.CameraPlane, true, true, false, false)]
    [InlineData(SceneBillboardAim.CameraPlane, false, false, false, false)]
    [InlineData(SceneBillboardAim.CameraPosition, false, false, false, false)]
    [InlineData(SceneBillboardAim.CameraPosition, true, false, true, false)]
    [InlineData(SceneBillboardAim.CameraPosition, true, false, false, true)]
    internal void ApproximatedBillboardsAreDegraded(SceneBillboardAim aim, bool rigid, bool frontIsX, bool lockZ, bool cameraRoll)
    {
        var billboard = new SceneBillboard(aim, lockZ ? Vector3.UnitZ : null, rigid, Vector3.Zero, Vector3.Zero,
            front: frontIsX ? Vector3.UnitX : Vector3.UnitZ, up: Vector3.UnitY,
            roll: !rigid ? null : cameraRoll ? SceneBillboardRoll.Camera : SceneBillboardRoll.FixedUp);
        var node = new SceneNode("b", Matrix4x4.Identity, meshIndex: 0) { Billboard = billboard };
        var row = Row(Plan(Single(nodes: [node])), SceneElementKind.Node, "billboard", 0);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendReasonCodes.BillboardApproximated, row.ReasonCode);
    }

    /// <summary>The locked axis is judged in node space: +Y locked in the document equals the node's +Y when the node
    /// is unrotated (exact), and becomes the node's front axis when the node is rotated a quarter turn about X.</summary>
    [Fact]
    public void LockedAxisIsJudgedInNodeSpace()
    {
        SceneBillboard Locked() => new(SceneBillboardAim.CameraPosition, Vector3.UnitY, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY);
        var upright = new SceneNode("upright", Matrix4x4.Identity, meshIndex: 0) { Billboard = Locked() };
        Assert.Equal(ModelFidelityOutcome.Converted, Row(Plan(Single(nodes: [upright])), SceneElementKind.Node, "billboard", 0).Outcome);

        var turned = new SceneNode("turned", Matrix4x4.CreateRotationX(MathF.PI / 2), meshIndex: 0) { Billboard = Locked() };
        Assert.Equal(ModelFidelityOutcome.Degraded, Row(Plan(Single(nodes: [turned])), SceneElementKind.Node, "billboard", 0).Outcome);
    }
}
