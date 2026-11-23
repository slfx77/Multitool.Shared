// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks the orientation, billboard source-scale and presentation analyses on linear-slot nodes, whose quaternion
///     and Euler channels replace a stored slot that need not be a rotation.
/// </summary>
/// <remarks>
///     Every expected value is derived by hand from the slot determinants and stored scales. The proper slot has rows
///     (1, 0.25, 0), (0, 1, 0), (0, 0, 1): determinant +1, singular values about 1.133, 1 and 0.883, so no rotation
///     represents it. The reflected slot negates its first row: determinant -1. A driven rotation replaces either slot
///     with a proper rotation (determinant +1, singular values 1, 1, 1); translation and scale channels keep it.
/// </remarks>
public sealed class SceneLinearTrsAnalysisTests
{
    private const string SignedScale = "explicitly signed scale ancestry.";
    private static readonly Matrix4x4 ProperSlot = new(1, .25f, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
    private static readonly Matrix4x4 ReflectedSlot = new(-1, .25f, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
    private static readonly int[] NegativePair = [-1, -1];

    /// <summary>
    ///     A driven rotation replaces a reflected slot (rest sign -1) with a proper rotation (+1), so no sign holds across
    ///     the clip and the node and its child are unproved; an undriven rotation leaves the stored slot and its sign.
    ///     Controls: without the replacement rule the keyed and constant rows would keep -1, because the orientation proof
    ///     admits both of those rotation layouts; a rule that ignored the channel state would also clear the undriven row.
    /// </summary>
    /// <param name="state">The rotation channel's driving state.</param>
    /// <param name="expected">The proved sign of the node and of its child.</param>
    [Theory]
    [InlineData(SceneAnimationChannelState.Keyed, 0)]
    [InlineData(SceneAnimationChannelState.Constant, 0)]
    [InlineData(SceneAnimationChannelState.NotDriven, -1)]
    public void RotationReplacingAReflectedSlotIsUnproved(SceneAnimationChannelState state, int expected)
    {
        var source = Document([SlotNode(ReflectedSlot, Vector3.One, [1]), Child()],
            [new SceneAnimation("turn", [], transformTracks: [Channel(SceneTransformProperty.Rotation, state)])]);

        Assert.Equal(new[] { expected, expected }, Evaluate(source));
    }

    /// <summary>
    ///     Replacing a proper slot keeps the determinant's sign, which the stored scale alone then carries: a uniform
    ///     stored scale of -1 gives -1 at rest (-1 cubed times +1) and in the clip (-1 cubed times the rotation's +1).
    ///     Controls: a rule that cleared every rotation on a linear-slot node, or every rotation whose rest composite is
    ///     not positive, would return zero for the second row.
    /// </summary>
    /// <param name="scale">The uniform stored scale.</param>
    /// <param name="expected">Its sign, proved for the node and for its child.</param>
    [Theory]
    [InlineData(1f, 1)]
    [InlineData(-1f, -1)]
    public void RotationReplacingAProperSlotKeepsTheScaleSign(float scale, int expected)
    {
        var source = Document([SlotNode(ProperSlot, new Vector3(scale), [1]), Child()],
        [
            new SceneAnimation("turn", [], transformTracks:
                [Channel(SceneTransformProperty.Rotation, SceneAnimationChannelState.Keyed)])
        ]);

        Assert.Equal(new[] { expected, expected }, Evaluate(source));
    }

    /// <summary>
    ///     Translation and scale channels keep the stored slot, so a reflected slot keeps its rest sign through them,
    ///     beside an undriven rotation. Controls: clearing the sign for every channel on a linear-slot node returns zero,
    ///     and so does a scale proof that still required authored TRS components.
    /// </summary>
    [Fact]
    public void SlotRetainingChannelsKeepTheReflectedRestSign()
    {
        var source = Document([SlotNode(ReflectedSlot, Vector3.One, [1]), Child()],
        [
            new SceneAnimation("move", [], transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3]),
                new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 2, 2, 2]),
                Channel(SceneTransformProperty.Rotation, SceneAnimationChannelState.NotDriven)
            ])
        ]);

        Assert.Equal(NegativePair, Evaluate(source));
    }

    /// <summary>
    ///     A scale channel is bounded against the stored linear-slot scale, sign included, as a constant and as keys
    ///     from the stored value: on the stored side the rest sign holds (+1 for (2, 2, 2) and -1 for (-2, 2, 2) over the
    ///     proper slot), and across zero the node is unproved. Controls: a proof that still required authored TRS
    ///     components gives zero for the first and third rows; one that assumed a positive base scale gives zero for the
    ///     third; one that admitted any scale on a linear-slot node gives +1 for the second.
    /// </summary>
    /// <param name="stored">The stored X scale; Y and Z are 2.</param>
    /// <param name="sampled">The channel's X value; Y and Z stay 2.</param>
    /// <param name="expected">The proved sign.</param>
    [Theory]
    [InlineData(2f, 3f, 1)]
    [InlineData(2f, -3f, 0)]
    [InlineData(-2f, -3f, -1)]
    public void ScaleChannelsAreBoundedByTheStoredScale(float stored, float sampled, int expected)
    {
        var node = SlotNode(ProperSlot, new Vector3(stored, 2, 2));
        var constant = new SceneTransformTrack(0, SceneTransformProperty.Scale, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [sampled, 2, 2]);
        var keyed = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [stored, 2, 2, sampled, 2, 2]);

        foreach (var track in new[] { constant, keyed })
        {
            Assert.Equal(expected, Assert.Single(Evaluate(Document([node],
                [new SceneAnimation("scale", [], transformTracks: [track])]))));
        }
    }

    /// <summary>
    ///     A driven rotation on a linear-slot ancestor replaces the stored shear, so the singular values (about 1.133,
    ///     1 and 0.883) become 1, 1 and 1 and a billboard's rest-only source scalar no longer describes its ancestry; the
    ///     card and its parent are marked and presentation refuses the card. Controls: the same rotation on an authored
    ///     TRS ancestor stays unmarked (rejects "every rotation marks scale"), and an undriven rotation or a translation on
    ///     the linear-slot ancestor keeps the slot (rejects "every channel on a linear slot marks scale").
    /// </summary>
    /// <param name="linear">Whether the ancestor carries linear-slot components rather than authored TRS.</param>
    /// <param name="property">The animated component.</param>
    /// <param name="state">The channel's driving state.</param>
    /// <param name="expected">Whether the ancestor and the card are marked.</param>
    [Theory]
    [InlineData(true, SceneTransformProperty.Rotation, SceneAnimationChannelState.Keyed, true)]
    [InlineData(true, SceneTransformProperty.Rotation, SceneAnimationChannelState.Constant, true)]
    [InlineData(true, SceneTransformProperty.Rotation, SceneAnimationChannelState.NotDriven, false)]
    [InlineData(true, SceneTransformProperty.Translation, SceneAnimationChannelState.Keyed, false)]
    [InlineData(false, SceneTransformProperty.Rotation, SceneAnimationChannelState.Keyed, false)]
    public void SlotReplacingRotationMarksAnimatedSourceScale(bool linear, SceneTransformProperty property,
        SceneAnimationChannelState state, bool expected)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document([Parent(linear), Card()],
            [new SceneAnimation("channel", [], transformTracks: [Channel(property, state)])]);
        SceneValidation.ValidateStructure(source, token);

        Assert.Equal(new[] { expected, expected },
            SceneBillboardSourceScaleAnalysis.FindAnimatedScalePaths(source, token));
        if (expected)
        {
            var error = Assert.Throws<NotSupportedException>(() => new ScenePresentationWorkspace(source, 0, token));
            Assert.Contains("sampled source-scale", error.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Any Euler channel replaces a stored slot, so it marks a linear-slot ancestor and its card; on an authored TRS
    ///     ancestor it stays unmarked. Controls: the TRS row rejects "every Euler channel marks scale", and the linear-slot
    ///     row rejects an analysis that never visits Euler channels.
    /// </summary>
    /// <param name="linear">Whether the ancestor carries linear-slot components rather than authored TRS.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EulerRotationMarksOnlyLinearSlots(bool linear)
    {
        var token = TestContext.Current.CancellationToken;
        var axis = new SceneCurve(1, [0, 1], [0, 1]);
        var source = Document([Parent(linear), Card()],
        [
            new SceneAnimation("Euler", [],
                eulerRotationTracks: [new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, axis, axis, axis)])
        ]);
        SceneValidation.ValidateStructure(source, token);

        Assert.Equal(new[] { linear, linear }, SceneBillboardSourceScaleAnalysis.FindAnimatedScalePaths(source, token));
    }

    /// <summary>
    ///     A legacy facing card refuses an explicitly signed stored scale, from linear-slot components exactly as from
    ///     authored TRS, on the card or on an ancestor. The composite diag(-1, -1, 1) is a proper rotation in every
    ///     case, so a card that carries it in its stored slot, or as a plain matrix, faces normally. Controls: the
    ///     slot-borne and matrix-only cards reject a rule that reads the sign from the composite or the slot, and the
    ///     scale-borne card rejects a rule that reads authored TRS scale only.
    /// </summary>
    [Fact]
    public void PresentationRefusesOnlyAStoredNegativeScale()
    {
        var token = TestContext.Current.CancellationToken;
        var flip = Matrix4x4.CreateScale(-1, -1, 1);
        var negative = new Vector3(-1, -1, 1);
        var facing = new SceneNodePresentation(billboard: SceneBillboardMode.AxialY);
        var scaleBorne = new SceneNode("card", new SceneLinearTrs(Vector3.Zero, Matrix4x4.Identity, negative),
            meshIndex: 0, presentation: facing);
        var slotBorne = new SceneNode("card", new SceneLinearTrs(Vector3.Zero, flip, Vector3.One), meshIndex: 0,
            presentation: facing);
        var matrixOnly = new SceneNode("card", flip, meshIndex: 0, presentation: facing);
        var authored = new SceneNode("card", new SceneTrs(Vector3.Zero, Quaternion.Identity, negative), meshIndex: 0,
            presentation: facing);
        var ancestor = new SceneNode("parent", new SceneLinearTrs(Vector3.Zero, Matrix4x4.Identity, negative), [1]);
        var card = new SceneNode("card", Matrix4x4.Identity, meshIndex: 0, presentation: facing);

        // One rest composite in value (the scale-borne card carries negative zeros the others do not).
        Assert.Equal(flip, scaleBorne.LocalTransform);
        Assert.Equal(flip, slotBorne.LocalTransform);
        Assert.Equal("Billboard node 0 has " + SignedScale, Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(FacingDocument(scaleBorne), 0, token)).Message);
        Assert.Equal("Billboard node 0 has " + SignedScale, Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(FacingDocument(authored), 0, token)).Message);
        Assert.Equal("Billboard node 1 has " + SignedScale, Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(FacingDocument(ancestor, card), 0, token)).Message);
        Assert.True(new ScenePresentationWorkspace(FacingDocument(slotBorne), 0, token).RequiresCamera);
        Assert.True(new ScenePresentationWorkspace(FacingDocument(matrixOnly), 0, token).RequiresCamera);
    }

    /// <summary>Creates a linear-slot node at the origin with the given stored slot and scale.</summary>
    /// <param name="slot">The stored rotation slot, kept exactly.</param>
    /// <param name="scale">The stored scale.</param>
    /// <param name="children">The child domain.</param>
    /// <returns>An immutable node whose rest is the element-rule composite.</returns>
    private static SceneNode SlotNode(Matrix4x4 slot, Vector3 scale, IEnumerable<int>? children = null)
    {
        return new SceneNode("slot", new SceneLinearTrs(Vector3.Zero, slot, scale), children);
    }

    /// <summary>Creates an identity authored TRS child whose proved sign is its parent's.</summary>
    /// <returns>An immutable node.</returns>
    private static SceneNode Child()
    {
        return new SceneNode("child", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
    }

    /// <summary>Creates the card's parent: the proper sheared slot, or the identity as authored TRS components.</summary>
    /// <param name="linear">Whether the parent carries linear-slot components.</param>
    /// <returns>An immutable node whose only child is node 1.</returns>
    private static SceneNode Parent(bool linear)
    {
        return linear
            ? SlotNode(ProperSlot, Vector3.One, [1])
            : new SceneNode("parent", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1]);
    }

    /// <summary>Creates a camera-plane card that declares a rest-only source scalar of one.</summary>
    /// <returns>An immutable matrix-only node.</returns>
    private static SceneNode Card()
    {
        return new SceneNode("card", Matrix4x4.Identity)
        {
            Billboard = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
                front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.Camera)
            {
                SourceScale = new SceneBillboardSourceScale(1)
            }
        };
    }

    /// <summary>Creates one channel on node 0: keys from rest to a second value, that value as a constant, or undriven.</summary>
    /// <param name="property">Rotation (identity to a half turn about +Y) or translation (origin to (1, 2, 3)).</param>
    /// <param name="state">The driving state.</param>
    /// <returns>A structurally valid channel.</returns>
    private static SceneTransformTrack Channel(SceneTransformProperty property, SceneAnimationChannelState state)
    {
        float[] keys = property == SceneTransformProperty.Rotation ? [0, 0, 0, 1, 0, 1, 0, 0] : [0, 0, 0, 1, 2, 3];
        return state switch
        {
            SceneAnimationChannelState.Keyed => new SceneTransformTrack(0, property, [0, 1], keys),
            SceneAnimationChannelState.Constant => new SceneTransformTrack(0, property, [], [], state: state,
                staticValue: keys[(keys.Length / 2)..]),
            _ => new SceneTransformTrack(0, property, [], [], state: state)
        };
    }

    /// <summary>Creates one hierarchy rooted at node zero without geometry.</summary>
    /// <param name="nodes">The exact node domain.</param>
    /// <param name="animations">Independent clips.</param>
    /// <returns>The immutable document.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<SceneAnimation>? animations = null)
    {
        return new ModelDocument("fixture", "linear-slot analysis", [new SceneDefinition("scene", [0])], nodes, [],
            animations: animations);
    }

    /// <summary>Creates a presentation scene rooted at node zero with the one triangle its facing cards place.</summary>
    /// <param name="nodes">The exact node domain.</param>
    /// <returns>The immutable document.</returns>
    private static ModelDocument FacingDocument(params SceneNode[] nodes)
    {
        return new ModelDocument("fixture", "linear-slot facing", [new SceneDefinition("scene", [0])], nodes,
            [new SceneMesh("mesh", [SceneTriangleInspectionTestScenes.Triangle(0)])]);
    }

    /// <summary>Validates the public helper's required input before evaluating the orientation proof.</summary>
    /// <param name="document">The test source.</param>
    /// <returns>The signed proof per node.</returns>
    private static int[] Evaluate(ModelDocument document)
    {
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        return SceneTransformOrientation.Evaluate(document, token: TestContext.Current.CancellationToken);
    }
}
