// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Evaluates linear-slot nodes against an independent element rule and the unchanged TRS-node arithmetic.</summary>
/// <remarks>
///     The stored slot is L = a I + b P: b = 0.9993215f is the squared amplitude of a pelvis-like non-unit
///     quaternion, a = 1 - b is exact in Float32 and P is the 120 degree rotation taking x to y, y to z and z to x.
///     L is not orthonormal (maximum |L L^T - I| about 1.36e-3, singular values 1, 0.99898 and 0.99898). Its three
///     zero entries and the stored translation's x are negative zeros, so bit comparisons see any decomposed,
///     normalized, transposed or Matrix4x4-product reading. The fixture members are shared with
///     <see cref="ScenePoseLayerLinearTrsTests" />.
/// </remarks>
public sealed class ScenePoseLinearTrsTests
{
    /// <summary>The negative zero stored in the slot and in the translation.</summary>
    internal static readonly float NegativeZero = BitConverter.Int32BitsToSingle(int.MinValue);

    /// <summary>b = 0.9993215f (0x3F7FD389), the weight of P in the stored slot.</summary>
    internal static readonly float SlotWeight = BitConverter.Int32BitsToSingle(0x3F7FD389);

    /// <summary>a = 1 - b (0x3A31DC00), exact in Float32, the weight of the identity in the stored slot.</summary>
    internal static readonly float IdentityWeight = BitConverter.Int32BitsToSingle(0x3A31DC00);

    /// <summary>The stored translation; its negative-zero x survives only the element rule.</summary>
    internal static readonly Vector3 StoredTranslation = new(NegativeZero, 14.5f, 11.25f);

    /// <summary>The stored scale, nonuniform so a column-scaled reading differs from the row-scaled element rule.</summary>
    internal static readonly Vector3 StoredScale = new(1.5f, 2f, 0.75f);

    /// <summary>The unit quaternion of P, (0.5, 0.5, 0.5, 0.5): the slot's normalized source rotation.</summary>
    internal static readonly Quaternion Permutation = new(0.5f, 0.5f, 0.5f, 0.5f);

    /// <summary>A half turn about z, diag(-1, -1, 1): an exact unit quaternion far from the stored slot.</summary>
    internal static readonly Quaternion HalfTurnZ = new(0, 0, 1, 0);

    /// <summary>A sheared and translated transform basis.</summary>
    internal static readonly Matrix4x4 ShearPost = new(1, 2, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 7, 11, 0, 1);

    private static readonly float[] SingleTime = [0];
    private static readonly float[] TwoTimes = [0, 1];
    private static readonly int[] ProductSignedZeroIndices = [2, 4, 9, 12];
    private static readonly float[] HalfTurnUpper = [-1.5f, 0, 0, 0, -2f, 0, 0, 0, 0.75f];

    // Hand-derived bits of the exact double products StoredScale[r] * L[r, c], each rounded once to Float32:
    // rows 1.5, 2 and 0.75 times (a, b, -0), (-0, a, b) and (b, -0, a).
    private static readonly uint[] RestUpperBits =
    [
        0x3A856500, 0x3FBFDEA7, 0x80000000,
        0x80000000, 0x3AB1DC00, 0x3FFFD389,
        0x3F3FDEA7, 0x80000000, 0x3A056500
    ];

    /// <summary>Rest publishes the element-rule composite bit for bit, and a child composes through the exact slot.</summary>
    [Fact]
    public void RestPublishesTheStoredCompositeAndFeedsTheHierarchy()
    {
        var token = TestContext.Current.CancellationToken;
        var source = LinearDocument();
        var (evaluator, pose) = Prepare(source);

        evaluator.EvaluateRest(pose, token);

        var rest = StoredRest();
        var local = pose.LocalMatrices.Span[0];
        Assert.Equal(RestUpperBits, UpperBits(local));
        AssertBits(rest, local);
        AssertBits(source.Nodes[0].LocalTransform, local);
        AssertBits(rest, pose.WorldMatrices.Span[0]);
        AssertBits(pose.LocalMatrices.Span[2] * rest, pose.WorldMatrices.Span[2]);
        // Control: composing with Matrix4x4 products rewrites the three -0 slot entries and the -0 translation as +0.
        var products = Matrix4x4.CreateScale(StoredScale) * StoredSlot() *
                       Matrix4x4.CreateTranslation(StoredTranslation);
        Assert.Equal(ProductSignedZeroIndices, DifferentBits(rest, products));
        // Control: the polar TRS reading (the slot replaced by its closest rotation) departs by more than 6e-4.
        Assert.True(MaxDifference(rest, PolarRest()) > 6e-4);
    }

