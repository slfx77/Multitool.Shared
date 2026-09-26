// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Defines the independent channel-value allowance for source-clock rounding.</summary>
/// <remarks>Output key placement retains its separate ULP allowance. Existing source-curve conversions
/// subtract their certified error before clock admission. Source tangent conversions without an aggregate certificate
/// require zero additional clock error instead of spending the allowance twice.</remarks>
internal sealed class ModelGltfClockPrecision
{
    /// <summary>Captures the explicit error domain without changing any source units or values.</summary>
    private ModelGltfClockPrecision(double maximum, string domain, string unit, double factor,
        bool normalized, bool requireExact, double priorError = 0)
    {
        Maximum = maximum;
        Domain = domain;
        Unit = unit;
        Factor = factor;
        Normalized = normalized;
        RequireExact = requireExact;
        PriorError = priorError;
    }

    /// <summary>The channel's normal maximum error in its declared domain.</summary>
    internal double Maximum { get; }
    /// <summary>The bounded quantity, including certified prior conversion and excluding output key placement.</summary>
    internal string Domain { get; }
    /// <summary>The invariant unit of the value error.</summary>
    internal string Unit { get; }
    /// <summary>The positive output-unit factor applied to local translation component error.</summary>
    private double Factor { get; }
    /// <summary>Whether component error is normalized by reached analytic-control magnitude.</summary>
    private bool Normalized { get; }
    /// <summary>Whether prior conversion has reserved the allowance and clocks must introduce no additional value error.</summary>
    internal bool RequireExact { get; }
    /// <summary>The prior source-curve conversion's bound in the same domain and unit.</summary>
    internal double PriorError { get; }

    /// <summary>Uses the established transform precision and source-unit conversion factor.</summary>
    /// <param name="source">The original channel, retaining any earlier source-curve conversion.</param>
    /// <param name="outputFactor">Positive source-unit and requested output scale used by planning and emission.</param>
    /// <param name="token">Cancels the same earlier conversion certificate used by planning.</param>
    /// <returns>The clock's channel-value policy.</returns>
    internal static ModelGltfClockPrecision Transform(SceneTransformTrack source, double outputFactor, CancellationToken token)
    {
        if (!double.IsFinite(outputFactor) || outputFactor <= 0)
            throw new ArgumentOutOfRangeException(nameof(outputFactor));
        var exact = ModelGltfSourceCurves.IsSource(source.Interpolation) &&
            !HasExactTangents(source.Times, source.Values, source.Property == SceneTransformProperty.Rotation ? 4 : 3,
                source.Interpolation, source.TbcParameters, source.TbcEndpoints, token);
        var prior = PriorBound(source, outputFactor, token);
        return source.Property switch
        {
            SceneTransformProperty.Rotation => new(0.1, "clock and prior-conversion normalized local rotation", "degrees", 1, false, exact, prior),
            SceneTransformProperty.Translation => new(0.0005, "clock and prior-conversion local translation after output-unit scale", "meters",
                Math.BitIncrement(Math.BitIncrement(Math.Sqrt(3)) * outputFactor), false, exact, prior),
            _ => new(0.000001, source.Spline is null
                    ? "clock-induced local scale component / max(1, reached analytic Bezier-control magnitude)"
                    : "clock and prior-conversion local scale component / max(1, source analytic Bezier-control magnitude)",
                "ratio", 1, source.Spline is null, exact, prior)
        };
    }

    /// <summary>Reuses the earlier stage's certificate without charging its keys to the document budget again.</summary>
    /// <param name="source">The original transform curve.</param>
    /// <param name="outputFactor">The translation-unit factor shared with the earlier stage.</param>
    /// <param name="token">Cancels analytic source-curve analysis.</param>
    /// <returns>The prior bound in degrees, output meters or normalized component ratio.</returns>
    private static double PriorBound(SceneTransformTrack source, double outputFactor, CancellationToken token)
    {
        if (source.Spline is null && source.Interpolation != SceneInterpolation.GamebryoCounterWarpedNlerp) return 0;
        var budget = new ModelGltfSplineBudget();
        var limitations = new List<string>();
        var track = ModelGltfClockLowering.WithoutClock(source);
        var row = source.Spline is not null
            ? ModelGltfBSpline.Plan(track, 0, 0, outputFactor, budget, limitations, token)
            : ModelGltfGamebryoRotation.Plan(track, 0, 0, budget, limitations, token);
        if (row.Outcome == ModelFidelityOutcome.Degraded || row.Bounds is not { IsWithinLimit: true, ObservedError: { } error })
            throw new NotSupportedException("The preceding source-curve conversion has no admitted channel-value bound.");
        return error;
    }

