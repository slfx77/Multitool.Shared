// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneGamebryoSquadNode;
using static Slfx77.Multitool.Core.Models.Export.SceneQuaternionGeometry;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Certifies LINEAR quaternion keys against the Gamebryo Squad sampler itself, including its nested normalization
///     rounding:
///     the PC Float32 Blow FastNormalize, or for the Xbox 360 estimate policy the unit-normalization center plus the
///     hardware estimate's
///     reach.
/// </summary>
/// <remarks>
///     Every emitted key is the normalized sampler output at an exact Float32 time, so the player's parameter equals the
///     source parameter and no time-displacement term exists. Each accepted sub-interval (a leaf) bounds the SO(3) angle
///     between
///     shortest-path slerp of its two keys and the sampler's direction by the outward sum of five terms over the
///     projection
///     floor p of the widened value box and both keys on K_a + K_b:
///     (1) curve to chord, the interval Taylor remainder h^2/8 |S''| on a settled leaf or the widened value-box diameter
///     across a FastNormalize threshold jump;
///     (2) sampler rounding, 2 (D_a + 2 E) / p, where E is the leaf's own Euclidean rounding bound and D_a is the start
///     key's
///     deviation from the exact curve. Writing L_F for the chord between the raw Float32 keys F(u_a) and F(u_b), |S(u) -
///     L_F(u)|
///     is at most the remainder plus max(|S(u_a) - F(u_a)|, |S(u_b) - F(u_b)|), and the interior |F(u) - S(u)| adds one E.
///     F(u_b) is this segment's own Float32 path at u_b in U: on a settled leaf its branches are the settled branches,
///     because its
///     Float32 quantities lie inside the deciding Float32-inclusive enclosures, so it is within E of S(u_b); on a box leaf
///     it lies
///     in the widened value box. Within a segment F(u_a) came from the same path at u_a in U, so the same holds and D_a =
///     0;
///     the 2 * 2E / p already covers it, and every accepted leaf hands 0 to the next leaf of its segment. At an internal
///     key t_i
///     of segment i >= 1, F(u_a) = F_{i-1}(1) is the sampler's Float32 value at amount exactly 1 (x / x is exact) on the
///     previous
///     segment's path, whose branches may differ from this leaf's. Let P be the point evaluation of segment i - 1 at U =
///     [1, 1].
///     F_{i-1}(1) lies within P's E of an exact branch value at u = 1, which is inside P's enclosure (a branch F could
///     have
///     taken makes P straddle, since P decides on the Float32-inclusive enclosure), and S_i(0) = S_{i-1}(1) in exact
///     arithmetic
///     lies in the same enclosure; hence |F(u_a) - S(u_a)| is at most the diameter of P widened by its E, which is the
///     branch
///     jump plus rounding (about 1.5e-4 at the outer threshold, 1.2e-5 at an inner one, about 2E when settled). That
///     diameter,
///     computed once per internal key, is D_a for the first leaf of segment i and for its left descendants that still
///     start at
///     t_i; a split passes the parent's start key to the left child unchanged and the left child's returned 0 to the right
///     child.
///     D_a = 0 for segment 0 and for K(t_0). The term is charged on the settled and the box path;
///     (3) unequal raw endpoint magnitudes against the normalized keys; (4) Float32 rounding of the emitted keys; (5)
///     nlerp
///     against slerp, 2 tan(phi/2)^3; and (6), for the Xbox 360 estimate policy only, the hardware-estimate term H.
///     <para>
///         Term (6). The Xbox 360 FastNormalize is <c>q * vrsqrtefp128(dot(q, q))</c> with no refinement (RE-24 answer 7).
///         The
///         sampler under that policy is the unit-normalization center, the same Float32 operations with each factor
///         exactly
///         <c>1 / sqrt(s)</c>; terms (1) to (5) certify the keys against it. A FastNormalize multiplies by one positive
///         scalar, so the
///         estimate cannot turn the unit inner results A and B, and the outer FastNormalize and the sequence normalization
///         only
///         rescale. The estimate therefore reaches the orientation through the outer blend alone: the X360 direction is
///         <c>dir((1 - t') (1 + e_a) A + t' (1 + e_b) B)</c> with <c>t' = CW(w, (1 + e_a)(1 + e_b) d)</c>, against the
///         center's
///         <c>dir((1 - t) A + t B)</c> with <c>t = CW(w, d)</c>, <c>d = A . B = cos theta</c> and <c>|e| &lt;= E</c> =
///         <see cref="Xbox360EstimateRelativeError" />. Both lie on the arc from A to B. Along it, the quaternion angle
///         moves at most
///         <c>1/2 tan(theta/2)</c> per unit of log weight ratio (the maximum of <c>t (1 - t) sin(theta) / |r|^2</c>, at t
///         = 1/2) and
///         <c>sin(theta) / |r|^2</c> per unit of t, with <c>|r|^2 = 1 - 2 t (1 - t)(1 - d)</c>. By the mean-value theorem
///         the SO(3)
///         angle is at most
///         <c>H = tan(theta/2) ln((1 + E)/(1 - E)) + 2 max(sin(theta)/|r|^2) max|dCW/dd| max|d| ((1 + E)^2 - 1)</c>,
///         where <c>dCW/dd = w (1 - w)(1 - 2w) (-2 SLOPE ATTEN (1 - ATTEN d~))</c> is enclosed over every d~ between d and
///         <c>(1 + e_a)(1 + e_b) d</c>, that is over <c>[(1 - E)^2, (1 + E)^2] d</c>; <c>|r|^2</c> over every t between t
///         and t',
///         which lie in <c>[0, CW(w_max, d_min) + delta]</c>; and <c>max|d|</c> over the upper dot bound as well as the
///         lower. Theta
///         is bounded above from the lower dot bound, which is the better of the interval dot product and
///         <c>1 - |A - B|^2 / 2</c>
///         (A and B are exactly unit), where <c>|A - B|</c> takes the smaller of the leaf's direct enclosure and its
///         centered form
///         about a point evaluation at the leaf's middle. A leaf whose lower dot bound is not provably above
///         <c>-1 + 2^-20</c> has no finite term and splits. H is irreducible: the traversal adds it to terms (1) to (5)
///         inside the same
///         <see cref="AllowedRadians" />, so it only reduces the headroom the reducible terms have. Its premises, not
///         charged: the
///         architected estimate accuracy, not measured on Xenon; X360-specific Float32 rounding (the retail X360 build was
///         not
///         examined, so fused multiply-adds are not ruled out); and the Xbox C runtime's acos, sin and cos that produced
///         the inner
///         points, both at the Float32 unit level.
///     </para>
///     The rounding bound is local to each leaf: over a whole segment the interval rules cannot see the cancellation
///     inside the
///     Newton-like FastNormalize refinements and the bound exceeds the budget by orders of magnitude, while on a narrow
///     leaf it
///     is small. The player's own slerp arithmetic is taken as exact-real, as the cubic certificate does. Inconclusive
///     leaves
///     split at the Float32 midpoint and refuse at the Float32 resolution, depth and work limits; nothing is sampled
///     optimistically.
///     <para>
///         Blender plays a quaternion as four component F-curves (LINEAR between these keys) and normalizes when it builds
///         the matrix: that is normalized linear interpolation (nlerp) between the same two keys at the same parameter.
///         Terms (1)
///         to (4) bound exactly that nlerp against the sampler (curve to chord, then projection); term (5) only converts
///         nlerp to
///         the glTF player's slerp. The total, which includes term (5), is therefore also a valid, conservative bound for
///         Blender
///         playback, and term (5) is kept so one certificate serves both destinations. Blender additionally requires
///         positive dot
///         products between consecutive keys (component interpolation would take the long way across a sign flip) and key
///         spacing
///         its F-curve search can resolve; those are destination checks made by the Blender writer, not certificate terms.
///     </para>
///     <para>
///         For the Xbox 360 estimate policy terms (1) to (5) bound the chord against the center, both its exact-real curve
///         and its
///         Float32 sampler, and term (6) bounds the center against the X360 sampler's exact-real curve for every
///         admissible estimate,
///         so the total bounds the chord against that set by the triangle inequality of the SO(3) angle.
///     </para>
///     <para>
///         The budgets (<see cref="AllowedRadians" />, <see cref="MaximumDepth" />, <see cref="MaximumCertificateNodes" />
///         and
///         <see cref="MaximumKeys" />) are the ones the GLB cubic quaternion certificate uses; that certificate reads
///         these
///         constants, so both refuse at the same limits. The certificate moved from Media to Core with the Blender Squad
///         slice
///         (2026-09-26) with the same math and traversal, so GLB admission and emitted keys are unchanged.
///     </para>
/// </remarks>
public static class SceneGamebryoSquadCertificate
{
    /// <summary>The largest number of emitted keys, shared with the GLB cubic quaternion certificate.</summary>
    public const int MaximumKeys = 1_048_576;

