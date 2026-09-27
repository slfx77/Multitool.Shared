// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneGamebryoSquadNode;
using static Slfx77.Multitool.Core.Models.Export.SceneQuaternionGeometry;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Certifies LINEAR quaternion keys against the PC Float32 Gamebryo Squad sampler itself, including its nested FastNormalize rounding.</summary>
/// <remarks>Every emitted key is the normalized sampler output at an exact Float32 time, so the player's parameter equals the
/// source parameter and no time-displacement term exists. Each accepted sub-interval (a leaf) bounds the SO(3) angle between
/// shortest-path slerp of its two keys and the sampler's direction by the outward sum of five terms over the projection
/// floor p of the widened value box and both keys on K_a + K_b:
/// (1) curve to chord, the interval Taylor remainder h^2/8 |S''| on a settled leaf or the widened value-box diameter
/// across a FastNormalize threshold jump;
/// (2) sampler rounding, 2 (D_a + 2 E) / p, where E is the leaf's own Euclidean rounding bound and D_a is the start key's
/// deviation from the exact curve. Writing L_F for the chord between the raw Float32 keys F(u_a) and F(u_b), |S(u) - L_F(u)|
/// is at most the remainder plus max(|S(u_a) - F(u_a)|, |S(u_b) - F(u_b)|), and the interior |F(u) - S(u)| adds one E.
/// F(u_b) is this segment's own Float32 path at u_b in U: on a settled leaf its branches are the settled branches, because its
/// Float32 quantities lie inside the deciding Float32-inclusive enclosures, so it is within E of S(u_b); on a box leaf it lies
/// in the widened value box. Within a segment F(u_a) came from the same path at u_a in U, so the same holds and D_a = 0;
/// the 2 * 2E / p already covers it, and every accepted leaf hands 0 to the next leaf of its segment. At an internal key t_i
/// of segment i >= 1, F(u_a) = F_{i-1}(1) is the sampler's Float32 value at amount exactly 1 (x / x is exact) on the previous
/// segment's path, whose branches may differ from this leaf's. Let P be the point evaluation of segment i - 1 at U = [1, 1].
/// F_{i-1}(1) lies within P's E of an exact branch value at u = 1, which is inside P's enclosure (a branch F could have
/// taken makes P straddle, since P decides on the Float32-inclusive enclosure), and S_i(0) = S_{i-1}(1) in exact arithmetic
/// lies in the same enclosure; hence |F(u_a) - S(u_a)| is at most the diameter of P widened by its E, which is the branch
/// jump plus rounding (about 1.5e-4 at the outer threshold, 1.2e-5 at an inner one, about 2E when settled). That diameter,
/// computed once per internal key, is D_a for the first leaf of segment i and for its left descendants that still start at
/// t_i; a split passes the parent's start key to the left child unchanged and the left child's returned 0 to the right child.
/// D_a = 0 for segment 0 and for K(t_0). The term is charged on the settled and the box path;
/// (3) unequal raw endpoint magnitudes against the normalized keys; (4) Float32 rounding of the emitted keys; and (5) nlerp
/// against slerp, 2 tan(phi/2)^3.
/// The rounding bound is local to each leaf: over a whole segment the interval rules cannot see the cancellation inside the
/// Newton-like FastNormalize refinements and the bound exceeds the budget by orders of magnitude, while on a narrow leaf it
/// is small. The player's own slerp arithmetic is taken as exact-real, as the cubic certificate does. Inconclusive leaves
/// split at the Float32 midpoint and refuse at the Float32 resolution, depth and work limits; nothing is sampled
/// optimistically.
/// <para>Blender plays a quaternion as four component F-curves (LINEAR between these keys) and normalizes when it builds
/// the matrix: that is normalized linear interpolation (nlerp) between the same two keys at the same parameter. Terms (1)
/// to (4) bound exactly that nlerp against the sampler (curve to chord, then projection); term (5) only converts nlerp to
/// the glTF player's slerp. The total, which includes term (5), is therefore also a valid, conservative bound for Blender
/// playback, and term (5) is kept so one certificate serves both destinations. Blender additionally requires positive dot
/// products between consecutive keys (component interpolation would take the long way across a sign flip) and key spacing
/// its F-curve search can resolve; those are destination checks made by the Blender writer, not certificate terms.</para>
/// <para>The budgets (<see cref="AllowedRadians"/>, <see cref="MaximumDepth"/>, <see cref="MaximumCertificateNodes"/> and
/// <see cref="MaximumKeys"/>) are the ones the GLB cubic quaternion certificate uses; that certificate reads these
/// constants, so both refuse at the same limits. The certificate moved from Media to Core with the Blender Squad slice
/// (2026-09-26) with the same math and traversal, so GLB admission and emitted keys are unchanged.</para></remarks>
public static class SceneGamebryoSquadCertificate
{
    /// <summary>The largest number of emitted keys, shared with the GLB cubic quaternion certificate.</summary>
    public const int MaximumKeys = 1_048_576;

