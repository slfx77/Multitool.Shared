// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks that a cubic derivative whose Float32 handle ordinate rounds onto its key is written as zero and reported,
///     by the validator's own arithmetic, instead of refusing the whole document.
/// </summary>
/// <remarks>
///     Fixtures are synthetic and given by bit pattern. The one-ULP Gamebryo span is the gate's refused
///     <c>gambler_pillbox_03_go.nif</c> / <c>skeleton.nif</c> <c>Bip01 L Finger32</c> rotation W span; the sweep and the
///     tie vectors are shared verbatim with <c>Python/test_numeric_animation.py</c>, which pins the same erased count
///     against the importer. Both lowering branches are covered: unclocked source curves and curves retimed by a
///     frequency-1, phase-0 clock (every refused gate sample is clocked), plus unclocked and clocked matrix curves.
/// </remarks>
public sealed class BlendNativeOrdinateTests
{
    /// <summary>
    ///     The number of erased handles in <see cref="FlattenZeroesExactlyTheValidatorsErasedSet" />'s sweep; the Python
    ///     importer test pins the same number over the same vectors.
    /// </summary>
    internal const int SweepErasedCount = 9876;

    private const uint PillboxStart = 0x4198CD3A; // 19.100208 s
    private const uint PillboxStop = 0x4199117F; // 19.133543 s
    private const uint PillboxFirst = 0x3F7FFE53; // 0.9999744
    private const uint PillboxSecond = 0x3F7FFE52; // 0.99997437, one ULP below
    private const uint PillboxDerivative = 0xB5F46806; // -1.8209691E-06 per second
    private const uint DoubledDerivative = 0xB6746806; // exactly twice PillboxDerivative
    private const uint OneUlpAboveOne = 0x3F800001; // 1 + 2^-23
    private const uint BelowOne = 0x3F7FFFFF; // 1 - 2^-24, the matrix window's predecessor key
    private const int MatrixErasedKey = 1;
    private const int MatrixErasedComponent = 12; // M41
    private const int MatrixSurvivingComponent = 13; // M42

    /// <summary>
    ///     Both handles of a one-ULP Gamebryo step sit at 0.3395 of the key spacing, so both round onto their keys: the raw
    ///     buffers still refuse, and after flattening both derivatives are +0, every other value is unchanged bit for bit,
    ///     the source buffer is untouched and validation passes. Control: twice the derivative (0.679 of the spacing)
    ///     survives Float32 rounding, so the buffer comes back as the same reference with no evidence. A flatten that zeroed
    ///     small derivatives by magnitude rather than by the validator's rounding fails the control.
    /// </summary>
    [Fact]
    public void OneUlpGamebryoStepZeroesBothOrdinatesAndMeasuresTheirSpacing()
    {
        float[] times = [F(PillboxStart), F(PillboxStop)];
        var derivative = F(PillboxDerivative);
        float[] values = [derivative, F(PillboxFirst), derivative, derivative, F(PillboxSecond), derivative];
        var original = Bits(values);
        Assert.Throws<NotSupportedException>(() => Validate(times, values));

        var (flattened, evidence) = Flatten(times, values);

        Assert.Equal([PillboxDerivative, PillboxFirst, 0u, 0u, PillboxSecond, PillboxDerivative], Bits(flattened));
        Assert.Equal(original, Bits(values));
        Validate(times, flattened);
        Assert.Equal(2, evidence.Count);
        Assert.InRange(evidence.MaximumSpacingRatio, .339467, .339468);
        Assert.InRange(evidence.MaximumDisplacement, 2.02338E-08, 2.02339E-08);
        Assert.Equal(times[0], evidence.WorstSeconds);

        var doubled = F(DoubledDerivative);
        float[] control = [doubled, F(PillboxFirst), doubled, doubled, F(PillboxSecond), doubled];
        var survived = Flatten(times, control);
        Assert.Same(control, survived.Values);
        Assert.Equal(default, survived.Evidence);
        Validate(times, control);
    }

