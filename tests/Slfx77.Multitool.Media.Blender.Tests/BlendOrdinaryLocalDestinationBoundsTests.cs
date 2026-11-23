// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks Blender ordinary component matrices against independent stored arithmetic and known rotations.</summary>
public sealed class BlendOrdinaryLocalDestinationBoundsTests
{
    private static readonly float[] UnitTimes = [0, 1];
    private static readonly float[] TranslationValues = [-10, 20, 30, 70, -40, 90];
    private static readonly float[] ScaleValues = [-1.25f, .75f, 2, -.5f, 1.5f, .5f];
    private static readonly float[] RawRotationValues = [0, 0, 0, 1, 0, 0, 3, 0];
    private static readonly float[] UnitRotationValues = [0, 0, 0, 1, 0, 0, 1, 0];
    private static readonly float[] CrossingRotationValues = [0, 0, 0, 1, 0, 0, 0, -1];
    private static readonly float[] StepTranslations = [0, 0, 0, 10, -5, 3];
    private static readonly float[] CubicTranslations = [0, 0, 0, 0, 0, 0, 100, 0, 0, 100, 0, 0, 1, 0, 0, 0, 0, 0];

    /// <summary>A real component just below the smallest normal admits the flushed zero although it rounds to that normal.</summary>
    /// <remarks>2^-126 - 2^-150 is the exact tie that nearest-even stores as 2^-126; x86 flush-to-zero stores 0.</remarks>
    [Fact]
    public void TinyUnroundedComponentsAdmitTheFlushedZero()
    {
        var tiny = Math.ScaleB(1d, -126) - Math.ScaleB(1d, -150);
        B[] translation = [B.Exact(tiny), B.Exact(0), B.Exact(0)];
        B[] rotation = [B.Exact(0), B.Exact(0), B.Exact(0), B.Exact(1)];
        B[] scale = [B.Exact(1), B.Exact(1), B.Exact(1)];

        var matrix = BlendOrdinaryLocalDestinationArithmetic.Enclose(translation, rotation, scale,
            TestContext.Current.CancellationToken);

        Assert.True(matrix.Components[12].Low <= 0);
        Assert.Equal(BitConverter.UInt32BitsToSingle(0x00800000u), matrix.Components[12].High);
    }

    /// <summary>Nonunit cardinal rest quaternions become the known half-turns while signed scale and translation survive.</summary>
    /// <param name="axis">The half-turn axis, or minus one for the identity orientation.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void HeldCardinalRotationsNormalizeBeforeMatrixConstruction(int axis)
    {
        var token = TestContext.Current.CancellationToken;
        var raw = axis switch
        {
            0 => new Quaternion(2, 0, 0, 0),
            1 => new Quaternion(0, -3, 0, 0),
            2 => new Quaternion(0, 0, 4, 0),
            _ => new Quaternion(0, 0, 0, -2)
        };
        var translation = new Vector3(8, -16, 32);
        var scale = new Vector3(-1.25f, .75f, 1.5f);
        var node = new SceneNode("raw rest", new SceneTrs(translation, raw, scale));
        var owner = BlendOrdinaryLocalDestinationBounds.Prepare(node, null, null, null, 3, token);
        var actual = owner.Enclose(0, 3, token);
        var signs = axis switch
        {
            0 => new Vector3(1, -1, -1),
            1 => new Vector3(-1, 1, -1),
            2 => new Vector3(-1, -1, 1),
            _ => Vector3.One
        };
        var expected = Matrix4x4.CreateScale(scale * signs) * Matrix4x4.CreateTranslation(translation);

        Assert.Same(node, owner.Node);
        Assert.Equal(0, owner.KeyCount);
        Contains(actual, expected);
        AssertIdentity(owner.ParentInverse);
        Assert.Equal(raw, node.LocalTrs!.Value.Rotation);
        for (var row = 0; row < 3; row++)
        {
            Assert.InRange(actual.Components[row * 5].High - actual.Components[row * 5].Low, 0, .0001);
        }
    }

