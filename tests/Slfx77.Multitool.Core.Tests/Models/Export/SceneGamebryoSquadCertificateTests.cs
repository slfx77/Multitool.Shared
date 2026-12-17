// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks the Gamebryo Squad certificate's internal rounding bound against the public sampler under both normalization
///     policies, and the Xbox 360 hardware-estimate term against a brute-force deviation, each with a failing control.
/// </summary>
/// <remarks>
///     Moved from Media's <c>ModelGlbGamebryoSquadTests</c> when the certificate moved to Core: the rounding bound is
///     internal certificate math that only this project can reach. The GLB playback checks stay in Media over the public
///     certificate API. The Xbox 360 checks (2026-09-27) use an exact-real double reference of the X360 sampler written
///     here,
///     independently of the production code: each inner result normalized and scaled by <c>1 + e</c>, then the outer blend
///     with
///     the scaled dot product, against the same with <c>e = 0</c>, the unit-normalization center.
/// </remarks>
public sealed class SceneGamebryoSquadCertificateTests
{
    private const double BranchMargin = 1e-4;
    private const double WeakerRoundingUnit = 1d / 1073741824;

    /// <summary>
    ///     The allowance for the double reference's own rounding when it is compared with an outward bound, far below the
    ///     smallest nonzero deviation any check here compares (about 4e-6 radians).
    /// </summary>
    private const double ReferenceSlack = 1e-12;

    private static readonly double Estimate = SceneGamebryoSquadCertificate.Xbox360EstimateRelativeError;
    private static readonly double DotWeight = 0.8227969f;
    private static readonly double CorrectionScale = 0.5854922f;
    private static readonly double StepCenter = 0.9590659737586975f;
    private static readonly double StepSlope = -0.5325155854225159f;
    private static readonly double StepOffset = 1.0214351415634155f;
    private static readonly double FirstThreshold = 0.9152119755744934f;
    private static readonly double SecondThreshold = 0.6521196961402893f;

    private static readonly string[] FixtureNames =
        ["receipt", "three-key 120", "thresholds", "tiny segment", "segment choice"];

    /// <summary>
    ///     The Float32 sampler stays within the point rounding bound on every fixture and random segment, and a weaker unit
    ///     does not: the PC Blow FastNormalize, and the Xbox 360 unit-normalization center whose reciprocal-square-root node
    ///     charges
    ///     its two correctly rounded operations.
    /// </summary>
    /// <param name="policy">The normalization policy every track declares.</param>
    /// <param name="randomCount">The number of seeded random segments.</param>
    [Theory]
    [InlineData(SceneGamebryoSquadPolicy.PcFloat32, 10_000)]
    [InlineData(SceneGamebryoSquadPolicy.Xbox360Estimate, 2_500)]
    public void SamplerStaysWithinTheRoundingBoundAndAWeakerUnitDoesNot(SceneGamebryoSquadPolicy policy,
        int randomCount)
    {
        var token = TestContext.Current.CancellationToken;
        var center = policy == SceneGamebryoSquadPolicy.Xbox360Estimate;
        var tracks = new List<SceneTransformTrack>();
        foreach (var name in FixtureNames)
        {
            tracks.Add(Fixture(name, policy));
        }

        var random = new Random(20260926);
        for (var index = 0; index < randomCount; index++)
        {
            tracks.Add(RandomNearUnitTrack(random, policy));
        }

        var samples = 0;
        var exceeded = false;
        foreach (var track in tracks)
        {
            for (var segment = 0; segment + 1 < track.Times.Count; segment++)
            {
                var start = (double)track.Times[segment];
                var duration = track.Times[segment + 1] - start;
                for (var step = 1; step <= 64; step++)
                {
                    var time = (float)(start + duration * step / 64);
                    // An internal key time samples the preceding segment; a tiny segment can round its early steps back onto it.
                    if (segment > 0 && time <= track.Times[segment])
                    {
                        continue;
                    }

                    var u = (time - start) / duration;
                    var actual = ToDouble(SceneGamebryoSquad.Sample(track, time, token));
                    var difference = double.PositiveInfinity;
                    foreach (var candidate in ExactCandidates(track.Values, segment, u, center))
                    {
                        difference = Math.Min(difference, Distance(actual, candidate));
                    }

                    var bound = SceneGamebryoSquadCertificate.SegmentRoundingBound(track, segment, u, u,
                        SceneGamebryoSquadNode.Float32RoundingUnit, token);
                    Assert.InRange(difference, 0, bound);
                    samples++;
                    if (!exceeded && difference >
                        SceneGamebryoSquadCertificate.SegmentRoundingBound(track, segment, u, u, WeakerRoundingUnit,
                            token))
                    {
                        exceeded = true;
                    }
                }
            }
        }

        Assert.True(samples > randomCount * 64);
        Assert.True(exceeded,
            "a bound charged at 2^-30 per operation was never exceeded, so the check cannot discriminate");
    }

