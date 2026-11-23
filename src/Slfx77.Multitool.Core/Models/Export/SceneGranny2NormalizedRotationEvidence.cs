// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns a qualified raw quaternion box and its completed native normalized SSE basis errors.</summary>
/// <remarks>
///     Only the admitted stable-sign polynomial finalizer supplies this evidence. Each error measures
///     the actual stored SSE lane against its exact-real raw-quaternion polynomial, including the original norm,
///     factor, component and basis operations. Optional separated errors retain one shared factor residual,
///     four component multiplication/store residuals and nine SSE-only errors. Storage and construction are O(1).
///     This immutable owner retains no source samples, normalization graph, enumeration or point-specific cache.
/// </remarks>
internal sealed class SceneGranny2NormalizedRotationEvidence
{
    private readonly double[] _componentErrors = [];
    private readonly Bound[] _raw;
    private readonly double[] _sseErrors;
    private readonly double[] _sseOperationErrors = [];
    private readonly double[] _sseProductErrors = [];
    private readonly double[] _sseTerminalErrors = [];

    /// <summary>Copies completed source evidence without recomputing any native operation.</summary>
    /// <param name="raw">Four admitted stored curve-output ranges before the fixed contribution sign.</param>
    /// <param name="sseErrors">Nine row-major native SSE errors relative to the same raw polynomial.</param>
    /// <exception cref="ArgumentException">Either shape or a finite ordered evidence value is invalid.</exception>
    internal SceneGranny2NormalizedRotationEvidence(ReadOnlySpan<Bound> raw, ReadOnlySpan<double> sseErrors)
    {
        if (raw.Length != 4 || sseErrors.Length != 9)
        {
            throw new ArgumentException("Normalized rotation evidence requires four raw lanes and nine errors.");
        }

        foreach (var value in raw)
        {
            if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High)
            {
                throw new ArgumentException("Raw rotation evidence must be finite and ordered.", nameof(raw));
            }
        }

        foreach (var error in sseErrors)
        {
            if (!double.IsFinite(error) || error < 0)
            {
                throw new ArgumentException("Native SSE errors must be finite and nonnegative.", nameof(sseErrors));
            }
        }

