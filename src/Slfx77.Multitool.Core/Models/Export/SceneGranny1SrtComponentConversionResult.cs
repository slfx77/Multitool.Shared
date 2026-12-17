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
///     A result made by sampled refinement (<see cref="IsCertified" /> false) has keys and LINEAR policies only: its
///     error bounds do not exist and reading one throws, so a missing certificate never appears as zero error. Its
///     measured deviation is in <see cref="Sampled" />.
/// </remarks>
public sealed class SceneGranny1SrtComponentConversionResult
{
    private double _approximation;
    private double _bridge;
    private double _component;
    private double _normalizedApproximation;
    private double _normalizedBridge;
    private double _normalizedComponent;
    private double _normalizedRuntime;
    private double _normalizedStorage;
    private double _runtime;
    private double _storage;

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

    /// <summary>Publishes sampled keys whose LINEAR segments carry no certificate, with their measured evidence.</summary>
    /// <param name="source">The unchanged source owner.</param>
    /// <param name="times">Strictly increasing owned Float32 keys.</param>
    /// <param name="values">Sixteen row-major Float32 components per key, the runtime's own samples.</param>
    /// <param name="segments">One LINEAR policy per adjacent key pair, with zero error fields and its magnitude.</param>
    /// <param name="magnitude">Maximum absolute stored component or one, whichever is greater.</param>
    /// <param name="sampled">The measured deviation and the certificate's refusal.</param>
    internal SceneGranny1SrtComponentConversionResult(SceneGranny1SrtCurve source, float[] times, float[] values,
        SceneGranny1SrtComponentSegment[] segments, double magnitude, SceneGranny1SrtSampledEvidence sampled)
    {
        Source = source;
        Times = Array.AsReadOnly(times);
        Values = Array.AsReadOnly(values);
        Segments = Array.AsReadOnly(segments);
        Magnitude = magnitude;
        Sampled = sampled;
        foreach (var segment in segments)
        {
            Magnitude = Math.Max(Magnitude, segment.ReferenceMagnitude);
        }
    }

    /// <summary>The exact retained input, including raw controls, mapping and source policies.</summary>
    public SceneGranny1SrtCurve Source { get; }

    /// <summary>Strictly increasing owned source-time keys, including both endpoints unless the window has zero width.</summary>
    public IReadOnlyList<float> Times { get; }

    /// <summary>Sixteen row-major matrix components per key, without tangent or decomposition fields.</summary>
    public IReadOnlyList<float> Values { get; }

    /// <summary>Times.Count minus one interval policies; their certificates exist only when the result is certified.</summary>
    public IReadOnlyList<SceneGranny1SrtComponentSegment> Segments { get; }

    /// <summary>Whether every interval carries the analytic certificate; false for a sampled result.</summary>
    public bool IsCertified => Sampled is null;

    /// <summary>The measured evidence of a sampled result, or null when the result is certified.</summary>
    public SceneGranny1SrtSampledEvidence? Sampled { get; }

    /// <summary>Max(1, absolute stored components, every interval reference envelope), covering the normalization budget.</summary>
    public double Magnitude { get; private set; }

    /// <summary>Maximum absolute source-runtime bound across endpoints and ordinary intervals.</summary>
    /// <exception cref="InvalidOperationException">The result is sampled and has no bound.</exception>
    public double MaximumAbsoluteRuntimeError => Certified(_runtime);

    /// <summary>Maximum normalized source-runtime bound.</summary>
    /// <exception cref="InvalidOperationException">The result is sampled and has no bound.</exception>
    public double MaximumNormalizedRuntimeError => Certified(_normalizedRuntime);

    /// <summary>Maximum absolute endpoint-storage bound.</summary>
    /// <exception cref="InvalidOperationException">The result is sampled and has no bound.</exception>
    public double MaximumAbsoluteStorageError => Certified(_storage);

    /// <summary>Maximum normalized endpoint-storage bound.</summary>
    /// <exception cref="InvalidOperationException">The result is sampled and has no bound.</exception>
    public double MaximumNormalizedStorageError => Certified(_normalizedStorage);