    /// <summary>Blender normalizes held rest amplitudes even when the source authored matrix retains their raw magnitude.</summary>
    [Fact]
    public void NonunitRestUsesNativeNormalizationWithoutMutatingTheSourceNode()
    {
        var token = TestContext.Current.CancellationToken;
        var rest = new SceneTrs(new Vector3(4096.125f, -8192.5f, 3), new Quaternion(1, -2, 3, -4),
            new Vector3(-1.25f, .75f, 1.5f));
        var node = new SceneNode("nonunit rest", rest);
        var owner = BlendOrdinaryLocalDestinationBounds.Prepare(node, null, null, null, 1, token);
        var bounds = owner.Enclose(.25f, .75f, token);
        var expected = NativeMatrix(rest.Translation, rest.Rotation, rest.Scale);

        Contains(bounds, expected);
        Assert.NotEqual(node.LocalTransform, expected);
        Assert.True(node.LocalTransform.M11 < bounds.Components[0].Low ||
                    node.LocalTransform.M11 > bounds.Components[0].High);
        Assert.Equal(rest, node.LocalTrs);
        AssertTranslation(bounds, rest.Translation);
    }

    /// <summary>
    ///     Changing native component curves retain raw quaternion amplitudes and enclose both scalar evaluation
    ///     schedules.
    /// </summary>
    [Fact]
    public void MovingComponentWindowsContainIndependentNativeMatrices()
    {
        var token = TestContext.Current.CancellationToken;
        var translation = Numeric(TranslationValues, 3);
        var rotation = Numeric(RawRotationValues, 4);
        var scale = Numeric(ScaleValues, 3);
        var node = IdentityNode();
        var owner = BlendOrdinaryLocalDestinationBounds.Prepare(node, translation, rotation, scale, 1, token);
        var wider = owner.Enclose(.375f, .625f, token);
        var narrow = owner.Enclose(.5f, MathF.BitIncrement(.5f), token);

        Assert.Same(node, owner.Node);
        Assert.Equal(6, owner.KeyCount);
        Assert.True(owner.RetainedBytes > 0);
        Assert.Equal(RawRotationValues, rotation.Values);
        Assert.True(narrow.Components[12].High - narrow.Components[12].Low <
                    wider.Components[12].High - wider.Components[12].Low);
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = .375f + sample / 128f;
            ContainsNativeSample(wider, seconds, false);
            ContainsNativeSample(wider, seconds, true);
        }

