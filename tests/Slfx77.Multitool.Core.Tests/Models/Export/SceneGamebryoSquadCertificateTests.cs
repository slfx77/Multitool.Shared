// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the Gamebryo Squad certificate's internal rounding bound against the public PC Float32 sampler, with a failing control.</summary>
/// <remarks>Moved from Media's <c>ModelGlbGamebryoSquadTests</c> when the certificate moved to Core: the rounding bound is
/// internal certificate math that only this project can reach. The GLB playback checks stay in Media over the public
/// certificate API.</remarks>
public sealed class SceneGamebryoSquadCertificateTests
{
    private const double BranchMargin = 1e-4;
    private const double WeakerRoundingUnit = 1d / 1073741824;
    private static readonly double DotWeight = 0.8227969f;
    private static readonly double CorrectionScale = 0.5854922f;
    private static readonly double StepCenter = 0.9590659737586975f;
    private static readonly double StepSlope = -0.5325155854225159f;
    private static readonly double StepOffset = 1.0214351415634155f;
    private static readonly double FirstThreshold = 0.9152119755744934f;
    private static readonly double SecondThreshold = 0.6521196961402893f;
    private static readonly string[] FixtureNames = ["receipt", "three-key 120", "thresholds", "tiny segment", "segment choice"];

    /// <summary>The Float32 sampler stays within the point rounding bound on every fixture and random segment, and a weaker unit does not.</summary>
    [Fact]
    public void SamplerStaysWithinTheRoundingBoundAndAWeakerUnitDoesNot()
    {
        var token = TestContext.Current.CancellationToken;
        var tracks = new List<SceneTransformTrack>();
        foreach (var name in FixtureNames) tracks.Add(Fixture(name));
        var random = new Random(20260926);
        for (var index = 0; index < 10_000; index++) tracks.Add(RandomNearUnitTrack(random));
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
                    if (segment > 0 && time <= track.Times[segment]) continue;
                    var u = (time - start) / duration;
                    var actual = ToDouble(SceneGamebryoSquad.Sample(track, time, token));
                    var difference = double.PositiveInfinity;
                    foreach (var candidate in ExactCandidates(track.Values, segment, u))
                        difference = Math.Min(difference, Distance(actual, candidate));
                    var bound = SceneGamebryoSquadCertificate.SegmentRoundingBound(track, segment, u, u,
                        SceneGamebryoSquadNode.Float32RoundingUnit, token);
                    Assert.InRange(difference, 0, bound);
                    samples++;
                    if (!exceeded && difference > SceneGamebryoSquadCertificate.SegmentRoundingBound(track, segment, u, u, WeakerRoundingUnit, token))
                        exceeded = true;
                }
            }
        }
        Assert.True(samples > 640_000);
        Assert.True(exceeded, "a bound charged at 2^-30 per operation was never exceeded, so the check cannot discriminate");
    }

    /// <summary>Enumerates the exact-real section 2 curve, both outcomes of any branch whose double quantity lies within the margin of its threshold.</summary>
    /// <param name="values">The track's incoming/key/outgoing triples.</param>
    /// <param name="segment">The zero-based segment.</param>
    /// <param name="u">The exact segment parameter.</param>
    /// <returns>Every reachable double-precision branch outcome.</returns>
    private static IEnumerable<double[]> ExactCandidates(IReadOnlyList<float> values, int segment, double u)
    {
        var first = Read(values, segment * 12 + 4);
        var second = Read(values, segment * 12 + 16);
        var outgoing = Read(values, segment * 12 + 8);
        var incoming = Read(values, segment * 12 + 12);
        var weight = (2 * u) * (1 - u);
        foreach (var endpoints in InterpolateCandidates(first, second, u))
            foreach (var controls in InterpolateCandidates(outgoing, incoming, u))
                foreach (var result in InterpolateCandidates(endpoints, controls, weight))
                    yield return result;
    }

    /// <summary>Enumerates one counter-warped interpolation followed by FastNormalize in double, over the reachable Float32 branches.</summary>
    /// <param name="first">The first quaternion.</param>
    /// <param name="second">The second quaternion, without a shortest-path flip.</param>
    /// <param name="amount">The interpolation fraction.</param>
    /// <returns>Every reachable normalized interpolation outcome.</returns>
    private static IEnumerable<double[]> InterpolateCandidates(double[] first, double[] second, double amount)
    {
        var dot = ((first[3] * second[3] + first[0] * second[0]) + first[1] * second[1]) + first[2] * second[2];
        var attenuation = 1 - DotWeight * dot;
        var correction = CorrectionScale * (attenuation * attenuation);
        foreach (var warp in WarpCandidates(amount, correction))
        {
            var value = new double[4];
            for (var c = 0; c < 4; c++) value[c] = first[c] + warp * (second[c] - first[c]);
            var squared = ((value[0] * value[0] + value[1] * value[1]) + value[2] * value[2]) + value[3] * value[3];
            foreach (var factor in FactorCandidates(squared))
            {
                var result = new double[4];
                for (var c = 0; c < 4; c++) result[c] = value[c] * factor;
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
        if (amount <= 0.5 + BranchMargin) yield return CounterWarp(amount, correction);
        if (amount > 0.5 - BranchMargin) yield return 1 - CounterWarp(1 - amount, correction);
    }

    /// <summary>Yields the Blow factor after zero, one or two refinements, over every count the thresholds could select.</summary>
    /// <param name="squared">The squared length.</param>
    /// <returns>Every reachable factor.</returns>
    private static IEnumerable<double> FactorCandidates(double squared)
    {
        var initial = Step(squared);
        if (squared > FirstThreshold - BranchMargin) yield return initial;
        if (squared > FirstThreshold + BranchMargin) yield break;
        var refined = initial * Step((initial * initial) * squared);
        if (squared > SecondThreshold - BranchMargin) yield return refined;
        if (squared > SecondThreshold + BranchMargin) yield break;
        yield return refined * Step((refined * refined) * squared);
    }

    /// <summary>Evaluates the sampler's first-half counter-warp cubic in double.</summary>
    /// <param name="x">The fraction.</param>
    /// <param name="k">The correction.</param>
    /// <returns>The warped fraction.</returns>
    private static double CounterWarp(double x, double k) => x * (k + (1 + (k * x) * ((x + x) - 3)));

    /// <summary>Evaluates the initialized Blow step in double.</summary>
    /// <param name="squared">The squared length.</param>
    /// <returns>The step value.</returns>
    private static double Step(double squared) => ((squared - StepCenter) * StepSlope) + StepOffset;

    /// <summary>Takes the Euclidean distance between two four-vectors.</summary>
    /// <param name="a">The first vector.</param>
    /// <param name="b">The second vector.</param>
    /// <returns>The distance.</returns>
    private static double Distance(double[] a, double[] b)
    {
        var sum = 0d;
        for (var c = 0; c < 4; c++) sum += (a[c] - b[c]) * (a[c] - b[c]);
        return Math.Sqrt(sum);
    }

    /// <summary>Reads one XYZW quaternion from a value array as doubles.</summary>
    /// <param name="values">The value array.</param>
    /// <param name="offset">The first component's index.</param>
    /// <returns>The four components.</returns>
    private static double[] Read(IReadOnlyList<float> values, int offset) =>
        [values[offset], values[offset + 1], values[offset + 2], values[offset + 3]];

    /// <summary>Widens a Float32 quaternion to doubles.</summary>
    /// <param name="value">The quaternion.</param>
    /// <returns>Its X, Y, Z, W components.</returns>
    private static double[] ToDouble(Quaternion value) => [value.X, value.Y, value.Z, value.W];

    /// <summary>Builds a random two-key track of near-unit quaternions with arbitrary directions and norms in [0.9, 1.1].</summary>
    /// <param name="random">The seeded generator, shared with Media's admission-class test.</param>
    /// <returns>A PC Float32 Squad track over [0, 1].</returns>
    private static SceneTransformTrack RandomNearUnitTrack(Random random)
    {
        var values = new float[24];
        for (var quaternion = 0; quaternion < 6; quaternion++)
        {
            double x = random.NextDouble() * 2 - 1, y = random.NextDouble() * 2 - 1, z = random.NextDouble() * 2 - 1, w = random.NextDouble() * 2 - 1;
            var length = Math.Sqrt(x * x + y * y + z * z + w * w);
            if (length < 0.1) { w = 1; length = Math.Sqrt(x * x + y * y + z * z + 1); }
            var norm = 0.9 + random.NextDouble() * 0.2;
            values[quaternion * 4] = (float)(x / length * norm);
            values[quaternion * 4 + 1] = (float)(y / length * norm);
            values[quaternion * 4 + 2] = (float)(z / length * norm);
            values[quaternion * 4 + 3] = (float)(w / length * norm);
        }
        return Track([0, 1], values);
    }

    /// <summary>Creates the named source track, as Media's GLB tests do.</summary>
    /// <param name="name">One of <see cref="FixtureNames"/>.</param>
    /// <returns>A PC Float32 Squad track.</returns>
    private static SceneTransformTrack Fixture(string name)
    {
        switch (name)
        {
            case "receipt":
                return ReceiptTrack();
            case "three-key 120":
            {
                Quaternion[] keys =
                [
                    Quaternion.Identity,
                    new(0, 0, 0.8660254f, 0.5f),
                    new(0, 0, 0.5f, -0.8660254f)
                ];
                return Track([0, 1, 2.5f], Triples(keys, MathF.PI / 6));
            }
            case "thresholds":
            {
                Quaternion[] keys = [Quaternion.Identity, new(0, 0.98480775f, 0, 0.17364818f)];
                var midpoint = (1 + 0.17364818) / 2;
                Assert.True(midpoint * midpoint + 0.98480775 * 0.98480775 / 4 < SecondThreshold);
                return Track([0, 1], Triples(keys, MathF.PI / 18));
            }
            case "tiny segment":
            {
                var second = new Quaternion(0, 0, 0.5f, 0.8660254f);
                Quaternion[] keys = [Quaternion.Identity, second, Quaternion.Multiply(second, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.01f * MathF.PI / 180))];
                return Track([0, 1, MathF.BitIncrement(MathF.BitIncrement(1))], Triples(keys, 0));
            }
            case "segment choice":
                return Track([0, 1, 2],
                    [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
                     .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f,
                     .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f]);
            default:
                throw new ArgumentOutOfRangeException(nameof(name));
        }
    }

    /// <summary>Forms incoming/key/outgoing triples whose inner points are the keys turned about X by the given angle either way.</summary>
    /// <param name="keys">The keys.</param>
    /// <param name="angle">The inner-point turn in radians; zero repeats the key.</param>
    /// <returns>The key-major triples.</returns>
    private static float[] Triples(Quaternion[] keys, float angle)
    {
        var values = new float[keys.Length * 12];
        for (var index = 0; index < keys.Length; index++)
        {
            var incoming = angle == 0 ? keys[index] : Quaternion.Multiply(keys[index], Quaternion.CreateFromAxisAngle(Vector3.UnitX, -angle));
            var outgoing = angle == 0 ? keys[index] : Quaternion.Multiply(keys[index], Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle));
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
        values[offset] = value.X; values[offset + 1] = value.Y; values[offset + 2] = value.Z; values[offset + 3] = value.W;
    }

    /// <summary>Creates the first two independently recorded keys and inner points, converting receipt WXYZ to XYZW only.</summary>
    /// <returns>The RE-24 receipt track.</returns>
    /// <remarks>RE-24 re24_oracle.json control sneak2hhattackspin.kf block85, source SHA256
    /// 57af689067e526dd7a3af20f9769e7b3bcb4deb0a9de266ed177f14ec928241c, as <c>SceneGamebryoSquadTests</c> records it.</remarks>
    private static SceneTransformTrack ReceiptTrack() => Track([0, F(1040746633u)],
    [
        F(2147483648u), F(2147483648u), F(2147483648u), F(3212836864u),
        F(2147483648u), F(2147483648u), F(2147483648u), F(3212836864u),
        F(3200511766u), 0, 0, F(3211559774u),
        F(1060439283u), F(2147483648u), 0, F(3207922931u),
        F(1060439283u), F(2147483648u), F(2147483648u), F(3207922931u),
        F(1060439283u), F(2147483648u), F(2147483648u), F(3207922931u)
    ]);

    /// <summary>Constructs an explicit PC track without any reader derivation or input normalization.</summary>
    /// <param name="times">The key times.</param>
    /// <param name="values">The incoming/key/outgoing triples.</param>
    /// <returns>The track.</returns>
    private static SceneTransformTrack Track(float[] times, float[] values) =>
        new(0, SceneTransformProperty.Rotation, times, values, SceneInterpolation.GamebryoSquad,
            gamebryoSquadPolicy: SceneGamebryoSquadPolicy.PcFloat32);

    /// <summary>Reinterprets an independent receipt's Float32 bits without decimal conversion.</summary>
    /// <param name="bits">The IEEE 754 bits.</param>
    /// <returns>The Float32 value.</returns>
    private static float F(uint bits) => BitConverter.UInt32BitsToSingle(bits);
}
