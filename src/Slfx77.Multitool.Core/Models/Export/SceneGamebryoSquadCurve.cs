// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneGamebryoSquadNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Composes the Gamebryo Squad sampler's exact operation order over interval Taylor nodes for one segment and one
///     parameter interval.
/// </summary>
/// <remarks>
///     The composition mirrors <see cref="SceneGamebryoSquad" /> operation for operation: three counter-warped
///     interpolations, each followed by the policy's normalization, with the outer weight <c>(2u)(1-u)</c>. The PC Float32
///     policy
///     normalizes with the Blow FastNormalize; the Xbox 360 estimate policy with the unit-normalization center
///     <c>1f / MathF.Sqrt(s)</c>, a smooth reciprocal-square-root node charged two correctly rounded operations
///     (<see cref="SceneGamebryoSquadNode.ReciprocalSquareRoot" />). Constants are the sampler's Float32 literals at their
///     exact
///     double values. Every Float32 branch (the half-segment reflection and the two Blow normalization thresholds) is
///     decided on
///     the Float32-inclusive enclosure of its tested quantity; a straddled branch encloses both outcomes. Only a straddled
///     normalization threshold is reported as a discontinuity, because the two reflection branches are one cubic in exact
///     arithmetic and only their Float32 rounding differs; the center has no thresholds and never reports one. With a
///     point
///     interval the nodes reproduce the exact-real curve; with a wider interval they enclose the curve, its parameter
///     derivatives and the sampler's Float32 deviation.
/// </remarks>
internal static class SceneGamebryoSquadCurve
{
    /// <summary>
    ///     The number of outer-blend nodes the blend overload of Evaluate hands back: the four normalized inner endpoint
    ///     components, then the four normalized inner control components.
    /// </summary>
    internal const int BlendNodeCount = 8;

    private const double Half = 0.5;

    /// <summary>The counter-warp's dot weight, the sampler's Float32 literal 0.8227969f at its exact double value.</summary>
    internal static readonly double DotWeight = 0.8227969f;

    /// <summary>The counter-warp's correction scale, the sampler's Float32 literal 0.5854922f at its exact double value.</summary>
    internal static readonly double CorrectionScale = 0.5854922f;

    private static readonly double StepCenter = 0.9590659737586975f;
    private static readonly double StepSlope = -0.5325155854225159f;
    private static readonly double StepOffset = 1.0214351415634155f;
    private static readonly double FirstThreshold = 0.9152119755744934f;
    private static readonly double SecondThreshold = 0.6521196961402893f;

    /// <summary>Encloses the sampler's final quaternion over a parameter interval of one segment.</summary>
    /// <param name="track">A validated clock-free Squad track; its policy selects the normalization.</param>
    /// <param name="segment">The zero-based segment whose keys and inner points are read.</param>
    /// <param name="domain">The exact-real parameter interval, a subset of [0, 1] up to outward rounding.</param>
    /// <param name="roundingUnit">The Float32 unit roundoff charged per operation.</param>
    /// <param name="result">Receives the four X, Y, Z, W result nodes.</param>
    /// <param name="token">Cancels between the nested interpolations.</param>
    /// <returns>True when any Float32 branch could not be settled over the interval, so the enclosure spans a jump.</returns>
    /// <exception cref="NotSupportedException">The segment duration is not provably positive under Float32 rounding.</exception>
    internal static bool Evaluate(SceneTransformTrack track, int segment, Bound domain, double roundingUnit,
        Span<Node> result, CancellationToken token)
    {
        return Evaluate(track, segment, domain, roundingUnit, result, Span<Node>.Empty, token);
    }

