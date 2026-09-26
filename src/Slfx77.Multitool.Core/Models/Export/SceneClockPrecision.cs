// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Defines a channel's aggregate conversion allowance independently of its destination format.</summary>
/// <remarks>Key-time placement keeps its separate ULP allowance. Prior conversion error is charged once;
/// an exact-only policy refuses any additional clock-induced value error.</remarks>
public sealed class SceneClockPrecision
{
    /// <summary>Captures an immutable, validated error domain without changing source units or values.</summary>
    /// <param name="maximum">Positive finite total error allowance.</param>
    /// <param name="domain">Nonblank description of the measured quantity.</param>
    /// <param name="unit">Nonblank invariant error-unit identifier.</param>
    /// <param name="factor">Positive finite multiplier applied to unnormalized component error.</param>
    /// <param name="normalized">Divide component error by the reached analytic control magnitude.</param>
    /// <param name="requireExact">Require clock-induced error to be exactly zero.</param>
    /// <param name="priorError">Nonnegative finite error already spent by source-curve conversion.</param>
    /// <exception cref="ArgumentOutOfRangeException">A numeric policy value is invalid.</exception>
    /// <exception cref="ArgumentException">The domain or unit is blank.</exception>
    public SceneClockPrecision(double maximum, string domain, string unit, double factor,
        bool normalized, bool requireExact, double priorError = 0)
    {
        if (!double.IsFinite(maximum) || maximum <= 0) throw new ArgumentOutOfRangeException(nameof(maximum));
        if (!double.IsFinite(factor) || factor <= 0) throw new ArgumentOutOfRangeException(nameof(factor));
        if (!double.IsFinite(priorError) || priorError < 0) throw new ArgumentOutOfRangeException(nameof(priorError));
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        Maximum = maximum;
        Domain = domain;
        Unit = unit;
        Factor = factor;
        Normalized = normalized;
        RequireExact = requireExact;
        PriorError = priorError;
    }

    /// <summary>The channel's maximum aggregate error in its declared domain.</summary>
    public double Maximum { get; }
    /// <summary>The bounded quantity, including prior conversion and excluding output key placement.</summary>
    public string Domain { get; }
    /// <summary>The invariant unit of the value error.</summary>
    public string Unit { get; }
    /// <summary>The positive multiplier applied to unnormalized component error.</summary>
    public double Factor { get; }
    /// <summary>Whether the component bound uses the reached analytic-control magnitude as its denominator.</summary>
    public bool Normalized { get; }
    /// <summary>Whether clocks must introduce exactly zero additional value error.</summary>
    public bool RequireExact { get; }
    /// <summary>The prior source-curve conversion bound in the same domain and unit.</summary>
    public double PriorError { get; }

    /// <summary>Converts a conservative curve bound into this policy's domain with outward rounding.</summary>
    /// <param name="bound">Analytic perturbation bounds and their conservative normalization denominator.</param>
    /// <param name="rotation">Select angular degrees instead of ordinary component error.</param>
    /// <returns>The clock-induced value error; infinity cannot authorize approximation.</returns>
    public double Error((double AbsoluteComponentError, double ControlMagnitude, double AngularErrorDegrees) bound,
        bool rotation)
    {
        var value = rotation ? bound.AngularErrorDegrees : bound.AbsoluteComponentError;
        if (!(value > 0)) return value;
        if (rotation) return value;
        return Normalized ? Math.BitIncrement(value / bound.ControlMagnitude) : Math.BitIncrement(value * Factor);
    }

    /// <summary>Tests the aggregate bound without reusing the prior conversion's allowance.</summary>
    /// <param name="clockError">The nonnegative clock-induced bound.</param>
    /// <returns>Whether the clock error and prior bound satisfy this policy.</returns>
    public bool Admits(double clockError) => double.IsFinite(clockError) && clockError >= 0 &&
        (!RequireExact || clockError <= 0) && Combined(clockError) <= Maximum;

    /// <summary>Adds same-domain bounds, preserving exact zero and rounding nonzero sums outward.</summary>
    /// <param name="clockError">The clock-induced bound.</param>
    /// <returns>The complete prior-conversion and clock bound.</returns>
    public double Combined(double clockError) => clockError <= 0 ? PriorError : PriorError <= 0
        ? clockError : Math.BitIncrement(PriorError + clockError);
}