    /// <summary>Uses a normalized component allowance for morph weights, preserving prior tangent conversion budgets.</summary>
    internal static ModelGltfClockPrecision Morph(SceneMorphTrack source, CancellationToken token = default) => new(0.000001,
        "clock-induced morph component / max(1, reached analytic Bezier-control magnitude)", "ratio", 1, true,
        ModelGltfSourceCurves.IsSource(source.Interpolation) && !HasExactTangents(source.Times, source.Weights,
            source.TargetCount, source.Interpolation, source.TbcParameters, source.TbcEndpoints, token));

    /// <summary>Recognizes source tangent conversion that consumes no part of the clock allowance.</summary>
    /// <param name="times">Original ordered key times.</param>
    /// <param name="values">Hermite triples or TBC values.</param>
    /// <param name="width">Components per key value.</param>
    /// <param name="interpolation">Hermite or TBC source interpolation.</param>
    /// <param name="parameters">Named TBC parameters when applicable.</param>
    /// <param name="endpoints">TBC endpoint tangents when applicable.</param>
    /// <param name="token">Cancels tangent traversal.</param>
    /// <returns>Whether every used derivative restores its exact normalized source tangent.</returns>
    private static bool HasExactTangents(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (times.Count <= 1) return true;
        var hermite = interpolation == SceneInterpolation.Hermite;
        for (var key = 0; key < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            for (var component = 0; component < width; component++)
            {
                if ((component & 255) == 0) token.ThrowIfCancellationRequested();
                var source = (key * (hermite ? 3 : 1) + (hermite ? 1 : 0)) * width + component;
                (float Incoming, float Outgoing) pair = hermite ? default : SceneTbcTangents.GetComponent(times,
                    values, width, parameters!, endpoints, key, component, token);
                if (key > 0 && !ExactDerivative(hermite ? values[source - width] : pair.Incoming,
                    times[key - 1], times[key])) return false;
                if (key + 1 < times.Count && !ExactDerivative(hermite ? values[source + width] : pair.Outgoing,
                    times[key], times[key + 1])) return false;
            }
        }
        return true;
    }

    /// <summary>Checks exact subtraction and exact restored multiplication, including extreme source time exponents.</summary>
    /// <remarks>The error-free sum detects an inexact interval; FMA detects any derivative quantization without
    /// losing the product residual. Products of finite Float32 tangents and intervals cannot underflow binary64.</remarks>
    private static bool ExactDerivative(float tangent, float start, float stop)
    {
        var interval = (double)stop - start;
        var virtualStart = interval - stop;
        var residual = ((double)stop - (interval - virtualStart)) + (-start - virtualStart);
        var derivative = (float)(tangent / interval);
#pragma warning disable S1244 // Exact representability is the admission condition, not numerical proximity.
        return residual == 0 && float.IsFinite(derivative) && Math.FusedMultiplyAdd(derivative, interval, -tangent) == 0;
#pragma warning restore S1244
    }

    /// <summary>Supplies the compatible direct-key helper's rotation or normalized scalar/vector policy.</summary>
    internal static ModelGltfClockPrecision Direct(bool rotation) => rotation
        ? new(0.1, "clock-induced normalized local rotation", "degrees", 1, false, false)
        : new(0.000001, "clock-induced component / max(1, reached analytic Bezier-control magnitude)", "ratio", 1, true, false);

    /// <summary>Converts a conservative curve bound into this policy's explicit domain with outward rounding.</summary>
    /// <param name="bound">Analytic channel perturbation bound from the same lowered curve.</param>
    /// <param name="rotation">Whether angular error rather than component error applies.</param>
    /// <returns>A conservative channel-value error; infinity cannot authorize an affine approximation.</returns>
    internal double Error((double AbsoluteComponentError, double ControlMagnitude, double AngularErrorDegrees) bound,
        bool rotation)
    {
        var value = rotation ? bound.AngularErrorDegrees : bound.AbsoluteComponentError;
        if (!(value > 0)) return value;
        if (rotation) return value;
        return Normalized ? Math.BitIncrement(value / bound.ControlMagnitude) : Math.BitIncrement(value * Factor);
    }

    /// <summary>Tests the aggregate bound without reusing the earlier conversion's portion of the allowance.</summary>
    internal bool Admits(double clockError) => double.IsFinite(clockError) && clockError >= 0 &&
        (!RequireExact || clockError <= 0) && Combined(clockError) <= Maximum;

    /// <summary>Adds bounds in the same domain, preserving exact zero and rounding nonzero sums outward.</summary>
    internal double Combined(double clockError) => clockError <= 0 ? PriorError : PriorError <= 0
        ? clockError : Math.BitIncrement(PriorError + clockError);
}