    /// <summary>Encloses the sampler's final quaternion and, on request, the inputs of its outer blend.</summary>
    /// <param name="track">A validated clock-free Squad track; its policy selects the normalization.</param>
    /// <param name="segment">The zero-based segment whose keys and inner points are read.</param>
    /// <param name="domain">The exact-real parameter interval, a subset of [0, 1] up to outward rounding.</param>
    /// <param name="roundingUnit">The Float32 unit roundoff charged per operation.</param>
    /// <param name="result">Receives the four X, Y, Z, W result nodes.</param>
    /// <param name="blend">
    ///     Empty, or at least <see cref="BlendNodeCount" /> nodes receiving the two inputs of the outer blend: the
    ///     normalized inner endpoint result A (X, Y, Z, W), then the normalized inner control result B (X, Y, Z, W). Under the
    ///     Xbox
    ///     360 estimate policy A and B are exactly unit in exact arithmetic, which the estimate term relies on.
    /// </param>
    /// <param name="token">Cancels between the nested interpolations.</param>
    /// <returns>True when any Float32 branch could not be settled over the interval, so the enclosure spans a jump.</returns>
    /// <exception cref="NotSupportedException">The segment duration is not provably positive under Float32 rounding.</exception>
    internal static bool Evaluate(SceneTransformTrack track, int segment, Bound domain, double roundingUnit,
        Span<Node> result, Span<Node> blend, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var center = track.GamebryoSquadPolicy == SceneGamebryoSquadPolicy.Xbox360Estimate;
        var parameter = Node.Parameter(domain, ParameterError(track, segment, domain, roundingUnit));
        Span<Node> source = stackalloc Node[24];
        for (var index = 0; index < 24; index++)
        {
            source[index] = Node.Constant(track.Values[segment * 12 + index]);
        }

        Span<Node> endpoints = stackalloc Node[4];
        Span<Node> controls = stackalloc Node[4];
        // Inner endpoints: key i to key i + 1. Inner controls: outgoing of key i to incoming of key i + 1.
        var discontinuous = Interpolate(source.Slice(4, 4), source.Slice(16, 4), parameter, roundingUnit, center,
            endpoints);
        token.ThrowIfCancellationRequested();
        discontinuous |= Interpolate(source.Slice(8, 4), source.Slice(12, 4), parameter, roundingUnit, center,
            controls);
        token.ThrowIfCancellationRequested();
        var weight = Node.Constant(2).Multiply(parameter, roundingUnit)
            .Multiply(Node.Constant(1).Subtract(parameter, roundingUnit), roundingUnit);
        discontinuous |= Interpolate(endpoints, controls, weight, roundingUnit, center, result);
        if (blend.Length >= BlendNodeCount)
        {
            endpoints.CopyTo(blend);
            controls.CopyTo(blend[4..]);
        }

        return discontinuous;
    }

    /// <summary>Emits the raw Float32 sampler output at an exact time and its normalized Float32 key.</summary>
    /// <param name="track">The validated clock-free Squad track.</param>
    /// <param name="seconds">An exact Float32 source time; an internal key time samples the preceding segment.</param>
    /// <param name="token">Cancels the sampler.</param>
    /// <returns>The sampler's raw quaternion and its double-normalized components rounded to Float32.</returns>
    internal static (Quaternion Raw, Quaternion Key) Key(SceneTransformTrack track, float seconds,
        CancellationToken token)
    {
        var raw = SceneGamebryoSquad.Sample(track, seconds, token);
        Span<Bound> exact = stackalloc Bound[4];
        exact[0] = Bound.Exact(raw.X);
        exact[1] = Bound.Exact(raw.Y);
        exact[2] = Bound.Exact(raw.Z);
        exact[3] = Bound.Exact(raw.W);
        return (raw, SceneQuaternionGeometry.RoundQuaternion(exact));
    }

    /// <summary>Proves a segment's Float32 duration positive after its own rounding, refusing the segment otherwise.</summary>
    /// <param name="track">The track whose exact Float32 key times bound the segment.</param>
    /// <param name="segment">The segment index.</param>
    /// <param name="roundingUnit">The Float32 unit roundoff.</param>
    /// <returns>The outward enclosure of the exact duration and of the duration less its rounding bound.</returns>
    /// <exception cref="NotSupportedException">The rounded duration is not provably positive.</exception>
    /// <remarks>
    ///     The duration is enclosed by interval subtraction of the two exact Float32 times: a double difference of two
    ///     floats is exact only while their exponents differ by at most 29, and the enclosure needs no such condition.
    /// </remarks>
    internal static (Bound Duration, Bound Denominator) RequireDuration(SceneTransformTrack track, int segment,
        double roundingUnit)
    {
        var duration = Bound.Exact(track.Times[segment + 1]) - Bound.Exact(track.Times[segment]);
        var durationError = Node.Rounding(duration, 0, roundingUnit);
        var denominator = duration - Bound.Exact(durationError);
        if (!(denominator.Low > 0))
        {
            throw new NotSupportedException(
                "A Gamebryo Squad segment duration is not provably positive under Float32 rounding.");
        }

        return (duration, denominator);
    }