    /// <summary>The subdivision depth beyond which every quaternion certificate refuses rather than samples.</summary>
    public const int MaximumDepth = 32;

    /// <summary>The total proof-node budget shared by admission and emission of one curve.</summary>
    public const int MaximumCertificateNodes = 4_194_304;

    /// <summary>One tenth of a degree in radians, rounded downward so a certified sum never exceeds the stated limit.</summary>
    public static readonly double AllowedRadians = Math.BitDecrement(
        Math.BitDecrement(Math.BitDecrement(Math.PI) / 180) * Math.BitDecrement(0.1));

    private const double RelativeNormFloor = 1e-12;

    /// <summary>Proves conversion admission and counts keys without allocating output-sized buffers.</summary>
    /// <param name="track">The clock-free PC Float32 Squad track.</param>
    /// <param name="cancellationToken">Cancels the pre-pass, subdivision and key counting; cancellation is never reported as a refusal.</param>
    /// <returns>A conservative continuous angular bound with the key count, or an explicit refusal.</returns>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="OperationCanceledException">Analysis was canceled.</exception>
    public static SceneGamebryoSquadAnalysis Analyze(SceneTransformTrack track, CancellationToken cancellationToken = default)
    {
        try
        {
            var output = Traverse(track, null, null, null, cancellationToken);
            return new(true, output.Count, output.MaximumErrorRadians, null);
        }
        catch (NotSupportedException exception) { return new(false, 0, 0, exception.Message); }
        catch (ArithmeticException exception) { return new(false, 0, 0, exception.Message); }
    }

    /// <summary>Allocates exactly the admitted keys and repeats the identical deterministic traversal.</summary>
    /// <param name="track">The unchanged source track.</param>
    /// <param name="cancellationToken">Cancels before or during publication; incomplete arrays never escape.</param>
    /// <returns>A single STEP hold for one key, otherwise LINEAR quaternion keys, each the normalized sampler output at an
    /// exact Float32 source time; interpreted by glTF slerp or Blender's normalized component interpolation.</returns>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="NotSupportedException">The source cannot meet the angular, timeline or key-count bound.</exception>
    /// <exception cref="InvalidDataException">Admission and emission disagree on the key count.</exception>
    /// <exception cref="OperationCanceledException">Emission was canceled.</exception>
    public static (SceneInterpolation Interpolation, float[] Times, float[] Values) Emit(SceneTransformTrack track,
        CancellationToken cancellationToken = default)
    {
        var analysis = Analyze(track, cancellationToken);
        if (!analysis.IsSupported) throw new NotSupportedException(analysis.Reason);
        cancellationToken.ThrowIfCancellationRequested();
        var times = new float[analysis.KeyCount];
        var values = new float[checked(analysis.KeyCount * 4)];
        var output = Traverse(track, times, values, null, cancellationToken);
        if (output.Count != analysis.KeyCount)
            throw new InvalidDataException("Gamebryo Squad admission and emission produced different key counts.");
        return (track.Times.Count == 1 ? SceneInterpolation.Step : SceneInterpolation.Linear, times, values);
    }

    /// <summary>Repeats the deterministic traversal and returns every accepted leaf with its certified bound, the per-leaf
    /// evidence a playback check compares against.</summary>
    /// <param name="track">The clock-free PC Float32 Squad track.</param>
    /// <param name="cancellationToken">Cancels the traversal.</param>
    /// <returns>The accepted leaves in emission order, each spanning two consecutive emitted keys; empty for a single key.</returns>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="NotSupportedException">The track is refused, with the same reason <see cref="Analyze"/> reports.</exception>
    /// <exception cref="OperationCanceledException">The traversal was canceled.</exception>
    public static IReadOnlyList<(float Start, float Stop, double ErrorRadians)> Leaves(SceneTransformTrack track,
        CancellationToken cancellationToken = default)
    {
        var leaves = new List<(float Start, float Stop, double ErrorRadians)>();
        _ = Traverse(track, null, null, leaves, cancellationToken);
        return leaves;
    }

