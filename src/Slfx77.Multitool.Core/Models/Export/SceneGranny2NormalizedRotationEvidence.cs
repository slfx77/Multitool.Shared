// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns a qualified raw quaternion box and its completed native normalized SSE basis errors.</summary>
/// <remarks>Only the admitted stable-sign polynomial finalizer supplies this evidence. Each error measures
/// the actual stored SSE lane against its exact-real raw-quaternion polynomial, including the original norm,
/// factor, component and basis operations. Storage and construction are O(1): four intervals and nine errors.
/// This immutable owner retains no source samples, normalization graph, enumeration or point-specific cache.</remarks>
internal sealed class SceneGranny2NormalizedRotationEvidence
{
    private readonly Bound[] _raw;
    private readonly double[] _sseErrors;

    /// <summary>Copies completed source evidence without recomputing any native operation.</summary>
    /// <param name="raw">Four admitted stored curve-output ranges before the fixed contribution sign.</param>
    /// <param name="sseErrors">Nine row-major native SSE errors relative to the same raw polynomial.</param>
    /// <exception cref="ArgumentException">Either shape or a finite ordered evidence value is invalid.</exception>
    internal SceneGranny2NormalizedRotationEvidence(ReadOnlySpan<Bound> raw, ReadOnlySpan<double> sseErrors)
    {
        if (raw.Length != 4 || sseErrors.Length != 9)
            throw new ArgumentException("Normalized rotation evidence requires four raw lanes and nine errors.");
        foreach (var value in raw)
            if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High)
                throw new ArgumentException("Raw rotation evidence must be finite and ordered.", nameof(raw));
        foreach (var error in sseErrors)
            if (!double.IsFinite(error) || error < 0)
                throw new ArgumentException("Native SSE errors must be finite and nonnegative.", nameof(sseErrors));
        _raw = raw.ToArray();
        _sseErrors = sseErrors.ToArray();
    }

    /// <summary>The original raw box, without a unit-length projection or a curve-time correlation assumption.</summary>
    internal ReadOnlySpan<Bound> Raw => _raw;

    /// <summary>Complete original finalization and SSE execution errors in row-major basis order.</summary>
    internal ReadOnlySpan<double> SseErrors => _sseErrors;
}
