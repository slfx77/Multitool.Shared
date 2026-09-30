// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Term = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTerm;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Carries one numeric channel's shared coefficient perturbations into the existing bounded SRT trace.</summary>
internal static class SceneGranny1SrtCertificateCurveTrace
{
    /// <summary>Records correlated numeric errors while retaining the original scalar reference, derivatives and fallback.</summary>
    /// <param name="trace">The current fixed-capacity local-SRT trace; exhaustion preserves scalar fallback.</param>
    /// <param name="curve">The unchanged immutable numeric source.</param>
    /// <param name="start">Inclusive Float32 start of a stable selector interval.</param>
    /// <param name="stop">Inclusive Float32 stop of the same selector interval.</param>
    /// <param name="time">Continuous time including the existing caller Float32-store allowance.</param>
    /// <param name="result">Three or four source terms in caller-owned private scratch.</param>
    /// <remarks>
    /// Zero-reference coefficient sources represent actual-minus-ideal coefficient errors. Their trace identities
    /// are reused by every lane, so reverse differentiation can retain cancellation across quaternion components.
    /// Each affine lane step adds only the native reduction and store noise. Its ideal-reference enclosure intersects
    /// the original value hull with the exact affine identity, retaining the entire original runtime-error allowance
    /// along the common straight-line perturbation path. No artificial multiply/add rounding is introduced.
    /// No source coefficients, controls or source-time derivatives are replaced by this auxiliary decomposition.
    /// </remarks>
    internal static void Enclose(ref SceneGranny1SrtCertificateTrace trace, SceneGrannyCurve curve,
        float start, float stop, Node time, scoped Span<Term> result)
    {
        Span<Node> scalar = stackalloc Node[4];
        Span<SceneGranny1SrtCertificateCoefficientLane> coefficients = stackalloc SceneGranny1SrtCertificateCoefficientLane[4];
        var components = scalar[..result.Length];
        var lanes = coefficients[..result.Length];
        SceneGranny1SrtCertificateCurve.Enclose(curve, start, stop, time, components, lanes);
        Record(ref trace, components, lanes, result);
    }

    /// <summary>Records the production caller-time proof while retaining the original shared coefficient noise.</summary>
    /// <param name="trace">The fixed-capacity SRT trace, with unchanged scalar fallback.</param>
    /// <param name="curve">The immutable numeric source.</param>
    /// <param name="start">Inclusive finite Float32 endpoint on one selector branch.</param>
    /// <param name="stop">The finite Float32 end of that branch interval.</param>
    /// <param name="result">Three or four source terms in caller-owned private scratch.</param>
    internal static void EncloseCallerTime(ref SceneGranny1SrtCertificateTrace trace, SceneGrannyCurve curve,
        float start, float stop, scoped Span<Term> result)
    {
        Span<Node> scalar = stackalloc Node[4];
        Span<SceneGranny1SrtCertificateCoefficientLane> coefficients = stackalloc SceneGranny1SrtCertificateCoefficientLane[4];
        var components = scalar[..result.Length];
        var lanes = coefficients[..result.Length];
        SceneGranny1SrtCertificateCurve.EncloseCallerTime(curve, start, stop, components, lanes);
        Record(ref trace, components, lanes, result);
    }

    /// <summary>Connects one curve's actual numeric operation graph to the caller-time term shared by the full frame.</summary>
    /// <param name="trace">The one fixed-capacity trace that owns the supplied time term.</param>
    /// <param name="curve">The unchanged numeric source.</param>
    /// <param name="start">The inclusive finite Float32 source-time start.</param>
    /// <param name="stop">The finite Float32 end on the same selector branch.</param>
    /// <param name="time">That trace's canonical SceneGranny1SrtCertificateTime node for exactly these endpoints.</param>
    /// <param name="result">Private terms retaining the established scalar reference, derivatives and fallback.</param>
    /// <remarks>
    /// The production frame creates time once and reuses its identity for every position, rotation and scale row.
    /// Ordinary intermediate trace boxes retain every upstream perturbation; the final scalar certificate is never
    /// used to narrow those boxes. This preserves Store's complete-image premise. Unlike the older affine-source
    /// graph, this path does not constrain an intermediate to an actual-endpoint source envelope. Its optional trace
    /// can consequently be broader, while the independently valid scalar fallback remains unchanged. Point and
    /// degree-zero sources retain their existing affine implementation, and fixed-capacity exhaustion stays safe.
    /// </remarks>
    internal static void EncloseSharedCallerTime(ref SceneGranny1SrtCertificateTrace trace, SceneGrannyCurve curve,
        float start, float stop, Term time, scoped Span<Term> result)
    {
        if (curve.Degree == 0 || time.Taylor.Error <= 0 || time.Index < 0)
        {
            EncloseCallerTime(ref trace, curve, start, stop, result);
            return;
        }
        Span<Node> scalar = stackalloc Node[4];
        var components = scalar[..result.Length];
        SceneGranny1SrtCertificateCurve.EncloseCallerTime(curve, start, stop, components, []);
        try
        {
            SceneGranny1SrtCertificateCurveGraph.Record(ref trace, curve, start, time, components, result);
        }
        catch (NotSupportedException)
        {
            // The original scalar proof has already succeeded. An unbounded optional graph cannot invalidate it.
            for (var lane = 0; lane < result.Length; lane++) result[lane] = trace.Source(components[lane]);
        }
    }

    /// <summary>Records the original coefficient dependencies against independently proved per-lane envelopes.</summary>
    /// <param name="trace">The current bounded trace.</param>
    /// <param name="components">Unchanged Taylor data with each lane's complete scalar runtime bound.</param>
    /// <param name="lanes">Shared coefficient descriptors retaining all original perturbation allowances.</param>
    /// <param name="result">The private terms published after their source steps are recorded.</param>
    private static void Record(ref SceneGranny1SrtCertificateTrace trace, scoped ReadOnlySpan<Node> components,
        scoped ReadOnlySpan<SceneGranny1SrtCertificateCoefficientLane> lanes, scoped Span<Term> result)
    {
        var initialized = false;
        var first = Term.Constant(0);
        var second = Term.Constant(0);
        for (var lane = 0; lane < result.Length; lane++)
        {
            var original = components[lane];
            var errors = lanes[lane];
            if (!errors.IsAvailable)
            {
                result[lane] = trace.Source(original);
                continue;
            }
            if (!initialized)
            {
                first = trace.Source(Noise(errors.FirstError));
                second = trace.Source(Noise(errors.SecondError));
                initialized = true;
            }
            result[lane] = trace.AffineSource(original, errors.Reference, first, second, errors.FirstWeight, errors.SecondWeight,
                errors.IndependentError);
        }
    }

    /// <summary>Represents one shared bounded perturbation around exact zero without adding reference derivatives.</summary>
    /// <param name="error">The complete upstream coefficient error.</param>
    /// <returns>A finite coefficient-noise source.</returns>
    private static Node Noise(double error) => new(Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), error);
}