    /// <summary>Exposes one segment's Euclidean Float32 rounding bound over a parameter interval so a test can compare the sampler against the exact-real curve.</summary>
    /// <param name="track">The clock-free PC Float32 Squad track.</param>
    /// <param name="segment">The zero-based segment.</param>
    /// <param name="parameterLow">The lower end of the parameter interval, at least zero.</param>
    /// <param name="parameterHigh">The upper end of the parameter interval, at most one; equal ends form the point evaluation.</param>
    /// <param name="roundingUnit">The unit roundoff to charge; production certificates use <see cref="SceneGamebryoSquadNode.Float32RoundingUnit"/>.</param>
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
        SceneGamebryoSquadCurve.Evaluate(track, segment, Node.Enclose(parameterLow, parameterHigh), roundingUnit, nodes, token);
        return EuclideanError(nodes);
    }

    /// <summary>Walks the source with one common admission/publication implementation.</summary>
    /// <param name="track">The validated source track.</param>
    /// <param name="times">Optional exactly sized publication storage; null performs admission only.</param>
    /// <param name="values">Optional exactly sized XYZW publication storage.</param>
    /// <param name="leaves">Optional sink receiving every accepted leaf in order.</param>
    /// <param name="token">Cancels every proof node and output step.</param>
    /// <returns>The counted or emitted keys and their maximum outward angular certificate.</returns>
    private static SceneGamebryoSquadOutput Traverse(SceneTransformTrack track, float[]? times, float[]? values,
        List<(float Start, float Stop, double ErrorRadians)>? leaves, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Require(track);
        var output = new SceneGamebryoSquadOutput(times, values);
        var count = track.Times.Count;
        if (count == 1)
        {
            var (raw, key) = SceneGamebryoSquadCurve.Key(track, track.Times[0], token);
            output.MaximumErrorRadians = SingleKeyError(raw, key);
            output.Add(track.Times[0], key);
            return output;
        }
        if (count - 1 >= MaximumKeys)
            throw new NotSupportedException("Gamebryo Squad segments exceed the supported key-count domain.");
        // Pre-pass: every segment's duration and source scale, so a refusal precedes any counted key.
        for (var segment = 0; segment < count - 1; segment++)
        {
            token.ThrowIfCancellationRequested();
            _ = SceneGamebryoSquadCurve.RequireDuration(track, segment, Node.Float32RoundingUnit);
            _ = NormFloor(track, segment);
        }
        var certificateNodes = 0;
        var first = SceneGamebryoSquadCurve.Key(track, track.Times[0], token);
        var previous = (first.Raw, first.Key, Deviation: 0d);
        output.Add(track.Times[0], first.Key);
        for (var segment = 0; segment < count - 1; segment++)
        {
            token.ThrowIfCancellationRequested();
            // Segment zero starts at K(t_0), its own Float32 path at u = 0, which its first leaf covers. A later segment starts
            // at the internal key the previous segment's path produced at amount one, whose branches may differ from this
            // segment's, so its first leaf is charged the previous segment's widened point enclosure at u = 1.
            var seed = (previous.Raw, previous.Key, Deviation: segment == 0 ? 0d : InternalKeyDeviation(track, segment, token));
            previous = Certify(track, segment, track.Times[segment], track.Times[segment + 1], seed,
                NormFloor(track, segment), 0, output, leaves, ref certificateNodes, token);
        }
        return output;
    }

    /// <summary>Accepts one certified leaf, emitting its end key, or splits it at the Float32 midpoint.</summary>
    /// <param name="track">The validated source track.</param>
    /// <param name="segment">The segment containing the sub-interval.</param>
    /// <param name="start">The exact Float32 start time, whose key is already emitted.</param>
    /// <param name="stop">The exact Float32 stop time.</param>
    /// <param name="startKey">The raw sampler output and emitted key at the start time, with the start key's deviation from the exact
    /// curve: the previous segment's widened point enclosure diameter at u = 1 while the leaf starts at an internal key, else zero.</param>
    /// <param name="floor">The segment's scale-relative projection floor.</param>
    /// <param name="depth">The current subdivision depth.</param>
    /// <param name="output">The common counting or publication sink.</param>
    /// <param name="leaves">Optional sink receiving every accepted leaf.</param>
    /// <param name="certificateNodes">The shared proof-work count.</param>
    /// <param name="token">Cancels each proof node.</param>
    /// <returns>The raw sampler output and emitted key at the stop time with deviation zero, because the next leaf of this
    /// segment starts on the same Float32 path at a parameter inside its own interval.</returns>
    private static (Quaternion Raw, Quaternion Key, double Deviation) Certify(SceneTransformTrack track, int segment, float start, float stop,
        (Quaternion Raw, Quaternion Key, double Deviation) startKey, double floor, int depth, SceneGamebryoSquadOutput output,
        List<(float Start, float Stop, double ErrorRadians)>? leaves, ref int certificateNodes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        AdmitNode(ref certificateNodes);
        var (stopRaw, stopKey) = SceneGamebryoSquadCurve.Key(track, stop, token);
        var origin = Bound.Exact(track.Times[segment]);
        var duration = Bound.Exact(track.Times[segment + 1]) - origin;
        var lower = (Bound.Exact(start) - origin) / duration;
        var upper = (Bound.Exact(stop) - origin) / duration;
        var domain = Node.Enclose(Math.Min(lower.Low, upper.Low), Math.Max(lower.High, upper.High));
        Span<Node> nodes = stackalloc Node[4];
        var discontinuous = SceneGamebryoSquadCurve.Evaluate(track, segment, domain, Node.Float32RoundingUnit, nodes, token);
        var rounding = EuclideanError(nodes);
        var box = discontinuous ? BoxDiameter(nodes) : 0d;
        var total = Error(nodes, discontinuous, domain, (startKey.Raw, startKey.Key), (stopRaw, stopKey),
            startKey.Deviation, rounding, box, floor, out var conditioned);
        if (double.IsFinite(total) && total <= AllowedRadians)
        {
            output.MaximumErrorRadians = Math.Max(output.MaximumErrorRadians, total);
            output.Add(stop, stopKey);
            leaves?.Add((start, stop, total));
            return (stopRaw, stopKey, 0d);
        }
        var middle = (float)(((double)start + stop) / 2);
        if (!(middle > start) || !(middle < stop))
            throw new NotSupportedException("Gamebryo Squad conversion cannot prove the 0.1-degree bound within Float32 time resolution." +
                (conditioned ? "" : " On the last sub-interval its normalization was not provably nonzero."));
        if (depth >= MaximumDepth)
            throw new NotSupportedException("Gamebryo Squad conversion cannot prove the 0.1-degree bound within 32 subdivisions.");
        var middleKey = Certify(track, segment, start, middle, startKey, floor, depth + 1, output, leaves, ref certificateNodes, token);
        return Certify(track, segment, middle, stop, middleKey, floor, depth + 1, output, leaves, ref certificateNodes, token);
    }

    /// <summary>Sums the five SO(3) error terms of one leaf with outward arithmetic.</summary>
    /// <param name="nodes">The four result nodes over the leaf.</param>
    /// <param name="discontinuous">Whether a FastNormalize threshold straddles the leaf.</param>
    /// <param name="domain">The leaf's parameter enclosure.</param>
    /// <param name="startKey">The raw sampler output and emitted key at the start.</param>
    /// <param name="stopKey">The raw sampler output and emitted key at the stop.</param>
    /// <param name="startDeviation">The start key's deviation from the exact curve: the previous segment's widened point enclosure
    /// diameter at u = 1 for a leaf starting at an internal key, zero within a segment and for the first key.</param>
    /// <param name="roundingBound">This leaf's Euclidean rounding bound.</param>
    /// <param name="boxDiameter">This leaf's widened value-box diameter, used when a threshold straddles it.</param>
    /// <param name="floor">The segment's projection floor.</param>
    /// <param name="conditioned">Whether the projection floor was proved; an unproved floor yields an infinite term.</param>
    /// <returns>The outward total, or positive infinity when a term cannot be established on this leaf.</returns>
    private static double Error(ReadOnlySpan<Node> nodes, bool discontinuous, Bound domain, (Quaternion Raw, Quaternion Key) startKey,
        (Quaternion Raw, Quaternion Key) stopKey, double startDeviation, double roundingBound, double boxDiameter, double floor,
        out bool conditioned)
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
        // At an internal key on a settled leaf the raw start key can lie up to D_a outside the widened box (its
        // Float32 path was the previous segment's), so every point of the chord from it has projection at least
        // p - D_a; the floor is lowered by D_a before it divides the terms.
        if (startDeviation > 0) projection = (Bound.Exact(projection) - Bound.Exact(startDeviation)).Low;
        if (!(projection > floor)) return double.PositiveInfinity;
        conditioned = true;
        var two = Bound.Exact(2);
        var p = Bound.Exact(projection);

        // 1. Curve to chord: interval Taylor remainder on a settled leaf, the widened value box across a threshold jump.
        Bound deviation;
        if (discontinuous) deviation = Bound.Exact(boxDiameter);
        else
        {
            var sum = Bound.Exact(0);
            for (var c = 0; c < 4; c++) sum += Bound.Exact(nodes[c].Second.Magnitude()).Square();
            var width = Bound.Exact(domain.High) - Bound.Exact(domain.Low);
            deviation = width.Square() / Bound.Exact(8) * sum.Sqrt();
        }
        var curveToChord = two * deviation / p;

        // 2. Sampler rounding: the start key's deviation (nonzero only at an internal key), the stop key and the interior, on both paths.
        var samplerRounding = two * (Bound.Exact(startDeviation) + two * Bound.Exact(roundingBound)) / p;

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

        // 5. Normalized lerp against slerp between the emitted keys (the glTF player's slerp; Blender plays the nlerp itself).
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
        if (!double.IsFinite(error) || error > AllowedRadians)
            throw new NotSupportedException("Gamebryo Squad Float32 normalization exceeds the certified 0.1-degree bound.");
        return error;
    }

    /// <summary>Sets the scale-relative projection floor from the largest norm among the segment's six source quaternions.</summary>
    /// <param name="track">The validated source track.</param>
    /// <param name="segment">The segment whose two keys and four inner points are read.</param>
    /// <returns>The outward floor, <c>10^-12</c> of the largest source norm.</returns>
    /// <exception cref="NotSupportedException">The segment has no finite nonzero source scale.</exception>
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
    /// <param name="nodes">The four result nodes.</param>
    /// <returns>The outward norm of their rounding bounds.</returns>
    private static double EuclideanError(ReadOnlySpan<Node> nodes)
    {
        var sum = Bound.Exact(0);
        for (var c = 0; c < 4; c++) sum += Bound.Exact(nodes[c].Error).Square();
        return sum.Sqrt().High;
    }

    /// <summary>Takes the outward diameter of the value box widened by each component's rounding bound on both sides.</summary>
    /// <param name="nodes">The four result nodes.</param>
    /// <returns>The outward diameter of the widened box.</returns>
    /// <remarks>Every exact value of every straddled branch, the sampler's Float32 value and the chord between two points of the
    /// box lie in this box, so its diameter bounds their mutual distances regardless of a threshold jump inside the leaf.</remarks>
    private static double BoxDiameter(ReadOnlySpan<Node> nodes)
    {
        var two = Bound.Exact(2);
        var sum = Bound.Exact(0);
        for (var c = 0; c < 4; c++)
            sum += (Bound.Exact(nodes[c].Value.High) - Bound.Exact(nodes[c].Value.Low) + two * Bound.Exact(nodes[c].Error)).Square();
        return sum.Sqrt().High;
    }

    /// <summary>Bounds the deviation of the internal key that starts a segment from the exact curve there.</summary>
    /// <param name="track">The validated source track.</param>
    /// <param name="segment">A segment index of at least one, whose start key the previous segment's path produced at amount one.</param>
    /// <param name="token">Cancels the point evaluation.</param>
    /// <returns>The widened diameter of the previous segment's point enclosure at u = 1: the sampler's value at amount exactly one
    /// lies within that evaluation's rounding bound of an exact branch value inside the enclosure, and the exact curve of this
    /// segment at u = 0 is the same exact value, so the diameter bounds their distance whether or not a threshold straddles the point.</returns>
    private static double InternalKeyDeviation(SceneTransformTrack track, int segment, CancellationToken token)
    {
        Span<Node> point = stackalloc Node[4];
        _ = SceneGamebryoSquadCurve.Evaluate(track, segment - 1, Node.Enclose(1, 1), Node.Float32RoundingUnit, point, token);
        return BoxDiameter(point);
    }

    /// <summary>Refuses everything the certificate does not cover before any proof work.</summary>
    /// <param name="track">The source track.</param>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="NotSupportedException">The track is clocked, not a keyed Squad rotation with complete triples,
    /// declares the Xbox 360 estimate policy, or has nonfinite or nonincreasing times.</exception>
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
    /// <param name="count">The shared proof-node count, incremented once per node.</param>
    /// <exception cref="NotSupportedException">The proof-node budget is exhausted.</exception>
    private static void AdmitNode(ref int count)
    {
        if (++count > MaximumCertificateNodes)
            throw new NotSupportedException("Gamebryo Squad certification exceeds 4,194,304 subdivision nodes.");
    }

    /// <summary>Reads one X, Y, Z or W component by ordinal.</summary>
    /// <param name="quaternion">The quaternion.</param>
    /// <param name="index">The component ordinal, 0 to 3.</param>
    /// <returns>The component.</returns>
    private static float Component(Quaternion quaternion, int index) => index switch
    {
        0 => quaternion.X,
        1 => quaternion.Y,
        2 => quaternion.Z,
        _ => quaternion.W
    };
}
