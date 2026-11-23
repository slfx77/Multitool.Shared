// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2ImageRefinement;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains component and squared-norm correlation in an admitted native polynomial pose finalizer.</summary>
/// <remarks>
///     The complete original source-domain proof and stable contribution sign must already be admitted.
///     This optional image encloses each exact-real component times the native factor polynomial by a multivariate
///     mean-value form over the entire raw quaternion box. A separate graph charges the original ordered native
///     arithmetic and stores. It assumes no curve or time correlation and changes no source values or derivatives.
///     Factor-error refinement visits at most 256 complete stored norms; total work is O(K) for K at most 256,
///     with O(1) scratch and optional immutable raw-box/basis-error evidence. No new tolerance or source-work
///     allowance is introduced. Optional separated point errors repeat only the fixed-size component and SSE
///     graphs with zero incoming error; they repeat no norm enumeration or source sample.
/// </remarks>
internal static class SceneGranny2NormalizedComponentImages
{
    /// <summary>Atomically intersects four completed rotation images with a correlated polynomial image.</summary>
    /// <param name="raw">Four admitted stored XYZW curve-output ranges before the fixed contribution sign.</param>
    /// <param name="precision">The unchanged PC24 or PC53 source operation precision.</param>
    /// <param name="rotationSigns">One admitted keep or negate sign for the entire nonsingleton source window.</param>
    /// <param name="original">Four admitted final component images; all remain unchanged if refinement is unavailable.</param>
    /// <param name="token">Cancels fixed-size traversals, each optional stored norm and atomic publication.</param>
    /// <exception cref="ArgumentException">Either quaternion span does not contain exactly four lanes.</exception>
    /// <exception cref="OperationCanceledException">No partially refined image is published.</exception>
    /// <remarks>
    ///     The caller retains singleton-time behavior and all original source and branch admission.
    ///     The full rounded norm's Float32 image must lie within the inclusive .9f through 1.1f branch; reciprocal
    ///     unions, ambiguous signs, nonfinite arithmetic and inconsistent intersections retain the original images.
    ///     Numeric sign reversal preserves the squared norm. Strict intersection comparisons preserve the original
    ///     endpoint bits on ties, including signed zero. Final components have a mandatory Float32 store, so only
    ///     contained stored values survive intersection; an empty stored domain retains every original lane.
    ///     The bounded proof never assumes an exactly unit quaternion.
    /// </remarks>
    internal static void TryContract(ReadOnlySpan<Bound> raw, SceneGranny2Precision precision, int rotationSigns,
        Span<Bound> original, CancellationToken token)
    {
        TryContractCore(raw, precision, rotationSigns, original, [], false, out _, token);
    }

    /// <summary>Contracts admitted components and optionally encloses their complete normalized SSE rotation basis.</summary>
    /// <param name="raw">Four admitted stored curve outputs before contribution and pose finalization.</param>
    /// <param name="precision">The unchanged native finalization precision.</param>
    /// <param name="rotationSigns">One admitted contribution sign over the complete source window.</param>
    /// <param name="original">Four completed component images, intersected only after optional arithmetic finishes.</param>
    /// <param name="sseRotation">Exactly nine private row-major basis lanes, unchanged unless a complete image succeeds.</param>
    /// <param name="token">Cancels preparation, bounded norm enumeration, basis construction and publication.</param>
    /// <returns>True when the nine-lane SSE image is published; component contraction can succeed independently.</returns>
    /// <exception cref="ArgumentException">A quaternion or basis span has the wrong cardinality.</exception>
    /// <exception cref="OperationCanceledException">Both supplied destinations retain their original contents.</exception>
    /// <remarks>
    ///     Raw norm, native factor and complete paired enumeration are prepared once for both images.
    ///     The independent basis image retains all native component stores and SSE operations; its consumer must
    ///     first execute the original SSE basis and intersect all nine lanes atomically. It is never x87 evidence.
    ///     Costs O(K) time for at most 256 stored norms and O(1) scratch, without another enumeration or source sample.
    /// </remarks>
    internal static bool TryContractWithSseRotation(ReadOnlySpan<Bound> raw, SceneGranny2Precision precision,
        int rotationSigns, Span<Bound> original, Span<Bound> sseRotation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (sseRotation.Length != 9)
        {
            throw new ArgumentException("An SSE rotation image requires nine lanes.", nameof(sseRotation));
        }

        return TryContractCore(raw, precision, rotationSigns, original, sseRotation, false, out _, token);
    }