        _raw = raw.ToArray();
        _sseErrors = sseErrors.ToArray();
    }

    /// <summary>Also retains separately derived local errors without subtracting absolute error bounds.</summary>
    /// <param name="raw">Four admitted stored curve-output ranges before the fixed contribution sign.</param>
    /// <param name="sseErrors">Nine complete native SSE errors for the original point proof.</param>
    /// <param name="factorError">Common factor deviation from its exact-real polynomial, including norm error.</param>
    /// <param name="componentErrors">Four multiplication/store errors with actual operands seeded at zero error.</param>
    /// <param name="sseOperationErrors">Nine SSE-only errors with actual stored quaternion inputs seeded at zero error.</param>
    /// <exception cref="ArgumentException">An evidence shape or a finite nonnegative error is invalid.</exception>
    internal SceneGranny2NormalizedRotationEvidence(ReadOnlySpan<Bound> raw, ReadOnlySpan<double> sseErrors,
        double factorError, ReadOnlySpan<double> componentErrors, ReadOnlySpan<double> sseOperationErrors)
        : this(raw, sseErrors)
    {
        if (componentErrors.Length != 4 || sseOperationErrors.Length != 9)
        {
            throw new ArgumentException("Separated rotation errors require four component and nine SSE lanes.");
        }

        if (!double.IsFinite(factorError) || factorError < 0)
        {
            throw new ArgumentException("The factor error must be finite and nonnegative.", nameof(factorError));
        }

        foreach (var error in componentErrors)
        {
            if (!double.IsFinite(error) || error < 0)
            {
                throw new ArgumentException("Component errors must be finite and nonnegative.",
                    nameof(componentErrors));
            }
        }

        foreach (var error in sseOperationErrors)
        {
            if (!double.IsFinite(error) || error < 0)
            {
                throw new ArgumentException("SSE-only errors must be finite and nonnegative.",
                    nameof(sseOperationErrors));
            }
        }

        FactorError = factorError;
        _componentErrors = componentErrors.ToArray();
        _sseOperationErrors = sseOperationErrors.ToArray();
    }

    /// <summary>Also retains shared doubled-product errors and independent terminal rounding.</summary>
    /// <param name="raw">Four admitted stored curve-output ranges before the fixed contribution sign.</param>
    /// <param name="sseErrors">Nine complete native SSE errors for the original point proof.</param>
    /// <param name="factorError">Common factor deviation from its exact-real polynomial, including norm error.</param>
    /// <param name="componentErrors">Four independent multiplication/store residual magnitudes.</param>
    /// <param name="sseOperationErrors">Nine complete SSE-only errors retained as the original bound.</param>
    /// <param name="sseProductErrors">Nine reused doubled-product errors in xx, yy, zz, xy, xz, yz, xw, yw, zw order.</param>
    /// <param name="sseTerminalErrors">Nine row-major errors from terminal sums, differences and stores.</param>
    /// <exception cref="ArgumentException">A separated error shape or finite nonnegative value is invalid.</exception>
    internal SceneGranny2NormalizedRotationEvidence(ReadOnlySpan<Bound> raw, ReadOnlySpan<double> sseErrors,
        double factorError, ReadOnlySpan<double> componentErrors, ReadOnlySpan<double> sseOperationErrors,
        ReadOnlySpan<double> sseProductErrors, ReadOnlySpan<double> sseTerminalErrors)
        : this(raw, sseErrors, factorError, componentErrors, sseOperationErrors)
    {
        if (sseProductErrors.Length != 9 || sseTerminalErrors.Length != 9)
        {
            throw new ArgumentException("Shared SSE evidence requires nine product and nine terminal errors.");
        }

        foreach (var error in sseProductErrors)
        {
            if (!double.IsFinite(error) || error < 0)
            {
                throw new ArgumentException("SSE product errors must be finite and nonnegative.",
                    nameof(sseProductErrors));
            }
        }

        foreach (var error in sseTerminalErrors)
        {
            if (!double.IsFinite(error) || error < 0)
            {
                throw new ArgumentException("SSE terminal errors must be finite and nonnegative.",
                    nameof(sseTerminalErrors));
            }
        }

        _sseProductErrors = sseProductErrors.ToArray();
        _sseTerminalErrors = sseTerminalErrors.ToArray();
    }

    /// <summary>The original raw box, without a unit-length projection or a curve-time correlation assumption.</summary>
    internal ReadOnlySpan<Bound> Raw => _raw;

    /// <summary>Complete original finalization and SSE execution errors in row-major basis order.</summary>
    internal ReadOnlySpan<double> SseErrors => _sseErrors;

    /// <summary>Whether the complete factor, component and SSE-only separation was admitted.</summary>
    internal bool HasSeparatedErrors => _componentErrors.Length == 4;

    /// <summary>One common native factor residual against the exact-real polynomial of the raw squared norm.</summary>
    internal double FactorError { get; }

    /// <summary>Four independent final component multiplication/store residual magnitudes.</summary>
    internal ReadOnlySpan<double> ComponentErrors => _componentErrors;

    /// <summary>Only the executed SSE basis operations, excluding incoming component uncertainty.</summary>
    internal ReadOnlySpan<double> SseOperationErrors => _sseOperationErrors;

    /// <summary>Whether the complete reused-product and terminal-rounding separation was admitted.</summary>
    internal bool HasSharedSseErrors => _sseProductErrors.Length == 9;

    /// <summary>Reused doubled-product errors in xx, yy, zz, xy, xz, yz, xw, yw, zw order.</summary>
    internal ReadOnlySpan<double> SseProductErrors => _sseProductErrors;

    /// <summary>Independent row-major terminal errors, including both diagonal operations and their stores.</summary>
    internal ReadOnlySpan<double> SseTerminalErrors => _sseTerminalErrors;
}