    /// <summary>
    ///     The reciprocal-square-root node encloses <c>s^-1/2</c> and its first and second parameter derivatives over its
    ///     interval, and bounds the Float32 <c>1f / MathF.Sqrt(s)</c> of the Float32 operand. Controls: the exact factor and
    ///     derivative outside the interval lie outside the enclosures, and a <c>2^-30</c> unit is exceeded, so neither the
    ///     enclosures nor the rounding bound is vacuous.
    /// </summary>
    [Fact]
    public void ReciprocalSquareRootEnclosesTheCenterFactorAndItsRounding()
    {
        double a = 0.3f, b = 0.5f, c = 0.4f;

        // <summary>Builds the reciprocal-square-root expression over parameter interval 0.2 to 0.25 using the captured quadratic coefficients.</summary>
        // <param name="unit">The rounding unit charged to each arithmetic operation.</param>
        // <returns>The node carrying value, derivative and rounding enclosures for comparison with the independent formula.</returns>
        SceneGamebryoSquadNode Factor(double unit)
        {
            var parameter = SceneGamebryoSquadNode.Parameter(SceneGamebryoSquadNode.Enclose(0.2, 0.25), 0);
            var squared = SceneGamebryoSquadNode.Constant(a)
                .Add(SceneGamebryoSquadNode.Constant(b).Multiply(parameter, unit), unit)
                .Add(SceneGamebryoSquadNode.Constant(c).Multiply(parameter.Multiply(parameter, unit), unit), unit);
            return squared.ReciprocalSquareRoot(unit);
        }

        var node = Factor(SceneGamebryoSquadNode.Float32RoundingUnit);
        var weaker = Factor(WeakerRoundingUnit);
        var exceeded = false;
        for (var step = 0; step < 100; step++)
        {
            var u = (float)(0.2 + 0.05 * (step + 0.5) / 100);
            double s = a + b * u + c * ((double)u * u), s1 = b + 2 * c * u, s2 = 2 * c;
            var value = 1 / Math.Sqrt(s);
            var first = -0.5 * Math.Pow(s, -1.5) * s1;
            var second = 0.75 * Math.Pow(s, -2.5) * s1 * s1 - 0.5 * Math.Pow(s, -1.5) * s2;
            Assert.InRange(value, node.Value.Low, node.Value.High);
            Assert.InRange(first, node.First.Low, node.First.High);
            Assert.InRange(second, node.Second.Low, node.Second.High);
            var sampled = 1f / MathF.Sqrt(0.3f + 0.5f * u + 0.4f * (u * u));
            Assert.InRange(Math.Abs(sampled - value), 0, node.Error);
            exceeded |= Math.Abs(sampled - value) > weaker.Error;
        }

        Assert.True(exceeded,
            "a rounding bound charged at 2^-30 per operation was never exceeded, so the check cannot discriminate");
        var outside = a + b * 0.9 + c * 0.81;
        Assert.False(1 / Math.Sqrt(outside) >= node.Value.Low && 1 / Math.Sqrt(outside) <= node.Value.High);
        var outsideFirst = -0.5 * Math.Pow(outside, -1.5) * (b + 2 * c * 0.9);
        Assert.False(outsideFirst >= node.First.Low && outsideFirst <= node.First.High);
    }

    /// <summary>
    ///     A leaf without a hardware-estimate term, which is every PC Float32 leaf, totals exactly the upper end of its
    ///     five-term sum, the bits the certificate published before the Xbox 360 term existed; a positive term is added
    ///     outward.
    ///     Control: the plain outward addition of an exact zero, which the traversal made on every PC leaf before the review
    ///     of
    ///     2026-09-27, steps the upper end up one ulp, so the first check tells the two formulations apart.
    /// </summary>
    [Fact]
    public void LeafTotalAddsTheEstimateTermOnlyWhenThereIsOne()
    {
        var reducible = SceneClockInterval.Exact(1e-3) + SceneClockInterval.Exact(Math.PI * 1e-4);
        Assert.Equal(BitConverter.DoubleToInt64Bits(reducible.High),
            BitConverter.DoubleToInt64Bits(SceneGamebryoSquadCertificate.LeafTotal(reducible, 0)));
        const double term = 1e-7;
        var total = SceneGamebryoSquadCertificate.LeafTotal(reducible, term);
        Assert.True(total >= reducible.High + term,
            $"the total {total:R} omits the term {term:R} over {reducible.High:R}");
        // Control: the outward addition of an exact zero moves the upper end, so a total built that way fails the first check.
        Assert.NotEqual(BitConverter.DoubleToInt64Bits(reducible.High),
            BitConverter.DoubleToInt64Bits((reducible + SceneClockInterval.Exact(0)).High));
    }