    /// <summary>Bounds the sampler's three-rounding Float32 parameter against the exact parameter over the interval.</summary>
    /// <param name="track">The track whose exact Float32 key times bound the segment.</param>
    /// <param name="segment">The segment index.</param>
    /// <param name="domain">The exact parameter interval.</param>
    /// <param name="roundingUnit">The Float32 unit roundoff.</param>
    /// <returns>
    ///     The numerator rounding, the duration rounding through the quotient, and the rounding of the quotient itself,
    ///     which is charged on the Float32 quotient's own magnitude: the exact-real quotient of the two rounded operands lies
    ///     within
    ///     the quotient error of the parameter interval, so its rounding is <c>rho(U, quotientError)</c>, not <c>rho(U, 0)</c>
    ///     .
    /// </returns>
    /// <exception cref="NotSupportedException">The rounded duration is not provably positive.</exception>
    private static double ParameterError(SceneTransformTrack track, int segment, Bound domain, double roundingUnit)
    {
        var (duration, denominator) = RequireDuration(track, segment, roundingUnit);
        var numeratorError = Node.Rounding(domain * duration, 0, roundingUnit);
        var durationError = Node.Rounding(duration, 0, roundingUnit);
        var quotient = (Bound.Exact(numeratorError) + Bound.Exact(domain.Magnitude()) * Bound.Exact(durationError)) /
                       denominator;
        return (quotient + Bound.Exact(Node.Rounding(domain, quotient.High, roundingUnit))).High;
    }

    /// <summary>Encloses one counter-warped component interpolation followed by the policy's normalization.</summary>
    /// <param name="first">The first quaternion's X, Y, Z, W nodes, retaining source sign and amplitude.</param>
    /// <param name="second">The second quaternion's nodes without any shortest-path flip.</param>
    /// <param name="amount">The Float32 segment fraction or outer weight node.</param>
    /// <param name="roundingUnit">The Float32 unit roundoff.</param>
    /// <param name="center">True for the Xbox 360 unit-normalization center, false for the PC Blow FastNormalize.</param>
    /// <param name="result">Receives the four normalized result nodes.</param>
    /// <returns>True when a normalization threshold branch straddles over the interval; always false for the center.</returns>
    /// <remarks>
    ///     A straddled reflection is not a discontinuity. Both reflection branches evaluate the same cubic
    ///     <c>(1+k)x - 3k x^2 + 2k x^3</c> in exact arithmetic, because that cubic satisfies <c>f(x) + f(1-x) = 1</c>; each
    ///     branch's nodes are therefore a valid enclosure of one smooth function's value, first and second derivative over the
    ///     interval, and the hull of two valid enclosures of the same function is again a valid enclosure of it. Only the
    ///     Float32
    ///     rounding differs by branch, which the hull's larger rounding bound covers. Treating the reflection as a jump would
    ///     spend
    ///     a third of every track's keys on the box path around u = 0.5 for nothing.
    /// </remarks>
    private static bool Interpolate(ReadOnlySpan<Node> first, ReadOnlySpan<Node> second, Node amount,
        double roundingUnit, bool center,
        Span<Node> result)
    {
        var one = Node.Constant(1);
        // The sampler's interpolation dot order is W, X, Y, Z.
        var dot = first[3].Multiply(second[3], roundingUnit)
            .Add(first[0].Multiply(second[0], roundingUnit), roundingUnit)
            .Add(first[1].Multiply(second[1], roundingUnit), roundingUnit)
            .Add(first[2].Multiply(second[2], roundingUnit), roundingUnit);
        var attenuation = one.Subtract(Node.Constant(DotWeight).Multiply(dot, roundingUnit), roundingUnit);
        var correction = Node.Constant(CorrectionScale)
            .Multiply(attenuation.Multiply(attenuation, roundingUnit), roundingUnit);
        var discontinuous = false;
        Node warp;
        if (amount.HighInclusive <= Half)
        {
            warp = CounterWarp(amount, correction, roundingUnit);
        }
        else if (amount.LowInclusive > Half)
        {
            warp = one.Subtract(CounterWarp(one.Subtract(amount, roundingUnit), correction, roundingUnit),
                roundingUnit);
        }
        else
        {
            warp = Node.Hull(CounterWarp(amount, correction, roundingUnit),
                one.Subtract(CounterWarp(one.Subtract(amount, roundingUnit), correction, roundingUnit), roundingUnit));
        }

        Span<Node> value = stackalloc Node[4];
        for (var c = 0; c < 4; c++)
        {
            value[c] = first[c].Add(warp.Multiply(second[c].Subtract(first[c], roundingUnit), roundingUnit),
                roundingUnit);
        }

        var squared = value[0].Multiply(value[0], roundingUnit)
            .Add(value[1].Multiply(value[1], roundingUnit), roundingUnit)
            .Add(value[2].Multiply(value[2], roundingUnit), roundingUnit)
            .Add(value[3].Multiply(value[3], roundingUnit), roundingUnit);
        var factor = center
            ? squared.ReciprocalSquareRoot(roundingUnit)
            : Factor(squared, roundingUnit, ref discontinuous);
        for (var c = 0; c < 4; c++)
        {
            result[c] = value[c].Multiply(factor, roundingUnit);
        }

        return discontinuous;
    }