    /// <summary>Maximum absolute smooth linear-approximation bound; selector bridges have separate bounds.</summary>
    /// <exception cref="InvalidOperationException">The result is sampled and has no bound.</exception>
    public double MaximumAbsoluteApproximationError => Certified(_approximation);

    /// <summary>Maximum normalized smooth linear-approximation bound.</summary>
    /// <exception cref="InvalidOperationException">The result is sampled and has no bound.</exception>
    public double MaximumNormalizedApproximationError => Certified(_normalizedApproximation);

    /// <summary>Maximum admitted per-interval total, excluding explicitly disclosed selector-bridge value error.</summary>
    /// <exception cref="InvalidOperationException">The result is sampled and has no bound.</exception>
    public double MaximumAbsoluteComponentError => Certified(_component);

    /// <summary>Maximum admitted per-interval normalized total, never exceeding the unchanged 1e-6 policy.</summary>
    /// <exception cref="InvalidOperationException">The result is sampled and has no bound.</exception>
    public double MaximumNormalizedComponentError => Certified(_normalizedComponent);

    /// <summary>Maximum complete absolute bridge value error, separate from ordinary-span admission.</summary>
    /// <exception cref="InvalidOperationException">The result is sampled and has no bound.</exception>
    public double MaximumAbsoluteBridgeError => Certified(_bridge);

    /// <summary>Maximum normalized bridge value error, which may exceed the ordinary component policy.</summary>
    /// <exception cref="InvalidOperationException">The result is sampled and has no bound.</exception>
    public double MaximumNormalizedBridgeError => Certified(_normalizedBridge);

    /// <summary>
    ///     Maximum explicitly bounded selector-bridge time displacement, in source seconds; zero for a sampled result,
    ///     whose jumps are two keys one Float32 step apart rather than held bridges.
    /// </summary>
    public double MaximumBoundaryShiftSeconds { get; private set; }

    /// <summary>Retains each maximum without combining unrelated component scales or losing bridge evidence.</summary>
    /// <param name="segment">One complete admitted interval or endpoint certificate.</param>
    private void Include(SceneGranny1SrtComponentSegment segment)
    {
        Magnitude = Math.Max(Magnitude, segment.ReferenceMagnitude);
        _runtime = Math.Max(_runtime, segment.MaximumAbsoluteRuntimeError);
        _normalizedRuntime = Math.Max(_normalizedRuntime, segment.MaximumNormalizedRuntimeError);
        _storage = Math.Max(_storage, segment.MaximumAbsoluteStorageError);
        _normalizedStorage = Math.Max(_normalizedStorage, segment.MaximumNormalizedStorageError);
        _approximation = Math.Max(_approximation, segment.MaximumAbsoluteApproximationError);
        _normalizedApproximation = Math.Max(_normalizedApproximation, segment.MaximumNormalizedApproximationError);
        _component = Math.Max(_component, segment.MaximumAbsoluteComponentError);
        _normalizedComponent = Math.Max(_normalizedComponent, segment.MaximumNormalizedComponentError);
        _bridge = Math.Max(_bridge, segment.MaximumAbsoluteBridgeError);
        _normalizedBridge = Math.Max(_normalizedBridge, segment.MaximumNormalizedBridgeError);
        MaximumBoundaryShiftSeconds = Math.Max(MaximumBoundaryShiftSeconds, segment.MaximumBoundaryShiftSeconds);
    }

    /// <summary>Returns an analytic bound, refusing to present a sampled result's missing bound as zero.</summary>
    /// <param name="value">The aggregated certified bound.</param>
    /// <returns>The bound unchanged.</returns>
    /// <exception cref="InvalidOperationException">The result is sampled.</exception>
    private double Certified(double value)
    {
        return IsCertified
            ? value
            : throw new InvalidOperationException(
                "A sampled Granny SRT conversion has no analytic error bound; its measured deviation is in Sampled.");
    }
}
