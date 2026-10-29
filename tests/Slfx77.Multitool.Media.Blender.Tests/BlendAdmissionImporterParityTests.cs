// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Admission claims only what <c>Python/import_model.py</c> builds: each rule is pinned with a case that
///     triggers it and a control that must not.
/// </summary>
public sealed class BlendAdmissionImporterParityTests
{
    private static readonly SceneBlendTerm SourceColor = Term(0, 1, SceneBlendInput.SourceColor);
    private static readonly SceneBlendTerm SourceAlpha = Term(0, 1, SceneBlendInput.SourceAlpha);
    private static readonly SceneBlendTerm InverseSourceAlpha = Term(1, -1, SceneBlendInput.SourceAlpha);
    private static readonly SceneBlendTerm One = Term(1, 0, SceneBlendInput.Zero);
    private static readonly SceneBlendTerm Zero = Term(0, 0, SceneBlendInput.Zero);

    /// <summary>A repeated triangle degrades native geometry while retaining its original topology separately as metadata.</summary>
    [Fact]
    public void RepeatedVertexTriangleIsOmittedAndReported()
    {
        var degenerate = Plan(Single(new ScenePrimitive("prim", Triangle(), [0, 1, 1])));
        var row = degenerate.Fidelity.Rows.Single(r => r.FeatureId == "topology/degenerate");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendReasonCodes.FacesRepeatVertex, row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.Equal(ModelFidelityOutcome.Metadata,
            degenerate.Fidelity.Rows.Single(r => r.FeatureId == "topology/source").Outcome);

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
        Assert.Equal(ModelFidelityOutcome.Degraded,
            Row(Plan(Single(nodes: [node])), SceneElementKind.Node, "billboard").Outcome);
    }

