// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Bound = Slfx77.Multitool.Media.Models.ModelGltfQuaternionInterval;
using Node = Slfx77.Multitool.Media.Models.ModelGltfGamebryoSquadNode;
using static Slfx77.Multitool.Media.Models.ModelGltfQuaternionGeometry;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Certifies LINEAR quaternion keys against the PC Float32 Gamebryo Squad sampler itself, including its nested FastNormalize rounding.</summary>
/// <remarks>Every emitted key is the normalized sampler output at an exact Float32 time, so the player's parameter equals the
/// source parameter and no time-displacement term exists. Each accepted sub-interval bounds the SO(3) angle between
/// shortest-path slerp of its two keys and the sampler's direction by the outward sum of five terms: curve to chord
/// (an interval Taylor remainder, or the widened value box across a Float32 branch jump), sampler rounding (twice twice the
/// larger of the sub-interval's Euclidean rounding bound and the bound of the sub-interval that produced its start key,
/// over the projection floor, which covers the chord endpoints, interior samples and the preceding-segment internal key),
/// unequal endpoint magnitudes, Float32 rounding of the emitted keys, and nlerp against slerp. The rounding bound is local
/// to each sub-interval: a whole-segment bound is not used because the interval rules cannot see the cancellation inside
/// the Newton-like FastNormalize refinements, so over a whole segment it exceeds the budget by orders of magnitude while on
/// a narrow sub-interval it is small. The player's own slerp arithmetic is taken as exact-real, as the cubic certificate
/// does. Inconclusive sub-intervals split at the Float32 midpoint and refuse at the Float32 resolution, depth and work
/// limits; nothing is sampled optimistically.</remarks>
internal static class ModelGltfGamebryoSquadCertificate
{
    private const double RelativeNormFloor = 1e-12;

    /// <summary>Proves conversion admission and counts keys without allocating output-sized buffers.</summary>
    /// <param name="track">The clock-free PC Float32 Squad track.</param>
    /// <param name="token">Cancels the pre-pass, subdivision and key counting; cancellation is never reported as a refusal.</param>
    /// <returns>A conservative continuous angular bound with the key count, or an explicit refusal.</returns>
    internal static ModelGltfQuaternionSplineAnalysis Analyze(SceneTransformTrack track, CancellationToken token)
    {
        try
        {
            var output = Traverse(track, null, null, token);
            return new(true, output.Count, output.MaximumErrorRadians, null);
        }
        catch (NotSupportedException exception) { return new(false, 0, 0, exception.Message); }
        catch (ArithmeticException exception) { return new(false, 0, 0, exception.Message); }
    }

    /// <summary>Allocates exactly the admitted keys and repeats the identical deterministic traversal.</summary>
    /// <param name="track">The unchanged source track.</param>
    /// <param name="token">Cancels before or during publication; incomplete arrays never escape.</param>
    /// <returns>A single STEP hold for one key, otherwise LINEAR quaternion keys interpreted using glTF slerp.</returns>
    /// <exception cref="NotSupportedException">The source cannot meet the angular, timeline or key-count bound.</exception>
    internal static (SceneInterpolation Interpolation, float[] Times, float[] Values) Emit(SceneTransformTrack track, CancellationToken token)
    {
        var analysis = Analyze(track, token);
        if (!analysis.IsSupported) throw new NotSupportedException(analysis.Reason);
        token.ThrowIfCancellationRequested();
        var times = new float[analysis.KeyCount];
        var values = new float[checked(analysis.KeyCount * 4)];
        var output = Traverse(track, times, values, token);
        if (output.Count != analysis.KeyCount)
            throw new InvalidDataException("Gamebryo Squad admission and emission produced different key counts.");
        return (track.Times.Count == 1 ? SceneInterpolation.Step : SceneInterpolation.Linear, times, values);
    }

