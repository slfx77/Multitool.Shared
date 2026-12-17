// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>
///     Checks the clock exactness certificate against exact evaluation of the clock map, and its use in clock
///     lowering.
/// </summary>
/// <remarks>
///     The oracle evaluates <see cref="SceneAnimationClock.Map" />'s own formula (with its binary64 length) in scaled
///     integer arithmetic, without any rounding, independently of the certificate's lattice reasoning. A certified range
///     must
///     match it at every sampled Float32 instant. Every refused control must show at least one real mismatch, so the same
///     comparison is able to fail. Several clocks are those of the gate-1b refusals: the Loop stops of the refused
///     samples,
///     nvdlc02_totemwhitelegs (8.066668 s), dynamite (Loop over [-1/30, 0)) and dlc05spacedomecore01 (Loop over
///     [-46.67, 286.67)).
/// </remarks>
public sealed class SceneClockExactnessTests
{
    private const int OracleScale = 400;

    private static readonly float[] GateLoopStops =
        [9, 8.066668f, 1.4666667f, 13.9f, 3.3333335f, 10.333334f, 46.666668f, 9.733334f, 16.666668f, 3, .70710677f];

    private static readonly SceneAnimationClock Dynamite = new(1, 0, -.033333335f, 0, SceneAnimationCycle.Loop);
    private static readonly SceneAnimationClock SpaceDome = new(1, 0, -46.666668f, 286.6667f, SceneAnimationCycle.Loop);
    private static readonly SceneAnimationClock OffsetLoop = new(1, 0, .1f, 8.2f, SceneAnimationCycle.Loop);

    /// <summary>The controls the design review requires are refused, and each really rounds somewhere in its range.</summary>
    /// <remarks>
    ///     Discriminating control for <see cref="UnitLoopsAreCertifiedInEveryCell" />: a certificate that accepted
    ///     any Loop with frequency one would accept the cell-1 and dynamite controls, and one that accepted every unit
    ///     frequency with zero phase would accept the dlc05 controls, which lose a bit once the result reaches 64 or on
    ///     ranges reaching below t = 2^-24. There t + 46.67 stops being exact for every instant (half the instants of
    ///     [2^-25, 2^-24) round, and nearly all below), so a range from 2^-25 is refused while one from 2^-24 is
    ///     certified.
    /// </remarks>
    [Fact]
    public void InexactControlsAreRefusedAndReallyRound()
    {
        var sixtyFour = Above(Length(SpaceDome) + 64);
        var controls = new[]
        {
            ("dynamite Loop(1, 0, -1/30, 0) over [0, 2^-6)", Dynamite, 0, MathF.BitDecrement(1f / 64)),
            ("dlc05 x-cell 1 over [397.33, 400)", SpaceDome, sixtyFour, MathF.BitDecrement(400)),
            ("Loop [0.1, 8.2) cell 1", OffsetLoop, Above(CellStart(OffsetLoop, 1)), Below(CellStart(OffsetLoop, 2))),
            ("Loop phase 0.1", new SceneAnimationClock(1, .1f, 0, 9, SceneAnimationCycle.Loop), 0,
                Below(9 - (double).1f)),
            ("Loop frequency 0.7", new SceneAnimationClock(.7f, 0, 0, 9, SceneAnimationCycle.Loop), 0, 12),
            ("Clamp phase 0.25 over [4, 8)", new SceneAnimationClock(1, .25f, 0, 10, SceneAnimationCycle.Clamp), 4,
                MathF.BitDecrement(8)),
            ("dlc05 cell 0 from t = 0", SpaceDome, 0, 1),
            ("dlc05 cell 0 from t = 2^-25", SpaceDome, MathF.ScaleB(1, -25), 1)
        };
        foreach (var (name, clock, first, last) in controls)
        {
            Assert.False(SceneClockExactness.IsExact(clock, first, last), name);
            Assert.False(SceneClockExactness.IsExactByLattice(clock, first, last), name);
            Assert.True(Mismatches(clock, first, last, 17) > 0,
                $"{name}: the oracle must observe the rounding the certificate refuses.");
        }
    }