    /// <summary>The subdivision depth beyond which every quaternion certificate refuses rather than samples.</summary>
    public const int MaximumDepth = 32;

    /// <summary>The total proof-node budget shared by admission and emission of one curve.</summary>
    public const int MaximumCertificateNodes = 4_194_304;

    /// <summary>The Xbox 360 FastNormalize estimate's relative error bound E, 2^-12.</summary>
    /// <remarks>
    ///     Evidence: the architected accuracy of the AltiVec/VMX reciprocal-square-root estimate <c>vrsqrtefp</c>, a
    ///     relative error of at most one part in 4096 (AltiVec Technology Programming Environments Manual), which RE-24 answer
    ///     12
    ///     applies to the Xbox 360 <c>vrsqrtefp128</c> used without a Newton step by the X360 FastNormalize (RE-24 answer 7,
    ///     verifier
    ///     point 8). It is a premise, not a measurement: the Xenon estimate table is not public and was not measured. With
    ///     this E
    ///     the term is at most 0.028 degrees wherever the outer-blend dot product is nonnegative (0.02798 degrees at a
    ///     90-degree quaternion angle, measured by brute force in the design); RE-24 answer 10 sampled that dot on retail at
    ///     u = 1/4, 1/2 and 3/4 and found 0 negative of 137,283.
    /// </remarks>
    public const double Xbox360EstimateRelativeError = 1d / 4096;

    /// <summary>The premises of the hardware-estimate term, worded for the fidelity rows of every writer that reports it.</summary>
    public const string Xbox360EstimatePremise =
        "The hardware-estimate term assumes the VMX128 reciprocal-square-root estimate's relative error is at most 2^-12, the " +
        "AltiVec architected accuracy that RE-24 applies; the Xenon estimate table is not public and was not measured. Each " +
        "accepted leaf's term is certified from its own outer-blend geometry. Where the outer-blend dot product is nonnegative " +
        "the term is at most 0.028 degrees; RE-24 sampled that dot product on retail files at u = 1/4, 1/2 and 3/4 and found none " +
        "of 137,283 negative. Xbox 360 Float32 rounding (fused multiply-adds are not ruled out) and the Xbox C runtime's acos, " +
        "sin and cos that produced the inner points are premises at the Float32 unit level, about 1e-5 degrees, and are not charged.";

    /// <summary>
    ///     The margin above -1 the outer-blend dot product's lower bound must provably exceed for the estimate term to
    ///     exist, 2^-20.
    /// </summary>
    /// <remarks>
    ///     The term grows as tan(theta/2), which diverges as the dot approaches -1; such a leaf has no finite term and
    ///     splits.
    /// </remarks>
    internal const double EstimateDotMargin = 1d / 1048576;

