// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns bounded local-matrix keys and the separate analytic, runtime, storage and selector-bridge evidence.</summary>
/// <remarks>
///     The original immutable source remains available; no controls or raw quaternion amplitudes are replaced.
///     Outside the requested window, the destination must hold endpoint values. Interpolation uses sixteen independent
///     row-major components, never TRS decomposition. These bounds exclude destination clock conversion, interpolation
///     arithmetic, world composition, matrix layering, affine factorization and vertex displacement. Magnitude includes
///     admitted analytic envelopes as well as stored keys; unlike the older component converters, it is not key-only.
///     A writer choosing another magnitude domain must re-charge the absolute bounds in that domain.
/// </remarks>
public sealed class SceneGranny1SrtComponentConversionResult
{
    /// <summary>Publishes completed private buffers and aggregates already admitted interval evidence.</summary>
    /// <param name="source">The unchanged source owner.</param>
    /// <param name="times">Strictly increasing owned Float32 keys.</param>
    /// <param name="values">Sixteen row-major Float32 components per key.</param>
    /// <param name="segments">One interpolation policy and certificate per adjacent key pair.</param>
    /// <param name="firstPoint">The first endpoint's certificate, also covering zero-width windows.</param>
    /// <param name="magnitude">Maximum absolute stored component or one, whichever is greater.</param>
    internal SceneGranny1SrtComponentConversionResult(SceneGranny1SrtCurve source, float[] times, float[] values,
        SceneGranny1SrtComponentSegment[] segments, SceneGranny1SrtComponentSegment firstPoint, double magnitude)
    {
        Source = source;
        Times = Array.AsReadOnly(times);
        Values = Array.AsReadOnly(values);
        Segments = Array.AsReadOnly(segments);
        Magnitude = magnitude;
        Include(firstPoint);
        foreach (var segment in segments)
        {
            Include(segment);
        }
    }

    /// <summary>The exact retained input, including raw controls, mapping and source policies.</summary>
    public SceneGranny1SrtCurve Source { get; }

    /// <summary>Strictly increasing owned source-time keys, including both endpoints unless the window has zero width.</summary>
    public IReadOnlyList<float> Times { get; }

    /// <summary>Sixteen row-major matrix components per key, without tangent or decomposition fields.</summary>
    public IReadOnlyList<float> Values { get; }

    /// <summary>Times.Count minus one complete interval certificates and required interpolation policies.</summary>
    public IReadOnlyList<SceneGranny1SrtComponentSegment> Segments { get; }

    /// <summary>Max(1, absolute stored components, every interval reference envelope), covering the normalization budget.</summary>
    public double Magnitude { get; private set; }

    /// <summary>Maximum absolute source-runtime bound across endpoints and ordinary intervals.</summary>
    public double MaximumAbsoluteRuntimeError { get; private set; }

    /// <summary>Maximum normalized source-runtime bound.</summary>
    public double MaximumNormalizedRuntimeError { get; private set; }

    /// <summary>Maximum absolute endpoint-storage bound.</summary>
    public double MaximumAbsoluteStorageError { get; private set; }

    /// <summary>Maximum normalized endpoint-storage bound.</summary>
    public double MaximumNormalizedStorageError { get; private set; }

    /// <summary>Maximum absolute smooth linear-approximation bound; selector bridges have separate bounds.</summary>
    public double MaximumAbsoluteApproximationError { get; private set; }

    /// <summary>Maximum normalized smooth linear-approximation bound.</summary>
    public double MaximumNormalizedApproximationError { get; private set; }

    /// <summary>Maximum admitted per-interval total, excluding explicitly disclosed selector-bridge value error.</summary>
    public double MaximumAbsoluteComponentError { get; private set; }

    /// <summary>Maximum admitted per-interval normalized total, never exceeding the unchanged 1e-6 policy.</summary>
    public double MaximumNormalizedComponentError { get; private set; }

    /// <summary>Maximum complete absolute bridge value error, separate from ordinary-span admission.</summary>
    public double MaximumAbsoluteBridgeError { get; private set; }

    /// <summary>Maximum normalized bridge value error, which may exceed the ordinary component policy.</summary>
    public double MaximumNormalizedBridgeError { get; private set; }

    /// <summary>Maximum explicitly bounded selector-bridge time displacement, in source seconds.</summary>
    public double MaximumBoundaryShiftSeconds { get; private set; }

    /// <summary>Retains each maximum without combining unrelated component scales or losing bridge evidence.</summary>
    /// <param name="segment">One complete admitted interval or endpoint certificate.</param>
    private void Include(SceneGranny1SrtComponentSegment segment)
    {
        Magnitude = Math.Max(Magnitude, segment.ReferenceMagnitude);
        MaximumAbsoluteRuntimeError = Math.Max(MaximumAbsoluteRuntimeError, segment.MaximumAbsoluteRuntimeError);
        MaximumNormalizedRuntimeError = Math.Max(MaximumNormalizedRuntimeError, segment.MaximumNormalizedRuntimeError);
        MaximumAbsoluteStorageError = Math.Max(MaximumAbsoluteStorageError, segment.MaximumAbsoluteStorageError);
        MaximumNormalizedStorageError = Math.Max(MaximumNormalizedStorageError, segment.MaximumNormalizedStorageError);
        MaximumAbsoluteApproximationError =
            Math.Max(MaximumAbsoluteApproximationError, segment.MaximumAbsoluteApproximationError);
        MaximumNormalizedApproximationError = Math.Max(MaximumNormalizedApproximationError,
            segment.MaximumNormalizedApproximationError);
        MaximumAbsoluteComponentError = Math.Max(MaximumAbsoluteComponentError, segment.MaximumAbsoluteComponentError);
        MaximumNormalizedComponentError =
            Math.Max(MaximumNormalizedComponentError, segment.MaximumNormalizedComponentError);
        MaximumAbsoluteBridgeError = Math.Max(MaximumAbsoluteBridgeError, segment.MaximumAbsoluteBridgeError);
        MaximumNormalizedBridgeError = Math.Max(MaximumNormalizedBridgeError, segment.MaximumNormalizedBridgeError);
        MaximumBoundaryShiftSeconds = Math.Max(MaximumBoundaryShiftSeconds, segment.MaximumBoundaryShiftSeconds);
    }
}