    /// <summary>Exposes one segment's Euclidean Float32 rounding bound over a parameter interval so a test can compare the sampler against the exact-real curve.</summary>
    /// <param name="track">The clock-free PC Float32 Squad track.</param>
    /// <param name="segment">The zero-based segment.</param>
    /// <param name="parameterLow">The lower end of the parameter interval, at least zero.</param>
    /// <param name="parameterHigh">The upper end of the parameter interval, at most one; equal ends form the point evaluation.</param>
    /// <param name="roundingUnit">The unit roundoff to charge; production certificates use <see cref="ModelGltfGamebryoSquadNode.Float32RoundingUnit"/>.</param>
    /// <param name="token">Cancels evaluation.</param>
    /// <returns>The outward Euclidean norm of the four component rounding bounds over the interval.</returns>
    internal static double SegmentRoundingBound(SceneTransformTrack track, int segment, double parameterLow, double parameterHigh,
        double roundingUnit, CancellationToken token)
    {
        Require(track);
        if (segment < 0 || segment >= track.Times.Count - 1) throw new ArgumentOutOfRangeException(nameof(segment));
        if (!(parameterLow >= 0) || !(parameterHigh <= 1) || !(parameterLow <= parameterHigh))
            throw new ArgumentOutOfRangeException(nameof(parameterLow));
        Span<Node> nodes = stackalloc Node[4];
        ModelGltfGamebryoSquadCurve.Evaluate(track, segment, Node.Enclose(parameterLow, parameterHigh), roundingUnit, nodes, token);
        return EuclideanError(nodes);
    }

    /// <summary>Walks the source with one common admission/publication implementation.</summary>
    /// <param name="track">The validated source track.</param>
    /// <param name="times">Optional exactly sized publication storage; null performs admission only.</param>
    /// <param name="values">Optional exactly sized XYZW publication storage.</param>
    /// <param name="token">Cancels every proof node and output step.</param>
    /// <returns>The counted or emitted keys and their maximum outward angular certificate.</returns>
    private static ModelGltfQuaternionSplineOutput Traverse(SceneTransformTrack track, float[]? times, float[]? values, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Require(track);
        var output = new ModelGltfQuaternionSplineOutput(times, values);
        var count = track.Times.Count;
        if (count == 1)
        {
            var (raw, key) = ModelGltfGamebryoSquadCurve.Key(track, track.Times[0], token);
            output.MaximumErrorRadians = SingleKeyError(raw, key);
            output.Add(track.Times[0], key);
            return output;
        }
        if (count - 1 >= ModelGltfQuaternionSpline.MaximumKeys)
            throw new NotSupportedException("Gamebryo Squad segments exceed the supported key-count domain.");
        // Pre-pass: every segment's duration and source scale, so a refusal precedes any counted key.
        for (var segment = 0; segment < count - 1; segment++)
        {
            token.ThrowIfCancellationRequested();
            _ = ModelGltfGamebryoSquadCurve.RequireDuration(track, segment, Node.Float32RoundingUnit);
            _ = NormFloor(track, segment);
        }
        var certificateNodes = 0;
        var first = ModelGltfGamebryoSquadCurve.Key(track, track.Times[0], token);
        // The first key is the sampler at parameter zero of segment zero, which its first sub-interval's own bound covers.
        var previous = (first.Raw, first.Key, Error: 0d);
        output.Add(track.Times[0], first.Key);
        for (var segment = 0; segment < count - 1; segment++)
        {
            token.ThrowIfCancellationRequested();
            previous = Certify(track, segment, track.Times[segment], track.Times[segment + 1], previous,
                NormFloor(track, segment), 0, output, ref certificateNodes, token);
        }
        return output;
    }