    /// <summary>A small matrix-scale deviation can move distant vertices beyond the position budget and is not an exact bind.</summary>
    [Fact]
    public void NearRigidBindIsNotExact()
    {
        var primitive = new ScenePrimitive("far", [
                new SceneVertex(new Vector3(1000, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(1000, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(1000, 0, 1), Vector3.UnitZ, Vector4.One, Vector2.Zero)
            ], [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]));
        var node = new SceneNode("node", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0);
        var plan = Plan(Single(primitive, nodes: [node],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.CreateScale(1.000004f)])]));
        var row = Row(plan, SceneElementKind.Skin, "bind");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendReasonCodes.BindHelperEmpty, row.ReasonCode);
        Assert.Null(row.Bounds!.ObservedError);
    }

    /// <summary>
    ///     The lighting rows follow the importer's _display_blend_closure: a lit surface under SRC_COLOR/ONE has no
    ///     lit route (its source term is not the lit color times one factor) and draws the unlit color (blend-lit-fallback);
    ///     lit SRC_ALPHA/INV_SRC_ALPHA draws the tabulated power curve (blend-display-lit at the set-B lit pin 36.4189/255);
    ///     lit
    ///     ONE/INV_SRC_ALPHA and SRC_ALPHA/ZERO draw the generic linear curve at its chosen exponent (blend-display-lit,
    ///     grid-measured: p 1 at 80.1618/255, and p 2.07 at 6.9032/255 where p 1 measured 73.2697; review_fixes2_mirror.json),
    ///     and premultiplied over's row states that it is ONE/ONE at As 0, where the generic route (tau within [0, 1]) does
    ///     not
    ///     reach the tabulated ONE/ONE curve's 43.6370/255, while SRC_ALPHA/ZERO's transmission never reaches one and its row
    ///     states nothing of the kind; lit ONE/ZERO draws the lit closure alone, exact, with no row; lit ZERO/SRC_COLOR has a
    ///     vanishing
    ///     source term but a transmission reading the source color (fallback), and lit SRC_ALPHA/SRC_COLOR a lit-scaled source
    ///     term beside such a transmission (fallback: no lit route); lit ZERO/INV_SRC_ALPHA loses nothing (no row); an unlit
    ///     surface has no lighting row.
    /// </summary>
    [Fact]
    public void LitBlendRowsFollowTheImporter()
    {
        var fallback = LightingRow(Pair(SourceColor, One));
        Assert.Equal(ModelFidelityOutcome.Degraded, fallback!.Outcome);
        Assert.Equal(BlendReasonCodes.BlendLitFallback, fallback.ReasonCode);
        Assert.Contains("The source term is not the lit color", fallback.Description, StringComparison.Ordinal);
        Assert.Contains("no lit route exists", fallback.Description, StringComparison.Ordinal);

        var over = LightingRow(Pair(SourceAlpha, InverseSourceAlpha));
        Assert.Equal(ModelFidelityOutcome.Degraded, over!.Outcome);
        Assert.Equal(BlendReasonCodes.BlendDisplayLit, over.ReasonCode);
        Assert.InRange(over.Bounds!.ObservedError!.Value * 255, 36.4189 - 0.01, 36.4189 + 0.01);
        Assert.Contains("the supremum was found at", over.Description, StringComparison.Ordinal);

        foreach (var (source, destination, exponent, bound255, oneOne) in new[]
                     { (One, InverseSourceAlpha, "1", 80.1618, true), (SourceAlpha, Zero, "2.07", 6.9032, false) })
        {
            var linear = LightingRow(Pair(source, destination));
            Assert.Equal(ModelFidelityOutcome.Degraded, linear!.Outcome);
            Assert.Equal(BlendReasonCodes.BlendDisplayLit, linear.ReasonCode);
            Assert.InRange(linear.Bounds!.ObservedError!.Value * 255, bound255 - 1e-3, bound255 + 1e-3);
            Assert.Contains(
                "the generic lit route: the equation's own source scale and source-alpha transmission raised to the exponent " +
                exponent + ",",
                linear.Description, StringComparison.Ordinal);
            Assert.Contains("grid maximum", linear.Description, StringComparison.Ordinal);
            Assert.Contains("the largest grid error was found at", linear.Description, StringComparison.Ordinal);
            Assert.DoesNotContain("supremum", linear.Description, StringComparison.Ordinal);
            Assert.Equal(oneOne, linear.Description.Contains("does not search one above it", StringComparison.Ordinal));
            Assert.Equal(oneOne, linear.Description.Contains(
                "At As 0 this equation is ONE/ONE, where the generic route draws m = tau = 1 whatever its exponent, so it does not reach the tabulated ONE/ONE curve's 43.6370/255 there.",
                StringComparison.Ordinal));
        }

        // a transmission that reaches one without a ONE/ONE end (0.5 S over ONE) states the unsearched transmission only
        var half = LightingRow(Pair(Term(0.5f, 0, SceneBlendInput.Zero), One));
        Assert.Contains("does not search one above it", half!.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("this equation is ONE/ONE", half.Description, StringComparison.Ordinal);
        var readsSource = LightingRow(Pair(SourceAlpha, SourceColor));
        Assert.Equal(BlendReasonCodes.BlendLitFallback, readsSource!.ReasonCode);
        Assert.Contains("which Blender cannot read from the lit closure", readsSource.Description,
            StringComparison.Ordinal);

        Assert.Null(LightingRow(Pair(One, Zero)));
        var multiplicative = LightingRow(Pair(Zero, SourceColor));
        Assert.Equal(BlendReasonCodes.BlendLitFallback, multiplicative!.ReasonCode);
        Assert.Contains("transmission term reads the source color", multiplicative.Description,
            StringComparison.Ordinal);
        Assert.Null(LightingRow(Pair(Zero, InverseSourceAlpha)));

        var unlit = new SceneMaterial("unlit", Vector4.One, unlit: true)
        {
            RenderState = new SceneRenderState(Pair(SourceColor, One))
        };
        Assert.DoesNotContain(Plan(Single(materials: [unlit])).Fidelity.Rows,
            r => r.FeatureId == "renderState/blend/lighting");
    }

    /// <summary>The lighting row of a lit material under one blend, or null.</summary>
    private static ModelFidelityRow? LightingRow(SceneBlendState blend)
    {
        return Plan(Single(materials: [Lit(blend)])).Fidelity.Rows
            .SingleOrDefault(r => r.FeatureId == "renderState/blend/lighting");
    }

    /// <summary>A lit material (the constructor defaults to unlit) whose only declared state is the blend.</summary>
    private static SceneMaterial Lit(SceneBlendState blend)
    {
        return new SceneMaterial("lit", Vector4.One, unlit: false) { RenderState = new SceneRenderState(blend) };
    }

    /// <summary>
    ///     Implemented typed constructions are Converted with separate Degraded evaluation limits;
    ///     unsupported legacy approximations remain Degraded.
    /// </summary>
    /// <param name="aim">The aim.</param>
    /// <param name="rigid">Whether rotation is non-minimized.</param>
    /// <param name="frontIsX">Use a +X front instead of the default +Z.</param>
    /// <param name="lockZ">Lock the +Z axis (the default front).</param>
    /// <param name="cameraRoll">Take the roll from the camera (minimum-arc rotation declares no roll rule).</param>
    /// <param name="supportedConstruction">Whether the importer implements the declared ideal rule.</param>
    [Theory]
    [InlineData(SceneBillboardAim.CameraPlane, true, true, false, false, true)]
    [InlineData(SceneBillboardAim.CameraPlane, false, false, false, false, true)]
    [InlineData(SceneBillboardAim.CameraPosition, false, false, false, false, true)]
    [InlineData(SceneBillboardAim.CameraPosition, true, false, true, false, false)]
    [InlineData(SceneBillboardAim.CameraPosition, true, false, false, true, false)]
    internal void BillboardConstructionKeepsApproximationLimits(SceneBillboardAim aim, bool rigid, bool frontIsX,
        bool lockZ, bool cameraRoll, bool supportedConstruction)
    {
        var billboard = new SceneBillboard(aim, lockZ ? Vector3.UnitZ : null, rigid, Vector3.Zero, Vector3.Zero,
            front: frontIsX ? Vector3.UnitX : Vector3.UnitZ, up: Vector3.UnitY,
            roll: !rigid ? null : cameraRoll ? SceneBillboardRoll.Camera : SceneBillboardRoll.FixedUp);
        var node = new SceneNode("b", Matrix4x4.Identity, meshIndex: 0) { Billboard = billboard };
        var plan = Plan(Single(nodes: [node]));
        var row = Row(plan, SceneElementKind.Node, "billboard", 0);
        Assert.Equal(supportedConstruction ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Degraded,
            row.Outcome);
        Assert.Equal(
            supportedConstruction ? BlendReasonCodes.BillboardConstraint : BlendReasonCodes.BillboardApproximated,
            row.ReasonCode);
        var limits = row;
        if (supportedConstruction)
        {
            limits = Row(plan, SceneElementKind.Node, "billboard/evaluation", 0);
            Assert.Equal(ModelFidelityOutcome.Degraded, limits.Outcome);
            Assert.Equal(BlendReasonCodes.BillboardEvaluationLimits, limits.ReasonCode);
        }
        else
        {
            Assert.DoesNotContain(plan.Fidelity.Rows, candidate => candidate.Target == row.Target
                                                                   && candidate.FeatureId == "billboard/evaluation");
        }

        Assert.NotNull(limits.Bounds);
        Assert.Equal("degrees", limits.Bounds.Unit);
        Assert.Equal(180d, limits.Bounds.MaximumError);
        Assert.Equal(180d, limits.Bounds.ObservedError);
    }

    /// <summary>
    ///     The locked axis is judged in node space: +Y locked in the document equals the node's +Y when the node
    ///     is unrotated (exact), and becomes the node's front axis when the node is rotated a quarter turn about X.
    /// </summary>
    [Fact]
    public void LockedAxisIsJudgedInNodeSpace()
    {
        // <summary>Creates a camera-position billboard with a locked Y axis, Z front and Y up.</summary>
        SceneBillboard Locked()
        {
            return new SceneBillboard(SceneBillboardAim.CameraPosition, Vector3.UnitY, true, Vector3.Zero, Vector3.Zero,
                front: Vector3.UnitZ, up: Vector3.UnitY);
        }

        var upright = new SceneNode("upright", Matrix4x4.Identity, meshIndex: 0) { Billboard = Locked() };
        Assert.Equal(ModelFidelityOutcome.Converted,
            Row(Plan(Single(nodes: [upright])), SceneElementKind.Node, "billboard", 0).Outcome);

        var turned = new SceneNode("turned", Matrix4x4.CreateRotationX(MathF.PI / 2), meshIndex: 0)
            { Billboard = Locked() };
        Assert.Equal(ModelFidelityOutcome.Degraded,
            Row(Plan(Single(nodes: [turned])), SceneElementKind.Node, "billboard", 0).Outcome);
    }
}