    /// <summary>
    ///     Sweeps 4,096 derivatives across plus and minus four key spacings, on keys 0.9999744, 1 (a binade edge whose
    ///     spacing below is half the spacing above), 0, -0.0003028214 and 1e7, over 1/30 s and 1 s spans, on both the
    ///     outgoing and the incoming handle. Every case zeroes exactly when the unchanged validator refuses the raw buffer,
    ///     the flattened buffer always validates, and no observed ratio exceeds the declared maximum. The erased total is
    ///     pinned to the count the Python importer test reaches over the same vectors.
    /// </summary>
    [Fact]
    public void FlattenZeroesExactlyTheValidatorsErasedSet()
    {
        float[] keys = [F(PillboxFirst), 1, 0, F(0xB99EC400), 1E+07f];
        float[] spans = [F(0x3D088889), 1];
        var erased = 0;
        foreach (var key in keys)
        foreach (var span in spans)
        {
            for (var side = 0; side < 2; side++)
            {
                var seconds = side == 0 ? ((double)span - 0f) / 3 : -((double)span - 0f) / 3;
                for (var step = 0; step < 4096; step++)
                {
                    var ratio = -4 + 8.0 * step / 4095;
                    var derivative = (float)(ratio * Gap(key, ratio > 0) / seconds);
                    erased += Case(key, span, side, derivative) ? 1 : 0;
                }
            }
        }

        Assert.Equal(SweepErasedCount, erased);
    }

    /// <summary>
    ///     A displacement up to 2^-30 of the spacing above one half rounds in binary64 to the exact Float32 midpoint, and
    ///     ties-to-even returns an even-mantissa key. These five handles (from the design challenge, verbatim) are erased by
    ///     the validator and by the importer; each observed ratio lies above 0.5 + 2^-52, the maximum the design first
    ///     proposed, whose fail-closed check would have refused them, and within the declared 0.5 + 2^-29. Control: the
    ///     derivative one Float32 ULP farther from zero survives rounding, so these vectors sit exactly at the tie edge.
    /// </summary>
    /// <param name="key">The key value's bits.</param>
    /// <param name="stop">The second key time's bits; the first key is at 0 s.</param>
    /// <param name="derivative">The first key's outgoing derivative bits.</param>
    [Theory]
    [InlineData(0x3F800000u, 0x3F99FDAAu, 0x341F9808u)]
    [InlineData(0x3F800000u, 0x3F5A382Cu, 0x34613DBEu)]
    [InlineData(0x3F800000u, 0x3F44E863u, 0x34799E92u)]
    [InlineData(0x3F400000u, 0x3FCB2FD5u, 0xB371E7CAu)]
    [InlineData(0x3F400000u, 0x3FF7CE1Fu, 0xB3465971u)]
    public void TieWindowHandlesAreErasedWithinTheDeclaredMaximum(uint key, uint stop, uint derivative)
    {
        float[] times = [0, F(stop)];
        float[] values = [0, F(key), F(derivative), 0, F(key), 0];
        Assert.Throws<NotSupportedException>(() => Validate(times, values));

        var (flattened, evidence) = Flatten(times, values);

        Assert.Equal(1, evidence.Count);
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(flattened[2]));
        Assert.True(evidence.MaximumSpacingRatio > Math.BitIncrement(Math.BitIncrement(.5)),
            FormattableString.Invariant(
                $"ratio {evidence.MaximumSpacingRatio:R} is inside the design's first maximum"));
        Assert.InRange(evidence.MaximumSpacingRatio, .5, BlendAnimationNativeOrdinates.MaximumSpacingRatio);
        Validate(times, flattened);