    /// <summary>Accepts one certified sub-interval, emitting its end key, or splits it at the Float32 midpoint.</summary>
    /// <param name="track">The validated source track.</param>
    /// <param name="segment">The segment containing the sub-interval.</param>
    /// <param name="start">The exact Float32 start time, whose key is already emitted.</param>
    /// <param name="stop">The exact Float32 stop time.</param>
    /// <param name="startKey">The raw sampler output and emitted key at the start time, with the Euclidean rounding bound of the sub-interval that produced them.</param>
    /// <param name="floor">The segment's scale-relative projection floor.</param>
    /// <param name="depth">The current subdivision depth.</param>
    /// <param name="output">The common counting or publication sink.</param>
    /// <param name="certificateNodes">The shared proof-work count.</param>
    /// <param name="token">Cancels each proof node.</param>
    /// <returns>The raw sampler output, emitted key and rounding bound at the stop time, for the following sub-interval.</returns>
    private static (Quaternion Raw, Quaternion Key, double Error) Certify(SceneTransformTrack track, int segment, float start, float stop,
        (Quaternion Raw, Quaternion Key, double Error) startKey, double floor, int depth,
        ModelGltfQuaternionSplineOutput output, ref int certificateNodes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        AdmitNode(ref certificateNodes);
        var (stopRaw, stopKey) = ModelGltfGamebryoSquadCurve.Key(track, stop, token);
        var origin = Bound.Exact(track.Times[segment]);
        var duration = Bound.Exact((double)track.Times[segment + 1] - track.Times[segment]);
        var lower = (Bound.Exact(start) - origin) / duration;
        var upper = (Bound.Exact(stop) - origin) / duration;
        var domain = Node.Enclose(Math.Min(lower.Low, upper.Low), Math.Max(lower.High, upper.High));
        Span<Node> nodes = stackalloc Node[4];
        var discontinuous = ModelGltfGamebryoSquadCurve.Evaluate(track, segment, domain, Node.Float32RoundingUnit, nodes, token);
        var rounding = Math.Max(EuclideanError(nodes), startKey.Error);
        var total = Error(nodes, discontinuous, domain, (startKey.Raw, startKey.Key), (stopRaw, stopKey), rounding, floor, out var conditioned);
        if (double.IsFinite(total) && total <= ModelGltfQuaternionSpline.AllowedRadians)
        {
            output.MaximumErrorRadians = Math.Max(output.MaximumErrorRadians, total);
            output.Add(stop, stopKey);
            return (stopRaw, stopKey, EuclideanError(nodes));
        }
        var middle = (float)(((double)start + stop) / 2);
        if (!(middle > start) || !(middle < stop))
            throw new NotSupportedException("Gamebryo Squad conversion cannot prove the 0.1-degree bound within Float32 time resolution." +
                (conditioned ? "" : " On the last sub-interval its normalization was not provably nonzero."));
        if (depth >= ModelGltfQuaternionSpline.MaximumDepth)
            throw new NotSupportedException("Gamebryo Squad conversion cannot prove the 0.1-degree bound within 32 subdivisions.");
        var middleKey = Certify(track, segment, start, middle, startKey, floor, depth + 1, output, ref certificateNodes, token);
        return Certify(track, segment, middle, stop, middleKey, floor, depth + 1, output, ref certificateNodes, token);
    }