    /// <summary>
    ///     A unit-frequency Loop from zero is exact in every cycle cell, by the constant-time path and by the lattice
    ///     proof.
    /// </summary>
    [Fact]
    public void UnitLoopsAreCertifiedInEveryCell()
    {
        foreach (var stop in GateLoopStops)
        {
            var clock = new SceneAnimationClock(1, 0, 0, stop, SceneAnimationCycle.Loop);
            foreach (var cell in new[] { 0, 1, 2, 3, 7, 100 })
            {
                var first = Above(CellStart(clock, cell));
                var last = Below(CellStart(clock, cell + 1));
                var name = $"Loop(1, 0, 0, {stop:R}) cell {cell}";
                Assert.True(SceneClockExactness.IsExact(clock, first, last), name);
                Assert.True(SceneClockExactness.IsExactByLattice(clock, first, last),
                    name + " by the lattice proof alone");
                Assert.Equal(0, Violations(SceneClockExactness.IsExact, clock, first, last, cell, 800, 150));
            }
        }
    }

    /// <summary>
    ///     The lattice proof certifies nonzero starts, phases, other frequencies, Reverse halves, Clamp interiors and
    ///     signed or subnormal inputs where the map is exact, and stops exactly where it starts to round.
    /// </summary>
    [Fact]
    public void GeneralRangesAreCertifiedWhereTheyAreExact()
    {
        var sixtyFour = Above(Length(SpaceDome) + 64);
        var reverse = new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Reverse);
        var offsetReverse = new SceneAnimationClock(1, 0, .1f, 8.2f, SceneAnimationCycle.Reverse);
        var cases = new[]
        {
            ("Loop [0.1, 8.2) cell 0", OffsetLoop, Above(CellStart(OffsetLoop, 0)), Below(CellStart(OffsetLoop, 1))),
            ("dlc05 cell 0 from t = 1", SpaceDome, 1, Below(286.6667f)),
            ("dlc05 cell 0 from t = 2^-24, the lowest binade where t + 46.67 is exact", SpaceDome, MathF.ScaleB(1, -24),
                1),
            ("dlc05 x-cell 1 below a result of 64", SpaceDome, Above(286.6667f), MathF.BitDecrement(sixtyFour)),
            ("dynamite cell 60, near t = 2", Dynamite, Above(CellStart(Dynamite, 60)), Below(CellStart(Dynamite, 61))),
            ("Clamp phase 0.25 over [4, 7.75)", new SceneAnimationClock(1, .25f, 0, 10, SceneAnimationCycle.Clamp), 4,
                MathF.BitDecrement(7.75f)),
            ("Clamp(2, -0.5, 0, 20) over [0.25, 10]",
                new SceneAnimationClock(2, -.5f, 0, 20, SceneAnimationCycle.Clamp), .25f, 10),
            ("Clamp(1, -2^24, 0, 4) over [2^24, 2^24 + 4]",
                new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Clamp), 16777216, 16777220),
            ("Reverse rising half", reverse, 0, 2),
            ("Reverse falling half", reverse, MathF.BitIncrement(2), MathF.BitDecrement(4)),
            ("Reverse [0.1, 8.2) falling half", offsetReverse, MathF.BitIncrement(8.2f),
                Below(.1f + 2 * Length(offsetReverse))),
            ("Reverse at frequency -1, falling half", new SceneAnimationClock(-1, 2, 0, 2, SceneAnimationCycle.Reverse),
                MathF.BitIncrement(2), MathF.BitDecrement(4)),
            ("Clamp over signed inputs", new SceneAnimationClock(1, 0, -4, 4, SceneAnimationCycle.Clamp), -3, 3),
            ("Loop cell 0 over negative inputs", new SceneAnimationClock(1, 0, -3, 5, SceneAnimationCycle.Loop), -3,
                -1),
            ("Loop frequency 2", new SceneAnimationClock(2, 0, 0, 4, SceneAnimationCycle.Loop), 0,
                MathF.BitDecrement(2)),
            ("Loop over subnormal inputs", new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop), 0,
                BitConverter.Int32BitsToSingle(0x00800000))
        };
        foreach (var (name, clock, first, last) in cases)
        {
            Assert.True(SceneClockExactness.IsExact(clock, first, last), name);
            Assert.Equal(0, Violations(SceneClockExactness.IsExact, clock, first, last, 5));
        }

        // Tight at dlc05's x-cell 1: one Float32 instant later the result reaches 64 and loses its lowest bit.
        Assert.False(SceneClockExactness.IsExact(SpaceDome, Above(286.6667f), sixtyFour));
    }

    /// <summary>The soundness check fails for a certificate that accepts everything, and passes for the real one.</summary>
    /// <remarks>
    ///     This is the mutation control: the comparison used by every certified case above detects a certificate
    ///     whose representability test always succeeds.
    /// </remarks>
    [Fact]
    public void SoundnessCheckRejectsAnAlwaysExactCertificate()
    {
        var clamp = new SceneAnimationClock(1, .25f, 0, 10, SceneAnimationCycle.Clamp);
        var phased = new SceneAnimationClock(1, .1f, 0, 9, SceneAnimationCycle.Loop);
        var phasedLast = Below(9 - (double).1f);
        Assert.True(Violations((_, _, _) => true, clamp, 4, MathF.BitDecrement(8), 3) > 0);
        Assert.True(Violations((_, _, _) => true, phased, 0, phasedLast, 4) > 0);
        Assert.Equal(0, Violations(SceneClockExactness.IsExact, clamp, 4, MathF.BitDecrement(8), 3));
        Assert.Equal(0, Violations(SceneClockExactness.IsExact, phased, 0, phasedLast, 4));
    }

    /// <summary>Random clocks on dyadic and arbitrary parameters are never certified on a range where the map rounds.</summary>
    [Fact]
    public void RandomClocksAreNeverCertifiedWhereTheyRound()
    {
        var random = new Random(20260927);
        float[] frequencies = [1, -1, 2, -2, .5f, .25f, 4, 1.5f, -.75f, 3];
        SceneAnimationCycle[] cycles =
            [SceneAnimationCycle.Loop, SceneAnimationCycle.Reverse, SceneAnimationCycle.Clamp];
        var certified = 0;
        for (var trial = 0; trial < 1500; trial++)
        {
            var cycle = cycles[random.Next(cycles.Length)];
            var frequency = frequencies[random.Next(frequencies.Length)];
            var phase = random.Next(10) < 7 ? Dyadic(random) : (float)(random.NextDouble() * 10 - 5);
            var start = random.Next(10) < 7 ? Dyadic(random) : (float)(random.NextDouble() * 10 - 5);
            var stop = (float)(start + Math.Abs(Dyadic(random)) + Math.ScaleB(1, random.Next(-6, 3)));
            if (!(start < stop))
            {
                continue;
            }

            var clock = new SceneAnimationClock(frequency, phase, start, stop, cycle);
            var first = (float)(random.Next(2) == 0 ? random.NextDouble() * 80 - 40 : random.NextDouble() * 40);
            var last = (float)(first + random.NextDouble() * 2 * Math.ScaleB(1, random.Next(-12, 2)));
            if (!(first <= last) || !SceneClockExactness.IsExact(clock, first, last))
            {
                continue;
            }

            certified++;
            var mismatches = Mismatches(clock, first, last, trial, 150, 50);
            Assert.True(mismatches == 0, string.Create(CultureInfo.InvariantCulture,
                $"({frequency:R}, {phase:R}, {start:R}, {stop:R}, {cycle}) over [{first:R}, {last:R}] was certified with {mismatches} mismatches."));
        }

        Assert.True(certified >= 150,
            $"Only {certified} random ranges were certified, too few for the check to mean anything.");
    }

    /// <summary>Holds, disordered or nonfinite ranges, and ranges crossing a wrap, a turn or a Clamp endpoint are refused.</summary>
    [Fact]
    public void DegenerateAndStraddlingRangesAreNotCertified()
    {
        var loop = new SceneAnimationClock(1, 0, 0, 9, SceneAnimationCycle.Loop);
        Assert.False(SceneClockExactness.IsExact(new SceneAnimationClock(0, .5f, 0, 1, SceneAnimationCycle.Loop), 0,
            1));
        Assert.False(SceneClockExactness.IsExact(new SceneAnimationClock(1, 0, 1, 1, SceneAnimationCycle.Loop), 0, 1));
        Assert.False(SceneClockExactness.IsExact(loop, 2, 1));
        Assert.False(SceneClockExactness.IsExact(loop, float.NaN, 1));
        Assert.False(SceneClockExactness.IsExact(loop, 0, float.PositiveInfinity));
        // Each value is exact, but the range holds two affine pieces, not one.
        Assert.False(SceneClockExactness.IsExact(loop, 8, 10));
        Assert.False(SceneClockExactness.IsExact(loop, 0, 9));
        Assert.True(SceneClockExactness.IsExact(loop, 0, MathF.BitDecrement(9)));
        Assert.False(
            SceneClockExactness.IsExact(new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Reverse), 1, 3));
        Assert.False(SceneClockExactness.IsExact(new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp), 1, 3));
        Assert.Throws<ArgumentNullException>(() => SceneClockExactness.IsExact(null!, 0, 1));
    }

    /// <summary>An identity Loop admits each whole cycle with zero source-time error, against the reached instants.</summary>
    /// <remarks>
    ///     nvdlc02_totemwhitelegs' sequence clock. An admission that accepts only zero error admits the three cycles
    ///     in three pieces. Before the certificate every Loop was charged one Float32 spacing, so this refused. It also
    ///     requires the reached Float32 instants rather than the piece's declared end: that end is the next cycle's start,
    ///     where a cell test would fail. Controls: phase 0.1 and frequency 0.7 are inexact and still cannot be admitted.
    /// </remarks>
    [Fact]
    public void IdentityLoopCyclesAdmitWithoutClockError()
    {
        var token = TestContext.Current.CancellationToken;
        var clock = new SceneAnimationClock(1, 0, 0, 8.066668f, SceneAnimationCycle.Loop);
        var length = Length(clock);
        var perturbations = new List<double>();
        var pieces = SceneClockMap.Enumerate(clock, null, 3 * length, 64, token, (_, _, error) =>
        {
            perturbations.Add(error);
            return error <= 0;
        });
        Assert.Equal(3, pieces.Count);
        for (var cell = 0; cell < pieces.Count; cell++)
        {
            Assert.Equal(cell * length, pieces[cell].OutputStart);
            Assert.Equal(0, pieces[cell].SourceStart);
            Assert.Equal(1, pieces[cell].Slope);
        }

        Assert.Equal(3, perturbations.Count);
        Assert.All(perturbations, error => Assert.Equal(0, error));
        foreach (var control in new[]
                 {
                     new SceneAnimationClock(1, .1f, 0, 8.066668f, SceneAnimationCycle.Loop),
                     new SceneAnimationClock(.7f, 0, 0, 8.066668f, SceneAnimationCycle.Loop)
                 })
        {
            Assert.Throws<NotSupportedException>(() => SceneClockMap.Enumerate(control, null,
                SceneClockMap.Extent(control), 64,
                token, (_, _, error) => error <= 0));
        }
    }

    /// <summary>A proven clock whose piece lines miss it by a binary64 residual is retried with its binary64 slack only.</summary>
    /// <remarks>
    ///     The clip holds 32 s until output 32 s and then plays the identity. The track Loop at frequency 3 is exact on
    ///     every input it reaches there (each result is a multiple of 2^-18 below one), but its wraps at thirds of a second
    ///     are
    ///     rounded binary64 times, so some piece lines miss the exact map by a few binary64 ULPs. Those pieces must still be
    ///     admitted at the binary64 slack of about 2e-13 s, not at the conservative Float32 spacing of about 1.2e-7 s, which
    ///     the
    ///     1e-9 s admission here refuses. Every admitted bound must cover the actual deviation at sampled instants. Control: a
    ///     phase makes the track inexact, and the same admission then cannot keep the span within the budget.
    /// </remarks>
    [Fact]
    public void ProvenClockRetriesWithBinary64SlackOnRoundedWrapTimes()
    {
        var token = TestContext.Current.CancellationToken;
        var clip = new SceneAnimationClock(1, 0, 32, 64, SceneAnimationCycle.Clamp);
        var track = new SceneAnimationClock(3, 0, 0, 1, SceneAnimationCycle.Loop);
        var admitted = new List<double>();
        var pieces = SceneClockMap.Enumerate(clip, track, 64, 4096, token, (_, _, error) =>
        {
            if (!(error <= 1e-9))
            {
                return false;
            }

            admitted.Add(error);
            return true;
        });
        var played = pieces.Where(piece => piece.Slope != 0).ToArray();
        Assert.Single(pieces, piece => piece.Slope == 0);
        Assert.Equal(96, played.Length);
        Assert.Equal(played.Length, admitted.Count);
        Assert.Contains(admitted, error => error <= 0);
        Assert.Contains(admitted, error => error > 0);
        Assert.All(admitted, error => Assert.InRange(error, 0, 1e-12));
        for (var index = 0; index < played.Length; index++)
        {
            var piece = played[index];
            var first = Above(piece.OutputStart);
            var last = Below(piece.OutputStop);
            foreach (var instant in Instants(first, last, index, 24, 4))
            {
                var line = piece.SourceStart + piece.Slope * (instant - piece.OutputStart);
                Assert.InRange(Math.Abs(SceneClockSampling.Map(clip, track, instant) - line), 0, admitted[index]);
            }
        }

        var phased = new SceneAnimationClock(3, .1f, 0, 1, SceneAnimationCycle.Loop);
        Assert.Throws<NotSupportedException>(() => SceneClockMap.Enumerate(clip, phased, 64, 4096, token,
            (_, _, error) => error <= 1e-9));
    }

    /// <summary>A track clock is proven on the clip's Float32 outputs it actually reads, not on the output instants.</summary>
    /// <remarks>
    ///     The clip Clamp(4, 0, 1, 12) holds 1 until output 0.25 s and then maps output [0.25, 0.75) onto clip values
    ///     [1, 3). The track Loop(1, 0, 1, 3) is exact on those values, all in its cell 0, so an admission that accepts only
    ///     zero error admits the hold and one affine piece. The raw output instants [0.25, 0.75) lie in the track's cell -1,
    ///     where t + 2 needs a finer lattice than those instants carry; a rule that proved the track on them would refuse this
    ///     window on the held-step budget (checked in the Python port of the enumeration). Control: the track at phase 0.1 is
    ///     inexact on the clip values and refuses under the same admission and budget.
    /// </remarks>
    [Fact]
    public void TrackIsProvenOnTheClipOutputsItReads()
    {
        var token = TestContext.Current.CancellationToken;
        var clip = new SceneAnimationClock(4, 0, 1, 12, SceneAnimationCycle.Clamp);
        var track = new SceneAnimationClock(1, 0, 1, 3, SceneAnimationCycle.Loop);
        var perturbations = new List<double>();
        var pieces = SceneClockMap.Enumerate(clip, track, .75, 64, token, (_, _, error) =>
        {
            perturbations.Add(error);
            return error <= 0;
        });
        Assert.Equal(2, pieces.Count);
        Assert.Equal(new SceneClockPiece(0, .25, 1, 1, 0), pieces[0]);
        Assert.Equal(new SceneClockPiece(.25, .75, 1, 3, 4), pieces[1]);
        Assert.Equal(0, Assert.Single(perturbations));
        var phased = new SceneAnimationClock(1, .1f, 1, 3, SceneAnimationCycle.Loop);
        var failure = Assert.Throws<NotSupportedException>(() => SceneClockMap.Enumerate(clip, phased, .75, 64, token,
            (_, _, error) => error <= 0));
        Assert.Equal(SceneClockMap.RoundingBudgetMessage, failure.Message);
    }

    /// <summary>
    ///     Under an unproven clip a proven track is charged its binary64 slack, and under an unproven Reverse clip
    ///     it is not proven at all.
    /// </summary>
    /// <remarks>
    ///     Both clips play at phase 0.1, which is inexact, and map output [0, 4) onto source [0.1, 4.1). The track
    ///     Loop(1, 0, 0, 8) is exact on every value they reach. Each enumeration admits one piece, and the admitted error with
    ///     the track minus the admitted error without it is what the track is charged. With the monotone Clamp clip, the
    ///     endpoint checks carry the clip's propagated bound and cannot see the track piece line's own binary64 residual. So
    ///     the proven track keeps its arithmetic slack (8 binary64 ULPs of its raw magnitude 8, as measured in the Python
    ///     port) rather than zero, and is charged nothing near its Float32 spacing. Control: an unproven Reverse clip could
    ///     turn
    ///     inside a span, so the hull of its end outputs does not bound what the track reads. The track then gets no proof and
    ///     is charged its full Float32 spacing on [4, 8). Without the slack rule the Clamp difference is one binary64 ULP of
    ///     the clip's error; without the Reverse guard the Reverse difference equals the Clamp one.
    /// </remarks>
    [Fact]
    public void UnprovenClipsChargeAProvenTrackItsSlackAndAReverseClipNoProof()
    {
        var track = new SceneAnimationClock(1, 0, 0, 8, SceneAnimationCycle.Loop);
        var clamp = new SceneAnimationClock(1, .1f, 0, 100, SceneAnimationCycle.Clamp);
        var reverse = new SceneAnimationClock(1, .1f, 0, 50, SceneAnimationCycle.Reverse);
        var slack = 4 * (Math.BitIncrement(8d) - 8);
        var spacing = (double)MathF.BitIncrement(4f) - 4;
        Assert.InRange(TrackCharge(clamp, track), slack, 1e-12);
        Assert.True(TrackCharge(reverse, track) >= spacing / 2,
            "An unproven Reverse clip must leave the track unproven.");
    }

    /// <summary>Returns the error admitted for a clip's single piece with a track clock minus the error admitted without it.</summary>
    private static double TrackCharge(SceneAnimationClock clip, SceneAnimationClock track)
    {
        var token = TestContext.Current.CancellationToken;

        // <summary>Enumerates the captured clip with an optional inner clock and asserts that one piece and one recorded error were produced.</summary>
        // <param name="inner">The track clock to compose, or null for the clip-only comparison.</param>
        // <returns>The single error recorded by the admission callback using its 0.001 cutoff.</returns>
        double Admitted(SceneAnimationClock? inner)
        {
            var errors = new List<double>();
            var pieces = SceneClockMap.Enumerate(clip, inner, 4, 64, token, (_, _, error) =>
            {
                errors.Add(error);
                return error <= 1e-3;
            });
            Assert.Single(pieces);
            return Assert.Single(errors);
        }

        return Admitted(track) - Admitted(null);
    }

    /// <summary>Counts oracle mismatches on a range that a certificate accepts; zero when it refuses.</summary>
    private static int Violations(Func<SceneAnimationClock, float, float, bool> certificate, SceneAnimationClock clock,
        float first, float last, int seed, int random = 3000, int dense = 600)
    {
        return certificate(clock, first, last) ? Mismatches(clock, first, last, seed, random, dense) : 0;
    }

    /// <summary>Counts sampled instants at which Map differs from the exact value of its own formula.</summary>
    private static int Mismatches(SceneAnimationClock clock, float first, float last, int seed, int random = 3000,
        int dense = 600)
    {
        return Instants(first, last, seed, random, dense)
            .Count(instant => Exact(clock.Map(instant)) != Unrounded(clock, instant));
    }

    /// <summary>Evaluates Map's formula exactly, scaled by 2^400: no binary64 or Float32 rounding at any step.</summary>
    private static BigInteger Unrounded(SceneAnimationClock clock, float seconds)
    {
        var local = Product(clock.Frequency, seconds) + Exact(clock.PhaseSeconds);
        var start = Exact(clock.StartSeconds);
        var stop = Exact(clock.StopSeconds);
        if (clock.Cycle == SceneAnimationCycle.Clamp)
        {
            return BigInteger.Min(BigInteger.Max(local, start), stop);
        }

        var length = Exact((double)clock.StopSeconds - clock.StartSeconds);
        var relative = local - start;
        if (clock.Cycle == SceneAnimationCycle.Loop)
        {
            return start + relative - Floor(relative, length) * length;
        }

        var period = 2 * length;
        var offset = relative - Floor(relative, period) * period;
        return offset <= length ? start + offset : stop - (offset - length);
    }

    /// <summary>Returns the exact product of two Float32 values, scaled by 2^400.</summary>
    private static BigInteger Product(float left, float right)
    {
        var quotient = BigInteger.DivRem(Exact(left) * Exact(right), BigInteger.One << OracleScale, out var remainder);
        Assert.True(remainder.IsZero);
        return quotient;
    }

    /// <summary>Returns a finite binary64 value times 2^400 as an exact integer, decoded from its bits.</summary>
    private static BigInteger Exact(double value)
    {
        var bits = BitConverter.DoubleToInt64Bits(value);
        var field = (int)((bits >> 52) & 0x7FF);
        var significand = new BigInteger((bits & 0xFFFFFFFFFFFFFL) | (field == 0 ? 0 : 1L << 52));
        if (significand.IsZero)
        {
            return BigInteger.Zero;
        }

        var shift = (field == 0 ? 1 : field) - 1075 + OracleScale;
        Assert.True(shift >= 0, "The oracle scale is too coarse for this value.");
        var magnitude = significand << shift;
        return bits < 0 ? -magnitude : magnitude;
    }

    /// <summary>Returns the floor of an exact quotient with a positive divisor.</summary>
    private static BigInteger Floor(BigInteger numerator, BigInteger denominator)
    {
        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        return remainder.Sign < 0 ? quotient - 1 : quotient;
    }

    /// <summary>Returns every Float32 instant of a small range, or its dense ends, powers of two and random instants.</summary>
    private static List<float> Instants(float first, float last, int seed, int random, int dense)
    {
        long low = Ordinal(first), high = Ordinal(last);
        var ordinals = new SortedSet<long> { low, high };
        if (high - low <= random + 2L * dense)
        {
            for (var ordinal = low; ordinal <= high; ordinal++)
            {
                ordinals.Add(ordinal);
            }

            return ordinals.Select(Instant).ToList();
        }

        for (var step = 0; step < dense; step++)
        {
            ordinals.Add(low + step);
            ordinals.Add(high - step);
        }

        var generator = new Random(seed);
        for (var sample = 0; sample < random; sample++)
        {
            ordinals.Add(low + (long)(generator.NextDouble() * (high - low)));
        }

        for (var exponent = -126; exponent <= 127; exponent++)
        {
            foreach (var power in new[] { MathF.ScaleB(1, exponent), -MathF.ScaleB(1, exponent) })
            {
                for (var neighbor = -1L; neighbor <= 1; neighbor++)
                {
                    var ordinal = Ordinal(power) + neighbor;
                    if (ordinal >= low && ordinal <= high)
                    {
                        ordinals.Add(ordinal);
                    }
                }
            }
        }

        return ordinals.Select(Instant).ToList();
    }

    /// <summary>A position on the Float32 number line that orders both signs, with both zeros equal.</summary>
    private static long Ordinal(float value)
    {
        var bits = BitConverter.SingleToInt32Bits(value);
        return bits >= 0 ? bits : -(long)(bits & int.MaxValue);
    }

    /// <summary>Returns the Float32 value at an ordinal.</summary>
    private static float Instant(long ordinal)
    {
        return ordinal >= 0
            ? BitConverter.Int32BitsToSingle((int)ordinal)
            : BitConverter.Int32BitsToSingle((int)-ordinal | int.MinValue);
    }

    /// <summary>A small dyadic value: an integer in [-64, 64] times a power of two in [2^-8, 2^3].</summary>
    private static float Dyadic(Random random)
    {
        return (float)(random.Next(-64, 65) * Math.ScaleB(1, random.Next(-8, 4)));
    }

    /// <summary>The binary64 interval length that Map itself computes.</summary>
    private static double Length(SceneAnimationClock clock)
    {
        return (double)clock.StopSeconds - clock.StartSeconds;
    }

    /// <summary>The input at which a unit-frequency clock enters a cycle cell.</summary>
    private static double CellStart(SceneAnimationClock clock, int cell)
    {
        return (double)clock.StartSeconds - clock.PhaseSeconds + cell * Length(clock);
    }

    /// <summary>The first Float32 value at or above a boundary.</summary>
    private static float Above(double boundary)
    {
        var value = (float)boundary;
        return value >= boundary ? value : MathF.BitIncrement(value);
    }

    /// <summary>The last Float32 value strictly below a boundary.</summary>
    private static float Below(double boundary)
    {
        var value = (float)boundary;
        return value < boundary ? value : MathF.BitDecrement(value);
    }
}