        ContainsNativeSample(narrow, .5f, false);
        ContainsNativeSample(narrow, MathF.BitIncrement(.5f), true);
        AssertIdentity(owner.ParentInverse);
    }

    /// <summary>
    ///     Unequal key amplitudes affect component interpolation before native normalization and cannot be normalized per
    ///     key.
    /// </summary>
    [Fact]
    public void RawQuaternionKeyAmplitudesRemainObservableInTheInterior()
    {
        var token = TestContext.Current.CancellationToken;
        var rotation = Numeric(RawRotationValues, 4);
        var owner = BlendOrdinaryLocalDestinationBounds.Prepare(IdentityNode(), null, rotation, null, 1, token);
        var middle = owner.Enclose(.5f, .5f, token);

        Contains(middle, NativeMatrix(Vector3.Zero, new Quaternion(0, 0, 1.5f, .5f), Vector3.One));
        Assert.True(middle.Components[0].High < -.7);
        var normalizedKeys = NativeMatrix(Vector3.Zero, new Quaternion(0, 0, .5f, .5f), Vector3.One);
        Assert.True(normalizedKeys.M11 > middle.Components[0].High);
        Assert.Equal(RawRotationValues, rotation.Values);
    }

    /// <summary>Native scalar quaternion curves do not establish source Slerp correspondence merely because their keys agree.</summary>
    [Fact]
    public void NativeQuaternionComponentsRemainDistinctFromSourceSlerp()
    {
        var token = TestContext.Current.CancellationToken;
        var node = IdentityNode();
        var rotation = Numeric(UnitRotationValues, 4);
        var owner = BlendOrdinaryLocalDestinationBounds.Prepare(node, null, rotation, null, 1, token);
        var native = owner.Enclose(.25f, .25f, token);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, UnitTimes, UnitRotationValues);
        var clip = new SceneAnimation("source Slerp", [], transformTracks: [track], durationSeconds: 1);
        var source = new ModelDocument("fixture", "independent source", [new SceneDefinition("scene", [0])],
            [node], [], animations: [clip]);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .25f, token);

        Contains(native, NativeMatrix(Vector3.Zero, new Quaternion(0, 0, .25f, .75f), Vector3.One));
        Assert.True(pose.LocalMatrices.Span[0].M11 < native.Components[0].Low);
        Assert.Equal(UnitRotationValues, track.Values);
    }

    /// <summary>A point before a STEP returns the native fuzzy right-key match while distant windows retain their held values.</summary>
    [Fact]
    public void StepWindowsIncludeFuzzyKeySearchAndTheCompleteHeldTail()
    {
        var token = TestContext.Current.CancellationToken;
        var translation = Numeric(StepTranslations, 3, SceneInterpolation.Step, 3);
        var owner = BlendOrdinaryLocalDestinationBounds.Prepare(IdentityNode(), translation, null, null, 3, token);
        var seconds = MathF.BitDecrement(1);
        var boundary = owner.Enclose(seconds, seconds, token);
        var band = owner.Enclose(.9999969f, .9999969f, token);

        // Blender 5.1.1 certainly matches the right key from 2^-24 s earlier; the held left value is unreachable there.
        Contains(boundary, Matrix4x4.CreateTranslation(10, -5, 3));
        Assert.True(boundary.Components[12].Low > 0,
            $"The held left value must be excluded: [{boundary.Components[12].Low:R}, {boundary.Components[12].High:R}].");
        Contains(band, Matrix4x4.Identity);
        Contains(band, Matrix4x4.CreateTranslation(10, -5, 3));
        AssertTranslation(owner.Enclose(.25f, .75f, token), Vector3.Zero);
        AssertTranslation(owner.Enclose(2, 3, token), new Vector3(10, -5, 3));
    }

    /// <summary>Translation, rotation and scale destinations must have their actual native component widths.</summary>
    /// <param name="slot">The incorrectly shaped destination channel.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void WrongComponentWidthsRefuseBeforePublication(int slot)
    {
        var token = TestContext.Current.CancellationToken;
        var wrong = slot == 1 ? Numeric(TranslationValues, 3) : Numeric(RawRotationValues, 4);
        Assert.Throws<NotSupportedException>(() => BlendOrdinaryLocalDestinationBounds.Prepare(IdentityNode(),
            slot == 0 ? wrong : null, slot == 1 ? wrong : null, slot == 2 ? wrong : null, 1, token));
    }

    /// <summary>Incomplete extents, measured chord loss and matrix-only rest cannot masquerade as complete native components.</summary>
    [Fact]
    public void MismatchedDurationChordLossAndAbsentAuthoredComponentsAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var longer = Numeric(TranslationValues, 3, duration: 2);
        Assert.Throws<NotSupportedException>(() =>
            BlendOrdinaryLocalDestinationBounds.Prepare(IdentityNode(), longer, null, null, 1, token));
        var shorter = Numeric(TranslationValues, 3);
        Assert.Throws<NotSupportedException>(() =>
            BlendOrdinaryLocalDestinationBounds.Prepare(IdentityNode(), shorter, null, null, 2, token));
        var chord = Numeric(CubicTranslations, 3, SceneInterpolation.CubicSpline);
        Assert.True(chord.ChordAbsoluteError > 0);
        Assert.Throws<NotSupportedException>(() =>
            BlendOrdinaryLocalDestinationBounds.Prepare(IdentityNode(), chord, null, null, 1, token));
        var matrixOnly = new SceneNode("matrix-only rest", Matrix4x4.Identity);
        Assert.Throws<NotSupportedException>(() =>
            BlendOrdinaryLocalDestinationBounds.Prepare(matrixOnly, null, null, null, 1, token));
    }

    /// <summary>Zero, overflowing and zero-crossing quaternion domains cannot publish a finite native normalization enclosure.</summary>
    [Fact]
    public void UndefinedNormalizationDomainsPreserveEarlierCompletedEnclosures()
    {
        var token = TestContext.Current.CancellationToken;
        var valid = BlendOrdinaryLocalDestinationBounds.Prepare(IdentityNode(), null, null, null, 1, token);
        var prior = valid.Enclose(.25f, .75f, token);
        var original = prior.Components.ToArray();
        var zero = new SceneNode("zero quaternion", new SceneTrs(Vector3.Zero, default, Vector3.One));
        var overflow = new SceneNode("overflowing quaternion",
            new SceneTrs(Vector3.Zero, new Quaternion(float.MaxValue, 0, 0, 1), Vector3.One));
        var zeroOwner = BlendOrdinaryLocalDestinationBounds.Prepare(zero, null, null, null, 1, token);
        var overflowOwner = BlendOrdinaryLocalDestinationBounds.Prepare(overflow, null, null, null, 1, token);
        var crossing = BlendOrdinaryLocalDestinationBounds.Prepare(IdentityNode(), null,
            Numeric(CrossingRotationValues, 4), null, 1, token);

        Assert.Throws<NotSupportedException>(() => zeroOwner.Enclose(0, 1, token));
        Assert.Throws<NotSupportedException>(() => overflowOwner.Enclose(.5f, .5f, token));
        Assert.Throws<NotSupportedException>(() =>
            crossing.Enclose(MathF.BitDecrement(.5f), MathF.BitIncrement(.5f), token));
        Assert.Equal(original, prior.Components);
        Contains(prior, Matrix4x4.Identity);
    }

    /// <summary>Invalid windows and canceled attempts do not alter previously published native local matrices.</summary>
    [Fact]
    public void InvalidWindowsAndCancellationPreserveCompletedEnclosures()
    {
        var token = TestContext.Current.CancellationToken;
        var node = IdentityNode();
        var owner = BlendOrdinaryLocalDestinationBounds.Prepare(node, Numeric(TranslationValues, 3), null, null, 1,
            token);
        var prior = owner.Enclose(.25f, .75f, token);
        var original = prior.Components.ToArray();
        var canceled = new CancellationToken(true);

        Assert.Throws<ArgumentOutOfRangeException>(() => owner.Enclose(-1, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.Enclose(float.NaN, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.Enclose(0, float.PositiveInfinity, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.Enclose(0, 2, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.Enclose(.75f, .25f, token));
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            BlendOrdinaryLocalDestinationBounds.Prepare(node, null, null, null, 1, canceled)).CancellationToken);
        Assert.Equal(canceled,
            Assert.Throws<OperationCanceledException>(() => owner.Enclose(.25f, .75f, canceled)).CancellationToken);
        Assert.Equal(original, prior.Components);
        AssertIdentity(owner.ParentInverse);
    }

    /// <summary>Prepares immutable native component controls without introducing a source interpolation assumption.</summary>
    /// <param name="values">The exact key-major component payload.</param>
    /// <param name="components">The complete number of scalar components.</param>
    /// <param name="interpolation">The native input policy.</param>
    /// <param name="duration">The complete held playback extent.</param>
    /// <returns>The original prepared numeric destination owner.</returns>
    private static BlendNumericDestinationResult Numeric(IReadOnlyList<float> values, int components,
        SceneInterpolation interpolation = SceneInterpolation.Linear, float duration = 1)
    {
        return BlendNumericDestinationCertificate.Prepare(UnitTimes, values, components, interpolation, null,
            TestContext.Current.CancellationToken, duration);
    }

    /// <summary>Creates an original node whose authored rest components provide identity defaults.</summary>
    /// <returns>A fresh node with authored TRS and no destination state.</returns>
    private static SceneNode IdentityNode()
    {
        return new SceneNode("native components", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
    }

    /// <summary>Executes one native numeric schedule followed by independently expressed quaternion and matrix arithmetic.</summary>
    /// <param name="bounds">The declared native local matrix enclosure.</param>
    /// <param name="seconds">The exact requested sample time.</param>
    /// <param name="quotientFirst">Whether the scalar schedule divides time before multiplying the component difference.</param>
    private static void ContainsNativeSample(SceneAffineMatrixEnvelope bounds, float seconds, bool quotientFirst)
    {
        var translation = new Vector3(Linear(TranslationValues, 3, 0, seconds, quotientFirst),
            Linear(TranslationValues, 3, 1, seconds, quotientFirst),
            Linear(TranslationValues, 3, 2, seconds, quotientFirst));
        var rotation = new Quaternion(Linear(RawRotationValues, 4, 0, seconds, quotientFirst),
            Linear(RawRotationValues, 4, 1, seconds, quotientFirst),
            Linear(RawRotationValues, 4, 2, seconds, quotientFirst),
            Linear(RawRotationValues, 4, 3, seconds, quotientFirst));
        var scale = new Vector3(Linear(ScaleValues, 3, 0, seconds, quotientFirst),
            Linear(ScaleValues, 3, 1, seconds, quotientFirst), Linear(ScaleValues, 3, 2, seconds, quotientFirst));
        Contains(bounds, NativeMatrix(translation, rotation, scale));
    }

    /// <summary>Executes native Float32 frame conversion and one of the admitted scalar LINEAR schedules.</summary>
    /// <param name="values">Two exact keys in key-major order.</param>
    /// <param name="components">The complete component stride.</param>
    /// <param name="lane">The independently evaluated scalar lane.</param>
    /// <param name="seconds">The requested output seconds between the unit-time keys.</param>
    /// <param name="quotientFirst">Whether division precedes difference multiplication.</param>
    /// <returns>The stored native scalar value.</returns>
    private static float Linear(float[] values, int components, int lane, float seconds, bool quotientFirst)
    {
        var frame = seconds * 32f;
        var difference = values[components + lane] - values[lane];
        var offset = quotientFirst ? difference * (frame / 32f) : difference * frame / 32f;
        return values[lane] + offset;
    }

    /// <summary>Independently executes WXYZ Float32 normalization and Blender's double sqrt-two quaternion polynomial.</summary>
    /// <param name="translation">The actual stored native location.</param>
    /// <param name="rotation">The raw XYZW component values before native normalization.</param>
    /// <param name="scale">The actual stored signed native scale.</param>
    /// <returns>The resulting stored matrix in source-compatible row-vector order.</returns>
    private static Matrix4x4 NativeMatrix(Vector3 translation, Quaternion rotation, Vector3 scale)
    {
        var sum = rotation.W * rotation.W + rotation.X * rotation.X;
        sum += rotation.Y * rotation.Y;
        sum += rotation.Z * rotation.Z;
        var inverse = 1f / MathF.Sqrt(sum);
        var normalized = new Quaternion(rotation.X * inverse, rotation.Y * inverse, rotation.Z * inverse,
            rotation.W * inverse);
        var factor = Math.Sqrt(2d);
        var w = normalized.W * factor;
        var x = normalized.X * factor;
        var y = normalized.Y * factor;
        var z = normalized.Z * factor;
        var matrix = new Matrix4x4(
            (float)(1 - y * y - z * z), (float)(x * y + w * z), (float)(x * z - w * y), 0,
            (float)(x * y - w * z), (float)(1 - x * x - z * z), (float)(y * z + w * x), 0,
            (float)(x * z + w * y), (float)(y * z - w * x), (float)(1 - x * x - y * y), 0,
            translation.X, translation.Y, translation.Z, 1);
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 3; column++)
        {
            matrix[row, column] *= scale[row];
        }

        return matrix;
    }

    /// <summary>Checks all independently computed stored matrix lanes against inclusive destination bounds.</summary>
    /// <param name="bounds">The complete row-major native matrix enclosure.</param>
    /// <param name="actual">The independently evaluated stored matrix.</param>
    private static void Contains(SceneAffineMatrixEnvelope bounds, Matrix4x4 actual)
    {
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            var component = bounds.Components[row * 4 + column];
            Assert.InRange(actual[row, column], component.Low, component.High);
        }
    }

    /// <summary>Checks the exact held translation without imposing singleton bounds on native rotation arithmetic.</summary>
    /// <param name="bounds">The local native matrix enclosure.</param>
    /// <param name="translation">The expected stored location.</param>
    private static void AssertTranslation(SceneAffineMatrixEnvelope bounds, Vector3 translation)
    {
        for (var lane = 0; lane < 3; lane++)
        {
            Assert.Equal(translation[lane], bounds.Components[12 + lane].Low);
            Assert.Equal(translation[lane], bounds.Components[12 + lane].High);
        }
    }

    /// <summary>Checks that the destination parent-inverse factor preserves the exact identity matrix.</summary>
    /// <param name="bounds">The retained parent-inverse factor.</param>
    private static void AssertIdentity(SceneAffineMatrixEnvelope bounds)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            var expected = lane % 5 == 0 ? 1d : 0d;
            Assert.Equal(expected, bounds.Components[lane].Low);
            Assert.Equal(expected, bounds.Components[lane].High);
        }
    }
}