    /// <summary>Also retains the original raw box and completed SSE errors for later normalized point contraction.</summary>
    /// <param name="raw">Four admitted stored curve outputs before the fixed contribution sign.</param>
    /// <param name="precision">The unchanged native finalization precision.</param>
    /// <param name="rotationSigns">One admitted contribution sign over the complete source window.</param>
    /// <param name="original">Four completed component images, atomically contracted on success.</param>
    /// <param name="sseRotation">Nine complete row-major SSE images, unchanged when unavailable.</param>
    /// <param name="evidence">The immutable raw-box and native-error owner, or null when basis proof is unavailable.</param>
    /// <param name="token">Cancels the shared preparation and publication of complete evidence.</param>
    /// <returns>Whether both the basis image and its normalized point evidence were completed.</returns>
    /// <exception cref="ArgumentException">A supplied image has an invalid cardinality.</exception>
    /// <exception cref="OperationCanceledException">The supplied images retain their original contents.</exception>
    /// <remarks>
    ///     The existing stable-sign and full stored-norm polynomial gates remain authoritative. Retaining
    ///     four raw intervals and complete plus separated errors adds O(1) work and storage. Only the local
    ///     component and SSE graphs repeat; norm enumeration and source sampling do not. The consumer must still
    ///     complete its original SSE and point proof, retained when the optional separation is unavailable.
    /// </remarks>
    internal static bool TryContractWithSseRotation(ReadOnlySpan<Bound> raw, SceneGranny2Precision precision,
        int rotationSigns, Span<Bound> original, Span<Bound> sseRotation,
        out SceneGranny2NormalizedRotationEvidence? evidence, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (sseRotation.Length != 9)
        {
            throw new ArgumentException("An SSE rotation image requires nine lanes.", nameof(sseRotation));
        }

        return TryContractCore(raw, precision, rotationSigns, original, sseRotation, true, out evidence, token);
    }