        var farther = F(derivative) > 0 ? MathF.BitIncrement(F(derivative)) : MathF.BitDecrement(F(derivative));
        float[] control = [0, F(key), farther, 0, F(key), 0];
        Assert.Same(control, Flatten(times, control).Values);
        Validate(times, control);
    }

    /// <summary>
    ///     A symmetric cubic B-spline has exact-rational derivative zero on both sides of its middle key; binary64 lowering
    ///     leaves rounding noise there that Float32 handle storage erases. The expected set is derived from production's own
    ///     source lowering over every active cubic derivative with a test-local restatement of the validator's clause (never
    ///     the writer's predicate, never a hard-coded replica figure): the evidence count equals it, key 2 contributes at
    ///     least one, both key-2 derivatives are +0 bit for bit in the lowered buffer and in the package stream, every other
    ///     value is written as the source lowering produced it, and the row states the same count. Control: raising the third
    ///     control from 0.5 to 0.6 gives key 2 a real slope near -1.5 on both sides, so nothing is erased, the lowered values
    ///     are unchanged and no row is added.
    /// </summary>
    [Fact]
    public async Task BSplineRoundingNoiseIsRestoredToAnExactZeroDerivative()
    {
        var noise = await SplineCase(F(0x3F000000));
        Assert.Equal(noise.Erased.Length, noise.Evidence.Count);
        Assert.InRange(noise.Erased.Count(index => index is 6 or 8), 1, 2);
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(noise.Package[6]));
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(noise.Package[8]));
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(noise.Native[6]));
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(noise.Native[8]));
        var expected = Bits(noise.Source);
        foreach (var index in noise.Erased)
        {
            expected[index] = 0;
        }

        Assert.Equal(expected, Bits(noise.Native));
        Assert.Equal(expected, Bits(noise.Package));
        var row = Assert.Single(noise.Rows);
        Assert.Equal("animation/euler-rotation-tracks/0/0/native-ordinates", row.FeatureId);
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationNativeOrdinates);
        Assert.Contains(FormattableString.Invariant($"On {noise.Erased.Length} handle(s)"), row.Description,
            StringComparison.Ordinal);
        Assert.InRange(row.Bounds!.ObservedError!.Value, 0, 1E-06);

        var slope = await SplineCase(F(0x3F19999A));
        Assert.Empty(slope.Erased);
        Assert.Equal(default, slope.Evidence);
        Assert.InRange(slope.Native[6], -1.51f, -1.49f);
        Assert.InRange(slope.Native[8], -1.51f, -1.49f);
        Assert.Equal(Bits(slope.Source), Bits(slope.Native));
        Assert.Equal(Bits(slope.Source), Bits(slope.Package));
        Assert.Empty(slope.Rows);
    }

    /// <summary>
    ///     A plain CubicSpline transform track is borrowed by lowering; packaging writes the zeroed derivative into the
    ///     package stream while the source track still holds its nonzero derivative. Control: the other components, whose
    ///     derivatives are zero, and the key values are written exactly as authored.
    /// </summary>
    [Fact]
    public async Task BorrowedSourceBuffersAreNeverMutated()
    {
        var derivative = F(PillboxDerivative);
        float[] authored =
            [0, 0, 0, F(PillboxFirst), 2, 3, derivative, 0, 0, derivative, 0, 0, F(PillboxSecond), 2, 3, 0, 0, 0];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [F(PillboxStart), F(PillboxStop)],
            authored, SceneInterpolation.CubicSpline);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree,
            Document(new SceneAnimation("borrowed", [], transformTracks: [track])));
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        var written = Read(package, channel, "values");

        var expected = Bits(authored);
        expected[6] = expected[9] = 0;
        Assert.Equal(expected, Bits(written));
        Assert.Equal(Bits(authored), Bits(track.Values));
        Assert.Equal(derivative, track.Values[6]);
        Assert.Equal(derivative, track.Values[9]);
    }

    /// <summary>
    ///     Only active cubic spans change: on a LINEAR bridge before a cubic span, derivatives that would erase keep their
    ///     values because neither the validator nor Blender reads them, while the cubic span's two erased derivatives become
    ///     zero. Mirrors <see cref="BlendMatrixNativePrecisionTests.MixedPoliciesOnlyChangeActiveCubicControls" />. Control:
    ///     the same buffer under segments [CubicSpline, CubicSpline] zeroes indices 2 and 3 as well (four derivatives), so
    ///     the LINEAR segment entry, and nothing else, is what preserved them.
    /// </summary>
    [Fact]
    public void InactiveSpansKeepTheirDerivatives()
    {
        float[] times = [0, 1, 2];
        SceneInterpolation[] segments = [SceneInterpolation.Linear, SceneInterpolation.CubicSpline];
        float[] values = [0, 1E+07f, .1f, .1f, 1E+07f, .1f, .1f, 1E+07f, 0];
        Assert.Throws<NotSupportedException>(() => Validate(times, values, segments));

        var (flattened, evidence) = BlendAnimationNativeOrdinates.Flatten(times, values, 1,
            SceneInterpolation.CubicSpline,
            segments, TestContext.Current.CancellationToken);

        Assert.Equal(2, evidence.Count);
        Assert.Equal([0f, 1E+07f, .1f, .1f, 1E+07f, 0, 0, 1E+07f, 0], flattened);
        Assert.Equal(times[1], evidence.WorstSeconds);
        Validate(times, flattened, segments);

        SceneInterpolation[] cubic = [SceneInterpolation.CubicSpline, SceneInterpolation.CubicSpline];
        Assert.Throws<NotSupportedException>(() => Validate(times, values, cubic));
        var (active, all) = BlendAnimationNativeOrdinates.Flatten(times, values, 1, SceneInterpolation.CubicSpline,
            cubic, TestContext.Current.CancellationToken);
        Assert.Equal(4, all.Count);
        var key = BitConverter.SingleToUInt32Bits(1E+07f);
        Assert.Equal([0u, key, 0u, 0u, key, 0u, 0u, key, 0u], Bits(active));
        Validate(times, active, cubic);
    }

    /// <summary>
    ///     The one-ULP Gamebryo span on a translation track yields exactly one Approximated <c>native-ordinates</c> row with
    ///     the declared domain, unit and 0.5 + 2^-29 maximum, and its observed 0.3395 key spacings. Control: the doubled
    ///     derivative yields no such row.
    /// </summary>
    [Fact]
    public async Task OneUlpStepReportsOneApproximatedNativeOrdinatesRow()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, Document(new SceneAnimation("erased", [],
            transformTracks: [PillboxTranslation(F(PillboxDerivative))])));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "native-ordinates");
        Assert.Equal("animation/transform-tracks/0/0/native-ordinates", row.FeatureId);
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationNativeOrdinates);
        Assert.Equal("animation-native-ordinates", row.ReasonCode);
        Assert.NotNull(row.Bounds);
        Assert.Equal("erased native Bezier ordinate", row.Bounds!.Domain);
        Assert.Equal("Float32 key spacing", row.Bounds.Unit);
        Assert.Equal(.5 + Math.ScaleB(1, -29), row.Bounds.MaximumError);
        Assert.InRange(row.Bounds.ObservedError!.Value, .339467, .339468);
        Assert.Contains("On 2 handle(s)", row.Description, StringComparison.Ordinal);

        var control = await BlendTestWriter.PlanAsync(tree, Document(new SceneAnimation("surviving", [],
            transformTracks: [PillboxTranslation(F(DoubledDerivative))])));
        Assert.Empty(BlendFidelityRows.Matching(control, BlendFidelityRows.Animation(), "native-ordinates"));
    }

    /// <summary>
    ///     The clocked lowering branch, which every refused gate sample takes (each gate clock has frequency 1, so the
    ///     channel is keyed and clocked): the pillbox span retimed by a frequency-1, phase-0 Clamp clock over [0, 20] s, on
    ///     the clip or on the track. The clock lowering itself still carries the nonzero derivative on both handles; the
    ///     package stream carries +0 there and every other value exactly as the clock lowering produced it, and admission
    ///     reports exactly one row at 0.3395 key spacings. Flattening only after the source branch would leave the derivative
    ///     in this buffer, and admission would refuse the document. Control: the doubled derivative gives no row and a
    ///     stream bit-identical to the clock lowering.
    /// </summary>
    /// <param name="clipClock">Places the clock on the clip rather than on the track.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClockedOneUlpStepIsZeroedAfterRetiming(bool clipClock)
    {
        var erased = await ClockedPillbox(F(PillboxDerivative), clipClock);
        var start = Array.IndexOf(erased.Times, F(PillboxStart));
        Assert.True(start >= 0 && start + 1 < erased.Times.Length && erased.Times[start + 1].Equals(F(PillboxStop)),
            "the retimed keys keep the pillbox span as one interval");
        var outgoing = (start * 3 + 2) * 3;
        var incoming = (start + 1) * 3 * 3;
        var retimed = Bits(erased.Retimed);
        Assert.Equal(PillboxDerivative, retimed[outgoing]);
        Assert.Equal(PillboxDerivative, retimed[incoming]);
        var expected = (uint[])retimed.Clone();
        expected[outgoing] = expected[incoming] = 0;
        Assert.Equal(expected, Bits(erased.Package));
        var row = Assert.Single(erased.Rows);
        Assert.Equal("animation/transform-tracks/0/0/native-ordinates", row.FeatureId);
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationNativeOrdinates);
        Assert.InRange(row.Bounds!.ObservedError!.Value, .339467, .339468);
        Assert.Contains("On 2 handle(s)", row.Description, StringComparison.Ordinal);

        var survived = await ClockedPillbox(F(DoubledDerivative), clipClock);
        Assert.Empty(survived.Rows);
        Assert.Equal(Bits(survived.Retimed), Bits(survived.Package));
        Assert.Contains(DoubledDerivative, Bits(survived.Package));
    }

    /// <summary>
    ///     An unclocked matrix curve is flattened by the generic step: a Granny 2 quadratic whose M41 rises by one Float32
    ///     step
    ///     toward a knot far outside the window has an incoming derivative of 2.4e-9 at the window's last cubic key, 0.0133 of
    ///     the key's spacing, so the handle rounds onto the key. That one derivative becomes +0 in the lowered buffer and the
    ///     package stream while M42's 0.01 on the same key is kept, the evidence and the one
    ///     <c>animation/matrix-tracks/0/0/native-ordinates</c> row state a single handle, and the erased set equals a
    ///     test-local restatement of the validator over the source lowering. Control: an M41 rise of 0.5 survives rounding,
    ///     so the lowered buffer equals the source lowering bit for bit and no row is added.
    /// </summary>
    [Fact]
    public async Task UnclockedMatrixCurveZeroesAndReportsItsErasedOrdinate()
    {
        var erased = await UnclockedMatrix(F(OneUlpAboveOne));
        var incoming = MatrixIndex(MatrixErasedKey, 0, MatrixErasedComponent);
        var surviving = MatrixIndex(MatrixErasedKey, 0, MatrixSurvivingComponent);
        Assert.Equal([0f, F(BelowOne), 1f], erased.Times);
        Assert.Equal([incoming], erased.Erased);
        Assert.NotEqual(0u, BitConverter.SingleToUInt32Bits(erased.Source[incoming]));
        Assert.NotEqual(0u, BitConverter.SingleToUInt32Bits(erased.Source[surviving]));
        var expected = Bits(erased.Source);
        expected[incoming] = 0;
        Assert.Equal(expected, Bits(erased.Native));
        Assert.Equal(expected, Bits(erased.Package));
        Assert.Equal(1, erased.Evidence.Count);
        Assert.InRange(erased.Evidence.MaximumSpacingRatio, .0133333, .0133334);
        Assert.InRange(erased.Evidence.MaximumDisplacement, 7.94728E-10, 7.94729E-10);
        Assert.Equal(F(BelowOne), erased.Evidence.WorstSeconds);
        var row = Assert.Single(erased.Rows);
        Assert.Equal("animation/matrix-tracks/0/0/native-ordinates", row.FeatureId);
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationNativeOrdinates);
        Assert.InRange(row.Bounds!.ObservedError!.Value, .0133333, .0133334);
        Assert.Contains("On 1 handle(s)", row.Description, StringComparison.Ordinal);

        var survived = await UnclockedMatrix(1.5f);
        Assert.Empty(survived.Erased);
        Assert.Equal(default, survived.Evidence);
        Assert.Equal(Bits(survived.Source), Bits(survived.Native));
        Assert.Equal(Bits(survived.Source), Bits(survived.Package));
        Assert.Empty(survived.Rows);
    }

    /// <summary>
    ///     A clocked matrix curve keeps its earlier rule: the same Granny 2 track retimed by a frequency-1, phase-0 Clamp
    ///     clock over [0, 1] s has the same erased derivative before retiming, and
    ///     <see cref="BlendAnimationMatrixNativePrecision" /> zeroes it and charges it to the matrix clock budget. The generic
    ///     pass therefore finds nothing further: <see cref="BlendAnimationCurves.LowerNative" /> returns empty evidence with
    ///     that derivative already +0 (M42's is kept), no native-ordinates row is added, and the removed displacement is
    ///     reported once, inside the clock-retiming row's observed bound above its prior source-conversion charge. Control:
    ///     <see cref="UnclockedMatrixCurveZeroesAndReportsItsErasedOrdinate" />, where the identical data without a clock
    ///     yields the native-ordinates row; a double count here would add that row or double the clock-row charge.
    /// </summary>
    [Fact]
    public async Task ClockedMatrixErasureIsChargedToItsClockBudgetOnce()
    {
        var token = TestContext.Current.CancellationToken;
        var track = GrannyTrack(F(OneUlpAboveOne), new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp));
        var clip = new SceneAnimation("clocked matrix", [], matrixTracks: [track], durationSeconds: 1);
        var curve = BlendAnimationCurves.Enumerate(clip).Single(value => value.MatrixTrack is not null);
        Assert.True(BlendAnimationClockCurves.HasClock(curve) && curve.State == SceneAnimationChannelState.Keyed);
        var window = SceneMatrixComponentConversion.LowerWindow(track, 0, 1, token);
        var incoming = MatrixIndex(MatrixErasedKey, 0, MatrixErasedComponent);
        Assert.Equal([0f, F(BelowOne), 1f], window.Times);
        Assert.Equal([incoming], RestatedErased(window.Times, window.Values, 16, window.SegmentInterpolations));

        var native = BlendAnimationCurves.LowerNative(curve, token);

        Assert.Equal(default, native.Ordinates);
        Assert.Empty(RestatedErased(native.Times, native.Values, 16, native.SegmentInterpolations));
        var key = native.Times.ToList().IndexOf(F(BelowOne));
        Assert.True(key > 0, "the retimed keys keep the window's last cubic key");
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(native.Values[MatrixIndex(key, 0, MatrixErasedComponent)]));
        Assert.Equal(
            BitConverter.SingleToUInt32Bits(window.Values[MatrixIndex(MatrixErasedKey, 0, MatrixSurvivingComponent)]),
            BitConverter.SingleToUInt32Bits(native.Values[MatrixIndex(key, 0, MatrixSurvivingComponent)]));
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, Document(clip));
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Animation(), "native-ordinates"));
        var retiming = BlendFidelityRows.Matching(plan, BlendFidelityRows.Animation(), "clock-retiming")
            .Single(row => row.FeatureId == "animation/matrix-tracks/0/0/clock-retiming");
        var factor = Math.BitIncrement(1 / window.Magnitude);
        var prior = window.MaximumAbsoluteComponentError > 0
            ? Math.BitIncrement(window.MaximumAbsoluteComponentError * factor)
            : 0;
        var displacement = Math.Abs((double)window.Values[incoming]) * ((double)window.Times[1] - window.Times[0]) / 3;
        Assert.InRange(retiming.Bounds!.ObservedError!.Value - prior, displacement * (1 - 1E-06),
            displacement * (1 + 1E-06));
    }

    /// <summary>Checks one sweep case against the validator and returns whether its handle was erased.</summary>
    private static bool Case(float key, float span, int side, float derivative)
    {
        float[] times = [0, span];
        float[] values = side == 0 ? [0, key, derivative, 0, key, 0] : [0, key, 0, derivative, key, 0];
        var refused = false;
        try
        {
            Validate(times, values);
        }
        catch (NotSupportedException error)
        {
            Assert.Contains("nonzero displacement", error.Message, StringComparison.Ordinal);
            refused = true;
        }

        var (flattened, evidence) = Flatten(times, values);
        if (evidence.Count != (refused ? 1 : 0) || refused == ReferenceEquals(values, flattened))
        {
            Assert.Fail(FormattableString.Invariant(
                $"key {key:R}, span {span:R}, side {side}, derivative {derivative:R}: validator refused {refused}, flatten zeroed {evidence.Count}"));
        }

        if (refused)
        {
            Assert.Equal(0u, BitConverter.SingleToUInt32Bits(flattened[side == 0 ? 2 : 3]));
        }

        Assert.InRange(evidence.MaximumSpacingRatio, 0, BlendAnimationNativeOrdinates.MaximumSpacingRatio);
        Validate(times, flattened);
        return refused;
    }

    /// <summary>
    ///     Packages a one-component cubic Euler B-spline and returns both production lowerings, the package stream and
    ///     the derivatives a test-local restatement of the validator erases in the source lowering.
    /// </summary>
    /// <param name="third">The third control; 0.5 makes the controls symmetric about key 2.</param>
    private static async Task<(float[] Source, float[] Native, float[] Package, int[] Erased,
        BlendNativeOrdinateEvidence Evidence, IReadOnlyList<ModelFidelityRow> Rows)> SplineCase(float third)
    {
        var low = F(0x3C553D95); // 0.013015171
        var spline = new SceneBSplineCurve(3, 1, 0, F(0x3E088889), new[] { .5f, low, third, low, .5f, low, .5f });
        var held = new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [0]);
        var clip = new SceneAnimation("spline", [], eulerRotationTracks:
        [
            new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz,
                new SceneCurve(1, [], [], SceneInterpolation.BSpline, spline: spline), held, held)
        ]);
        var source = Document(clip);
        var token = TestContext.Current.CancellationToken;
        var curve = BlendAnimationCurves.Enumerate(clip).Single(value => value.Spline is not null);
        var lowered = BlendAnimationCurves.LowerSource(curve, token);
        var values = lowered.Values.ToArray();
        Assert.Equal(15, values.Length);
        var native = BlendAnimationCurves.LowerNative(curve, token);
        Assert.Equal(Bits(lowered.Times), Bits(native.Times));
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        using var package = await BlendTestPackage.WriteAsync(plan, Path.Combine(tree.OutputDirectory, "spline.zip"));
        var channel = package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray()
            .Single(value => value.GetProperty("componentOffset").GetInt32() == 0);
        return (values, native.Values.ToArray(), Read(package, channel, "values"),
            RestatedErased(lowered.Times, values, 1, native.SegmentInterpolations), native.Ordinates,
            BlendFidelityRows.Matching(plan, BlendFidelityRows.Animation(), "native-ordinates"));
    }

    /// <summary>
    ///     A translation whose first component carries the one-ULP Gamebryo span with the given derivative on both
    ///     handles.
    /// </summary>
    /// <param name="derivative">The outgoing derivative of the first key and the incoming derivative of the second.</param>
    /// <param name="clock">An optional track clock.</param>
    private static SceneTransformTrack PillboxTranslation(float derivative, SceneAnimationClock? clock = null)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Translation, [F(PillboxStart), F(PillboxStop)],
            [0, 0, 0, F(PillboxFirst), 0, 0, derivative, 0, 0, derivative, 0, 0, F(PillboxSecond), 0, 0, 0, 0, 0],
            SceneInterpolation.CubicSpline, clock);
    }

    /// <summary>
    ///     Packages the pillbox translation under a frequency-1, phase-0 Clamp clock over [0, 20] s and returns the
    ///     clock lowering's own buffer next to the package stream.
    /// </summary>
    /// <param name="derivative">The derivative on both handles of the pillbox span.</param>
    /// <param name="clipClock">Places the clock on the clip rather than on the track.</param>
    private static async Task<(float[] Times, float[] Retimed, float[] Package, IReadOnlyList<ModelFidelityRow> Rows)>
        ClockedPillbox(float derivative, bool clipClock)
    {
        var clock = new SceneAnimationClock(1, 0, 0, 20, SceneAnimationCycle.Clamp);
        var clip = new SceneAnimation("clocked", [],
            transformTracks: [PillboxTranslation(derivative, clipClock ? null : clock)],
            clock: clipClock ? clock : null);
        var token = TestContext.Current.CancellationToken;
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(clip));
        Assert.True(BlendAnimationClockCurves.HasClock(curve) && curve.State == SceneAnimationChannelState.Keyed,
            "the fixture takes the clocked lowering branch");
        var retimed = BlendAnimationClockCurves.Lower(curve, token);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, Document(clip));
        using var package = await BlendTestPackage.WriteAsync(plan, Path.Combine(tree.OutputDirectory, "clocked.zip"));
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        var times = Read(package, channel, "times");
        Assert.Equal(Bits(retimed.Times), Bits(times));
        return (times, retimed.Values, Read(package, channel, "values"),
            BlendFidelityRows.Matching(plan, BlendFidelityRows.Animation(), "native-ordinates"));
    }

    /// <summary>
    ///     Packages the unclocked Granny 2 matrix over [0, 1] s and returns its source and native lowerings, the package
    ///     stream and the derivatives a test-local restatement of the validator erases in the source lowering.
    /// </summary>
    /// <param name="m41">The M41 component of the second and third knots; the first knot's is 1.</param>
    private static async Task<(float[] Times, float[] Source, float[] Native, float[] Package, int[] Erased,
        BlendNativeOrdinateEvidence Evidence, IReadOnlyList<ModelFidelityRow> Rows)> UnclockedMatrix(float m41)
    {
        var clip = new SceneAnimation("matrix", [], matrixTracks: [GrannyTrack(m41, null)], durationSeconds: 1);
        var token = TestContext.Current.CancellationToken;
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(clip));
        Assert.False(BlendAnimationClockCurves.HasClock(curve), "the fixture takes the source lowering branch");
        var source = BlendAnimationCurves.LowerSource(curve, token);
        var native = BlendAnimationCurves.LowerNative(curve, token);
        Assert.Equal(Bits(source.Times), Bits(native.Times));
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, Document(clip));
        using var package = await BlendTestPackage.WriteAsync(plan, Path.Combine(tree.OutputDirectory, "matrix.zip"));
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        Assert.Equal("LocalMatrix", channel.GetProperty("property").GetString());
        return (source.Times.ToArray(), source.Values.ToArray(), native.Values.ToArray(),
            Read(package, channel, "values"),
            RestatedErased(source.Times, source.Values, 16, native.SegmentInterpolations), native.Ordinates,
            BlendFidelityRows.Matching(plan, BlendFidelityRows.Animation(), "native-ordinates"));
    }

    /// <summary>
    ///     A Granny 2 quadratic matrix track over knots 0, 1 and 100 s whose M41 and M42 rise between the first two
    ///     knots.
    /// </summary>
    /// <remarks>
    ///     With a window of [0, 1] s the native keys are 0, 1 - 2^-24 and 1, the last span a LINEAR bridge. The far third
    ///     knot makes the incoming derivative at 1 - 2^-24 about 2 × rise / 100 per second: 2.4e-9 for a one-step M41 rise,
    ///     whose handle rounds onto the key, and 0.01 for M42's rise of 0.5, which survives.
    /// </remarks>
    /// <param name="m41">The M41 component of the second and third knots; the first knot's is 1.</param>
    /// <param name="clock">An optional track clock.</param>
    private static SceneMatrixTrack GrannyTrack(float m41, SceneAnimationClock? clock)
    {
        return new SceneMatrixTrack(0, [0, 1, 100], [
            Matrix4x4.CreateTranslation(1, 0, 0), Matrix4x4.CreateTranslation(m41, .5f, 0),
            Matrix4x4.CreateTranslation(m41, .5f, 0)
        ], SceneMatrixInterpolation.QuadraticGranny2, clock: clock);
    }

    /// <summary>
    ///     The value-buffer index of one matrix component's incoming derivative (part 0), value (1) or outgoing
    ///     derivative (2).
    /// </summary>
    private static int MatrixIndex(int key, int part, int component)
    {
        return (key * 3 + part) * 16 + component;
    }

    /// <summary>
    ///     Lists, independently of the writer, the active cubic derivatives whose Float32 handle ordinate rounds onto
    ///     its key.
    /// </summary>
    /// <param name="times">The native key times.</param>
    /// <param name="values">Key-major incoming derivatives, values and outgoing derivatives.</param>
    /// <param name="width">Components per key.</param>
    /// <param name="segments">Per-interval policies, or null for a uniform cubic curve; only CUBICSPLINE spans are read.</param>
    /// <returns>The value-buffer index of every such derivative, in span order.</returns>
    private static int[] RestatedErased(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        IReadOnlyList<SceneInterpolation>? segments)
    {
        var result = new List<int>();
        for (var span = 0; span + 1 < times.Count; span++)
        {
            if (segments is not null && segments[span] != SceneInterpolation.CubicSpline)
            {
                continue;
            }

            var seconds = ((double)times[span + 1] - times[span]) / 3;
            for (var component = 0; component < width; component++)
            {
                var outgoing = (span * 3 + 2) * width + component;
                if (RoundsOntoKey(values[(span * 3 + 1) * width + component], values[outgoing], seconds))
                {
                    result.Add(outgoing);
                }

                var incoming = (span + 1) * 3 * width + component;
                if (RoundsOntoKey(values[((span + 1) * 3 + 1) * width + component], values[incoming], -seconds))
                {
                    result.Add(incoming);
                }
            }
        }

        return [.. result];
    }

    /// <summary>
    ///     Restates the native validator's erased-ordinate clause: a nonzero derivative whose handle ordinate, the
    ///     binary64 sum value + derivative × seconds, rounds to the key's own Float32 value.
    /// </summary>
    private static bool RoundsOntoKey(float value, float derivative, double seconds)
    {
        return derivative != 0 && (float)(value + derivative * seconds) == value;
    }

    /// <summary>One node with an authored TRS instancing the test triangle, animated by the clip.</summary>
    private static ModelDocument Document(SceneAnimation clip)
    {
        return BlendTestDocuments.Single(animations: [clip],
            nodes: [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>Flattens a one-component uniform cubic curve.</summary>
    private static (IReadOnlyList<float> Values, BlendNativeOrdinateEvidence Evidence) Flatten(float[] times,
        float[] values)
    {
        return BlendAnimationNativeOrdinates.Flatten(times, values, 1, SceneInterpolation.CubicSpline, null,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Runs the unchanged native validator on a one-component cubic curve.</summary>
    private static void Validate(float[] times, IReadOnlyList<float> values, SceneInterpolation[]? segments = null)
    {
        var curve = new BlendAnimationCurve("euler-rotation-tracks", 0, 0, "EulerRotation", 0, 1, times, values,
            SceneInterpolation.CubicSpline, SceneAnimationChannelState.Keyed, null, null, null, null);
        BlendAnimationNativeCurve.Validate(curve, times, values, SceneInterpolation.CubicSpline, segments,
            TestContext.Current.CancellationToken);
    }

    /// <summary>The exact binary64 gap from a Float32 key to its neighbor, computed independently of the writer.</summary>
    private static double Gap(float value, bool upward)
    {
        return upward ? (double)MathF.BitIncrement(value) - value : value - (double)MathF.BitDecrement(value);
    }

    /// <summary>Reads a package stream independently of the numeric lowering implementation.</summary>
    private static float[] Read(BlendTestPackage package, JsonElement channel, string property)
    {
        return package.Floats(channel.GetProperty(property).GetProperty("path").GetString()!);
    }

    /// <summary>A Float32 from its IEEE bits.</summary>
    private static float F(uint bits)
    {
        return BitConverter.UInt32BitsToSingle(bits);
    }

    /// <summary>The IEEE bits of every value, so signed zeros and exact values compare bit for bit.</summary>
    private static uint[] Bits(IEnumerable<float> values)
    {
        return values.Select(BitConverter.SingleToUInt32Bits).ToArray();
    }
}