    /// <summary>
    ///     On every accepted leaf, the Xbox 360 hardware-estimate term H bounds a brute-force deviation of the exact X360
    ///     sampler from the unit-normalization center over 33 times in the leaf, every sign of the two inner estimate errors
    ///     and
    ///     four seeded random pairs, and the leaf total bounds the same X360 set against glTF slerp of the emitted keys.
    ///     Controls:
    ///     the same term with E = 0 is exceeded on some leaf of every fixture whose outer-blend inputs are apart, so the term
    ///     carries the deviation, not the other five; and on the wide constant angles some leaf's played deviation exceeds its
    ///     total less H, so the total bounds the X360 set only because the traversal adds H into it. Dropping H from the total
    ///     fails the played check (port: on 24, 12 and 34 leaves at 30, 60 and 89.9 degrees).
    /// </summary>
    /// <param name="fixture">A constant outer-blend angle in degrees ("theta N"), or a named moving fixture.</param>
    /// <param name="termCarriesTheTotal">
    ///     Whether some leaf's played deviation must exceed its total less H. The port measures
    ///     it at 30, 60 and 89.9 degrees (largest excess 8.6e-5, 2.1e-4 and 2.7e-4 radians) and on no leaf of the other
    ///     fixtures,
    ///     whose five reducible terms alone cover the set.
    /// </param>
    [Theory]
    [InlineData("theta 0", false)]
    [InlineData("theta 1", false)]
    [InlineData("theta 30", true)]
    [InlineData("theta 60", true)]
    [InlineData("theta 89.9", true)]
    [InlineData("receipt", false)]
    [InlineData("three-key 120", false)]
    public void EstimateTermBoundsTheX360DeviationOnEveryLeaf(string fixture, bool termCarriesTheTotal)
    {
        var token = TestContext.Current.CancellationToken;
        var track = fixture.StartsWith("theta ", StringComparison.Ordinal)
            ? ThetaTrack(double.Parse(fixture[6..], CultureInfo.InvariantCulture))
            : Fixture(fixture, SceneGamebryoSquadPolicy.Xbox360Estimate);
        var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
        Assert.True(analysis.IsSupported, analysis.Reason);
        var (_, times, keys) = SceneGamebryoSquadCertificate.Emit(track, token);
        var leaves = SceneGamebryoSquadCertificate.Leaves(track, token);
        Assert.Equal(leaves.Count + 1, times.Length);
        var random = new Random(20260927);
        var exceededWithoutTerm = false;
        var carried = false;
        var maximumDeviation = 0d;
        var maximumTerm = 0d;
        for (var leaf = 0; leaf < leaves.Count; leaf++)
        {
            var (start, stop, errorRadians) = leaves[leaf];
            Assert.Equal(start, times[leaf]);
            Assert.Equal(stop, times[leaf + 1]);
            var segment = Segment(track, start);
            var term = SceneGamebryoSquadCertificate.LeafEstimateBound(track, segment, start, stop, Estimate, token);
            var zero = SceneGamebryoSquadCertificate.LeafEstimateBound(track, segment, start, stop, 0, token);
            Assert.InRange(term, 0, errorRadians);
            var deviation = 0d;
            var played = 0d;
            for (var step = 0; step <= 32; step++)
            {
                var time = start + ((double)stop - start) * step / 32;
                var u = (time - track.Times[segment]) / ((double)track.Times[segment + 1] - track.Times[segment]);
                var center = X360(track.Values, segment, u, 0, 0);
                var chord = Slerp(keys, leaf, (time - start) / ((double)stop - start));
                foreach (var (endpointError, controlError) in EstimateErrors(random))
                {
                    var sampled = X360(track.Values, segment, u, endpointError, controlError);
                    deviation = Math.Max(deviation, Rotation(sampled, center));
                    played = Math.Max(played, Rotation(sampled, chord));
                }
            }

            Assert.True(deviation <= term + ReferenceSlack,
                $"leaf [{start:R}, {stop:R}]: X360 deviation {deviation} exceeds the term {term}");
            Assert.True(played <= errorRadians + ReferenceSlack,
                $"leaf [{start:R}, {stop:R}]: X360 against the played keys {played} exceeds the leaf total {errorRadians}");
            exceededWithoutTerm |= deviation > zero + ReferenceSlack;
            carried |= played > errorRadians - term + ReferenceSlack;
            maximumDeviation = Math.Max(maximumDeviation, deviation);
            maximumTerm = Math.Max(maximumTerm, term);
        }

        Assert.Equal(maximumTerm, analysis.MaximumEstimateRadians);
        if (fixture == "theta 0")
        {
            // Parallel outer-blend inputs: the estimate cannot move the direction, and the term is at rounding level.
            Assert.Equal(0d, maximumDeviation);
            Assert.InRange(maximumTerm, 0, 1e-15);
        }
        else
        {
            Assert.True(exceededWithoutTerm, "a zero term was never exceeded, so the check cannot discriminate");
        }

        if (termCarriesTheTotal)
        {
            Assert.True(carried,
                "no leaf's played deviation exceeded its total less the estimate term, so the played check cannot show that the traversal adds the term");
        }
    }

