// SPDX-License-Identifier: 0BSD
using static Slfx77.Multitool.Core.Models.Export.SceneQuaternionNormProof;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Certifies normalized raw XYZW component cubics without changing their values, signs or amplitudes.</summary>
/// <remarks>
/// The reference is the exact-real polynomial of the supplied Float32 key values and tangent fields over the
/// exact-real difference of the Float32 key times. CubicSpline fields are derivatives per second. Hermite fields
/// are normalized-segment tangents; component TBC uses the original Float32 normalized tangents returned by
/// <see cref="SceneTbcTangents"/>, including its authored endpoints, rather than ideal-real TBC coefficients.
/// Hermite/TBC admission uses the same Float32 derivative conversion as <see cref="SceneSourceCurveConversion"/>.
/// Its continuous Euclidean component-error bound E includes division/storage rounding and the exact key duration
/// multiplying each stored derivative. CubicSpline conversion and singleton constants have E = 0.
/// An outward-rounded Bézier convex-hull/subdivision proof establishes a positive continuous source norm and
/// 4E/minimumNorm radians at most 0.1 degrees. No sample grid, hemisphere adjustment or input normalization is used.
/// This certificate excludes source-sampler arithmetic, native Bézier-handle storage, runtime curve evaluation,
/// time/frame mapping and quaternion normalization arithmetic. Those require separate destination qualification.
/// Source lists must remain unchanged throughout analysis. Analysis allocates no output-sized buffers; its two
/// source passes and bounded subdivision use constant-sized span scratch. A singleton remains a raw constant:
/// a consumer normalizes its orientation when emitting a held key.
/// </remarks>
public static class SceneQuaternionPolynomialAdmission
{
    /// <summary>The maximum admitted source key count; oversized sources are refused before payload traversal.</summary>
    public const int MaximumKeys = 1_048_576;
    /// <summary>The maximum certified SO(3) conversion error, excluding separately qualified runtime arithmetic.</summary>
    public const double MaximumAngularErrorDegrees = SceneQuaternionNormProof.MaximumAngularErrorDegrees;
    /// <summary>The maximum total number of source and subdivision nodes.</summary>
    public const int MaximumProofNodes = SceneQuaternionNormProof.MaximumProofNodes;
    /// <summary>The maximum midpoint subdivision depth in each original polynomial span.</summary>
    public const int MaximumDepth = SceneQuaternionNormProof.MaximumDepth;

    /// <summary>Validates the complete immediate source and proves continuous raw-component normalization admission.</summary>
    /// <param name="times">Finite strictly increasing Float32 seconds, including signed domains.</param>
    /// <param name="values">Raw key-major XYZW incoming/value/outgoing triples, or component TBC XYZW values.</param>
    /// <param name="interpolation">CubicSpline, Hermite or component TBC; no orientation-valued tangent policies.</param>
    /// <param name="parameters">Exactly one finite named parameter set per TBC key; null for other policies.</param>
    /// <param name="endpoints">Explicit four-component TBC boundary tangents for a multi-key TBC source.</param>
    /// <param name="cancellationToken">Cancels validation, conversion analysis and every subdivision node.</param>
    /// <returns>Outward global source norm bounds, angular error in degrees, continuous Euclidean component error
    /// from stored derivative conversion, and the number of inspected proof nodes. Bounds need not be tight.</returns>
    /// <exception cref="ArgumentNullException">A required source list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The interpolation policy is unsupported.</exception>
    /// <exception cref="ArgumentException">Keys, payloads, times or TBC declarations are malformed or nonfinite.</exception>
    /// <exception cref="NotSupportedException">Key count, derivative representation, angular error or bounded norm
    /// proof cannot be admitted, including a zero or uncertifiably small continuous raw quaternion.</exception>
    /// <exception cref="ArithmeticException">Component TBC cannot represent an original Float32 normalized tangent.</exception>
    /// <exception cref="OperationCanceledException">Analysis was canceled; no partial certificate is returned.</exception>
    public static (double MinimumNorm, double MaximumNorm, double MaximumAngularErrorDegrees,
        double MaximumComponentError, int ProofNodeCount) Analyze(IReadOnlyList<float> times,
        IReadOnlyList<float> values, SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(times, values, interpolation, parameters, endpoints, cancellationToken);
        var error = ConversionError(times, values, interpolation, parameters, endpoints, cancellationToken);
        Span<Bounds> controls = stackalloc Bounds[16];
        var minimum = double.PositiveInfinity;
        var maximum = 0d;
        var nodes = 0;
        var spans = Math.Max(1, times.Count - 1);
        for (var span = 0; span < spans; span++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            BuildControls(times, values, interpolation, parameters, endpoints, span, controls, cancellationToken);
            var result = Visit(controls, error, 0, ref nodes, cancellationToken);
            minimum = Math.Min(minimum, result.Minimum);
            maximum = Math.Max(maximum, result.Maximum);
        }
        var degrees = AngularDegrees(error, minimum);
        cancellationToken.ThrowIfCancellationRequested();
        return (minimum, maximum, degrees, error, nodes);
    }