    /// <summary>Sums the five SO(3) error terms of one sub-interval with outward arithmetic.</summary>
    /// <param name="nodes">The four result nodes over the sub-interval.</param>
    /// <param name="discontinuous">Whether a Float32 branch straddles the sub-interval.</param>
    /// <param name="domain">The sub-interval's parameter enclosure.</param>
    /// <param name="startKey">The raw sampler output and emitted key at the start.</param>
    /// <param name="stopKey">The raw sampler output and emitted key at the stop.</param>
    /// <param name="samplerRoundingBound">The larger Euclidean rounding bound of this sub-interval and of the start key's origin.</param>
    /// <param name="floor">The segment's projection floor.</param>
    /// <param name="conditioned">Whether the projection floor was proved; an unproved floor yields an infinite term.</param>
    /// <returns>The outward total, or positive infinity when a term cannot be established on this sub-interval.</returns>
    private static double Error(ReadOnlySpan<Node> nodes, bool discontinuous, Bound domain, (Quaternion Raw, Quaternion Key) startKey,
        (Quaternion Raw, Quaternion Key) stopKey, double samplerRoundingBound, double floor, out bool conditioned)
    {
        conditioned = false;
        Span<Bound> reference = stackalloc Bound[4];
        reference[0] = Bound.Exact((double)startKey.Key.X + stopKey.Key.X);
        reference[1] = Bound.Exact((double)startKey.Key.Y + stopKey.Key.Y);
        reference[2] = Bound.Exact((double)startKey.Key.Z + stopKey.Key.Z);
        reference[3] = Bound.Exact((double)startKey.Key.W + stopKey.Key.W);
        Span<Bound> vectors = stackalloc Bound[12];
        for (var c = 0; c < 4; c++)
        {
            vectors[c] = Node.Enclose(nodes[c].LowInclusive, nodes[c].HighInclusive);
            vectors[4 + c] = Bound.Exact(Component(startKey.Key, c));
            vectors[8 + c] = Bound.Exact(Component(stopKey.Key, c));
        }
        var projection = ProjectionMinimum(vectors, reference);
        if (!(projection > floor)) return double.PositiveInfinity;
        conditioned = true;
        var two = Bound.Exact(2);
        var p = Bound.Exact(projection);

        // 1. Curve to chord: interval Taylor remainder on a smooth sub-interval, the widened value box across a jump.
        var sum = Bound.Exact(0);
        if (!discontinuous)
            for (var c = 0; c < 4; c++) sum += Bound.Exact(nodes[c].Second.Magnitude()).Square();
        else
            for (var c = 0; c < 4; c++)
                sum += (Bound.Exact(nodes[c].Value.High) - Bound.Exact(nodes[c].Value.Low) + two * Bound.Exact(nodes[c].Error)).Square();
        var width = Bound.Exact(domain.High) - Bound.Exact(domain.Low);
        var deviation = discontinuous ? sum.Sqrt() : width.Square() / Bound.Exact(8) * sum.Sqrt();
        var curveToChord = two * deviation / p;

        // 2. Sampler rounding: chord endpoints, interior samples and the preceding-segment internal key.
        var samplerRounding = two * two * Bound.Exact(samplerRoundingBound) / p;

        // 3. Unequal endpoint magnitudes of the raw sampler outputs against the player's normalized keys.
        Span<Bound> raw = stackalloc Bound[8];
        for (var c = 0; c < 4; c++)
        {
            raw[c] = Bound.Exact(Component(startKey.Raw, c));
            raw[4 + c] = Bound.Exact(Component(stopKey.Raw, c));
        }
        var n0 = Norm(raw[..4]); var n1 = Norm(raw[4..]);
        Span<Bound> unit = stackalloc Bound[8];
        Normalize(raw[..4], unit[..4]); Normalize(raw[4..], unit[4..]);
        Span<Bound> rounded = stackalloc Bound[8];
        QuaternionIntervals(startKey.Key, rounded[..4]); QuaternionIntervals(stopKey.Key, rounded[4..]);
        var tangent = HalfAngleTangent(rounded[..4], rounded[4..]);
        if (!double.IsFinite(tangent)) return double.PositiveInfinity;
        var magnitudeDifference = Bound.Exact((n1 - n0).Magnitude());
        var chordWeight = Bound.Exact(tangent) * magnitudeDifference / Bound.Exact(Math.Min(n0.Low, n1.Low));

        // 4. Float32 rounding of the emitted keys against the exact normalized sampler directions.
        var directionError = Math.Max(DifferenceNorm(unit[..4], rounded[..4]).High, DifferenceNorm(unit[4..], rounded[4..]).High);
        var unitMinimum = Math.Min(ProjectionMinimum(unit, reference), ProjectionMinimum(rounded, reference));
        if (!(unitMinimum > 0)) return double.PositiveInfinity;
        var keyRounding = two * Bound.Exact(directionError) / Bound.Exact(unitMinimum);

        // 5. Normalized lerp against slerp between the emitted keys.
        var t = Bound.Exact(tangent);
        var nlerpToSlerp = two * t * t * t;
        return (curveToChord + samplerRounding + chordWeight + keyRounding + nlerpToSlerp).High;
    }

