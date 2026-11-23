// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseLinearTrsTests;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Mixes layers on a linear-slot node per property, with the stored slot as the rotation rest below unit weight.</summary>
/// <remarks>
///     Uses the stored-slot fixture of <see cref="ScenePoseLinearTrsTests" />. Expected values restate the mixing rule in
///     double precision: (1 - w) first + w second per element, rounded once, then the element rule.
/// </remarks>
public sealed class ScenePoseLayerLinearTrsTests
{
    private const float TinyWeight = 1e-6f;
    private static readonly float[] TwoTimes = [0, 1];

    /// <summary>A basis that doubles z and then moves it by three units.</summary>
    private static readonly Matrix4x4 StretchPost = new(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 2, 0, 0, 0, 3, 1);

    /// <summary>One full-weight layer publishes exactly the single-clip pose, whether it replaces or keeps the slot.</summary>
    /// <param name="clip">
    ///     Rotation with translation, translation and scale beside an undriven rotation, Euler, a basis with a rotation,
    ///     a basis alone, or a basis with an Euler rotation.
    /// </param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void OneFullLayerMatchesTheSingleClipBits(int clip)
    {
        var token = TestContext.Current.CancellationToken;
        var (evaluator, pose) = Prepare(LinearDocument(SingleLayerClips()));
        evaluator.EvaluateClip(pose, clip, 0.5f, token);
        var locals = pose.LocalMatrices.ToArray();
        var worlds = pose.WorldMatrices.ToArray();

        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(clip, 0.5f)], 0.5, token);

        Assert.Equal(AllBits(locals), AllBits(pose.LocalMatrices.ToArray()));
        Assert.Equal(AllBits(worlds), AllBits(pose.WorldMatrices.ToArray()));
        // Control: every clip moves the linear-slot node, so equal bits cannot come from two untouched rests.
        Assert.True(MaxDifference(locals[0], StoredRest()) > 0.01);
    }

    /// <summary>A tiny rotation weight stays within its share of the slot-to-rotation distance from the exact rest.</summary>
    [Fact]
    public void TinyRotationWeightStaysContinuousWithTheExactRest()
    {
        var token = TestContext.Current.CancellationToken;
        var (evaluator, pose) = Prepare(LinearDocument(
            [new SceneAnimation("turn", [], transformTracks: [KeyedRotation(0, HalfTurnZ)])]));

        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, TinyWeight)], 0, token);

        var local = pose.LocalMatrices.Span[0];
        var rotation = Matrix4x4.CreateFromQuaternion(HalfTurnZ);
        AssertBits(ElementRule(StoredTranslation, BlendSlot(StoredSlot(), rotation, TinyWeight), StoredScale), local);
        // Independent bound: each element leaves the exact rest by at most w s[r] |R - L|, plus the Float32 roundings of
        // the blended slot element, the scaled product and the rest product.
        var actual = Upper(local);
        var rest = Upper(StoredRest());
        var slot = Upper(StoredSlot());
        var target = Upper(rotation);
        float[] scales = [StoredScale.X, StoredScale.Y, StoredScale.Z];
        for (var index = 0; index < actual.Length; index++)
        {
            var share = TinyWeight * Math.Abs(scales[index / 3] * ((double)target[index] - slot[index]));
            Assert.True(Math.Abs((double)actual[index] - rest[index]) <= share + 3e-7, $"Element {index}.");
        }

        // Control: slerping from a decomposed base quaternion (the slot's normalized source P) jumps by s[r] * a.
        var decomposed = new SceneTrs(StoredTranslation, Quaternion.Slerp(Permutation, HalfTurnZ, TinyWeight),
            StoredScale).ToMatrix();
        Assert.True(MaxDifference(decomposed, StoredRest()) > 1e-3);
    }

    /// <summary>
    ///     With a full translation layer and a half-weight rotation layer, the translation is the sample and the slot
    ///     blends element by element halfway toward the rotation.
    /// </summary>
    [Fact]
    public void HalfRotationWeightBlendsTheStoredSlotElementwise()
    {
        var token = TestContext.Current.CancellationToken;
        var translation = new Vector3(5, -6, 7);
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("translate", [], transformTracks: [KeyedTranslation(0, translation)]),
            new SceneAnimation("turn", [], transformTracks: [KeyedRotation(0, HalfTurnZ)])
        ]));

        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0, 0.5f)], 0,
            token);

        var expected = ElementRule(translation,
            BlendSlot(StoredSlot(), Matrix4x4.CreateFromQuaternion(HalfTurnZ), 0.5), StoredScale);
        AssertBits(expected, pose.LocalMatrices.Span[0]);
        // Controls: a full replacement, or slerp from the slot's normalized source rotation, gives a rotation instead.
        Assert.True(MaxDifference(expected, new SceneTrs(translation, HalfTurnZ, StoredScale).ToMatrix()) > 0.1);
        Assert.True(MaxDifference(expected,
            new SceneTrs(translation, Quaternion.Slerp(Permutation, HalfTurnZ, 0.5f), StoredScale).ToMatrix()) > 0.1);
    }

    /// <summary>Two full opposed rotation layers slerp to the identity instead of averaging matrices, keeping the scale.</summary>
    [Fact]
    public void TwoFullOpposedRotationLayersStayOrthonormal()
    {
        var token = TestContext.Current.CancellationToken;
        var cosine = MathF.Cos(MathF.PI / 6);
        var forward = new Quaternion(0, 0, 0.5f, cosine);
        var backward = new Quaternion(0, 0, -0.5f, cosine);
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("plus sixty degrees", [], transformTracks: [KeyedRotation(0, forward)]),
            new SceneAnimation("minus sixty degrees", [], transformTracks: [KeyedRotation(0, backward)])
        ]));

        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0), new SceneAnimationLayer(1, 0)], 0, token);

        var local = pose.LocalMatrices.Span[0];
        var unrotated = new SceneTrs(StoredTranslation, Quaternion.Identity, StoredScale).ToMatrix();
        Assert.True(MaxDifference(local, unrotated) < 1e-5);
        Assert.True(OrthonormalityError(local, StoredScale) < 1e-5);
        // Control: complete-affine averaging of the two rotated locals has diagonal s cos(60 degrees); after the scale
        // its singular values are 1, 0.5 and 0.5, so it would shrink the node.
        var averaged = BlendAll(new SceneTrs(StoredTranslation, forward, StoredScale).ToMatrix(),
            new SceneTrs(StoredTranslation, backward, StoredScale).ToMatrix(), 0.5);
        Assert.InRange(averaged.M11 / StoredScale.X, 0.49f, 0.51f);
        Assert.True(MaxDifference(averaged, unrotated) > 0.5);
    }

    /// <summary>Partial translation and scale layers blend with the stored values and keep the stored slot exactly.</summary>
    [Fact]
    public void PartialTranslationAndScaleLayersKeepTheStoredSlot()
    {
        var token = TestContext.Current.CancellationToken;
        var translation = new Vector3(5, 6, 7);
        var scale = new Vector3(3, 4, 1.75f);
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("translate", [], transformTracks: [KeyedTranslation(0, translation)]),
            new SceneAnimation("scale", [], transformTracks: [KeyedScale(0, scale)])
        ]));

        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, 0.5f), new SceneAnimationLayer(1, 0, 0.25f)], 0,
            token);

        var mixedTranslation = BlendVector(StoredTranslation, translation, 0.5);
        var mixedScale = BlendVector(StoredScale, scale, 0.25);
        // Hand-derived: (-0, 14.5, 11.25) halfway to (5, 6, 7), and (1.5, 2, 0.75) a quarter of the way to (3, 4, 1.75).
        Assert.Equal(new Vector3(2.5f, 10.25f, 9.125f), mixedTranslation);
        Assert.Equal(new Vector3(1.875f, 2.5f, 1), mixedScale);
        var local = pose.LocalMatrices.Span[0];
        AssertBits(ElementRule(mixedTranslation, StoredSlot(), mixedScale), local);
        // Control: a quaternion base (the slot's normalized source rotation P) moves each slot row by a * s[r].
        Assert.True(MaxDifference(local, new SceneTrs(mixedTranslation, Permutation, mixedScale).ToMatrix()) > 1e-3);
    }

    /// <summary>
    ///     Basis layers compose each layer on its own: a layer that samples the rotation replaces the slot, the next layer
    ///     starts again from the stored slot, and a total weight below one blends toward the exact stored composite.
    /// </summary>
    [Fact]
    public void BasisLayersComposeEachLayerWithItsOwnRotationState()
    {
        var token = TestContext.Current.CancellationToken;
        var (evaluator, pose) = Prepare(LinearDocument(
        [
            new SceneAnimation("turn with basis", [], transformTracks: [KeyedRotation(0, HalfTurnZ)],
                transformBases: [new SceneTransformBasis(0, ShearPost)]),
            new SceneAnimation("basis", [], transformBases: [new SceneTransformBasis(0, StretchPost)])
        ]));

        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, 0.5f), new SceneAnimationLayer(1, 0, 0.5f)], 0,
            token);

        var first = new SceneTrs(StoredTranslation, HalfTurnZ, StoredScale).ToMatrix() * ShearPost;
        var second = StoredRest() * StretchPost;
        var local = pose.LocalMatrices.Span[0];
        AssertBits(BlendAll(first, second, 0.5), local);
        // Controls: a rotation marker leaking into the second layer composes it from the identity placeholder; a
        // missing marker keeps the stored slot in the first layer.
        var placeholder = new SceneTrs(StoredTranslation, Quaternion.Identity, StoredScale).ToMatrix() * StretchPost;
        Assert.True(MaxDifference(local, BlendAll(first, placeholder, 0.5)) > 0.1);
        Assert.True(MaxDifference(local, BlendAll(StoredRest() * ShearPost, second, 0.5)) > 0.1);

        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(1, 0, 0.5f)], 0, token);

        AssertBits(BlendAll(StoredRest(), second, 0.5), pose.LocalMatrices.Span[0]);
    }

    /// <summary>Builds six clips on the linear-slot node for single-layer comparisons at 0.5 seconds.</summary>
    /// <returns>The clips described by the single-layer comparison theory, in its index order.</returns>
    private static SceneAnimation[] SingleLayerClips()
    {
        return
        [
            new SceneAnimation("rotation and translation", [], transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Rotation, TwoTimes, [0, 0, 0, 1, 0, 0, 1, 0]),
                new SceneTransformTrack(0, SceneTransformProperty.Translation, TwoTimes, [0, 0, 0, 4, -6, 8])
            ]),
            new SceneAnimation("translation and scale", [], transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Translation, TwoTimes, [1, 2, 3, 5, 6, 7]),
                new SceneTransformTrack(0, SceneTransformProperty.Scale, TwoTimes, [1, 1, 1, 2, 3, 4]),
                Undriven(0, SceneTransformProperty.Rotation)
            ]),
            new SceneAnimation("euler", [], eulerRotationTracks: [HeldEuler(0)]),
            new SceneAnimation("basis and rotation", [], transformTracks: [KeyedRotation(0, HalfTurnZ)],
                transformBases: [new SceneTransformBasis(0, ShearPost)]),
            new SceneAnimation("basis", [], transformBases: [new SceneTransformBasis(0, StretchPost)]),
            new SceneAnimation("basis and euler", [], transformBases: [new SceneTransformBasis(0, ShearPost)],
                eulerRotationTracks: [HeldEuler(0)])
        ];
    }

    /// <summary>Blends the nine slot elements toward a rotation matrix: (1 - w) L + w R in double, rounded once.</summary>
    /// <param name="slot">The stored slot.</param>
    /// <param name="rotation">The mixed rotation's matrix.</param>
    /// <param name="weight">The total rotation weight.</param>
    /// <returns>A pure linear slot with a zero translation row and the fourth column (0, 0, 0, 1).</returns>
    private static Matrix4x4 BlendSlot(Matrix4x4 slot, Matrix4x4 rotation, double weight)
    {
        return new Matrix4x4(
            Blend(slot.M11, rotation.M11, weight), Blend(slot.M12, rotation.M12, weight),
            Blend(slot.M13, rotation.M13, weight), 0,
            Blend(slot.M21, rotation.M21, weight), Blend(slot.M22, rotation.M22, weight),
            Blend(slot.M23, rotation.M23, weight), 0,
            Blend(slot.M31, rotation.M31, weight), Blend(slot.M32, rotation.M32, weight),
            Blend(slot.M33, rotation.M33, weight), 0,
            0, 0, 0, 1);
    }

    /// <summary>Blends all sixteen elements, as complete-matrix layer accumulation and its rest residual do.</summary>
    /// <param name="first">The earlier average or the exact stored composite.</param>
    /// <param name="second">The next complete layer matrix.</param>
    /// <param name="weight">The normalized contribution of the second matrix.</param>
    /// <returns>The element-wise blend.</returns>
    private static Matrix4x4 BlendAll(Matrix4x4 first, Matrix4x4 second, double weight)
    {
        return new Matrix4x4(
            Blend(first.M11, second.M11, weight), Blend(first.M12, second.M12, weight),
            Blend(first.M13, second.M13, weight), Blend(first.M14, second.M14, weight),
            Blend(first.M21, second.M21, weight), Blend(first.M22, second.M22, weight),
            Blend(first.M23, second.M23, weight), Blend(first.M24, second.M24, weight),
            Blend(first.M31, second.M31, weight), Blend(first.M32, second.M32, weight),
            Blend(first.M33, second.M33, weight), Blend(first.M34, second.M34, weight),
            Blend(first.M41, second.M41, weight), Blend(first.M42, second.M42, weight),
            Blend(first.M43, second.M43, weight), Blend(first.M44, second.M44, weight));
    }

    /// <summary>Blends three components with one weight.</summary>
    /// <param name="first">The stored value.</param>
    /// <param name="second">The mixed sample.</param>
    /// <param name="weight">The total property weight.</param>
    /// <returns>The blended vector.</returns>
    private static Vector3 BlendVector(Vector3 first, Vector3 second, double weight)
    {
        return new Vector3(Blend(first.X, second.X, weight), Blend(first.Y, second.Y, weight),
            Blend(first.Z, second.Z, weight));
    }

    /// <summary>Computes (1 - w) first + w second in double precision and rounds once to Float32.</summary>
    /// <param name="first">The rest or earlier value.</param>
    /// <param name="second">The sampled or later value.</param>
    /// <param name="weight">The weight of the second value.</param>
    /// <returns>The blended Float32 value.</returns>
    private static float Blend(float first, float second, double weight)
    {
        return (float)((1 - weight) * first + weight * second);
    }

    /// <summary>Concatenates the Float32 bit patterns of every matrix.</summary>
    /// <param name="values">The matrices in node order.</param>
    /// <returns>Sixteen bit patterns per matrix.</returns>
    private static uint[] AllBits(Matrix4x4[] values)
    {
        var bits = new List<uint>(values.Length * 16);
        foreach (var value in values)
        {
            bits.AddRange(Bits(value));
        }

        return bits.ToArray();
    }
}