    private const double RelativeNormFloor = 1e-12;

    /// <summary>A bracket around the stationary weight <c>(3 - sqrt 3) / 6</c> where the counter-warp's dot sensitivity peaks.</summary>
    private const double StationaryWeightLow = 0.2113;

    /// <summary>The upper end of the bracket around the stationary weight.</summary>
    private const double StationaryWeightHigh = 0.2114;

    /// <summary>One tenth of a degree in radians, rounded downward so a certified sum never exceeds the stated limit.</summary>
    public static readonly double AllowedRadians = Math.BitDecrement(
        Math.BitDecrement(Math.BitDecrement(Math.PI) / 180) * Math.BitDecrement(0.1));

    /// <summary>The outward maximum of <c>w (1 - w)(1 - 2w)</c> over [0, 1/2], <c>sqrt(3) / 18</c>.</summary>
    private static readonly double CoefficientMaximum = (Bound.Exact(3).Sqrt() / Bound.Exact(18)).High;

    /// <summary>Proves conversion admission and counts keys without allocating output-sized buffers.</summary>
    /// <param name="track">The clock-free Squad track, under either normalization policy.</param>
    /// <param name="cancellationToken">
    ///     Cancels the pre-pass, subdivision and key counting; cancellation is never reported as a
    ///     refusal.
    /// </param>
    /// <returns>
    ///     A conservative continuous angular bound with the key count and, for the Xbox 360 estimate policy, the largest
    ///     hardware-estimate term it includes; or an explicit refusal.
    /// </returns>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="OperationCanceledException">Analysis was canceled.</exception>
    public static SceneGamebryoSquadAnalysis Analyze(SceneTransformTrack track,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var output = Traverse(track, null, null, null, cancellationToken);
            return new SceneGamebryoSquadAnalysis(true, output.Count, output.MaximumErrorRadians, null,
                output.MaximumEstimateRadians);
        }
        catch (NotSupportedException exception)
        {
            return new SceneGamebryoSquadAnalysis(false, 0, 0, exception.Message);
        }
        catch (ArithmeticException exception)
        {
            return new SceneGamebryoSquadAnalysis(false, 0, 0, exception.Message);
        }
    }

    /// <summary>Allocates exactly the admitted keys and repeats the identical deterministic traversal.</summary>
    /// <param name="track">The unchanged source track.</param>
    /// <param name="cancellationToken">Cancels before or during publication; incomplete arrays never escape.</param>
    /// <returns>
    ///     A single STEP hold for one key, otherwise LINEAR quaternion keys, each the normalized sampler output (the PC
    ///     FastNormalize or the Xbox 360 unit-normalization center) at an exact Float32 source time; interpreted by glTF slerp
    ///     or
    ///     Blender's normalized component interpolation.
    /// </returns>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="NotSupportedException">The source cannot meet the angular, timeline or key-count bound.</exception>
    /// <exception cref="InvalidDataException">Admission and emission disagree on the key count.</exception>
    /// <exception cref="OperationCanceledException">Emission was canceled.</exception>
    public static (SceneInterpolation Interpolation, float[] Times, float[] Values) Emit(SceneTransformTrack track,
        CancellationToken cancellationToken = default)
    {
        var analysis = Analyze(track, cancellationToken);
        if (!analysis.IsSupported)
        {
            throw new NotSupportedException(analysis.Reason);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var times = new float[analysis.KeyCount];
        var values = new float[checked(analysis.KeyCount * 4)];
        var output = Traverse(track, times, values, null, cancellationToken);
        if (output.Count != analysis.KeyCount)
        {
            throw new InvalidDataException("Gamebryo Squad admission and emission produced different key counts.");
        }

        return (track.Times.Count == 1 ? SceneInterpolation.Step : SceneInterpolation.Linear, times, values);
    }

    /// <summary>
    ///     Repeats the deterministic traversal and returns every accepted leaf with its certified bound, the per-leaf
    ///     evidence a playback check compares against.
    /// </summary>
    /// <param name="track">The clock-free Squad track, under either normalization policy.</param>
    /// <param name="cancellationToken">Cancels the traversal.</param>
    /// <returns>
    ///     The accepted leaves in emission order, each spanning two consecutive emitted keys; empty for a single key. Each
    ///     bound includes the leaf's hardware-estimate term under the Xbox 360 estimate policy.
    /// </returns>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="NotSupportedException">The track is refused, with the same reason <see cref="Analyze" /> reports.</exception>
    /// <exception cref="OperationCanceledException">The traversal was canceled.</exception>
    public static IReadOnlyList<(float Start, float Stop, double ErrorRadians)> Leaves(SceneTransformTrack track,
        CancellationToken cancellationToken = default)
    {
        var leaves = new List<(float Start, float Stop, double ErrorRadians)>();
        _ = Traverse(track, null, null, leaves, cancellationToken);
        return leaves;
    }

    /// <summary>
    ///     Exposes one segment's Euclidean Float32 rounding bound over a parameter interval so a test can compare the
    ///     sampler against the exact-real curve.
    /// </summary>
    /// <param name="track">The clock-free Squad track; its policy selects the normalization.</param>
    /// <param name="segment">The zero-based segment.</param>
    /// <param name="parameterLow">The lower end of the parameter interval, at least zero.</param>
    /// <param name="parameterHigh">The upper end of the parameter interval, at most one; equal ends form the point evaluation.</param>
    /// <param name="roundingUnit">
    ///     The unit roundoff to charge; production certificates use
    ///     <see cref="SceneGamebryoSquadNode.Float32RoundingUnit" />.
    /// </param>
    /// <param name="token">Cancels evaluation.</param>
    /// <returns>The outward Euclidean norm of the four component rounding bounds over the interval.</returns>
    internal static double SegmentRoundingBound(SceneTransformTrack track, int segment, double parameterLow,
        double parameterHigh,
        double roundingUnit, CancellationToken token)
    {
        Require(track);
        if (segment < 0 || segment >= track.Times.Count - 1)
        {
            throw new ArgumentOutOfRangeException(nameof(segment));
        }

        if (!(parameterLow >= 0) || !(parameterHigh <= 1) || !(parameterLow <= parameterHigh))
        {
            throw new ArgumentOutOfRangeException(nameof(parameterLow));
        }

        Span<Node> nodes = stackalloc Node[4];
        SceneGamebryoSquadCurve.Evaluate(track, segment, Node.Enclose(parameterLow, parameterHigh), roundingUnit, nodes,
            token);
        return EuclideanError(nodes);
    }

    /// <summary>
    ///     Exposes one leaf's Xbox 360 hardware-estimate term, over the same parameter enclosure the traversal uses, so a
    ///     test can compare it with a brute-force deviation of the X360 sampler from the center.
    /// </summary>
    /// <param name="track">The clock-free Squad track declaring the Xbox 360 estimate policy.</param>
    /// <param name="segment">The zero-based segment containing the leaf.</param>
    /// <param name="start">The leaf's exact Float32 start time, inside the segment.</param>
    /// <param name="stop">The leaf's exact Float32 stop time, after the start and inside the segment.</param>
    /// <param name="relativeError">
    ///     The estimate's relative error bound E in [0, 1/2]; production uses
    ///     <see cref="Xbox360EstimateRelativeError" />.
    /// </param>
    /// <param name="token">Cancels evaluation.</param>
    /// <returns>The outward term H in radians, or positive infinity when it cannot be established on this leaf.</returns>
    /// <exception cref="ArgumentException">The track does not declare the Xbox 360 estimate policy.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The segment, times or relative error are outside their domains.</exception>
    internal static double LeafEstimateBound(SceneTransformTrack track, int segment, float start, float stop,
        double relativeError,
        CancellationToken token)
    {
        Require(track);
        if (track.GamebryoSquadPolicy != SceneGamebryoSquadPolicy.Xbox360Estimate)
        {
            throw new ArgumentException("The hardware-estimate term applies to the Xbox 360 estimate policy only.",
                nameof(track));
        }

        if (segment < 0 || segment >= track.Times.Count - 1)
        {
            throw new ArgumentOutOfRangeException(nameof(segment));
        }

        if (!(start >= track.Times[segment]) || !(stop <= track.Times[segment + 1]) || !(start < stop))
        {
            throw new ArgumentOutOfRangeException(nameof(start));
        }

        if (!(relativeError >= 0) || !(relativeError <= 0.5))
        {
            throw new ArgumentOutOfRangeException(nameof(relativeError));
        }

        _ = SceneGamebryoSquadCurve.RequireDuration(track, segment, Node.Float32RoundingUnit);
        var domain = LeafDomain(track, segment, start, stop);
        Span<Node> nodes = stackalloc Node[4];
        Span<Node> blend = stackalloc Node[SceneGamebryoSquadCurve.BlendNodeCount];
        _ = SceneGamebryoSquadCurve.Evaluate(track, segment, domain, Node.Float32RoundingUnit, nodes, blend, token);
        return EstimateTerm(track, segment, domain, blend, relativeError, token);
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
        {
            throw new NotSupportedException("Gamebryo Squad segments exceed the supported key-count domain.");
        }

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
            var seed = (previous.Raw, previous.Key,
                Deviation: segment == 0 ? 0d : InternalKeyDeviation(track, segment, token));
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
    /// <param name="startKey">
    ///     The raw sampler output and emitted key at the start time, with the start key's deviation from the exact
    ///     curve: the previous segment's widened point enclosure diameter at u = 1 while the leaf starts at an internal key,
    ///     else zero.
    /// </param>
    /// <param name="floor">The segment's scale-relative projection floor.</param>
    /// <param name="depth">The current subdivision depth.</param>
    /// <param name="output">The common counting or publication sink.</param>
    /// <param name="leaves">Optional sink receiving every accepted leaf.</param>
    /// <param name="certificateNodes">The shared proof-work count.</param>
    /// <param name="token">Cancels each proof node.</param>
    /// <returns>
    ///     The raw sampler output and emitted key at the stop time with deviation zero, because the next leaf of this
    ///     segment starts on the same Float32 path at a parameter inside its own interval.
    /// </returns>
    private static (Quaternion Raw, Quaternion Key, double Deviation) Certify(SceneTransformTrack track, int segment,
        float start, float stop,
        (Quaternion Raw, Quaternion Key, double Deviation) startKey, double floor, int depth,
        SceneGamebryoSquadOutput output,
        List<(float Start, float Stop, double ErrorRadians)>? leaves, ref int certificateNodes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        AdmitNode(ref certificateNodes);
        var (stopRaw, stopKey) = SceneGamebryoSquadCurve.Key(track, stop, token);
        var domain = LeafDomain(track, segment, start, stop);
        var estimated = track.GamebryoSquadPolicy == SceneGamebryoSquadPolicy.Xbox360Estimate;
        Span<Node> nodes = stackalloc Node[4];
        Span<Node> blend = stackalloc Node[SceneGamebryoSquadCurve.BlendNodeCount];
        var discontinuous = SceneGamebryoSquadCurve.Evaluate(track, segment, domain, Node.Float32RoundingUnit, nodes,
            estimated ? blend : Span<Node>.Empty, token);
        var hardware =
            estimated ? EstimateTerm(track, segment, domain, blend, Xbox360EstimateRelativeError, token) : 0d;
        var rounding = EuclideanError(nodes);
        var box = discontinuous ? BoxDiameter(nodes) : 0d;
        var total = Error(nodes, discontinuous, domain, (startKey.Raw, startKey.Key), (stopRaw, stopKey),
            startKey.Deviation, rounding, box, floor, hardware, out var conditioned);
        if (double.IsFinite(total) && total <= AllowedRadians)
        {
            output.MaximumErrorRadians = Math.Max(output.MaximumErrorRadians, total);
            output.MaximumEstimateRadians = Math.Max(output.MaximumEstimateRadians, hardware);
            output.Add(stop, stopKey);
            leaves?.Add((start, stop, total));
            return (stopRaw, stopKey, 0d);
        }

        var middle = (float)(((double)start + stop) / 2);
        var estimateNote = hardware <= AllowedRadians
            ? ""
            : " On the last sub-interval the Xbox 360 hardware-estimate term alone was not within the bound.";
        if (!(middle > start) || !(middle < stop))
        {
            throw new NotSupportedException(
                "Gamebryo Squad conversion cannot prove the 0.1-degree bound within Float32 time resolution." +
                (conditioned ? "" : " On the last sub-interval its normalization was not provably nonzero.") +
                estimateNote);
        }

        if (depth >= MaximumDepth)
        {
            throw new NotSupportedException(
                "Gamebryo Squad conversion cannot prove the 0.1-degree bound within 32 subdivisions." + estimateNote);
        }

        var middleKey = Certify(track, segment, start, middle, startKey, floor, depth + 1, output, leaves,
            ref certificateNodes, token);
        return Certify(track, segment, middle, stop, middleKey, floor, depth + 1, output, leaves, ref certificateNodes,
            token);
    }

    /// <summary>
    ///     Sums the SO(3) error terms of one leaf with outward arithmetic: the five reducible terms and the
    ///     hardware-estimate term.
    /// </summary>
    /// <param name="nodes">The four result nodes over the leaf.</param>
    /// <param name="discontinuous">Whether a FastNormalize threshold straddles the leaf.</param>
    /// <param name="domain">The leaf's parameter enclosure.</param>
    /// <param name="startKey">The raw sampler output and emitted key at the start.</param>
    /// <param name="stopKey">The raw sampler output and emitted key at the stop.</param>
    /// <param name="startDeviation">
    ///     The start key's deviation from the exact curve: the previous segment's widened point enclosure
    ///     diameter at u = 1 for a leaf starting at an internal key, zero within a segment and for the first key.
    /// </param>
    /// <param name="roundingBound">This leaf's Euclidean rounding bound.</param>
    /// <param name="boxDiameter">This leaf's widened value-box diameter, used when a threshold straddles it.</param>
    /// <param name="floor">The segment's projection floor.</param>
    /// <param name="estimate">
    ///     The leaf's Xbox 360 hardware-estimate term (6), zero for the PC Float32 policy, whose total is then
    ///     the five-term sum unchanged; positive infinity when it could not be established.
    /// </param>
    /// <param name="conditioned">Whether the projection floor was proved; an unproved floor yields an infinite term.</param>
    /// <returns>The outward total, or positive infinity when a term cannot be established on this leaf.</returns>
    private static double Error(ReadOnlySpan<Node> nodes, bool discontinuous, Bound domain,
        (Quaternion Raw, Quaternion Key) startKey,
        (Quaternion Raw, Quaternion Key) stopKey, double startDeviation, double roundingBound, double boxDiameter,
        double floor,
        double estimate, out bool conditioned)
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
        if (startDeviation > 0)
        {
            projection = (Bound.Exact(projection) - Bound.Exact(startDeviation)).Low;
        }

        if (!(projection > floor))
        {
            return double.PositiveInfinity;
        }

        conditioned = true;
        var two = Bound.Exact(2);
        var p = Bound.Exact(projection);

        // 1. Curve to chord: interval Taylor remainder on a settled leaf, the widened value box across a threshold jump.
        Bound deviation;
        if (discontinuous)
        {
            deviation = Bound.Exact(boxDiameter);
        }
        else
        {
            var sum = Bound.Exact(0);
            for (var c = 0; c < 4; c++)
            {
                sum += Bound.Exact(nodes[c].Second.Magnitude()).Square();
            }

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

        var n0 = Norm(raw[..4]);
        var n1 = Norm(raw[4..]);
        Span<Bound> unit = stackalloc Bound[8];
        Normalize(raw[..4], unit[..4]);
        Normalize(raw[4..], unit[4..]);
        Span<Bound> rounded = stackalloc Bound[8];
        QuaternionIntervals(startKey.Key, rounded[..4]);
        QuaternionIntervals(stopKey.Key, rounded[4..]);
        var tangent = HalfAngleTangent(rounded[..4], rounded[4..]);
        if (!double.IsFinite(tangent))
        {
            return double.PositiveInfinity;
        }

        var magnitudeDifference = Bound.Exact((n1 - n0).Magnitude());
        var chordWeight = Bound.Exact(tangent) * magnitudeDifference / Bound.Exact(Math.Min(n0.Low, n1.Low));

        // 4. Float32 rounding of the emitted keys against the exact normalized sampler directions.
        var directionError = Math.Max(DifferenceNorm(unit[..4], rounded[..4]).High,
            DifferenceNorm(unit[4..], rounded[4..]).High);
        var unitMinimum = Math.Min(ProjectionMinimum(unit, reference), ProjectionMinimum(rounded, reference));
        if (!(unitMinimum > 0))
        {
            return double.PositiveInfinity;
        }

        var keyRounding = two * Bound.Exact(directionError) / Bound.Exact(unitMinimum);

        // 5. Normalized lerp against slerp between the emitted keys (the glTF player's slerp; Blender plays the nlerp itself).
        var t = Bound.Exact(tangent);
        var nlerpToSlerp = two * t * t * t;

        // 6. The Xbox 360 hardware estimate's reach from the unit-normalization center; zero for the PC policy.
        if (!(estimate <= double.MaxValue))
        {
            return double.PositiveInfinity;
        }

        return LeafTotal(curveToChord + samplerRounding + chordWeight + keyRounding + nlerpToSlerp, estimate);
    }

    /// <summary>Adds the hardware-estimate term (6) to the outward sum of terms (1) to (5), only when there is a term.</summary>
    /// <param name="reducible">The outward sum of terms (1) to (5).</param>
    /// <param name="estimate">The finite, nonnegative term (6); zero for the PC Float32 policy.</param>
    /// <returns>
    ///     The leaf total's upper end. With no term it is exactly the upper end of <paramref name="reducible" />: an outward
    ///     addition of an exact zero would still step the upper end up one ulp, which would move every PC leaf total, and so
    ///     the
    ///     PC rows' observed error, off the bits the five-term certificate published before the Xbox 360 term existed.
    /// </returns>
    internal static double LeafTotal(Bound reducible, double estimate)
    {
        return estimate == 0 ? reducible.High : (reducible + Bound.Exact(estimate)).High;
    }

    /// <summary>
    ///     Bounds term (6): the SO(3) angle between the Xbox 360 sampler, for every estimate error within the relative bound,
    ///     and the unit-normalization center over one leaf, by the mean-value form in the class remarks.
    /// </summary>
    /// <param name="track">The validated Xbox 360 estimate track.</param>
    /// <param name="segment">The segment containing the leaf.</param>
    /// <param name="domain">The leaf's outward parameter enclosure.</param>
    /// <param name="blend">The leaf's outer-blend nodes from <c>SceneGamebryoSquadCurve.Evaluate</c>: A, then B.</param>
    /// <param name="relativeError">The estimate's relative error bound E, in [0, 1/2].</param>
    /// <param name="token">Cancels the midpoint evaluation.</param>
    /// <returns>
    ///     The outward term H in radians, or positive infinity when the lower dot bound is not provably above
    ///     <c>-1 + 2^-20</c> or an enclosure is unbounded.
    /// </returns>
    /// <remarks>
    ///     The outer weight <c>w = 2u(1 - u)</c> is enclosed from the parameter range directly (it rises to 1/2 at u = 1/2 and
    ///     falls after), and the counter-warp <c>t = CW(w, d)</c> from w and the dot product by monotonicity (it rises with w
    ///     and falls
    ///     with d for w in [0, 1/2]), both tighter than the interval nodes, whose dependency widens them on a wide leaf.
    /// </remarks>
    private static double EstimateTerm(SceneTransformTrack track, int segment, Bound domain, ReadOnlySpan<Node> blend,
        double relativeError, CancellationToken token)
    {
        // The exact parameter of a leaf lies in [0, 1]; the outward enclosure may exceed it by rounding only.
        var low = Math.Max(0, domain.Low);
        var high = Math.Min(1, domain.High);
        if (!(low <= high))
        {
            return double.PositiveInfinity;
        }

        var middle = low + (high - low) / 2;
        Span<Node> pointResult = stackalloc Node[4];
        Span<Node> point = stackalloc Node[SceneGamebryoSquadCurve.BlendNodeCount];
        _ = SceneGamebryoSquadCurve.Evaluate(track, segment, Bound.Exact(middle), Node.Float32RoundingUnit, pointResult,
            point, token);
        var offset = Node.Enclose((Bound.Exact(low) - Bound.Exact(middle)).Low,
            (Bound.Exact(high) - Bound.Exact(middle)).High);

        // Theta: A and B are exactly unit, so A . B = 1 - |A - B|^2 / 2. |A - B| takes, per component, the smaller of the
        // direct enclosure and the centered form D(m) + D'(xi)(u - m), which stays tight where A and B move together.
        var dot = Bound.Exact(0);
        var chordSquared = Bound.Exact(0);
        for (var c = 0; c < 4; c++)
        {
            dot += blend[c].Value * blend[4 + c].Value;
            var direct = (blend[c].Value - blend[4 + c].Value).Magnitude();
            var centered = (point[c].Value - point[4 + c].Value + (blend[c].First - blend[4 + c].First) * offset)
                .Magnitude();
            chordSquared += Bound.Exact(Smaller(direct, centered)).Square();
        }

        var chord = chordSquared.Sqrt().High;
        var one = Bound.Exact(1);
        var cosineLow = Math.Max(-1, Larger(dot.Low, (one - Bound.Exact(chord).Square() * Bound.Exact(0.5)).Low));
        var cosineHigh = Math.Min(1, dot.High);
        if (!(cosineLow > -1 + EstimateDotMargin) || !(cosineLow <= cosineHigh))
        {
            return double.PositiveInfinity;
        }

        var cosineMagnitude = Math.Max(Math.Abs(cosineLow), Math.Abs(cosineHigh));

        // tan(theta/2) from the lower dot bound, or from the chord (sin(theta/2) = |A - B| / 2), whichever is smaller.
        var halfChord = Bound.Exact(chord) * Bound.Exact(0.5);
        var halfCosine = (one - halfChord.Square()).Sqrt();
        var tangent = Smaller(((one - Bound.Exact(cosineLow)) / (one + Bound.Exact(cosineLow))).Sqrt().High,
            halfCosine.Low > 0 ? (halfChord / halfCosine).High : double.PositiveInfinity);
        // sin(theta) <= |A - B|, and from the dot enclosure it peaks at the dot nearest zero.
        var nearestZero = cosineLow > 0 ? cosineLow : cosineHigh < 0 ? -cosineHigh : 0;
        var sine = Smaller(Math.Min(1, (one - Bound.Exact(nearestZero).Square()).Sqrt().High), chord);

        // The outer weight over the leaf and the counter-warp's dot sensitivity |dCW/dd| over d~ in [(1 - E)^2, (1 + E)^2] d.
        var weightLow = Math.Max(0, Math.Min(Weight(low).Low, Weight(high).Low));
        var weightHigh = low <= 0.5 && high >= 0.5 ? 0.5 : Math.Min(0.5, Math.Max(Weight(low).High, Weight(high).High));
        var coefficient = Math.Max(Coefficient(weightLow).High, Coefficient(weightHigh).High);
        if (weightLow <= StationaryWeightHigh && weightHigh >= StationaryWeightLow)
        {
            coefficient = Math.Max(coefficient, CoefficientMaximum);
        }

        var e = Bound.Exact(relativeError);
        var scale = Node.Enclose((one - e).Square().Low, (one + e).Square().High);
        var perturbed = Node.Enclose(cosineLow, cosineHigh) * scale;
        var attenuation = (one - Bound.Exact(SceneGamebryoSquadCurve.DotWeight) * perturbed).Magnitude();
        var sensitivity = Bound.Exact(2) * Bound.Exact(SceneGamebryoSquadCurve.CorrectionScale) *
                          Bound.Exact(SceneGamebryoSquadCurve.DotWeight) * Bound.Exact(attenuation) *
                          Bound.Exact(coefficient);
        var dotShift = ((one + e).Square() - one) * Bound.Exact(cosineMagnitude);
        var warpShift = sensitivity * dotShift;

        // |r|^2 = 1 - 2 t (1 - t)(1 - d) over every t between t and t', which lie in [0, CW(w_max, d_min) + shift] within [0, 1/2].
        var warpHigh = Math.Min(0.5, (Bound.Exact(Warp(weightHigh, cosineLow).High) + warpShift).High);
        var spread = Math.Min(0.25, (Bound.Exact(warpHigh) * (one - Bound.Exact(warpHigh))).High);
        var radius = (one - Bound.Exact(2) * Bound.Exact(spread) * (one - Bound.Exact(cosineLow))).Low;
        if (!(radius > 0))
        {
            return double.PositiveInfinity;
        }

        var turnRate = Bound.Exact(sine) / Bound.Exact(radius);

        // ln((1 + E)/(1 - E)) = 2 atanh(E) <= 2E + E^3 for E <= 1/2.
        var logRatio = Bound.Exact(2) * e + e * e * e;
        var term = (Bound.Exact(tangent) * logRatio + Bound.Exact(2) * turnRate * warpShift).High;
        return double.IsFinite(term) ? term : double.PositiveInfinity;
    }

    /// <summary>Encloses the outer weight <c>2u(1 - u)</c> at one parameter.</summary>
    /// <param name="u">The parameter.</param>
    /// <returns>The outward enclosure.</returns>
    private static Bound Weight(double u)
    {
        return Bound.Exact(2) * Bound.Exact(u) * (Bound.Exact(1) - Bound.Exact(u));
    }

    /// <summary>Encloses the counter-warp's correction coefficient <c>w (1 - w)(1 - 2w)</c>, its derivative with respect to k.</summary>
    /// <param name="w">The outer weight.</param>
    /// <returns>The outward enclosure.</returns>
    private static Bound Coefficient(double w)
    {
        return Bound.Exact(w) * (Bound.Exact(1) - Bound.Exact(w)) * (Bound.Exact(1) - Bound.Exact(2) * Bound.Exact(w));
    }

    /// <summary>Encloses the exact counter-warp <c>CW(w, d) = w + k w (1 - w)(1 - 2w)</c>, <c>k = SLOPE (1 - ATTEN d)^2</c>.</summary>
    /// <param name="w">The outer weight.</param>
    /// <param name="d">The dot product.</param>
    /// <returns>The outward enclosure.</returns>
    private static Bound Warp(double w, double d)
    {
        var attenuation = Bound.Exact(1) - Bound.Exact(SceneGamebryoSquadCurve.DotWeight) * Bound.Exact(d);
        return Bound.Exact(w) + Bound.Exact(SceneGamebryoSquadCurve.CorrectionScale) * attenuation.Square() *
            Coefficient(w);
    }

    /// <summary>Takes the smaller of two upper bounds, ignoring one that is not a number.</summary>
    /// <param name="a">The first bound.</param>
    /// <param name="b">The second bound.</param>
    /// <returns>The smaller valid bound.</returns>
    private static double Smaller(double a, double b)
    {
        return double.IsNaN(a) ? b : double.IsNaN(b) ? a : Math.Min(a, b);
    }

    /// <summary>Takes the larger of two lower bounds, ignoring one that is not a number.</summary>
    /// <param name="a">The first bound.</param>
    /// <param name="b">The second bound.</param>
    /// <returns>The larger valid bound.</returns>
    private static double Larger(double a, double b)
    {
        return double.IsNaN(a) ? b : double.IsNaN(b) ? a : Math.Max(a, b);
    }

    /// <summary>Encloses a leaf's exact parameter interval from its exact Float32 times.</summary>
    /// <param name="track">The validated source track.</param>
    /// <param name="segment">The segment containing the leaf.</param>
    /// <param name="start">The leaf's exact Float32 start time.</param>
    /// <param name="stop">The leaf's exact Float32 stop time.</param>
    /// <returns>The outward enclosure of the leaf's parameters.</returns>
    private static Bound LeafDomain(SceneTransformTrack track, int segment, float start, float stop)
    {
        var origin = Bound.Exact(track.Times[segment]);
        var duration = Bound.Exact(track.Times[segment + 1]) - origin;
        var lower = (Bound.Exact(start) - origin) / duration;
        var upper = (Bound.Exact(stop) - origin) / duration;
        return Node.Enclose(Math.Min(lower.Low, upper.Low), Math.Max(lower.High, upper.High));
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
        if (!(minimum > 0))
        {
            throw new NotSupportedException("Gamebryo Squad normalization is not provably nonzero.");
        }

        var error = (Bound.Exact(2) * DifferenceNorm(unit, rounded) / Bound.Exact(minimum)).High;
        if (!double.IsFinite(error) || error > AllowedRadians)
        {
            throw new NotSupportedException(
                "Gamebryo Squad Float32 normalization exceeds the certified 0.1-degree bound.");
        }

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
            for (var c = 0; c < 4; c++)
            {
                vector[c] = Bound.Exact(track.Values[segment * 12 + quaternion * 4 + c]);
            }

            scale = Math.Max(scale, Norm(vector).High);
        }

        if (!(scale > 0) || !double.IsFinite(scale))
        {
            throw new NotSupportedException("A Gamebryo Squad segment has no finite nonzero source-quaternion scale.");
        }

        return (Bound.Exact(scale) * Bound.Exact(RelativeNormFloor)).High;
    }

    /// <summary>Takes the outward Euclidean norm of the four component rounding bounds.</summary>
    /// <param name="nodes">The four result nodes.</param>
    /// <returns>The outward norm of their rounding bounds.</returns>
    private static double EuclideanError(ReadOnlySpan<Node> nodes)
    {
        var sum = Bound.Exact(0);
        for (var c = 0; c < 4; c++)
        {
            sum += Bound.Exact(nodes[c].Error).Square();
        }

        return sum.Sqrt().High;
    }

    /// <summary>Takes the outward diameter of the value box widened by each component's rounding bound on both sides.</summary>
    /// <param name="nodes">The four result nodes.</param>
    /// <returns>The outward diameter of the widened box.</returns>
    /// <remarks>
    ///     Every exact value of every straddled branch, the sampler's Float32 value and the chord between two points of the
    ///     box lie in this box, so its diameter bounds their mutual distances regardless of a threshold jump inside the leaf.
    /// </remarks>
    private static double BoxDiameter(ReadOnlySpan<Node> nodes)
    {
        var two = Bound.Exact(2);
        var sum = Bound.Exact(0);
        for (var c = 0; c < 4; c++)
        {
            sum += (Bound.Exact(nodes[c].Value.High) - Bound.Exact(nodes[c].Value.Low) +
                    two * Bound.Exact(nodes[c].Error)).Square();
        }

        return sum.Sqrt().High;
    }

    /// <summary>Bounds the deviation of the internal key that starts a segment from the exact curve there.</summary>
    /// <param name="track">The validated source track.</param>
    /// <param name="segment">
    ///     A segment index of at least one, whose start key the previous segment's path produced at amount
    ///     one.
    /// </param>
    /// <param name="token">Cancels the point evaluation.</param>
    /// <returns>
    ///     The widened diameter of the previous segment's point enclosure at u = 1: the sampler's value at amount exactly one
    ///     lies within that evaluation's rounding bound of an exact branch value inside the enclosure, and the exact curve of
    ///     this
    ///     segment at u = 0 is the same exact value, so the diameter bounds their distance whether or not a threshold
    ///     straddles the point.
    /// </returns>
    private static double InternalKeyDeviation(SceneTransformTrack track, int segment, CancellationToken token)
    {
        Span<Node> point = stackalloc Node[4];
        _ = SceneGamebryoSquadCurve.Evaluate(track, segment - 1, Node.Enclose(1, 1), Node.Float32RoundingUnit, point,
            token);
        return BoxDiameter(point);
    }

    /// <summary>Refuses everything the certificate does not cover before any proof work.</summary>
    /// <param name="track">The source track.</param>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="NotSupportedException">
    ///     The track is clocked, not a keyed Squad rotation with complete triples, declares
    ///     no known normalization policy, or has nonfinite or nonincreasing times.
    /// </exception>
    private static void Require(SceneTransformTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.Clock is not null || track.State != SceneAnimationChannelState.Keyed ||
            track.Property != SceneTransformProperty.Rotation ||
            track.Interpolation != SceneInterpolation.GamebryoSquad ||
            track.Times.Count < 1 || (long)track.Times.Count * 12 != track.Values.Count)
        {
            throw new NotSupportedException(
                "Gamebryo Squad GLB conversion requires a clock-free keyed rotation with complete quaternion triples.");
        }

        if (track.GamebryoSquadPolicy is not (SceneGamebryoSquadPolicy.PcFloat32
            or SceneGamebryoSquadPolicy.Xbox360Estimate))
        {
            throw new NotSupportedException(
                "Gamebryo Squad conversion requires an explicit known nested normalization policy.");
        }

        for (var key = 0; key < track.Times.Count; key++)
        {
            if (!float.IsFinite(track.Times[key]) || (key > 0 && !(track.Times[key] > track.Times[key - 1])))
            {
                throw new NotSupportedException(
                    "Gamebryo Squad GLB conversion requires finite strictly increasing Float32 key times.");
            }
        }
    }

    /// <summary>Bounds total proof work independently of recursive depth and the eventual emitted-key count.</summary>
    /// <param name="count">The shared proof-node count, incremented once per node.</param>
    /// <exception cref="NotSupportedException">The proof-node budget is exhausted.</exception>
    private static void AdmitNode(ref int count)
    {
        if (++count > MaximumCertificateNodes)
        {
            throw new NotSupportedException("Gamebryo Squad certification exceeds 4,194,304 subdivision nodes.");
        }
    }

    /// <summary>Reads one X, Y, Z or W component by ordinal.</summary>
    /// <param name="quaternion">The quaternion.</param>
    /// <param name="index">The component ordinal, 0 to 3.</param>
    /// <returns>The component.</returns>
    private static float Component(Quaternion quaternion, int index)
    {
        return index switch
        {
            0 => quaternion.X,
            1 => quaternion.Y,
            2 => quaternion.Z,
            _ => quaternion.W
        };
    }
}
