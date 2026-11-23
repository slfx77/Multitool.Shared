// SPDX-License-Identifier: 0BSD

using static Slfx77.Multitool.Core.Models.Export.SceneQuaternionNormProof;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Certifies normalization of raw four-component B-spline conversion without replacing its component curves.</summary>
/// <remarks>
///     The reference is the exact-real open-uniform spline of the originally decoded Float32 controls, matching
///     <see cref="SceneBSplineSegments" />. Source amplitudes, signed Int16 decoding and quaternion signs remain
///     unchanged.
///     An outward-rounded Bézier subdivision proves a positive raw norm over every entire source span. Given a
///     continuous absolute Euclidean component error E, the normalized rotation error is at most 4E/minimumNorm
///     radians, admitted only below 0.1 degrees. This conservative inequality bounds twice the angle between raw
///     vectors when E/minimumNorm is below one half; the much smaller admission limit guarantees that premise.
///     It also guarantees the converted curve cannot reach zero. No sample grid participates in admission.
///     The supplied error must cover the destination component representation over the same source-time domain.
///     Passing SceneBSplineComponentConversion.Analyze.Error includes its Float32 values, derivatives and knot-time
///     displacement, but does not certify additional destination Bézier-handle quantization, runtime spline arithmetic,
///     time/frame mapping or quaternion normalization arithmetic. Those require independent bounds or qualification.
///     Degree-zero spans are independent held vectors: antipodal jumps are not interpolated or hemisphere-adjusted.
/// </remarks>
public static class SceneQuaternionBSplineAdmission
{
    /// <summary>The maximum certified SO(3) conversion error in degrees, excluding separately qualified runtime arithmetic.</summary>
    public const double MaximumAngularErrorDegrees = SceneQuaternionNormProof.MaximumAngularErrorDegrees;

    /// <summary>The maximum number of source spans inspected; no output keys are created by this admission helper.</summary>
    public const int MaximumSpans = SceneBSplineCurve.MaximumControlPointCount;

    /// <summary>The maximum number of source and subdivision nodes inspected across the entire curve.</summary>
    public const int MaximumProofNodes = SceneQuaternionNormProof.MaximumProofNodes;

    /// <summary>The maximum number of midpoint subdivisions within one source knot span.</summary>
    public const int MaximumDepth = SceneQuaternionNormProof.MaximumDepth;

    /// <summary>Proves a bounded continuous angular error for an already bounded raw numeric conversion.</summary>
    /// <param name="curve">An immutable four-component source spline, including signed domains and degree-zero jumps.</param>
    /// <param name="absoluteComponentError">
    ///     A finite nonnegative upper bound on the continuous Euclidean error of all
    ///     four unnormalized output components together. Additional destination storage error may be included by the caller.
    /// </param>
    /// <param name="cancellationToken">Cancels source extraction and every subdivision before publishing an analysis.</param>
    /// <returns>
    ///     Conservative global lower and upper raw source norms, the maximum angular bound in degrees, and work count.
    ///     The norm bounds need not be tight. They describe source amplitudes, not normalized quaternions or destination
    ///     amplitudes.
    /// </returns>
    /// <exception cref="ArgumentNullException">The curve is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The component error is negative or nonfinite.</exception>
    /// <exception cref="NotSupportedException">
    ///     The source is not four-dimensional, reaches or approaches zero, or the
    ///     angular, depth or total work bound cannot be certified. No partial admission is returned.
    /// </exception>
    /// <exception cref="OperationCanceledException">The operation was canceled.</exception>
    public static (double MinimumNorm, double MaximumNorm, double MaximumAngularErrorDegrees, int ProofNodeCount)
        Analyze(SceneBSplineCurve curve, double absoluteComponentError, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (!double.IsFinite(absoluteComponentError) || absoluteComponentError < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(absoluteComponentError));
        }

        if (curve.ComponentCount != 4)
        {
            throw new NotSupportedException("Quaternion component admission requires four source components.");
        }

        var spans = curve.ControlPointCount - curve.Degree;
        if (spans is < 1 or > MaximumSpans)
        {
            throw new NotSupportedException("Quaternion component admission exceeds its source-span bound.");
        }

        Span<double> centers = stackalloc double[16];
        Span<double> errors = stackalloc double[16];
        Span<Bounds> controls = stackalloc Bounds[16];
        var minimum = double.PositiveInfinity;
        var maximum = 0d;
        var nodes = 0;
        for (var span = 0; span < spans; span++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SceneBSplineSegments.GetCubicBezierSpan(curve, span, centers, errors, cancellationToken);
            for (var component = 0; component < 16; component++)
            {
                controls[component] = Bounds.Around(centers[component], errors[component]);
            }

            var result = Visit(controls, absoluteComponentError, 0, ref nodes, cancellationToken);
            minimum = Math.Min(minimum, result.Minimum);
            maximum = Math.Max(maximum, result.Maximum);
        }

        var degrees = AngularDegrees(absoluteComponentError, minimum);
        cancellationToken.ThrowIfCancellationRequested();
        return (minimum, maximum, degrees, nodes);
    }
}
