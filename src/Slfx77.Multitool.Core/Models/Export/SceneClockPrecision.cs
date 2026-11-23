// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Defines a channel's aggregate conversion allowance independently of its destination format.</summary>
/// <remarks>
///     Key-time placement keeps its separate ULP allowance. Prior conversion error is charged once;
///     an exact-only policy refuses any additional clock-induced value error. A writer may add a visual time tier
///     (<see cref="WithVisualTime" />): where a source clock's certified time error is at most that many seconds and no
///     narrower affine span can meet the value allowance, the span is drawn as a smooth affine retime instead of exact
///     held steps, and the writer reports the time error and the value error it induces. A positive tier prevents
///     smoothing
///     above its time bound even when the channel-value allowance would admit it; an exactly zero channel-error
///     certificate
///     or a proven constant curve still admits constant output. A null or zero tier retains ordinary value-based
///     admission.
/// </remarks>
public sealed class SceneClockPrecision
{
    /// <summary>The owner's visual time tier: 2^-11 s (0.49 ms), about 3% of a 60 Hz frame.</summary>
    /// <remarks>
    ///     Owner ruling 2026-09-27: the engine's Float32 clock jitter is a technical limitation that need not be
    ///     reproduced while it is imperceptible. A source-clock time error at most this long moves a displayed pose by at most
    ///     about 3% of the motion shown between two 60 Hz frames. Both writers use this value. The largest time error
    ///     charged to any inexact clock of the 65,764-file corpus is 2^-17 s, a factor of 64 below it.
    /// </remarks>
    public const double ImperceptibleTimeSeconds = 1.0 / 2048;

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
        if (!double.IsFinite(maximum) || maximum <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximum));
        }

        if (!double.IsFinite(factor) || factor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(factor));
        }

        if (!double.IsFinite(priorError) || priorError < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(priorError));
        }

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

    /// <summary>Copies a validated policy and sets its visual time tier.</summary>
    /// <param name="source">The policy whose value allowance is kept.</param>
    /// <param name="visualTimeSeconds">The tier's largest admitted source-time error.</param>
    private SceneClockPrecision(SceneClockPrecision source, double visualTimeSeconds)
    {
        Maximum = source.Maximum;
        Domain = source.Domain;
        Unit = source.Unit;
        Factor = source.Factor;
        Normalized = source.Normalized;
        RequireExact = source.RequireExact;
        PriorError = source.PriorError;
        VisualTimeSeconds = visualTimeSeconds;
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

    /// <summary>The visual time tier's largest admitted source-time error in seconds, or null without a tier.</summary>
    /// <remarks>
    ///     Zero admits only spans whose certified time error is zero, which the value allowance already admits,
    ///     so a zero tier reproduces the policy without one.
    /// </remarks>
    public double? VisualTimeSeconds { get; }

    /// <summary>Returns this policy with a visual time tier; the value allowance and prior error are unchanged.</summary>
    /// <param name="seconds">The largest source-time error the tier admits, finite and nonnegative.</param>
    /// <returns>A new immutable policy; this instance is not changed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The time is negative, NaN or infinite.</exception>
    public SceneClockPrecision WithVisualTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        return new SceneClockPrecision(this, seconds);
    }

    /// <summary>Converts a conservative curve bound into this policy's domain with outward rounding.</summary>
    /// <param name="bound">Analytic perturbation bounds and their conservative normalization denominator.</param>
    /// <param name="rotation">Select angular degrees instead of ordinary component error.</param>
    /// <returns>The clock-induced value error; infinity cannot authorize approximation.</returns>
    public double Error((double AbsoluteComponentError, double ControlMagnitude, double AngularErrorDegrees) bound,
        bool rotation)
    {
        var value = rotation ? bound.AngularErrorDegrees : bound.AbsoluteComponentError;
        if (!(value > 0))
        {
            return value;
        }

        if (rotation)
        {
            return value;
        }

        return Normalized ? Math.BitIncrement(value / bound.ControlMagnitude) : Math.BitIncrement(value * Factor);
    }

    /// <summary>Tests the aggregate bound without reusing the prior conversion's allowance.</summary>
    /// <param name="clockError">The nonnegative clock-induced bound.</param>
    /// <returns>Whether the clock error and prior bound satisfy this policy.</returns>
    public bool Admits(double clockError)
    {
        return double.IsFinite(clockError) && clockError >= 0 &&
               (!RequireExact || clockError <= 0) && Combined(clockError) <= Maximum;
    }

    /// <summary>Adds same-domain bounds, preserving exact zero and rounding nonzero sums outward.</summary>
    /// <param name="clockError">The clock-induced bound.</param>
    /// <returns>The complete prior-conversion and clock bound.</returns>
    public double Combined(double clockError)
    {
        return clockError <= 0
            ? PriorError
            : PriorError <= 0
                ? clockError
                : Math.BitIncrement(PriorError + clockError);
    }
}
