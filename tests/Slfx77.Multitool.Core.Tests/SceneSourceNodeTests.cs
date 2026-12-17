using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact node-purpose and billboard storage, conservative derivation, and legacy fail-closed behavior.</summary>
public sealed class SceneSourceNodeTests
{
    /// <summary>Repeated labels retain indexed identity, original transforms, and the same immutable source declaration.</summary>
    [Fact]
    public void SourceNodesRetainIndexedIdentityAndExactState()
    {
        var billboard = new SceneBillboard(SceneBillboardAim.CameraPosition, new Vector3(0, 0, 7), false,
            new Vector3(-3, 2, 5), new Vector3(10, -20, 30), 9,
            new Vector3(0, -2, 0), new Vector3(0, 0, 3));
        var matrix = Matrix4x4.CreateScale(2, 3, -4) * Matrix4x4.CreateTranslation(11, 12, 13);
        var source = new SceneNode("same", matrix, [1]) { Role = SceneNodeRole.Helper, Billboard = billboard };
        var child = new SceneNode("same", Matrix4x4.CreateTranslation(5, 6, 7)) { Role = SceneNodeRole.Marker };
        var document = new ModelDocument("fixture", "nodes", [new SceneDefinition("scene", [0])], [source, child], []);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Same(source, document.Nodes[0]);
        Assert.Same(child, document.Nodes[1]);
        Assert.Same(billboard, document.Nodes[0].Billboard);
        Assert.Equal(matrix, source.LocalTransform);
        Assert.Equal([1], source.Children);
        Assert.Equal(SceneNodeRole.Helper, source.Role);
        Assert.Equal(new Vector3(0, 0, 7), billboard.LockedAxis);
        Assert.False(billboard.Rigid);
        Assert.Equal(new Vector3(-3, 2, 5), billboard.Pivot);
        Assert.Equal(new Vector3(10, -20, 30), billboard.Anchor);
        Assert.Equal(new Vector3(0, -2, 0), billboard.Front);
        Assert.Equal(new Vector3(0, 0, 3), billboard.Up);
        Assert.Equal(9UL, billboard.RawMode);
    }