    /// <summary>Checks every immediate source field, including unused boundary tangents and singleton declarations.</summary>
    private static void Validate(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(values);
        if (interpolation is not (SceneInterpolation.CubicSpline or SceneInterpolation.Hermite or SceneInterpolation.Tbc))
            throw new ArgumentOutOfRangeException(nameof(interpolation));
        if (times.Count == 0) throw new ArgumentException("Quaternion component admission requires at least one key.", nameof(times));
        if (times.Count > MaximumKeys)
            throw new NotSupportedException("Quaternion component admission exceeds its source-key bound.");
        var tbc = interpolation == SceneInterpolation.Tbc;
        var stride = tbc ? 4 : 12;
        if ((long)times.Count * stride != values.Count)
            throw new ArgumentException("Quaternion keys require complete raw XYZW values or tangent triples.", nameof(values));
        if (!tbc && (parameters is not null || endpoints is not null))
            throw new ArgumentException("Only component TBC curves can declare TBC parameters or boundaries.", nameof(parameters));
        if (tbc)
        {
            ArgumentNullException.ThrowIfNull(parameters);
            if (parameters.Count != times.Count || times.Count > 1 && endpoints is null)
                throw new ArgumentException("Component TBC requires matching parameters and explicit multi-key boundaries.", nameof(parameters));
            if (endpoints is not null && (endpoints.StartOutgoing.Count != 4 || endpoints.EndIncoming.Count != 4))
                throw new ArgumentException("Quaternion TBC boundaries must contain four raw components.", nameof(endpoints));
        }
        for (var key = 0; key < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(times[key]) || key > 0 && times[key] <= times[key - 1])
                throw new ArgumentException("Quaternion source times must be finite and strictly increasing.", nameof(times));
            for (var field = 0; field < stride; field++)
                if (!float.IsFinite(values[key * stride + field]))
                    throw new ArgumentException("Every raw quaternion value and tangent must be finite.", nameof(values));
            if (!tbc) continue;
            var parameter = parameters![key];
            if (parameter is null || !float.IsFinite(parameter.Tension) || !float.IsFinite(parameter.Continuity) ||
                !float.IsFinite(parameter.Bias))
                throw new ArgumentException("Every component TBC key requires finite named parameters.", nameof(parameters));
        }
        if (endpoints is null) return;
        for (var component = 0; component < 4; component++)
            if (!float.IsFinite(endpoints.StartOutgoing[component]) || !float.IsFinite(endpoints.EndIncoming[component]))
                throw new ArgumentException("Quaternion TBC boundaries must be finite.", nameof(endpoints));
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Bounds the difference between source and lowered cubics through their derivative-control differences.</summary>
    private static double ConversionError(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints, CancellationToken token)
    {
        if (times.Count == 1 || interpolation == SceneInterpolation.CubicSpline) return 0;
        Span<Bounds> outgoing = stackalloc Bounds[4];
        Span<Bounds> incoming = stackalloc Bounds[4];
        var error = 0d;
        for (var span = 0; span < times.Count - 1; span++)
        {
            token.ThrowIfCancellationRequested();
            var duration = Duration(times, span);
            // This rounded duration is deliberately identical to Lower's input to Derivative. The
            // interval duration above separately encloses the exact-real source/output polynomial domain.
            var roundedDuration = (double)times[span + 1] - times[span];
            var nonzero = false;
            for (var component = 0; component < 4; component++)
            {
                var pair = Tangents(times, values, interpolation, parameters, endpoints, span, component, token);
                outgoing[component] = DerivativeError(pair.Outgoing, roundedDuration, duration);
                incoming[component] = DerivativeError(pair.Incoming, roundedDuration, duration);
                nonzero |= pair.Outgoing != 0 || pair.Incoming != 0;
            }
            // All-zero tangents lower exactly to zero, even though an outward generic norm intentionally
            // rounds zero products upward. Preserve this proven exact conversion without a spurious E.
            if (nonzero) error = Math.Max(error, Math.Max(UpperNorm(outgoing), UpperNorm(incoming)));
        }
        return error;
    }