    /// <summary>Encloses the first-half counter-warp <c>x * (k + (1 + (k*x) * ((x + x) - 3)))</c> in the sampler's grouping.</summary>
    /// <param name="amount">The interpolation fraction node.</param>
    /// <param name="correction">The counter-warp correction node <c>k</c>.</param>
    /// <param name="roundingUnit">The Float32 unit roundoff.</param>
    /// <returns>The warped fraction node.</returns>
    private static Node CounterWarp(Node amount, Node correction, double roundingUnit)
    {
        var product = correction.Multiply(amount, roundingUnit);
        var doubled = amount.Add(amount, roundingUnit);
        var shifted = doubled.Subtract(Node.Constant(3), roundingUnit);
        var inner = Node.Constant(1).Add(product.Multiply(shifted, roundingUnit), roundingUnit);
        return amount.Multiply(correction.Add(inner, roundingUnit), roundingUnit);
    }

    /// <summary>Encloses the Blow reciprocal-length factor with its zero, one or two threshold-gated refinements.</summary>
    /// <param name="squared">The squared-length node.</param>
    /// <param name="roundingUnit">The Float32 unit roundoff.</param>
    /// <param name="discontinuous">Set when a threshold straddles over the interval.</param>
    /// <returns>The factor node, or the hull over every reachable refinement count.</returns>
    private static Node Factor(Node squared, double roundingUnit, ref bool discontinuous)
    {
        var initial = Step(squared, roundingUnit);
        if (squared.LowInclusive > FirstThreshold)
        {
            return initial;
        }

        if (squared.HighInclusive <= FirstThreshold)
        {
            return SecondRefinement(Refine(initial, squared, roundingUnit), squared, roundingUnit, ref discontinuous);
        }

        discontinuous = true;
        return Node.Hull(initial,
            SecondRefinement(Refine(initial, squared, roundingUnit), squared, roundingUnit, ref discontinuous));
    }

    /// <summary>Applies the second threshold to an already refined factor.</summary>
    /// <param name="refined">The factor after one refinement.</param>
    /// <param name="squared">The squared-length node.</param>
    /// <param name="roundingUnit">The Float32 unit roundoff.</param>
    /// <param name="discontinuous">Set when the second threshold straddles over the interval.</param>
    /// <returns>The refined factor, its second refinement, or the hull of both.</returns>
    private static Node SecondRefinement(Node refined, Node squared, double roundingUnit, ref bool discontinuous)
    {
        if (squared.LowInclusive > SecondThreshold)
        {
            return refined;
        }

        if (squared.HighInclusive <= SecondThreshold)
        {
            return Refine(refined, squared, roundingUnit);
        }

        discontinuous = true;
        return Node.Hull(refined, Refine(refined, squared, roundingUnit));
    }

    /// <summary>Encloses one refinement <c>f * Step((f*f)*s)</c>.</summary>
    /// <param name="factor">The factor node <c>f</c>.</param>
    /// <param name="squared">The squared-length node <c>s</c>.</param>
    /// <param name="roundingUnit">The Float32 unit roundoff.</param>
    /// <returns>The refined factor node.</returns>
    private static Node Refine(Node factor, Node squared, double roundingUnit)
    {
        return factor.Multiply(
            Step(factor.Multiply(factor, roundingUnit).Multiply(squared, roundingUnit), roundingUnit), roundingUnit);
    }

    /// <summary>Encloses the initialized Blow step <c>((y - N) * F) + A</c> in the sampler's grouping.</summary>
    /// <param name="squared">The squared-length node <c>y</c>.</param>
    /// <param name="roundingUnit">The Float32 unit roundoff.</param>
    /// <returns>The step node.</returns>
    private static Node Step(Node squared, double roundingUnit)
    {
        return squared.Subtract(Node.Constant(StepCenter), roundingUnit)
            .Multiply(Node.Constant(StepSlope), roundingUnit)
            .Add(Node.Constant(StepOffset), roundingUnit);
    }
}