    /// <summary>Shares original normalization preparation between component contraction and optional basis evidence.</summary>
    /// <param name="raw">The four admitted stored curve-output ranges.</param>
    /// <param name="precision">The original native operation precision.</param>
    /// <param name="rotationSigns">The admitted stable contribution sign.</param>
    /// <param name="original">Four completed component images, atomically contracted on success.</param>
    /// <param name="sseRotation">Nine optional basis output lanes, or an empty span for component-only callers.</param>
    /// <param name="retainEvidence">Whether completed raw-box and native basis-error evidence is requested.</param>
    /// <param name="evidence">Optional immutable evidence, assigned only after the entire proof succeeds.</param>
    /// <param name="token">Cancels bounded arithmetic and the combined publication boundary.</param>
    /// <returns>Whether a complete optional SSE basis image was also published.</returns>
    [SuppressMessage("Sonar", "S107", Justification =
        "Shares admitted normalization and bounded local-error preparation across component, basis and immutable point evidence.")]
    private static bool TryContractCore(ReadOnlySpan<Bound> raw, SceneGranny2Precision precision, int rotationSigns,
        Span<Bound> original, Span<Bound> sseRotation, bool retainEvidence,
        out SceneGranny2NormalizedRotationEvidence? evidence, CancellationToken token)
    {
        evidence = null;
        token.ThrowIfCancellationRequested();
        if (raw.Length != 4)
        {
            throw new ArgumentException("A raw rotation requires four lanes.", nameof(raw));
        }

        if (original.Length != 4)
        {
            throw new ArgumentException("A rotation requires four lanes.", nameof(original));
        }

        if (precision is not (SceneGranny2Precision.Pc24 or SceneGranny2Precision.Pc53) ||
            rotationSigns is not (SceneGranny2FrameBounds.KeepRotationSign
                or SceneGranny2FrameBounds.NegateRotationSign))
        {
            return false;
        }

        Span<Node> inputs = stackalloc Node[4];
        Span<Node> normalized = stackalloc Node[4];
        Span<Bound> centers = stackalloc Bound[4];
        Span<Bound> deltas = stackalloc Bound[4];
        Span<Bound> image = stackalloc Bound[4];
        Span<Bound> rotationImage = stackalloc Bound[9];
        Span<double> sseErrors = stackalloc double[9];
        Span<double> componentErrors = stackalloc double[4];
        Span<double> sseOperationErrors = stackalloc double[9];
        Span<double> sseProductErrors = stackalloc double[9];
        Span<double> sseTerminalErrors = stackalloc double[9];
        var factorError = 0d;
        var hasSeparatedErrors = false;
        var hasSharedSseErrors = false;
        var hasRotation = false;
        for (var lane = 0; lane < raw.Length; lane++)
        {
            token.ThrowIfCancellationRequested();
            if (!IsFinite(raw[lane]) || !IsFinite(original[lane]))
            {
                return false;
            }

            var center = raw[lane].Center();
            if (!double.IsFinite(center) || center < raw[lane].Low || center > raw[lane].High)
            {
                return false;
            }

            inputs[lane] = ExactImage(raw[lane]);
            centers[lane] = Bound.Exact(center);
            deltas[lane] = raw[lane] - centers[lane];
        }

        try
        {
            var norm = NativeNorm(inputs, precision);
            // Monotone conversion encloses every actual branch store, including all preceding norm error.
            // The stored node below separately carries that conversion's loss into the factor error graph.
            var storedLow = (float)norm.LowInclusive;
            var storedHigh = (float)norm.HighInclusive;
            if (!(storedLow >= .9f && storedHigh <= 1.1f))
            {
                return false;
            }

            var storedNorm = StoreRoundedRegister(norm, precision);
            storedNorm.RequireFinite();
            var factor = SceneGranny2NormalizationImages.NativePolynomialFactor(storedNorm, precision);
            factor = SceneGranny2NormalizationImages.RefinePolynomialFactor(storedNorm, factor, precision, token);
            var squaredNorm = ReferenceNorm(raw);
            var polynomial = SceneGranny2NormalizationImages.PolynomialReference(squaredNorm);
            var derivative = SceneGranny2NormalizationImages.PolynomialDerivative(squaredNorm);
            var centerFactor = SceneGranny2NormalizationImages.PolynomialReference(ReferenceNorm(centers));
            var negate = rotationSigns == SceneGranny2FrameBounds.NegateRotationSign;
            for (var lane = 0; lane < image.Length; lane++)
            {
                token.ThrowIfCancellationRequested();
                var reference = MeanValue(raw, centers, deltas, lane, polynomial, derivative, centerFactor);
                var component = inputs[lane];
                if (negate)
                {
                    reference = Bound.Exact(0) - reference;
                    component = Node.Constant(0).Subtract(component);
                }

                var execution = StoreRoundedRegister(Round(factor.Multiply(component), precision), precision);
                execution.RequireFinite();
                normalized[lane] = execution;
                var candidate = reference + Bound.Around(0, execution.Error);
                if (!IsFinite(candidate))
                {
                    return false;
                }

                var prior = original[lane];
                var low = candidate.Low > prior.Low ? candidate.Low : prior.Low;
                var high = candidate.High < prior.High ? candidate.High : prior.High;
                if (low > high)
                {
                    return false;
                }

                if (!SceneHierarchyFloatImages.TryStoredRange(Bound.FromBounds(low, high), out var first, out var last))
                {
                    return false;
                }

                image[lane] = Bound.FromBounds(first, last);
            }

            if (!sseRotation.IsEmpty)
            {
                hasRotation = SceneGranny2NormalizedRotationImages.TryEnclose(raw, normalized, rotationImage,
                    retainEvidence ? sseErrors : [], token);
            }

            if (hasRotation && retainEvidence)
            {
                hasSeparatedErrors = TrySeparateErrors(inputs, factor, image, precision,
                    componentErrors, sseOperationErrors, token);
                factorError = factor.Error;
                if (hasSeparatedErrors)
                {
                    hasSharedSseErrors = SceneGranny2TransformTaylor.TryCopySseProductErrors(image,
                        sseProductErrors, sseTerminalErrors, token);
                }
            }
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }

        var completedEvidence = hasRotation && retainEvidence
            ? hasSharedSseErrors
                ? new SceneGranny2NormalizedRotationEvidence(raw, sseErrors, factorError,
                    componentErrors, sseOperationErrors, sseProductErrors, sseTerminalErrors)
                : hasSeparatedErrors
                    ? new SceneGranny2NormalizedRotationEvidence(raw, sseErrors, factorError,
                        componentErrors, sseOperationErrors)
                    : new SceneGranny2NormalizedRotationEvidence(raw, sseErrors)
            : null;
        token.ThrowIfCancellationRequested();
        image.CopyTo(original);
        if (hasRotation)
        {
            rotationImage.CopyTo(sseRotation);
        }

        evidence = completedEvidence;
        return hasRotation;
    }