    /// <summary>A translation-only clip keeps every stored slot bit, even beside an undriven rotation declaration.</summary>
    [Fact]
    public void TranslationClipKeepsTheStoredSlotBits()
    {
        var token = TestContext.Current.CancellationToken;
        var translation = new Vector3(NegativeZero, 3.5f, -7.25f);
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("translate", [], transformTracks:
                [KeyedTranslation(0, translation), Undriven(0, SceneTransformProperty.Rotation)])
        ]));

        evaluator.EvaluateClip(pose, 0, 0, token);

        var expected = ElementRule(translation, StoredSlot(), StoredScale);
        var local = pose.LocalMatrices.Span[0];
        AssertBits(expected, local);
        Assert.Equal(RestUpperBits, UpperBits(local));
        // Control: a quaternion base (the slot's normalized source rotation P) moves each slot row by a * s[r].
        Assert.True(MaxDifference(expected, new SceneTrs(translation, Permutation, StoredScale).ToMatrix()) > 1e-3);
        // Control: counting the undriven rotation as a replacement would publish the identity placeholder.
        Assert.True(MaxDifference(expected,
            new SceneTrs(translation, Quaternion.Identity, StoredScale).ToMatrix()) > 0.5);
    }

    /// <summary>A driven rotation replaces all nine slot entries and composes exactly like an authored TRS node.</summary>
    [Fact]
    public void RotationClipReplacesTheWholeSlotWithTrsArithmetic()
    {
        var token = TestContext.Current.CancellationToken;
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("turn", [], transformTracks: [KeyedRotation(0, HalfTurnZ), KeyedRotation(1, HalfTurnZ)])
        ]));

        evaluator.EvaluateClip(pose, 0, 0, token);

        var local = pose.LocalMatrices.Span[0];
        AssertBits(new SceneTrs(StoredTranslation, HalfTurnZ, StoredScale).ToMatrix(), local);
        AssertBits(pose.LocalMatrices.Span[1], local);
        // Hand-derived: the half turn is diag(-1, -1, 1); its rows carry the stored scale and the stored y and z.
        Assert.Equal(HalfTurnUpper, Upper(local));
        Assert.Equal(14.5f, local.M42);
        Assert.Equal(11.25f, local.M43);
        // Controls: keeping the slot, or composing the sample with it in either order, misses by more than 0.99.
        var rotation = Matrix4x4.CreateFromQuaternion(HalfTurnZ);
        Assert.True(MaxDifference(local, StoredRest()) > 0.99);
        Assert.True(MaxDifference(local, ElementRule(StoredTranslation, StoredSlot() * rotation, StoredScale)) > 0.99);
        Assert.True(MaxDifference(local, ElementRule(StoredTranslation, rotation * StoredSlot(), StoredScale)) > 0.99);
    }

    /// <summary>A scale-only clip keeps the stored slot and translation and scales each slot row by its sample.</summary>
    [Fact]
    public void ScaleClipScalesTheStoredSlotRows()
    {
        var token = TestContext.Current.CancellationToken;
        var scale = new Vector3(2.5f, -3f, 4f);
        var (evaluator, pose) = Prepare(LinearDocument(
            [new SceneAnimation("scale", [], transformTracks: [KeyedScale(0, scale)])]));

        evaluator.EvaluateClip(pose, 0, 0, token);

        var expected = ElementRule(StoredTranslation, StoredSlot(), scale);
        AssertBits(expected, pose.LocalMatrices.Span[0]);
        // Control: scaling slot columns instead of rows misses by more than one unit.
        Assert.True(MaxDifference(expected,
            ElementRule(StoredTranslation, StoredSlot() * Matrix4x4.CreateScale(scale), Vector3.One)) > 1);
        // Control: Matrix4x4 products lose negative zeros that the element rule keeps.
        Assert.NotEmpty(DifferentBits(expected,
            Matrix4x4.CreateScale(scale) * StoredSlot() * Matrix4x4.CreateTranslation(StoredTranslation)));
    }

    /// <summary>
    ///     A clip that drives translation and scale together composes both samples with the stored slot, element by
    ///     element: the -3 scale row turns the slot's -0 into +0 and the 4 row keeps it (hand-derived bits).
    /// </summary>
    [Fact]
    public void TranslationAndScaleClipComposesBothSamplesWithTheStoredSlot()
    {
        var token = TestContext.Current.CancellationToken;
        var translation = new Vector3(NegativeZero, 3.5f, -7.25f);
        var scale = new Vector3(2.5f, -3f, 4f);
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("scale then translation", [], transformTracks:
                [KeyedScale(0, scale), KeyedTranslation(0, translation)])
        ]));

        evaluator.EvaluateClip(pose, 0, 0, token);

        var expected = ElementRule(translation, StoredSlot(), scale);
        var local = pose.LocalMatrices.Span[0];
        AssertBits(expected, local);
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(local.M21));
        Assert.Equal(0x80000000u, BitConverter.SingleToUInt32Bits(local.M32));
        // Control: a quaternion base (the slot's normalized source rotation P) moves each slot row by s[r] * a.
        Assert.True(MaxDifference(expected, new SceneTrs(translation, Permutation, scale).ToMatrix()) > 1e-3);
        // Controls: dropping either sample for its stored component (for example recomposing each track from the stored
        // components, so only the last track's sample survives) misses by more than one unit.
        Assert.True(MaxDifference(expected, ElementRule(StoredTranslation, StoredSlot(), scale)) > 1);
        Assert.True(MaxDifference(expected, ElementRule(translation, StoredSlot(), StoredScale)) > 1);
    }

    /// <summary>The replacement is decided per clip, so track order cannot make the last recompose keep the slot.</summary>
    [Fact]
    public void TrackOrderDoesNotChangeAReplacedSlot()
    {
        var token = TestContext.Current.CancellationToken;
        var translation = new Vector3(1.25f, -2.5f, 6f);
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("translation first", [], transformTracks:
                [KeyedTranslation(0, translation), KeyedRotation(0, HalfTurnZ)]),
            new SceneAnimation("rotation first", [], transformTracks:
                [KeyedRotation(0, HalfTurnZ), KeyedTranslation(0, translation)])
        ]));

        evaluator.EvaluateClip(pose, 0, 0, token);
        var translationFirst = pose.LocalMatrices.Span[0];
        evaluator.EvaluateClip(pose, 1, 0, token);
        var rotationFirst = pose.LocalMatrices.Span[0];

        var expected = new SceneTrs(translation, HalfTurnZ, StoredScale).ToMatrix();
        AssertBits(expected, translationFirst);
        AssertBits(expected, rotationFirst);
        // Control: a per-track decision would recompose the rotation-first clip's translation with the stored slot.
        Assert.True(MaxDifference(expected, ElementRule(translation, StoredSlot(), StoredScale)) > 0.99);
    }

    /// <summary>
    ///     A constant rotation replaces the slot like a key, and its sample is normalized: the slot's own non-unit source
    ///     quaternion publishes P, departing from the rest by s[r] * a in each row.
    /// </summary>
    [Fact]
    public void ConstantRotationReplacesTheSlotWithItsNormalizedValue()
    {
        var token = TestContext.Current.CancellationToken;
        // c (1, 1, 1, 1) with c = sqrt(b) / 2 has squared length b, so the unnormalized rotation formula
        // (1 - |q|^2) I + |q|^2 P gives the stored slot; double normalization makes it exactly (0.5, 0.5, 0.5, 0.5).
        var component = (float)(Math.Sqrt(SlotWeight) / 2);
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("static", [], transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
                    state: SceneAnimationChannelState.Constant,
                    staticValue: [component, component, component, component])
            ])
        ]));

        evaluator.EvaluateClip(pose, 0, 0, token);

        var local = pose.LocalMatrices.Span[0];
        AssertBits(new SceneTrs(StoredTranslation, Permutation, StoredScale).ToMatrix(), local);
        // Independent: replacing a I + b P by P moves row r by s[r] * a; rest products round by at most half an ulp.
        float[] scales = [StoredScale.X, StoredScale.Y, StoredScale.Z];
        for (var row = 0; row < 3; row++)
        {
            var expected = scales[row] * (double)IdentityWeight;
            Assert.InRange(RowDifference(local, StoredRest(), row), expected - 1e-7, expected + 1e-7);
        }
    }

    /// <summary>An Euler rotation replaces the slot exactly as it drives an authored TRS node with the same components.</summary>
    [Fact]
    public void EulerRotationReplacesTheSlotLikeAnAuthoredTrsNode()
    {
        var token = TestContext.Current.CancellationToken;
        var (evaluator, pose) = Prepare(LinearDocument(
            [new SceneAnimation("euler", [], eulerRotationTracks: [HeldEuler(0), HeldEuler(1)])]));

        evaluator.EvaluateClip(pose, 0, 0, token);

        var local = pose.LocalMatrices.Span[0];
        AssertBits(pose.LocalMatrices.Span[1], local);
        // Independent: rows divided by the stored scale are orthonormal to Float32 rounding; the stored slot's are not.
        Assert.True(OrthonormalityError(local, StoredScale) < 1e-5);
        Assert.True(OrthonormalityError(StoredRest(), StoredScale) > 1e-3);
        Assert.Equal(14.5f, local.M42);
        Assert.Equal(11.25f, local.M43);
    }

    /// <summary>Undriven declarations and clips that drive other nodes publish the stored composite bit for bit.</summary>
    [Fact]
    public void UndrivenAndUnrelatedClipsLeaveTheExactRest()
    {
        var token = TestContext.Current.CancellationToken;
        var source = LinearDocument(
        [
            new SceneAnimation("undriven", [], transformTracks:
            [
                Undriven(0, SceneTransformProperty.Translation), Undriven(0, SceneTransformProperty.Rotation),
                Undriven(0, SceneTransformProperty.Scale)
            ]),
            new SceneAnimation("other nodes", [], transformTracks:
                [KeyedRotation(2, HalfTurnZ), KeyedTranslation(1, new Vector3(1, 2, 3))])
        ]);
        var (evaluator, pose) = Prepare(source);

        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            evaluator.EvaluateClip(pose, clip, 0, token);
            AssertBits(StoredRest(), pose.LocalMatrices.Span[0]);
        }

        // Control: the second clip drives its own targets, so the comparison above is not vacuous.
        Assert.True(MaxDifference(pose.LocalMatrices.Span[2], source.Nodes[2].LocalTransform) > 1);
    }

    /// <summary>Every sample starts from the stored slot; a replacing clip leaves nothing behind for the next clip.</summary>
    [Fact]
    public void EachClipStartsFromTheStoredSlot()
    {
        var token = TestContext.Current.CancellationToken;
        var translation = new Vector3(2, -4, 8);
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("turn", [], transformTracks: [KeyedRotation(0, HalfTurnZ)]),
            new SceneAnimation("translate", [], transformTracks: [KeyedTranslation(0, translation)])
        ]));

        evaluator.EvaluateClip(pose, 0, 0, token);
        evaluator.EvaluateClip(pose, 1, 0, token);

        var expected = ElementRule(translation, StoredSlot(), StoredScale);
        AssertBits(expected, pose.LocalMatrices.Span[0]);
        evaluator.EvaluateRest(pose, token);
        AssertBits(StoredRest(), pose.LocalMatrices.Span[0]);
        // Control: carrying the replaced slot into the next clip, as a runtime that restores nothing would, misses.
        Assert.True(MaxDifference(expected,
            ElementRule(translation, Matrix4x4.CreateFromQuaternion(HalfTurnZ), StoredScale)) > 0.99);
    }

    /// <summary>A basis alone composes the stored slot first and multiplies the post-transform after it.</summary>
    [Fact]
    public void BasisAloneComposesTheStoredSlotBeforeThePostTransform()
    {
        var token = TestContext.Current.CancellationToken;
        var (evaluator, pose) = Prepare(LinearDocument(
            [new SceneAnimation("basis", [], transformBases: [new SceneTransformBasis(0, ShearPost)])]));

        evaluator.EvaluateClip(pose, 0, 0, token);

        var expected = StoredRest() * ShearPost;
        AssertBits(expected, pose.LocalMatrices.Span[0]);
        // Controls: treating a basis as a slot replacement publishes the placeholder; the reversed product misses too.
        Assert.True(MaxDifference(expected,
            new SceneTrs(StoredTranslation, Quaternion.Identity, StoredScale).ToMatrix() * ShearPost) > 0.99);
        Assert.True(MaxDifference(expected, ShearPost * StoredRest()) > 0.99);
    }

    /// <summary>A basis beside a driven rotation multiplies after the replaced slot.</summary>
    [Fact]
    public void BasisWithRotationComposesTheReplacedSlot()
    {
        var token = TestContext.Current.CancellationToken;
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("turn with basis", [], transformTracks: [KeyedRotation(0, HalfTurnZ)],
                transformBases: [new SceneTransformBasis(0, ShearPost)])
        ]));

        evaluator.EvaluateClip(pose, 0, 0, token);

        var expected = new SceneTrs(StoredTranslation, HalfTurnZ, StoredScale).ToMatrix() * ShearPost;
        AssertBits(expected, pose.LocalMatrices.Span[0]);
        // Control: keeping the slot because the basis is composed separately misses by more than 0.99.
        Assert.True(MaxDifference(expected, StoredRest() * ShearPost) > 0.99);
    }

    /// <summary>A rotation-only clip starts from the stored translation and scale instead of default components.</summary>
    [Fact]
    public void InterpolatedRotationKeepsTheStoredTranslationAndScale()
    {
        var token = TestContext.Current.CancellationToken;
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("quarter turn", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Rotation, TwoTimes, [0, 0, 0, 1, 0, 0, 1, 0])])
        ]));

        evaluator.EvaluateClip(pose, 0, 0.5f, token);

        var local = pose.LocalMatrices.Span[0];
        // Independent: the sample is a quarter turn about z (x to y), each row's length is its stored scale component
        // and the translation keeps the stored y and z bits.
        Assert.InRange(local.M12, 1.5f - 2e-6f, 1.5f + 2e-6f);
        Assert.InRange(RowLength(local, 0), 1.5 - 2e-6, 1.5 + 2e-6);
        Assert.InRange(RowLength(local, 1), 2 - 2e-6, 2 + 2e-6);
        Assert.InRange(RowLength(local, 2), 0.75 - 2e-6, 0.75 + 2e-6);
        Assert.Equal(BitConverter.SingleToUInt32Bits(StoredTranslation.Y), BitConverter.SingleToUInt32Bits(local.M42));
        Assert.Equal(BitConverter.SingleToUInt32Bits(StoredTranslation.Z), BitConverter.SingleToUInt32Bits(local.M43));
        Assert.True(MaxDifference(local, StoredRest()) > 0.5);
        // Control: default components have zero scale and translation, so a default seed collapses the node to a point.
        var collapsed = new SceneTrs(Vector3.Zero, HalfTurnZ, Vector3.Zero).ToMatrix();
        Assert.True(MaxDifference(local, collapsed) > 0.7);
    }

    /// <summary>Places the linear-slot node at root zero, an authored TRS twin at root one and a TRS child under node zero.</summary>
    /// <param name="clips">Clips whose exact indices are preserved.</param>
    /// <returns>A mesh-free document for direct pose sampling.</returns>
    internal static ModelDocument LinearDocument(IEnumerable<SceneAnimation>? clips = null)
    {
        return new ModelDocument("fixture", "linear slot", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("pelvis", new SceneLinearTrs(StoredTranslation, StoredSlot(), StoredScale), [2]),
                new SceneNode("twin", new SceneTrs(StoredTranslation, Quaternion.Identity, StoredScale)),
                new SceneNode("tail", new SceneTrs(new Vector3(14.75f, 0, 0), Quaternion.Identity, Vector3.One))
            ],
            [], animations: clips);
    }

    /// <summary>Creates the evaluator and one workspace for the fixture's single scene.</summary>
    /// <param name="source">The document under test.</param>
    /// <returns>The evaluator and its caller-owned workspace.</returns>
    internal static (ScenePoseEvaluator Evaluator, ScenePoseWorkspace Pose) Prepare(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(source, token);
        return (evaluator, evaluator.CreateWorkspace(0, token));
    }

    /// <summary>Builds the stored slot a I + b P, with negative zeros in its three zero entries.</summary>
    /// <returns>A pure linear row-vector slot: a zero translation row and the fourth column (0, 0, 0, 1).</returns>
    internal static Matrix4x4 StoredSlot()
    {
        var a = IdentityWeight;
        var b = SlotWeight;
        return new Matrix4x4(
            a, b, NegativeZero, 0,
            NegativeZero, a, b, 0,
            b, NegativeZero, a, 0,
            0, 0, 0, 1);
    }

    /// <summary>The exact stored composite, from the independent element rule.</summary>
    /// <returns>The stored translation, slot and scale composed element by element.</returns>
    internal static Matrix4x4 StoredRest()
    {
        return ElementRule(StoredTranslation, StoredSlot(), StoredScale);
    }

    /// <summary>Composes the element rule without Shared code: one Float32 rounding of each exact double product.</summary>
    /// <param name="translation">The translation row, copied with its signed zeros.</param>
    /// <param name="slot">The slot; only its upper 3x3 is read.</param>
    /// <param name="scale">The per-row scale.</param>
    /// <returns>The expected local matrix with the fourth column (0, 0, 0, 1).</returns>
    internal static Matrix4x4 ElementRule(Vector3 translation, Matrix4x4 slot, Vector3 scale)
    {
        return new Matrix4x4(
            Product(scale.X, slot.M11), Product(scale.X, slot.M12), Product(scale.X, slot.M13), 0,
            Product(scale.Y, slot.M21), Product(scale.Y, slot.M22), Product(scale.Y, slot.M23), 0,
            Product(scale.Z, slot.M31), Product(scale.Z, slot.M32), Product(scale.Z, slot.M33), 0,
            translation.X, translation.Y, translation.Z, 1);
    }

    /// <summary>Creates a keyed single-key rotation channel.</summary>
    /// <param name="node">The exact target node.</param>
    /// <param name="value">The unit key.</param>
    /// <returns>A keyed track that holds the key at every time.</returns>
    internal static SceneTransformTrack KeyedRotation(int node, Quaternion value)
    {
        return new SceneTransformTrack(node, SceneTransformProperty.Rotation, SingleTime,
            [value.X, value.Y, value.Z, value.W]);
    }

    /// <summary>Creates a keyed single-key translation channel.</summary>
    /// <param name="node">The exact target node.</param>
    /// <param name="value">The key, copied bit for bit by the sampler.</param>
    /// <returns>A keyed track that holds the key at every time.</returns>
    internal static SceneTransformTrack KeyedTranslation(int node, Vector3 value)
    {
        return new SceneTransformTrack(node, SceneTransformProperty.Translation, SingleTime,
            [value.X, value.Y, value.Z]);
    }

    /// <summary>Creates a keyed single-key scale channel.</summary>
    /// <param name="node">The exact target node.</param>
    /// <param name="value">The key, copied bit for bit by the sampler.</param>
    /// <returns>A keyed track that holds the key at every time.</returns>
    internal static SceneTransformTrack KeyedScale(int node, Vector3 value)
    {
        return new SceneTransformTrack(node, SceneTransformProperty.Scale, SingleTime, [value.X, value.Y, value.Z]);
    }

    /// <summary>Declares a component that the clip does not drive.</summary>
    /// <param name="node">The exact target node.</param>
    /// <param name="property">The undriven component.</param>
    /// <returns>A NotDriven track without keys or static value.</returns>
    internal static SceneTransformTrack Undriven(int node, SceneTransformProperty property)
    {
        return new SceneTransformTrack(node, property, [], [], state: SceneAnimationChannelState.NotDriven);
    }

    /// <summary>Holds the Euler angles 0.25, -0.5 and 1.25 radians on one node.</summary>
    /// <param name="node">The exact target node.</param>
    /// <returns>An XYZ Euler track of three constant curves.</returns>
    internal static SceneEulerRotationTrack HeldEuler(int node)
    {
        return new SceneEulerRotationTrack(node, SceneEulerOrder.Xyz, Held(0.25f), Held(-0.5f), Held(1.25f));
    }

    /// <summary>Compares all sixteen elements as Float32 bit patterns, so signed zeros and last bits count.</summary>
    /// <param name="expected">The independently derived matrix.</param>
    /// <param name="actual">The published matrix.</param>
    internal static void AssertBits(Matrix4x4 expected, Matrix4x4 actual)
    {
        Assert.Equal(Bits(expected), Bits(actual));
    }

    /// <summary>Returns the sixteen row-major Float32 bit patterns of a matrix.</summary>
    /// <param name="value">The matrix.</param>
    /// <returns>The bits of M11 through M44.</returns>
    internal static uint[] Bits(Matrix4x4 value)
    {
        return [.. Elements(value).Select(BitConverter.SingleToUInt32Bits)];
    }

    /// <summary>Returns the upper 3x3 elements of a matrix in row-major order.</summary>
    /// <param name="value">The matrix.</param>
    /// <returns>M11, M12, M13, M21, M22, M23, M31, M32 and M33.</returns>
    internal static float[] Upper(Matrix4x4 value)
    {
        return [value.M11, value.M12, value.M13, value.M21, value.M22, value.M23, value.M31, value.M32, value.M33];
    }

    /// <summary>Measures the largest absolute element difference of two matrices in double precision.</summary>
    /// <param name="first">The first matrix.</param>
    /// <param name="second">The second matrix.</param>
    /// <returns>The maximum over all sixteen elements.</returns>
    internal static double MaxDifference(Matrix4x4 first, Matrix4x4 second)
    {
        var left = Elements(first);
        var right = Elements(second);
        var maximum = 0d;
        for (var index = 0; index < left.Length; index++)
        {
            maximum = Math.Max(maximum, Math.Abs((double)left[index] - right[index]));
        }

        return maximum;
    }

    /// <summary>Measures max |R R^T - I| of the upper rows divided by their scale components, in double precision.</summary>
    /// <param name="local">A local matrix whose rows are scaled per row.</param>
    /// <param name="scale">The per-row scale to divide out.</param>
    /// <returns>Zero for an exact rotation; about 1.36e-3 for the stored slot.</returns>
    internal static double OrthonormalityError(Matrix4x4 local, Vector3 scale)
    {
        var upper = Upper(local);
        double[] divisors = [scale.X, scale.Y, scale.Z];
        var error = 0d;
        for (var first = 0; first < 3; first++)
        {
            for (var second = 0; second < 3; second++)
            {
                var dot = 0d;
                for (var column = 0; column < 3; column++)
                {
                    dot += upper[3 * first + column] / divisors[first] *
                           (upper[3 * second + column] / divisors[second]);
                }

                error = Math.Max(error, Math.Abs(dot - (first == second ? 1 : 0)));
            }
        }

        return error;
    }

    /// <summary>Returns the bits of the upper 3x3 elements in row-major order.</summary>
    /// <param name="value">The matrix.</param>
    /// <returns>Nine Float32 bit patterns.</returns>
    private static uint[] UpperBits(Matrix4x4 value)
    {
        return [.. Upper(value).Select(BitConverter.SingleToUInt32Bits)];
    }

    /// <summary>Lists the row-major element indices whose Float32 bits differ.</summary>
    /// <param name="first">The first matrix.</param>
    /// <param name="second">The second matrix.</param>
    /// <returns>Ascending indices from 0 (M11) to 15 (M44).</returns>
    private static int[] DifferentBits(Matrix4x4 first, Matrix4x4 second)
    {
        var left = Bits(first);
        var right = Bits(second);
        return [.. Enumerable.Range(0, left.Length).Where(index => left[index] != right[index])];
    }

    /// <summary>Returns all sixteen elements in row-major order.</summary>
    /// <param name="value">The matrix.</param>
    /// <returns>M11 through M44.</returns>
    private static float[] Elements(Matrix4x4 value)
    {
        return
        [
            value.M11, value.M12, value.M13, value.M14, value.M21, value.M22, value.M23, value.M24,
            value.M31, value.M32, value.M33, value.M34, value.M41, value.M42, value.M43, value.M44
        ];
    }

    /// <summary>Measures the largest absolute difference within one upper row, in double precision.</summary>
    /// <param name="first">The first matrix.</param>
    /// <param name="second">The second matrix.</param>
    /// <param name="row">The row, from zero to two.</param>
    /// <returns>The maximum over the row's three linear elements.</returns>
    private static double RowDifference(Matrix4x4 first, Matrix4x4 second, int row)
    {
        var left = Upper(first);
        var right = Upper(second);
        var maximum = 0d;
        for (var column = 0; column < 3; column++)
        {
            maximum = Math.Max(maximum, Math.Abs((double)left[3 * row + column] - right[3 * row + column]));
        }

        return maximum;
    }

    /// <summary>Measures the Euclidean length of one upper row in double precision.</summary>
    /// <param name="value">The matrix.</param>
    /// <param name="row">The row, from zero to two.</param>
    /// <returns>The row length.</returns>
    private static double RowLength(Matrix4x4 value, int row)
    {
        var upper = Upper(value);
        var squared = 0d;
        for (var column = 0; column < 3; column++)
        {
            squared += (double)upper[3 * row + column] * upper[3 * row + column];
        }

        return Math.Sqrt(squared);
    }

    /// <summary>The polar TRS reading of the rest: the stored slot replaced by its closest rotation.</summary>
    /// <returns>The element rule applied to U = L / |z| + (1 - 1 / |z|) J / 3, with |z| = sqrt(a^2 + b^2 - a b).</returns>
    /// <remarks>
    ///     L = a I + b P is normal: L^T L is 1 on the axis (1, 1, 1), because a + b = 1, and |z|^2 on the orthogonal
    ///     plane, so (L^T L)^(-1/2) = I / |z| + (1 - 1 / |z|) J / 3 and, since L J = J, U = L (L^T L)^(-1/2) has the
    ///     form above. J is the all-ones matrix.
    /// </remarks>
    private static Matrix4x4 PolarRest()
    {
        double a = IdentityWeight;
        double b = SlotWeight;
        var modulus = Math.Sqrt(a * a + b * b - a * b);
        var slot = StoredSlot();
        var polar = new Matrix4x4(
            Polar(slot.M11, modulus), Polar(slot.M12, modulus), Polar(slot.M13, modulus), 0,
            Polar(slot.M21, modulus), Polar(slot.M22, modulus), Polar(slot.M23, modulus), 0,
            Polar(slot.M31, modulus), Polar(slot.M32, modulus), Polar(slot.M33, modulus), 0,
            0, 0, 0, 1);
        return ElementRule(StoredTranslation, polar, StoredScale);
    }

    /// <summary>Computes one element of L / |z| + (1 - 1 / |z|) J / 3 in double precision.</summary>
    /// <param name="element">The stored slot element.</param>
    /// <param name="modulus">|z|, the in-plane singular value of the slot.</param>
    /// <returns>The polar factor's element rounded to Float32.</returns>
    private static float Polar(float element, double modulus)
    {
        return (float)(element / modulus + (1 - 1 / modulus) / 3);
    }

    /// <summary>Rounds the exact double product of two Float32 values once, as an IEEE single multiplication does.</summary>
    /// <param name="scale">The row's scale component.</param>
    /// <param name="element">The slot element.</param>
    /// <returns>The correctly rounded Float32 product, signed zero included.</returns>
    private static float Product(float scale, float element)
    {
        return (float)((double)scale * element);
    }

    /// <summary>Creates a constant scalar curve.</summary>
    /// <param name="value">The held angle in radians.</param>
    /// <returns>A Constant curve with no keys.</returns>
    private static SceneCurve Held(float value)
    {
        return new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [value]);
    }
}