    /// <summary>Bounds a single held key's error, which is the Float32 rounding of its normalized direction alone.</summary>
    /// <param name="raw">The raw held source key the sampler returns.</param>
    /// <param name="key">Its double-normalized components rounded to Float32.</param>
    /// <returns>The outward SO(3) bound.</returns>
    /// <exception cref="NotSupportedException">The normalization is unprovable or exceeds the certified bound.</exception>
    private static double SingleKeyError(Quaternion raw, Quaternion key)
    {
        Span<Bound> reference = stackalloc Bound[4];
        Span<Bound> exact = stackalloc Bound[4];
        for (var c = 0; c < 4; c++)
        {
            reference[c] = Bound.Exact((double)Component(key, c) + Component(key, c));
            exact[c] = Bound.Exact(Component(raw, c));
        }
        Span<Bound> unit = stackalloc Bound[4];
        Normalize(exact, unit);
        Span<Bound> rounded = stackalloc Bound[4];
        QuaternionIntervals(key, rounded);
        var minimum = Math.Min(ProjectionMinimum(unit, reference), ProjectionMinimum(rounded, reference));
        if (!(minimum > 0)) throw new NotSupportedException("Gamebryo Squad normalization is not provably nonzero.");
        var error = (Bound.Exact(2) * DifferenceNorm(unit, rounded) / Bound.Exact(minimum)).High;
        if (!double.IsFinite(error) || error > ModelGltfQuaternionSpline.AllowedRadians)
            throw new NotSupportedException("Gamebryo Squad Float32 normalization exceeds the certified 0.1-degree bound.");
        return error;
    }

    /// <summary>Sets the scale-relative projection floor from the largest norm among the segment's six source quaternions.</summary>
    private static double NormFloor(SceneTransformTrack track, int segment)
    {
        Span<Bound> vector = stackalloc Bound[4];
        var scale = 0d;
        for (var quaternion = 0; quaternion < 6; quaternion++)
        {
            for (var c = 0; c < 4; c++) vector[c] = Bound.Exact(track.Values[segment * 12 + quaternion * 4 + c]);
            scale = Math.Max(scale, Norm(vector).High);
        }
        if (!(scale > 0) || !double.IsFinite(scale))
            throw new NotSupportedException("A Gamebryo Squad segment has no finite nonzero source-quaternion scale.");
        return (Bound.Exact(scale) * Bound.Exact(RelativeNormFloor)).High;
    }

    /// <summary>Takes the outward Euclidean norm of the four component rounding bounds.</summary>
    private static double EuclideanError(ReadOnlySpan<Node> nodes)
    {
        var sum = Bound.Exact(0);
        for (var c = 0; c < 4; c++) sum += Bound.Exact(nodes[c].Error).Square();
        return sum.Sqrt().High;
    }

    /// <summary>Refuses everything the certificate does not cover before any proof work.</summary>
    private static void Require(SceneTransformTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.Clock is not null || track.State != SceneAnimationChannelState.Keyed ||
            track.Property != SceneTransformProperty.Rotation || track.Interpolation != SceneInterpolation.GamebryoSquad ||
            track.Times.Count < 1 || (long)track.Times.Count * 12 != track.Values.Count)
            throw new NotSupportedException("Gamebryo Squad GLB conversion requires a clock-free keyed rotation with complete quaternion triples.");
        if (track.GamebryoSquadPolicy != SceneGamebryoSquadPolicy.PcFloat32)
            throw new NotSupportedException("Gamebryo Squad with the Xbox 360 estimate policy has no implemented hardware estimate sampler; no PC FastNormalize or exact-normalization substitute is used.");
        for (var key = 0; key < track.Times.Count; key++)
        {
            if (!float.IsFinite(track.Times[key]) || key > 0 && !(track.Times[key] > track.Times[key - 1]))
                throw new NotSupportedException("Gamebryo Squad GLB conversion requires finite strictly increasing Float32 key times.");
        }
    }

    /// <summary>Bounds total proof work independently of recursive depth and the eventual emitted-key count.</summary>
    private static void AdmitNode(ref int count)
    {
        if (++count > ModelGltfQuaternionSpline.MaximumCertificateNodes)
            throw new NotSupportedException("Gamebryo Squad certification exceeds 4,194,304 subdivision nodes.");
    }

    /// <summary>Reads one X, Y, Z or W component by ordinal.</summary>
    private static float Component(Quaternion quaternion, int index) => index switch
    {
        0 => quaternion.X,
        1 => quaternion.Y,
        2 => quaternion.Z,
        _ => quaternion.W
    };
}