    /// <summary>Separates component stores and SSE operations by directly seeding their actual input images.</summary>
    /// <param name="raw">Four original raw nodes with no preceding execution error.</param>
    /// <param name="factor">The admitted common factor graph, retaining its complete incoming norm error.</param>
    /// <param name="stored">Four completed actual stored component images.</param>
    /// <param name="precision">The original multiplication and store policy.</param>
    /// <param name="componentErrors">Four local multiplication/store residuals, used only on complete success.</param>
    /// <param name="sseErrors">Nine local SSE residuals, used only on complete success.</param>
    /// <param name="token">Cancels the bounded local graphs.</param>
    /// <returns>Whether every separated error was enclosed finitely.</returns>
    /// <remarks>
    ///     Global negation preserves each round-to-nearest error magnitude. The unsigned raw image therefore
    ///     bounds either admitted fixed sign; the point residual uses correspondingly symmetric component errors.
    ///     No bound is subtracted from another. Optional failure preserves the original completed basis evidence.
    /// </remarks>
    private static bool TrySeparateErrors(ReadOnlySpan<Node> raw, Node factor, ReadOnlySpan<Bound> stored,
        SceneGranny2Precision precision, Span<double> componentErrors, Span<double> sseErrors, CancellationToken token)
    {
        try
        {
            factor.RequireFinite();
            var actualFactor = ExactImage(Bound.FromBounds(factor.LowInclusive, factor.HighInclusive));
            Span<Node> inputs = stackalloc Node[4];
            Span<Node> basis = stackalloc Node[9];
            for (var lane = 0; lane < raw.Length; lane++)
            {
                token.ThrowIfCancellationRequested();
                var component = StoreRoundedRegister(Round(actualFactor.Multiply(raw[lane]), precision), precision);
                component.RequireFinite();
                componentErrors[lane] = component.Error;
                inputs[lane] = ExactImage(stored[lane]);
            }

            SceneGranny2TransformTaylor.CopySseRotation(inputs, basis, token);
            for (var lane = 0; lane < basis.Length; lane++)
            {
                basis[lane].RequireFinite();
                sseErrors[lane] = basis[lane].Error;
            }

            token.ThrowIfCancellationRequested();
            return true;
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
    }

    /// <summary>Encloses the native z-squared, y-squared, x-squared, w-squared norm and every ordered rounding.</summary>
    /// <param name="raw">The four actual stored input images, seeded with no preceding execution error.</param>
    /// <param name="precision">The unchanged native arithmetic policy.</param>
    /// <returns>The retained norm graph before its branch-only Float32 store.</returns>
    /// <exception cref="NotSupportedException">The optional native arithmetic cannot be enclosed finitely.</exception>
    private static Node NativeNorm(ReadOnlySpan<Node> raw, SceneGranny2Precision precision)
    {
        var norm = Round(Round(raw[2].Multiply(raw[2]), precision)
            .Add(Round(raw[1].Multiply(raw[1]), precision)), precision);
        norm = Round(norm.Add(Round(raw[0].Multiply(raw[0]), precision)), precision);
        return Round(norm.Add(Round(raw[3].Multiply(raw[3]), precision)), precision);
    }

    /// <summary>Encloses the exact-real squared norm while retaining each square's repeated-operand identity.</summary>
    /// <param name="raw">Four component intervals or exact midpoint constants.</param>
    /// <returns>The outward squared-norm reference interval.</returns>
    private static Bound ReferenceNorm(ReadOnlySpan<Bound> raw)
    {
        return raw[2].Square() + raw[1].Square() + raw[0].Square() + raw[3].Square();
    }

    /// <summary>Encloses one component polynomial by its midpoint value and its complete box gradient.</summary>
    /// <param name="raw">The convex raw quaternion box containing every source input.</param>
    /// <param name="centers">Exact binary64 midpoint constants lying inside that box.</param>
    /// <param name="deltas">Outward component displacements from those constants.</param>
    /// <param name="lane">The output component ordinal.</param>
    /// <param name="polynomial">The factor polynomial over the full squared-norm box.</param>
    /// <param name="derivative">Its derivative over the same box.</param>
    /// <param name="centerFactor">The factor polynomial at the midpoint quaternion.</param>
    /// <returns>An outward exact-real component image before separately charged source execution error.</returns>
    /// <remarks>
    ///     The own-component derivative is P(s) + 2*q-lane-squared*P'(s); each cross derivative is
    ///     2*q-lane*q-other*P'(s). The mean-value theorem applies along every midpoint-to-input segment in the box.
    /// </remarks>
    private static Bound MeanValue(ReadOnlySpan<Bound> raw, ReadOnlySpan<Bound> centers,
        ReadOnlySpan<Bound> deltas, int lane, Bound polynomial, Bound derivative, Bound centerFactor)
    {
        var result = centers[lane] * centerFactor;
        for (var other = 0; other < raw.Length; other++)
        {
            var gradient = other == lane
                ? polynomial + Bound.Exact(2) * raw[lane].Square() * derivative
                : Bound.Exact(2) * raw[lane] * raw[other] * derivative;
            result += gradient * deltas[other];
        }

        return result;
    }

    /// <summary>Checks whether an optional interval is finite, ordered and suitable for intersection.</summary>
    /// <param name="value">The interval to inspect.</param>
    /// <returns>True for two ordered finite endpoints.</returns>
    private static bool IsFinite(Bound value)
    {
        return double.IsFinite(value.Low) && double.IsFinite(value.High) && value.Low <= value.High;
    }
}