    /// <summary>Encloses one Bézier control's exact error from storing a normalized tangent per second in Float32.</summary>
    private static Bounds DerivativeError(float tangent, double roundedDuration, Bounds duration)
    {
        var derivative = SceneSourceCurveConversion.Derivative(tangent, roundedDuration);
        if (tangent == 0) return Bounds.Exact(0);
        var reconstructed = Bounds.Multiply(Bounds.Exact(derivative), duration);
        return Bounds.Divide(Bounds.Subtract(reconstructed, Bounds.Exact(tangent)), 3);
    }

    /// <summary>Constructs source Bézier intervals from the original raw fields, never from rounded output derivatives.</summary>
    private static void BuildControls(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints, int span, Span<Bounds> controls, CancellationToken token)
    {
        var tbc = interpolation == SceneInterpolation.Tbc;
        var firstOffset = tbc ? span * 4 : span * 12 + 4;
        if (times.Count == 1)
        {
            for (var point = 0; point < 4; point++)
                for (var component = 0; component < 4; component++)
                    controls[point * 4 + component] = Bounds.Exact(values[firstOffset + component]);
            return;
        }
        var lastOffset = firstOffset + (tbc ? 4 : 12);
        var duration = Duration(times, span);
        for (var component = 0; component < 4; component++)
        {
            var pair = Tangents(times, values, interpolation, parameters, endpoints, span, component, token);
            var outgoing = Bounds.Exact(pair.Outgoing);
            var incoming = Bounds.Exact(pair.Incoming);
            if (interpolation == SceneInterpolation.CubicSpline)
            {
                outgoing = Bounds.Multiply(outgoing, duration);
                incoming = Bounds.Multiply(incoming, duration);
            }
            controls[component] = Bounds.Exact(values[firstOffset + component]);
            controls[4 + component] = Bounds.Add(controls[component], Bounds.Divide(outgoing, 3));
            controls[12 + component] = Bounds.Exact(values[lastOffset + component]);
            controls[8 + component] = Bounds.Subtract(controls[12 + component], Bounds.Divide(incoming, 3));
        }
    }

    /// <summary>Returns original Float32 tangent fields for one span, including the shared component TBC evaluator.</summary>
    private static (float Outgoing, float Incoming) Tangents(IReadOnlyList<float> times,
        IReadOnlyList<float> values, SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints, int span, int component, CancellationToken token)
    {
        if (interpolation != SceneInterpolation.Tbc)
            return (values[span * 12 + 8 + component], values[(span + 1) * 12 + component]);
        return (SceneTbcTangents.GetComponent(times, values, 4, parameters!, endpoints, span, component, token).Outgoing,
            SceneTbcTangents.GetComponent(times, values, 4, parameters!, endpoints, span + 1, component, token).Incoming);
    }

    /// <summary>Includes subtraction rounding even for widely separated Float32 exponents with a nonrepresentable difference.</summary>
    private static Bounds Duration(IReadOnlyList<float> times, int span) =>
        Bounds.Subtract(Bounds.Exact(times[span + 1]), Bounds.Exact(times[span]));
}
