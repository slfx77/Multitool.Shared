// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Separates smooth local-matrix approximation from a disclosed Float32 selector bridge.</summary>
/// <remarks>All normalized bounds use max(1, the component's analytic reference envelope) before taking
/// maxima across components. Runtime, key storage and continuous linear-approximation errors are separate.
/// Bridge value error is a separate complete bound, not an increment to the ordinary total, and does not satisfy
/// the ordinary 1e-6 admission by implication.</remarks>
public readonly struct SceneGranny1SrtComponentSegment
{
    /// <summary>Retains finite conservative errors after a complete interval or endpoint has been certified.</summary>
    /// <param name="start">Inclusive source-time start.</param><param name="stop">Inclusive source-time stop.</param>
    /// <param name="runtime">Maximum absolute source runtime error.</param><param name="normalizedRuntime">Its normalized bound.</param>
    /// <param name="storage">Maximum absolute emitted-key storage error.</param><param name="normalizedStorage">Its normalized bound.</param>
    /// <param name="approximation">Maximum absolute smooth interpolation error.</param><param name="normalizedApproximation">Its normalized bound.</param>
    /// <param name="bridge">Maximum complete absolute bridge value error, or zero for a smooth interval.</param>
    /// <param name="normalizedBridge">The normalized bridge value bound.</param>
    /// <param name="boundaryShift">Maximum bridge time displacement in seconds, or zero.</param>
    /// <param name="referenceMagnitude">Maximum per-component reference envelope or one, matching normalization.</param>
    internal SceneGranny1SrtComponentSegment(float start, float stop, double runtime, double normalizedRuntime,
        double storage, double normalizedStorage, double approximation, double normalizedApproximation,
        double bridge = 0, double normalizedBridge = 0, double boundaryShift = 0, double referenceMagnitude = 1)
    {
        StartSeconds = start;
        StopSeconds = stop;
        MaximumAbsoluteRuntimeError = runtime;
        MaximumNormalizedRuntimeError = normalizedRuntime;
        MaximumAbsoluteStorageError = storage;
        MaximumNormalizedStorageError = normalizedStorage;
        MaximumAbsoluteApproximationError = approximation;
        MaximumNormalizedApproximationError = normalizedApproximation;
        MaximumAbsoluteComponentError = Sum(runtime, storage, approximation);
        MaximumNormalizedComponentError = Sum(normalizedRuntime, normalizedStorage, normalizedApproximation);
        MaximumAbsoluteBridgeError = bridge;
        MaximumNormalizedBridgeError = normalizedBridge;
        MaximumBoundaryShiftSeconds = boundaryShift;
        ReferenceMagnitude = referenceMagnitude;
    }

    /// <summary>The inclusive Float32 source-time start.</summary>
    public float StartSeconds { get; }
    /// <summary>The inclusive Float32 source-time stop.</summary>
    public float StopSeconds { get; }
    /// <summary>Whether the interval crosses an inclusive selector between adjacent Float32 source times.</summary>
    public bool IsSelectorBridge => MaximumBoundaryShiftSeconds > 0;
    /// <summary>STEP holds the left bridge key until its successor; other intervals interpolate LINEAR components.</summary>
    public SceneInterpolation Interpolation => IsSelectorBridge ? SceneInterpolation.Step : SceneInterpolation.Linear;
    /// <summary>The absolute qualified source-runtime versus continuous-reference error.</summary>
    public double MaximumAbsoluteRuntimeError { get; }
    /// <summary>The corresponding normalized source-runtime error.</summary>
    public double MaximumNormalizedRuntimeError { get; }
    /// <summary>The absolute error from storing analytically enclosed endpoint values as Float32.</summary>
    public double MaximumAbsoluteStorageError { get; }
    /// <summary>The corresponding normalized endpoint-storage error.</summary>
    public double MaximumNormalizedStorageError { get; }
    /// <summary>The absolute second-derivative linear-interpolation bound; zero on explicitly nonsmooth bridges.</summary>
    public double MaximumAbsoluteApproximationError { get; }
    /// <summary>The corresponding normalized smooth-interpolation error.</summary>
    public double MaximumNormalizedApproximationError { get; }
    /// <summary>The outward sum of runtime, storage and smooth-approximation bounds, excluding bridge value error.</summary>
    public double MaximumAbsoluteComponentError { get; }
    /// <summary>The outward sum admitted against the ordinary component budget, excluding bridge value error.</summary>
    public double MaximumNormalizedComponentError { get; }
    /// <summary>The complete absolute value bound across a bridge, including either endpoint's runtime and key error.</summary>
    public double MaximumAbsoluteBridgeError { get; }
    /// <summary>The bridge value bound normalized by the two endpoint reference envelopes.</summary>
    public double MaximumNormalizedBridgeError { get; }
    /// <summary>The maximum source-time displacement caused by holding a bridge's left key, in seconds.</summary>
    public double MaximumBoundaryShiftSeconds { get; }
    /// <summary>Max(1, every component's reference envelope); covers all denominators used to normalize this interval.</summary>
    public double ReferenceMagnitude { get; }

    /// <summary>Adds nonnegative proved bounds with outward binary64 rounding.</summary>
    /// <param name="first">The source-runtime bound.</param><param name="second">The key-storage bound.</param>
    /// <param name="third">The interpolation bound.</param><returns>A conservative total.</returns>
    private static double Sum(double first, double second, double third) =>
        (SceneClockInterval.Exact(first) + SceneClockInterval.Exact(second) + SceneClockInterval.Exact(third)).High;
}
