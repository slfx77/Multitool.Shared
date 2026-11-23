using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks additive source-facing contracts, exact evidence retention, and rejection of unrepresentable legacy
///     rules.
/// </summary>
public sealed class SceneBillboardContractTests
{
    /// <summary>The original constructor keeps its runtime signature, named arguments, defaults and existing enum values.</summary>
    [Fact]
    public void OriginalConstructorAndDefaultsRemainAvailable()
    {
        Assert.NotNull(typeof(SceneBillboard).GetConstructor([
            typeof(SceneBillboardAim?), typeof(Vector3?), typeof(bool?), typeof(Vector3), typeof(Vector3),
            typeof(ulong?), typeof(Vector3?), typeof(Vector3?), typeof(SceneBillboardRoll?)
        ]));
        var minimal = new SceneBillboard(SceneBillboardAim.CameraPlane, null, null, Vector3.Zero, Vector3.Zero);
        var named = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true,
            Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ,
            Vector3.UnitY, SceneBillboardRoll.Camera);
        Assert.Null(minimal.LockedAxisFrame);
        Assert.Null(minimal.Reflection);
        Assert.Null(minimal.PlaneFallbackCosine);
        Assert.Null(minimal.UnfacedDistanceSquared);
        Assert.Null(minimal.PlaneFallbackEdge);
        Assert.Equal(SceneValueProvenance.Unknown, minimal.FacingProvenance);
        Assert.Equal(SceneValueProvenance.Unknown, minimal.ScheduleProvenance);
        Assert.Null(minimal.FacingEvidence);
        Assert.Null(minimal.ScheduleEvidence);
        Assert.Equal(0, (int)SceneBillboardRoll.Camera);
        Assert.Equal(1, (int)SceneBillboardRoll.FixedUp);
        Assert.Equal(SceneBillboardMode.CameraPlane,
            SceneNodePresentation.FromSourceBillboard(named, Basis()).Billboard);
    }

    /// <summary>All additions retain exact values, including non-unit vectors, signed zero, and untrimmed evidence.</summary>
    [Fact]
    public void ExtendedStateRetainsExactReaderValues()
    {
        const string facing = "  reader rule\r\ncamera premise: κ ≤ 4u  ";
        const string schedule = "\tanimated locals → facing → descendants\n";
        var reflection = new Vector3(float.Epsilon, -0f, float.MaxValue);
        var source = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true,
            new Vector3(3, 4, 5), new Vector3(6, 7, 8), ulong.MaxValue, 2 * Vector3.UnitZ, 3 * Vector3.UnitY,
            SceneBillboardRoll.CameraSwung, null, reflection, .75, -0d, Math.Acos(.75),
            SceneValueProvenance.ReverseEngineered, facing, SceneValueProvenance.Authored, schedule);
        Assert.Equal(new Vector3(3, 4, 5), source.Pivot);
        Assert.Equal(new Vector3(6, 7, 8), source.Anchor);
        Assert.Equal(ulong.MaxValue, source.RawMode);
        Assert.Equal(2 * Vector3.UnitZ, source.Front);
        Assert.Equal(3 * Vector3.UnitY, source.Up);
        Assert.Equal(SceneBillboardRoll.CameraSwung, source.Roll);
        Assert.Equal(reflection, source.Reflection);
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f), BitConverter.SingleToInt32Bits(source.Reflection!.Value.Y));
        Assert.Equal(.75, source.PlaneFallbackCosine);
        Assert.Equal(BitConverter.DoubleToInt64Bits(-0d),
            BitConverter.DoubleToInt64Bits(source.UnfacedDistanceSquared!.Value));
        Assert.Equal(Math.Acos(.75), source.PlaneFallbackEdge);
        Assert.Equal(SceneValueProvenance.ReverseEngineered, source.FacingProvenance);
        Assert.Equal(SceneValueProvenance.Authored, source.ScheduleProvenance);
        Assert.Same(facing, source.FacingEvidence);
        Assert.Same(schedule, source.ScheduleEvidence);
    }

    /// <summary>
    ///     Node locks turn an independent local axis while document locks replace orientation with a declared front/up
    ///     pair.
    /// </summary>
    [Fact]
    public void ExplicitFramesPreserveTheirDifferentCoordinateSemantics()
    {
        var node = WithFrame(SceneBillboardAxisFrame.Node, 7 * Vector3.UnitY, false, Vector3.UnitZ, null);
        var document = WithFrame(SceneBillboardAxisFrame.Document, 9 * Vector3.UnitX, true, Vector3.UnitZ,
            Vector3.UnitY);
        var unresolved = WithFrame(SceneBillboardAxisFrame.Node, Vector3.UnitY, false, null, null);
        Assert.Equal(SceneBillboardAxisFrame.Node, node.LockedAxisFrame);
        Assert.Equal(7 * Vector3.UnitY, node.LockedAxis);
        Assert.False(node.Rigid);
        Assert.Equal(SceneBillboardAxisFrame.Document, document.LockedAxisFrame);
        Assert.Equal(9 * Vector3.UnitX, document.LockedAxis);
        Assert.True(document.Rigid);
        Assert.Null(unresolved.Front);
    }

    /// <summary>Missing axes, contradictory rotation policies and degenerate node-axis turns fail at construction.</summary>
    [Fact]
    public void InvalidFrameCombinationsNameTheInvalidArgument()
    {
        Assert.Equal("lockedAxis", Assert.Throws<ArgumentException>(() =>
            WithFrame(SceneBillboardAxisFrame.Node, null, false, Vector3.UnitZ, null)).ParamName);
        Assert.Equal("rigid", Assert.Throws<ArgumentException>(() =>
            WithFrame(SceneBillboardAxisFrame.Node, Vector3.UnitY, true, Vector3.UnitZ, null)).ParamName);
        Assert.Equal("rigid", Assert.Throws<ArgumentException>(() =>
            WithFrame(SceneBillboardAxisFrame.Node, Vector3.UnitY, null, Vector3.UnitZ, null)).ParamName);
        Assert.Equal("lockedAxis", Assert.Throws<ArgumentException>(() =>
            WithFrame(SceneBillboardAxisFrame.Node, -2 * Vector3.UnitZ, false, Vector3.UnitZ, null)).ParamName);
        Assert.Equal("rigid", Assert.Throws<ArgumentException>(() =>
            WithFrame(SceneBillboardAxisFrame.Document, Vector3.UnitY, false, Vector3.UnitZ, Vector3.UnitY)).ParamName);
        Assert.Equal("front", Assert.Throws<ArgumentException>(() =>
            WithFrame(SceneBillboardAxisFrame.Document, Vector3.UnitY, true, null, Vector3.UnitY)).ParamName);
        Assert.Equal("up", Assert.Throws<ArgumentException>(() =>
            WithFrame(SceneBillboardAxisFrame.Document, Vector3.UnitY, true, Vector3.UnitZ, null)).ParamName);
        Assert.Equal("up", Assert.Throws<ArgumentException>(() =>
            WithFrame(SceneBillboardAxisFrame.Document, Vector3.UnitY, true, Vector3.UnitZ, -Vector3.UnitZ)).ParamName);
        Assert.Equal("roll", Assert.Throws<ArgumentException>(() => new SceneBillboard(
            SceneBillboardAim.CameraPosition, Vector3.UnitY, true, Vector3.Zero, Vector3.Zero, null,
            Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.FixedUp, SceneBillboardAxisFrame.Document)).ParamName);
    }

    /// <summary>New roll modes require declared replacement axes and camera-swung roll requires a position target.</summary>
    [Fact]
    public void NewRollRulesRequireTheirOrientationInputs()
    {
        var nodeUp = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.NodeUp);
        Assert.Equal(SceneBillboardRoll.NodeUp, nodeUp.Roll);
        Assert.Throws<ArgumentException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane, null, false,
            Vector3.Zero, Vector3.Zero, front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.NodeUp));
        Assert.Throws<ArgumentException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane, null, null,
            Vector3.Zero, Vector3.Zero, front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.NodeUp));
        Assert.Throws<ArgumentException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane, null, true,
            Vector3.Zero, Vector3.Zero, up: Vector3.UnitY, roll: SceneBillboardRoll.NodeUp));
        Assert.Throws<ArgumentException>(() => new SceneBillboard(SceneBillboardAim.CameraPosition, null, true,
            Vector3.Zero, Vector3.Zero, front: Vector3.UnitZ, roll: SceneBillboardRoll.CameraSwung));
        Assert.Equal("aim", Assert.Throws<ArgumentException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane,
            null, true, Vector3.Zero, Vector3.Zero, front: Vector3.UnitZ, up: Vector3.UnitY,
            roll: SceneBillboardRoll.CameraSwung)).ParamName);
    }

    /// <summary>Cosine limits are open at negative one and closed at positive one, with no inferred source threshold.</summary>
    [Fact]
    public void ScalarBoundariesRetainTheirDeclaredComparisonRules()
    {
        var widest = WithThresholds(Math.BitIncrement(-1));
        var narrowest = WithThresholds(1, 0, 0);
        var finite = WithThresholds(.5, double.MaxValue, Math.Acos(.5));
        Assert.Equal(Math.BitIncrement(-1), widest.PlaneFallbackCosine);
        Assert.Equal(1d, narrowest.PlaneFallbackCosine);
        Assert.Equal(0d, narrowest.UnfacedDistanceSquared);
        Assert.Equal(0d, narrowest.PlaneFallbackEdge);
        Assert.Equal(double.MaxValue, finite.UnfacedDistanceSquared);
        Assert.Equal(Math.Acos(.5), finite.PlaneFallbackEdge);
        Assert.Throws<ArgumentOutOfRangeException>(() => WithThresholds(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => WithThresholds(Math.BitIncrement(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => WithThresholds(null, -double.Epsilon));
        Assert.Throws<ArgumentOutOfRangeException>(() => WithThresholds(.5, edge: Math.BitDecrement(Math.Acos(.5))));
        Assert.Throws<ArgumentOutOfRangeException>(() => WithThresholds(1, edge: Math.PI / 2));
        Assert.Throws<ArgumentException>(() => WithThresholds(null, edge: 0));
    }

    /// <summary>Every optional scalar rejects nonfinite input before it can become an unbounded branch or fidelity claim.</summary>
    /// <param name="value">A nonfinite scalar.</param>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ScalarValuesMustBeFinite(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WithThresholds(value));
        Assert.Throws<ArgumentOutOfRangeException>(() => WithThresholds(null, value));
        Assert.Throws<ArgumentOutOfRangeException>(() => WithThresholds(1, edge: value));
    }

    /// <summary>Position-facing thresholds never apply to plane aim or to a locked axis.</summary>
    [Fact]
    public void ThresholdsRequireUnlockedPositionFacing()
    {
        Assert.Equal("planeFallbackCosine", Assert.Throws<ArgumentException>(() => new SceneBillboard(
            SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ,
            Vector3.UnitY, SceneBillboardRoll.Camera, null, planeFallbackCosine: .5)).ParamName);
        Assert.Equal("unfacedDistanceSquared", Assert.Throws<ArgumentException>(() => new SceneBillboard(
            SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ,
            Vector3.UnitY, SceneBillboardRoll.Camera, null, unfacedDistanceSquared: 0)).ParamName);
        Assert.Throws<ArgumentException>(() => new SceneBillboard(SceneBillboardAim.CameraPosition, Vector3.UnitY,
            true, Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ, Vector3.UnitY,
            SceneBillboardRoll.FixedUp, null, planeFallbackCosine: .5));
        Assert.Throws<ArgumentException>(() => new SceneBillboard(SceneBillboardAim.CameraPosition, Vector3.UnitY,
            true, Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ, Vector3.UnitY,
            SceneBillboardRoll.FixedUp, null, unfacedDistanceSquared: 0));
    }

    /// <summary>Reflections require a direction, and new categorical fields reject undefined values.</summary>
    [Fact]
    public void NewDirectionsAndEnumsAreValidated()
    {
        foreach (var invalid in new[]
                     { Vector3.Zero, new Vector3(float.NaN, 0, 0), new Vector3(0, float.PositiveInfinity, 0) })
        {
            Assert.Equal("reflection", Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboard(
                SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ,
                Vector3.UnitY, SceneBillboardRoll.Camera, null, invalid)).ParamName);
        }

        Assert.Equal("lockedAxisFrame", Assert.Throws<ArgumentOutOfRangeException>(() =>
            WithFrame((SceneBillboardAxisFrame)99, Vector3.UnitY, true, Vector3.UnitZ, Vector3.UnitY)).ParamName);
        Assert.Equal("facingProvenance", Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboard(
            SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ,
            Vector3.UnitY, SceneBillboardRoll.Camera, null, facingProvenance: (SceneValueProvenance)99)).ParamName);
        Assert.Equal("scheduleProvenance", Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboard(
            SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ,
            Vector3.UnitY, SceneBillboardRoll.Camera, null, scheduleProvenance: (SceneValueProvenance)99)).ParamName);
    }

    /// <summary>Legacy presentation rejects new behavior while provenance alone leaves an exactly matching policy unchanged.</summary>
    [Fact]
    public void LegacyDerivationDoesNotDiscardNewFacingBehavior()
    {
        var reflected = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null, Vector3.UnitX);
        var nodeUp = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.NodeUp);
        var cameraSwung = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.CameraSwung);
        foreach (var source in new[]
                 {
                     reflected, nodeUp, cameraSwung, WithThresholds(1), WithThresholds(null, 0),
                     WithThresholds(1, edge: 0),
                     WithFrame(SceneBillboardAxisFrame.Node, Vector3.UnitY, false, Vector3.UnitZ, Vector3.UnitY)
                 })
        {
            Assert.Throws<NotSupportedException>(() => SceneNodePresentation.FromSourceBillboard(source, Basis()));
        }

        var evidenceOnly = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null,
            facingProvenance: SceneValueProvenance.Authored, facingEvidence: "source declaration",
            scheduleProvenance: SceneValueProvenance.ReverseEngineered, scheduleEvidence: "draw schedule");
        Assert.Equal(SceneBillboardMode.CameraPlane,
            SceneNodePresentation.FromSourceBillboard(evidenceOnly, Basis()).Billboard);
    }

    /// <summary>Creates a frame fixture with caller-controlled directions and no unrelated roll rule.</summary>
    /// <param name="frame">The lock's coordinate frame.</param>
    /// <param name="axis">The declared lock.</param>
    /// <param name="rigid">The replacement or turn policy.</param>
    /// <param name="front">The optional node front.</param>
    /// <param name="up">The optional node up.</param>
    /// <returns>The validated exact source declaration.</returns>
    private static SceneBillboard WithFrame(SceneBillboardAxisFrame frame, Vector3? axis, bool? rigid, Vector3? front,
        Vector3? up)
    {
        return new SceneBillboard(SceneBillboardAim.CameraPosition, axis, rigid, Vector3.Zero, Vector3.Zero, null,
            front, up, null,
            frame);
    }

    /// <summary>Creates an unlocked position-facing fixture for independent threshold validation.</summary>
    /// <param name="cosine">The plane-fallback cosine.</param>
    /// <param name="distanceSquared">The unfaced radius squared.</param>
    /// <param name="edge">The reader's angular bound.</param>
    /// <returns>The validated exact threshold declaration.</returns>
    private static SceneBillboard WithThresholds(double? cosine, double? distanceSquared = null, double? edge = null)
    {
        return new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero, null,
            Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.NodeUp, null,
            planeFallbackCosine: cosine, unfacedDistanceSquared: distanceSquared, planeFallbackEdge: edge);
    }

    /// <summary>Supplies the exact existing normalized legacy convention without a basis conversion.</summary>
    /// <returns>A right-handed Y-up, Z-front coordinate declaration.</returns>
    private static SceneSourceBasis Basis()
    {
        return new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded);
    }
}