    /// <summary>A native numeric mode never causes an aim, source front, roll or rigid rule to be fabricated.</summary>
    /// <param name="rawMode">An uninterpreted example from the full unsigned mode domain.</param>
    [Theory]
    [InlineData(0UL)]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(4UL)]
    [InlineData(5UL)]
    [InlineData(9UL)]
    [InlineData(ulong.MaxValue)]
    public void RawModesRemainUninterpreted(ulong rawMode)
    {
        var billboard = new SceneBillboard(null, null, null, Vector3.Zero, Vector3.Zero, rawMode);
        var document = Document(new SceneNode("raw", Matrix4x4.Identity) { Billboard = billboard });
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Equal(rawMode, billboard.RawMode);
        Assert.Null(billboard.Aim);
        Assert.Null(billboard.Front);
        Assert.Null(billboard.Up);
        Assert.Null(billboard.Rigid);
        Assert.Null(billboard.Roll);
        Assert.Throws<NotSupportedException>(() => SceneNodePresentation.FromSourceBillboard(billboard, Basis()));
    }

    /// <summary>Purpose and raw facing additions remain absent for existing callers, including the TRS constructor.</summary>
    [Fact]
    public void LegacyDefaultsAndExplicitTransformRoleRemainCompatible()
    {
        var ordinary = new SceneNode("legacy", new SceneTrs(Vector3.One, Quaternion.Identity, Vector3.One));
        Assert.Null(ordinary.Role);
        Assert.Null(ordinary.Billboard);
        SceneValidation.Validate(Document(ordinary), TestContext.Current.CancellationToken);
        SceneValidation.Validate(Document(new SceneNode("transform", Matrix4x4.Identity)
            { Role = SceneNodeRole.Transform }), TestContext.Current.CancellationToken);
    }

    /// <summary>Every behavior-bearing role is structurally valid but must be explicitly lowered before legacy consumption.</summary>
    /// <param name="role">The source node purpose that has no implicit legacy rendering policy.</param>
    [Theory]
    [InlineData(SceneNodeRole.Joint)]
    [InlineData(SceneNodeRole.Helper)]
    [InlineData(SceneNodeRole.Marker)]
    [InlineData(SceneNodeRole.Collision)]
    [InlineData(SceneNodeRole.NoDraw)]
    public void SourceRolesRequireLegacyLowering(SceneNodeRole role)
    {
        var document = Document(new SceneNode("source", Matrix4x4.Identity) { Role = role });
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new ScenePoseEvaluator(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Undefined enum values fail structurally rather than silently becoming ordinary nodes.</summary>
    [Fact]
    public void UndefinedRoleFailsStructuralValidation()
    {
        var document = Document(new SceneNode("bad", Matrix4x4.Identity) { Role = (SceneNodeRole)999 });
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     The one derivation function retains independent sky and flipbook state while matching exact camera roll
    ///     semantics.
    /// </summary>
    [Fact]
    public void ExplicitCameraPlaneDerivesWithoutChangingSource()
    {
        var source = Normalized(SceneBillboardAim.CameraPlane, SceneBillboardRoll.Camera);
        var flipbook = new SceneFlipbookFrame("source-frame", 0, 1, .25);
        var presentation = SceneNodePresentation.FromSourceBillboard(source, Basis(), true, flipbook);
        Assert.Equal(SceneBillboardMode.CameraPlane, presentation.Billboard);
        Assert.True(presentation.IsSky);
        Assert.Same(flipbook, presentation.Flipbook);
        var node = new SceneNode("camera", Matrix4x4.CreateTranslation(2, 3, 4), presentation: presentation)
            { Billboard = source };
        var document = Document(node, Basis());
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Same(source, node.Billboard);
        Assert.Same(presentation, node.Presentation);
        Assert.Equal(Matrix4x4.CreateTranslation(2, 3, 4), node.LocalTransform);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        var lowered = Document(new SceneNode(node.Name, node.LocalTransform, presentation: presentation), Basis());
        SceneValidation.Validate(lowered, TestContext.Current.CancellationToken);
    }

    /// <summary>Yaw-only legacy behavior is derived only from explicit eye-facing, fixed-up rotation around +Y.</summary>
    [Fact]
    public void ExplicitEyeFacingAxialPolicyDerivesExactly()
    {
        var source = Normalized(SceneBillboardAim.CameraPosition, SceneBillboardRoll.FixedUp, Vector3.UnitY);
        var presentation = SceneNodePresentation.FromSourceBillboard(source, Basis());
        Assert.Equal(SceneBillboardMode.AxialY, presentation.Billboard);
        SceneValidation.ValidateStructure(Document(new SceneNode("axial", Matrix4x4.Identity,
            presentation: presentation) { Billboard = source }, Basis()), TestContext.Current.CancellationToken);
    }

    /// <summary>Different legacy facing is a contradiction even when both forms are individually valid.</summary>
    [Fact]
    public void ContradictoryPresentationFailsStructuralValidation()
    {
        var document = Document(new SceneNode("mismatch", Matrix4x4.Identity,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY))
            { Billboard = Normalized(SceneBillboardAim.CameraPlane, SceneBillboardRoll.Camera) }, Basis());
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     A sky-only presentation declares no legacy billboard; unresolved source facing may coexist without a
    ///     fabricated summary.
    /// </summary>
    [Fact]
    public void IndependentSkyRuleDoesNotClaimUnsupportedFacing()
    {
        var node = new SceneNode("sky", Matrix4x4.Identity, presentation: new SceneNodePresentation(true))
            { Billboard = new SceneBillboard(null, null, null, Vector3.Zero, Vector3.Zero, 600) };
        SceneValidation.ValidateStructure(Document(node), TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(node), TestContext.Current.CancellationToken));
    }

    /// <summary>Unknown, minimum-arc, free eye-facing and nonzero-offset rules never acquire an approximate legacy billboard.</summary>
    /// <param name="kind">The unsupported component varied independently of the exact baseline.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void UnsupportedFacingStateIsRetainedButNeverApproximated(int kind)
    {
        var source = new SceneBillboard(
            kind == 0 ? null : kind == 1 ? SceneBillboardAim.CameraPosition : SceneBillboardAim.CameraPlane,
            kind == 2 ? Vector3.UnitZ : null,
            kind == 3 ? false : true,
            kind == 4 ? Vector3.UnitX : Vector3.Zero,
            kind == 5 ? Vector3.UnitX : Vector3.Zero,
            10,
            kind == 6 ? -Vector3.UnitZ : Vector3.UnitZ,
            kind == 7 ? 2 * Vector3.UnitY : Vector3.UnitY,
            kind is 3 or 8 ? null : SceneBillboardRoll.Camera);
        SceneValidation.ValidateStructure(Document(new SceneNode("retained", Matrix4x4.Identity)
            { Billboard = source }), TestContext.Current.CancellationToken);
        Assert.Throws<NotSupportedException>(() => SceneNodePresentation.FromSourceBillboard(source, Basis()));
        var contradictory = new SceneNode("unsupported", Matrix4x4.Identity,
            presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane)) { Billboard = source };
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(
            Document(contradictory, Basis()), TestContext.Current.CancellationToken));
    }

    /// <summary>Source basis normalization is not inferred from a provenance flag, absent metadata, or scaled axis vectors.</summary>
    [Fact]
    public void NonNormalizedAndUnknownBasisCannotDeriveLegacyPresentation()
    {
        var source = Normalized(SceneBillboardAim.CameraPlane, SceneBillboardRoll.Camera);
        var nifBasis = new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.RightHanded,
            true);
        Assert.Throws<NotSupportedException>(() => SceneNodePresentation.FromSourceBillboard(source, nifBasis));
        Assert.Throws<NotSupportedException>(() =>
            SceneNodePresentation.FromSourceBillboard(source, SceneSourceBasis.Unknown));
        Assert.Throws<NotSupportedException>(() => SceneNodePresentation.FromSourceBillboard(source,
            new SceneSourceBasis(2 * Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded)));
        var noBasis = Document(new SceneNode("unknown-basis", Matrix4x4.Identity,
            presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane)) { Billboard = source });
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(noBasis, TestContext.Current.CancellationToken));
    }

    /// <summary>Finite subnormal and maximum vectors survive storage without overflow, underflow or normalization.</summary>
    [Fact]
    public void FiniteExtremeDirectionsAndOffsetsAreRetained()
    {
        var front = new Vector3(float.Epsilon, 0, 0);
        var up = new Vector3(0, float.MaxValue, 0);
        var anchor = new Vector3(float.MaxValue, -float.MaxValue, -0f);
        var source = new SceneBillboard(SceneBillboardAim.CameraPosition, front, null, anchor, anchor,
            front: front, up: up);
        Assert.Equal(front, source.Front);
        Assert.Equal(up, source.Up);
        Assert.Equal(anchor, source.Anchor);
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f), BitConverter.SingleToInt32Bits(source.Pivot.Z));
    }

    /// <summary>Invalid numeric and enum domains fail before any malformed immutable billboard can be retained.</summary>
    [Fact]
    public void MalformedBillboardArgumentsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboard((SceneBillboardAim)300, null, null,
            Vector3.Zero, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane, null, true,
            Vector3.Zero, Vector3.Zero, roll: (SceneBillboardRoll)300));
        Assert.Throws<ArgumentException>(() => new SceneBillboard(null, null, null, Vector3.Zero, Vector3.Zero));
        Assert.Throws<ArgumentException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane, null, false,
            Vector3.Zero, Vector3.Zero, roll: SceneBillboardRoll.Camera));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane, Vector3.Zero,
            null,
            Vector3.Zero, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane, null, null,
            new Vector3(float.NaN, 0, 0), Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane, null, null,
            Vector3.Zero, new Vector3(0, float.PositiveInfinity, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane, null, null,
            Vector3.Zero, Vector3.Zero, front: Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane, null, null,
            Vector3.Zero, Vector3.Zero, up: new Vector3(0, 0, float.NegativeInfinity)));
        Assert.Throws<ArgumentException>(() => new SceneBillboard(SceneBillboardAim.CameraPlane, null, null,
            Vector3.Zero, Vector3.Zero, front: Vector3.UnitY, up: -2 * Vector3.UnitY));
    }

    /// <summary>
    ///     Builds a minimal indexed hierarchy fixture without introducing materials or geometry unrelated to source-node
    ///     validation.
    /// </summary>
    /// <param name="node">The exact node object retained by the fixture.</param>
    /// <param name="basis">Optional exact coordinate metadata.</param>
    /// <returns>A single-root immutable document.</returns>
    private static ModelDocument Document(SceneNode node, SceneSourceBasis? basis = null)
    {
        return new ModelDocument("fixture", "source-node", [new SceneDefinition("scene", [0])], [node], [],
            sourceBasis: basis);
    }

    /// <summary>Declares the exact coordinate convention already required by legacy presentation.</summary>
    /// <returns>An explicit right-handed, unit-axis +Y-up/+Z-front basis.</returns>
    private static SceneSourceBasis Basis()
    {
        return new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ,
            SceneHandedness.RightHanded, provenance: SceneValueProvenance.Authored, right: Vector3.UnitX);
    }

    /// <summary>Supplies every facing rule needed by the narrow exact derivation tests.</summary>
    /// <param name="aim">The explicit target kind.</param>
    /// <param name="roll">The explicit non-minimized roll rule.</param>
    /// <param name="axis">An optional exact locked axis.</param>
    /// <returns>An origin-pivoted normalized source billboard.</returns>
    private static SceneBillboard Normalized(SceneBillboardAim aim, SceneBillboardRoll roll, Vector3? axis = null)
    {
        return new SceneBillboard(aim, axis, true, Vector3.Zero, Vector3.Zero, front: Vector3.UnitZ, up: Vector3.UnitY,
            roll: roll);
    }
}