    /// <summary>
    ///     The three Xbox 360 Squad clips of <c>effects/nv/secanimfx.nif</c> (node 24, every key and inner point one
    ///     direction) are admitted with a hardware-estimate term of at most 1e-5 degrees on every leaf. Control: the same keys
    ///     with
    ///     their inner points turned 60 degrees about X carry a term above 1e-3 degrees, so the bound is not trivially small.
    /// </summary>
    [Fact]
    public void SecanimfxLiteralsHaveANegligibleEstimateTerm()
    {
        // X360 dump of secanimfx.nif (TestOutput/gate1b-gap-designs-20260927/one-offs/b_secanimfx_squad_x360.json), Float32 bits.
        var token = TestContext.Current.CancellationToken;
        var first = new Quaternion(F(0x3F3504F4u), 0, 0, F(0x3F3504F2u));
        var last = new Quaternion(F(0x3F34F53Au), 0, 0, F(0x3F34F538u));
        (SceneTransformTrack Track, int Keys)[] clips =
        [
            (Held([0, F(0x3D088889u), F(0x41855556u)], [first, first, first]), 3),
            (Held([0, F(0x40533330u)], [first, first]), 2),
            (Held([0, F(0x3D088889u), F(0x41055556u)], [first, first, last]), 4)
        ];
        var limit = 1e-5 * Math.PI / 180;
        foreach (var (track, keys) in clips)
        {
            var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
            Assert.True(analysis.IsSupported, analysis.Reason);
            Assert.Equal(keys, analysis.KeyCount);
            Assert.InRange(analysis.MaximumEstimateDegrees, 0, 1e-5);
            foreach (var (start, stop, errorRadians) in SceneGamebryoSquadCertificate.Leaves(track, token))
            {
                var term = SceneGamebryoSquadCertificate.LeafEstimateBound(track, Segment(track, start), start, stop,
                    Estimate, token);
                Assert.InRange(term, 0, Math.Min(limit, errorRadians));
            }
        }

        // Control: the SpecialIdle keys with inner points turned either way about X, 30 degrees apart in quaternion space.
        var values = new float[36];
        Quaternion[] keysOf = [first, first, last];
        for (var index = 0; index < 3; index++)
        {
            Write(values, index * 12,
                Quaternion.Multiply(keysOf[index], Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 3)));
            Write(values, index * 12 + 4, keysOf[index]);
            Write(values, index * 12 + 8,
                Quaternion.Multiply(keysOf[index], Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 3)));
        }

        var turned = SceneGamebryoSquadCertificate.Analyze(
            Track(clips[2].Track.Times.ToArray(), values, SceneGamebryoSquadPolicy.Xbox360Estimate), token);
        Assert.True(turned.IsSupported, turned.Reason);
        Assert.True(turned.MaximumEstimateDegrees > 1e-3,
            $"the turned control's term {turned.MaximumEstimateDegrees} degrees is not above 1e-3");
    }

    /// <summary>
    ///     On a segment whose inner points are 150 degrees apart (a 0.067 squared length mid-segment), the certificate
    ///     admits the Xbox 360 track and every accepted leaf's total bounds the exact X360 sampler, for every sign of the
    ///     estimate
    ///     errors, against glTF slerp between the emitted keys. Control: the PC Float32 sampler, the source of every
    ///     PC-certified
    ///     key, leaves the same X360 set by more than one degree, so the PC formula is no proxy where the center passes.
    /// </summary>
    /// <remarks>
    ///     This segment cannot also show that the total needs the hardware-estimate term: its five reducible terms cover the
    ///     X360 set on every leaf (port: played deviation at most 0.58 of the total with the term dropped). That control is in
    ///     <see cref="EstimateTermBoundsTheX360DeviationOnEveryLeaf" />, on the constant angles where it holds.
    /// </remarks>
    [Fact]
    public void CenterCertificateCoversTheXbox360SetWhereThePcSamplerDoesNot()
    {
        var token = TestContext.Current.CancellationToken;
        float[] values =
        [
            0, 0, 0, 1, 0, 0, 0, 1, 0.9659258f, 0, 0, 0.25881904f,
            -0.9659258f, 0, 0, 0.25881904f, 0, 0, 0.34202015f, 0.9396926f, 0, 0, 0.34202015f, 0.9396926f
        ];
        var track = Track([0, 1], values, SceneGamebryoSquadPolicy.Xbox360Estimate);
        var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
        Assert.True(analysis.IsSupported, analysis.Reason);
        Assert.InRange(analysis.MaximumEstimateDegrees, 0.01, 0.028);
        var (_, times, keys) = SceneGamebryoSquadCertificate.Emit(track, token);
        var leaves = SceneGamebryoSquadCertificate.Leaves(track, token);
        Assert.Equal(leaves.Count + 1, times.Length);
        for (var leaf = 0; leaf < leaves.Count; leaf++)
        {
            var (start, stop, errorRadians) = leaves[leaf];
            Assert.Equal(start, times[leaf]);
            Assert.Equal(stop, times[leaf + 1]);
            for (var step = 0; step <= 16; step++)
            {
                var time = start + ((double)stop - start) * step / 16;
                var played = Slerp(keys, leaf, (time - start) / ((double)stop - start));
                foreach (var endpointError in new[] { -Estimate, 0, Estimate })
                foreach (var controlError in new[] { -Estimate, 0, Estimate })
                {
                    var deviation = Rotation(X360(values, 0, time, endpointError, controlError), played);
                    Assert.True(deviation <= errorRadians + ReferenceSlack,
                        $"leaf {leaf} at {time:R}: {deviation} exceeds {errorRadians}");
                }
            }
        }

        // Control: the PC Blow FastNormalize on the same values, against the same X360 set.
        var pc = Track([0, 1], values);
        var proxy = 0d;
        for (var step = 0; step <= 1024; step++)
        {
            var time = step / 1024f;
            var sampled = SceneGamebryoSquad.Sample(pc, time, token);
            double[] pcValue = [sampled.X, sampled.Y, sampled.Z, sampled.W];
            foreach (var endpointError in new[] { -Estimate, 0, Estimate })
            foreach (var controlError in new[] { -Estimate, 0, Estimate })
            {
                proxy = Math.Max(proxy, Rotation(X360(values, 0, time, endpointError, controlError), pcValue));
            }
        }

        Assert.True(proxy > Math.PI / 180,
            $"the PC sampler stays within one degree of the X360 set ({proxy} radians), so the control cannot discriminate");
    }

    /// <summary>
    ///     Enumerates the exact-real section 2 curve, both outcomes of any branch whose double quantity lies within the
    ///     margin of its threshold.
    /// </summary>
    /// <param name="values">The track's incoming/key/outgoing triples.</param>
    /// <param name="segment">The zero-based segment.</param>
    /// <param name="u">The exact segment parameter.</param>
    /// <param name="center">
    ///     Whether the normalization is the exact unit-normalization center rather than the Blow
    ///     FastNormalize.
    /// </param>
    /// <returns>Every reachable double-precision branch outcome.</returns>
    private static IEnumerable<double[]> ExactCandidates(IReadOnlyList<float> values, int segment, double u,
        bool center)
    {
        var first = Read(values, segment * 12 + 4);
        var second = Read(values, segment * 12 + 16);
        var outgoing = Read(values, segment * 12 + 8);
        var incoming = Read(values, segment * 12 + 12);
        var weight = 2 * u * (1 - u);
        foreach (var endpoints in InterpolateCandidates(first, second, u, center))
        foreach (var controls in InterpolateCandidates(outgoing, incoming, u, center))
        foreach (var result in InterpolateCandidates(endpoints, controls, weight, center))
        {
            yield return result;
        }
    }

    /// <summary>
    ///     Enumerates one counter-warped interpolation followed by FastNormalize in double, over the reachable Float32
    ///     branches.
    /// </summary>
    /// <param name="first">The first quaternion.</param>
    /// <param name="second">The second quaternion, without a shortest-path flip.</param>
    /// <param name="amount">The interpolation fraction.</param>
    /// <param name="center">Whether the factor is exactly <c>1 / sqrt(s)</c> rather than the Blow FastNormalize candidates.</param>
    /// <returns>Every reachable normalized interpolation outcome.</returns>
    private static IEnumerable<double[]> InterpolateCandidates(double[] first, double[] second, double amount,
        bool center)
    {
        var dot = first[3] * second[3] + first[0] * second[0] + first[1] * second[1] + first[2] * second[2];
        var attenuation = 1 - DotWeight * dot;
        var correction = CorrectionScale * (attenuation * attenuation);
        foreach (var warp in WarpCandidates(amount, correction))
        {
            var value = new double[4];
            for (var c = 0; c < 4; c++)
            {
                value[c] = first[c] + warp * (second[c] - first[c]);
            }

            var squared = value[0] * value[0] + value[1] * value[1] + value[2] * value[2] + value[3] * value[3];
            foreach (var factor in center ? new[] { 1 / Math.Sqrt(squared) } : FactorCandidates(squared))
            {
                var result = new double[4];
                for (var c = 0; c < 4; c++)
                {
                    result[c] = value[c] * factor;
                }

                yield return result;
            }
        }
    }

    /// <summary>Yields the first-half warp, the mirrored warp, or both near one half.</summary>
    /// <param name="amount">The interpolation fraction.</param>
    /// <param name="correction">The counter-warp correction.</param>
    /// <returns>One or both warped fractions.</returns>
    private static IEnumerable<double> WarpCandidates(double amount, double correction)
    {
        if (amount <= 0.5 + BranchMargin)
        {
            yield return CounterWarp(amount, correction);
        }

        if (amount > 0.5 - BranchMargin)
        {
            yield return 1 - CounterWarp(1 - amount, correction);
        }
    }

    /// <summary>Yields the Blow factor after zero, one or two refinements, over every count the thresholds could select.</summary>
    /// <param name="squared">The squared length.</param>
    /// <returns>Every reachable factor.</returns>
    private static IEnumerable<double> FactorCandidates(double squared)
    {
        var initial = Step(squared);
        if (squared > FirstThreshold - BranchMargin)
        {
            yield return initial;
        }

        if (squared > FirstThreshold + BranchMargin)
        {
            yield break;
        }

        var refined = initial * Step(initial * initial * squared);
        if (squared > SecondThreshold - BranchMargin)
        {
            yield return refined;
        }

        if (squared > SecondThreshold + BranchMargin)
        {
            yield break;
        }

        yield return refined * Step(refined * refined * squared);
    }

    /// <summary>Evaluates the sampler's first-half counter-warp cubic in double.</summary>
    /// <param name="x">The fraction.</param>
    /// <param name="k">The correction.</param>
    /// <returns>The warped fraction.</returns>
    private static double CounterWarp(double x, double k)
    {
        return x * (k + (1 + k * x * (x + x - 3)));
    }

    /// <summary>Evaluates the initialized Blow step in double.</summary>
    /// <param name="squared">The squared length.</param>
    /// <returns>The step value.</returns>
    private static double Step(double squared)
    {
        return (squared - StepCenter) * StepSlope + StepOffset;
    }

    /// <summary>Takes the Euclidean distance between two four-vectors.</summary>
    /// <param name="a">The first vector.</param>
    /// <param name="b">The second vector.</param>
    /// <returns>The distance.</returns>
    private static double Distance(double[] a, double[] b)
    {
        var sum = 0d;
        for (var c = 0; c < 4; c++)
        {
            sum += (a[c] - b[c]) * (a[c] - b[c]);
        }

        return Math.Sqrt(sum);
    }

    /// <summary>Reads one XYZW quaternion from a value array as doubles.</summary>
    /// <param name="values">The value array.</param>
    /// <param name="offset">The first component's index.</param>
    /// <returns>The four components.</returns>
    private static double[] Read(IReadOnlyList<float> values, int offset)
    {
        return [values[offset], values[offset + 1], values[offset + 2], values[offset + 3]];
    }

    /// <summary>Widens a Float32 quaternion to doubles.</summary>
    /// <param name="value">The quaternion.</param>
    /// <returns>Its X, Y, Z, W components.</returns>
    private static double[] ToDouble(Quaternion value)
    {
        return [value.X, value.Y, value.Z, value.W];
    }

    /// <summary>Builds a random two-key track of near-unit quaternions with arbitrary directions and norms in [0.9, 1.1].</summary>
    /// <param name="random">The seeded generator, shared with Media's admission-class test.</param>
    /// <param name="policy">The declared normalization policy.</param>
    /// <returns>A Squad track over [0, 1].</returns>
    private static SceneTransformTrack RandomNearUnitTrack(Random random, SceneGamebryoSquadPolicy policy)
    {
        var values = new float[24];
        for (var quaternion = 0; quaternion < 6; quaternion++)
        {
            double x = random.NextDouble() * 2 - 1,
                y = random.NextDouble() * 2 - 1,
                z = random.NextDouble() * 2 - 1,
                w = random.NextDouble() * 2 - 1;
            var length = Math.Sqrt(x * x + y * y + z * z + w * w);
            if (length < 0.1)
            {
                w = 1;
                length = Math.Sqrt(x * x + y * y + z * z + 1);
            }

            var norm = 0.9 + random.NextDouble() * 0.2;
            values[quaternion * 4] = (float)(x / length * norm);
            values[quaternion * 4 + 1] = (float)(y / length * norm);
            values[quaternion * 4 + 2] = (float)(z / length * norm);
            values[quaternion * 4 + 3] = (float)(w / length * norm);
        }

        return Track([0, 1], values, policy);
    }

    /// <summary>Creates the named source track, as Media's GLB tests do.</summary>
    /// <param name="name">One of <see cref="FixtureNames" />.</param>
    /// <param name="policy">The declared normalization policy.</param>
    /// <returns>A Squad track.</returns>
    private static SceneTransformTrack Fixture(string name,
        SceneGamebryoSquadPolicy policy = SceneGamebryoSquadPolicy.PcFloat32)
    {
        switch (name)
        {
            case "receipt":
                return Track(ReceiptTrack().Times.ToArray(), ReceiptTrack().Values.ToArray(), policy);
            case "three-key 120":
            {
                Quaternion[] keys =
                [
                    Quaternion.Identity,
                    new(0, 0, 0.8660254f, 0.5f),
                    new(0, 0, 0.5f, -0.8660254f)
                ];
                return Track([0, 1, 2.5f], Triples(keys, MathF.PI / 6), policy);
            }
            case "thresholds":
            {
                Quaternion[] keys = [Quaternion.Identity, new(0, 0.98480775f, 0, 0.17364818f)];
                var midpoint = (1 + 0.17364818) / 2;
                Assert.True(midpoint * midpoint + 0.98480775 * 0.98480775 / 4 < SecondThreshold);
                return Track([0, 1], Triples(keys, MathF.PI / 18), policy);
            }
            case "tiny segment":
            {
                var second = new Quaternion(0, 0, 0.5f, 0.8660254f);
                Quaternion[] keys =
                [
                    Quaternion.Identity, second,
                    Quaternion.Multiply(second, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.01f * MathF.PI / 180))
                ];
                return Track([0, 1, MathF.BitIncrement(MathF.BitIncrement(1))], Triples(keys, 0), policy);
            }
            case "segment choice":
                return Track([0, 1, 2],
                [
                    0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
                    .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f,
                    .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f
                ], policy);
            default:
                throw new ArgumentOutOfRangeException(nameof(name));
        }
    }

    /// <summary>
    ///     Forms incoming/key/outgoing triples whose inner points are the keys turned about X by the given angle either
    ///     way.
    /// </summary>
    /// <param name="keys">The keys.</param>
    /// <param name="angle">The inner-point turn in radians; zero repeats the key.</param>
    /// <returns>The key-major triples.</returns>
    private static float[] Triples(Quaternion[] keys, float angle)
    {
        var values = new float[keys.Length * 12];
        for (var index = 0; index < keys.Length; index++)
        {
            var incoming = angle == 0
                ? keys[index]
                : Quaternion.Multiply(keys[index], Quaternion.CreateFromAxisAngle(Vector3.UnitX, -angle));
            var outgoing = angle == 0
                ? keys[index]
                : Quaternion.Multiply(keys[index], Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle));
            Write(values, index * 12, incoming);
            Write(values, index * 12 + 4, keys[index]);
            Write(values, index * 12 + 8, outgoing);
        }

        return values;
    }

    /// <summary>Writes one XYZW quaternion into a value array.</summary>
    /// <param name="values">The value array.</param>
    /// <param name="offset">The first component's index.</param>
    /// <param name="value">The quaternion.</param>
    private static void Write(float[] values, int offset, Quaternion value)
    {
        values[offset] = value.X;
        values[offset + 1] = value.Y;
        values[offset + 2] = value.Z;
        values[offset + 3] = value.W;
    }

    /// <summary>Creates the first two independently recorded keys and inner points, converting receipt WXYZ to XYZW only.</summary>
    /// <returns>The RE-24 receipt track.</returns>
    /// <remarks>
    ///     RE-24 re24_oracle.json control sneak2hhattackspin.kf block85, source SHA256
    ///     57af689067e526dd7a3af20f9769e7b3bcb4deb0a9de266ed177f14ec928241c, as <c>SceneGamebryoSquadTests</c> records it.
    /// </remarks>
    private static SceneTransformTrack ReceiptTrack()
    {
        return Track([0, F(1040746633u)],
        [
            F(2147483648u), F(2147483648u), F(2147483648u), F(3212836864u),
            F(2147483648u), F(2147483648u), F(2147483648u), F(3212836864u),
            F(3200511766u), 0, 0, F(3211559774u),
            F(1060439283u), F(2147483648u), 0, F(3207922931u),
            F(1060439283u), F(2147483648u), F(2147483648u), F(3207922931u),
            F(1060439283u), F(2147483648u), F(2147483648u), F(3207922931u)
        ]);
    }

    /// <summary>Constructs an explicit track without any reader derivation or input normalization.</summary>
    /// <param name="times">The key times.</param>
    /// <param name="values">The incoming/key/outgoing triples.</param>
    /// <param name="policy">The declared normalization policy.</param>
    /// <returns>The track.</returns>
    private static SceneTransformTrack Track(float[] times, float[] values,
        SceneGamebryoSquadPolicy policy = SceneGamebryoSquadPolicy.PcFloat32)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, values,
            SceneInterpolation.GamebryoSquad,
            gamebryoSquadPolicy: policy);
    }

    /// <summary>
    ///     Creates an Xbox 360 two-key segment whose outer-blend inputs are a constant angle apart: identity keys, and the
    ///     outgoing and incoming inner points turned about X by that quaternion angle.
    /// </summary>
    /// <param name="degrees">The quaternion-space angle between the inner endpoint and inner control results.</param>
    /// <returns>The track over [0, 1].</returns>
    private static SceneTransformTrack ThetaTrack(double degrees)
    {
        var radians = degrees * (Math.PI / 180);
        float x = (float)Math.Sin(radians), w = (float)Math.Cos(radians);
        return Track([0, 1],
        [
            0, 0, 0, 1, 0, 0, 0, 1, x, 0, 0, w,
            x, 0, 0, w, 0, 0, 0, 1, 0, 0, 0, 1
        ], SceneGamebryoSquadPolicy.Xbox360Estimate);
    }

    /// <summary>Creates an Xbox 360 track whose incoming, key and outgoing quaternions are all the key.</summary>
    /// <param name="times">The key times.</param>
    /// <param name="keys">The keys.</param>
    /// <returns>The track.</returns>
    private static SceneTransformTrack Held(float[] times, Quaternion[] keys)
    {
        var values = new float[keys.Length * 12];
        for (var index = 0; index < keys.Length; index++)
        for (var slot = 0; slot < 3; slot++)
        {
            Write(values, index * 12 + slot * 4, keys[index]);
        }

        return Track(times, values, SceneGamebryoSquadPolicy.Xbox360Estimate);
    }

    /// <summary>Finds the segment containing a leaf by its start time.</summary>
    /// <param name="track">The track.</param>
    /// <param name="start">The leaf's start time.</param>
    /// <returns>The zero-based segment.</returns>
    private static int Segment(SceneTransformTrack track, float start)
    {
        var segment = 0;
        while (segment + 2 < track.Times.Count && track.Times[segment + 1] <= start)
        {
            segment++;
        }

        return segment;
    }

    /// <summary>
    ///     Yields every sign of the two inner estimate errors at the architected bound, zero included, and four random
    ///     pairs.
    /// </summary>
    /// <param name="random">The seeded generator.</param>
    /// <returns>Pairs of relative errors for the inner endpoint and inner control results.</returns>
    private static IEnumerable<(double Endpoint, double Control)> EstimateErrors(Random random)
    {
        foreach (var endpoint in new[] { -Estimate, 0, Estimate })
        foreach (var control in new[] { -Estimate, 0, Estimate })
        {
            yield return (endpoint, control);
        }

        for (var index = 0; index < 4; index++)
        {
            yield return ((random.NextDouble() * 2 - 1) * Estimate, (random.NextDouble() * 2 - 1) * Estimate);
        }
    }

    /// <summary>
    ///     Evaluates the exact X360 sampler in double: both inner results normalized and scaled by their estimate factor,
    ///     then the outer blend on those scaled inputs; the outer and sequence normalizations only rescale and are omitted.
    /// </summary>
    /// <param name="values">The track's incoming/key/outgoing triples.</param>
    /// <param name="segment">The zero-based segment.</param>
    /// <param name="u">The exact segment parameter.</param>
    /// <param name="endpointError">The relative estimate error of the inner endpoint result.</param>
    /// <param name="controlError">The relative estimate error of the inner control result.</param>
    /// <returns>The unit output direction; zero errors give the unit-normalization center.</returns>
    private static double[] X360(IReadOnlyList<float> values, int segment, double u, double endpointError,
        double controlError)
    {
        var endpoints = Scaled(Read(values, segment * 12 + 4), Read(values, segment * 12 + 16), u, 1 + endpointError);
        var controls = Scaled(Read(values, segment * 12 + 8), Read(values, segment * 12 + 12), u, 1 + controlError);
        return Scaled(endpoints, controls, 2 * u * (1 - u), 1);
    }

    /// <summary>Evaluates one counter-warped interpolation in double, normalized and then scaled.</summary>
    /// <param name="first">The first quaternion.</param>
    /// <param name="second">The second quaternion, without a shortest-path flip.</param>
    /// <param name="amount">The interpolation fraction.</param>
    /// <param name="scale">The factor applied after exact normalization.</param>
    /// <returns>The scaled result.</returns>
    private static double[] Scaled(double[] first, double[] second, double amount, double scale)
    {
        var dot = first[3] * second[3] + first[0] * second[0] + first[1] * second[1] + first[2] * second[2];
        var attenuation = 1 - DotWeight * dot;
        var correction = CorrectionScale * (attenuation * attenuation);
        var warp = amount <= 0.5 ? CounterWarp(amount, correction) : 1 - CounterWarp(1 - amount, correction);
        var value = new double[4];
        for (var c = 0; c < 4; c++)
        {
            value[c] = first[c] + warp * (second[c] - first[c]);
        }

        var length = Math.Sqrt(value[0] * value[0] + value[1] * value[1] + value[2] * value[2] + value[3] * value[3]);
        for (var c = 0; c < 4; c++)
        {
            value[c] = value[c] * scale / length;
        }

        return value;
    }

    /// <summary>
    ///     Measures the sign-independent SO(3) angle between two quaternions from the wedge norm, which stays exact for
    ///     parallel inputs where an arccosine of the dot product would not.
    /// </summary>
    /// <param name="a">The first quaternion.</param>
    /// <param name="b">The second quaternion.</param>
    /// <returns>The rotation angle in radians.</returns>
    private static double Rotation(double[] a, double[] b)
    {
        var dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
        var wedge = 0d;
        for (var i = 0; i < 4; i++)
        for (var j = i + 1; j < 4; j++)
        {
            wedge += (a[i] * b[j] - a[j] * b[i]) * (a[i] * b[j] - a[j] * b[i]);
        }

        return 2 * Math.Atan2(Math.Sqrt(wedge), Math.Abs(dot));
    }

    /// <summary>Plays glTF slerp between two consecutive emitted keys in double, along the shorter arc.</summary>
    /// <param name="keys">Four XYZW components per emitted key.</param>
    /// <param name="index">The first key of the interval.</param>
    /// <param name="amount">The interval fraction.</param>
    /// <returns>The interpolated unit quaternion.</returns>
    private static double[] Slerp(float[] keys, int index, double amount)
    {
        var a = Unit([keys[index * 4], keys[index * 4 + 1], keys[index * 4 + 2], keys[index * 4 + 3]]);
        var b = Unit([keys[index * 4 + 4], keys[index * 4 + 5], keys[index * 4 + 6], keys[index * 4 + 7]]);
        var dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
        if (dot < 0)
        {
            for (var c = 0; c < 4; c++)
            {
                b[c] = -b[c];
            }

            dot = -dot;
        }

        var angle = Math.Acos(Math.Min(1, dot));
        if (angle < 1e-12)
        {
            return a;
        }

        var sine = Math.Sin(angle);
        var result = new double[4];
        for (var c = 0; c < 4; c++)
        {
            result[c] = (Math.Sin((1 - amount) * angle) * a[c] + Math.Sin(amount * angle) * b[c]) / sine;
        }

        return result;
    }

    /// <summary>Normalizes a four-vector in double.</summary>
    /// <param name="value">The vector.</param>
    /// <returns>The unit vector.</returns>
    private static double[] Unit(double[] value)
    {
        var length = Math.Sqrt(value[0] * value[0] + value[1] * value[1] + value[2] * value[2] + value[3] * value[3]);
        return [value[0] / length, value[1] / length, value[2] / length, value[3] / length];
    }

    /// <summary>Reinterprets an independent receipt's Float32 bits without decimal conversion.</summary>
    /// <param name="bits">The IEEE 754 bits.</param>
    /// <returns>The Float32 value.</returns>
    private static float F(uint bits)
    {
        return BitConverter.UInt32BitsToSingle(bits);
    }
}
