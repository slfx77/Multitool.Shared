// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Converts normalized-segment Hermite or component TBC tangents into per-second cubic derivatives.</summary>
/// <remarks>
///     Callers first validate the complete immutable source curve. This helper checks immediate input shape
///     and output representability; it does not rescan all source values or infer a time origin, clock, target or rotation
///     policy. Signed times and arbitrary positive component widths are retained. Conversion does not establish an error
///     certificate for rounded derivatives; a writer must admit that precision independently.
/// </remarks>
public static class SceneSourceCurveConversion
{
    /// <summary>Checks the complete conversion without allocating an output-sized buffer.</summary>
    /// <param name="times">Validated finite, strictly increasing source seconds, including signed times.</param>
    /// <param name="values">Validated key-major Hermite incoming/value/outgoing triples or TBC values.</param>
    /// <param name="width">The positive complete component count per value and tangent.</param>
    /// <param name="interpolation">Hermite or component TBC interpolation.</param>
    /// <param name="parameters">One named parameter set per TBC key; null for Hermite.</param>
    /// <param name="endpoints">Explicit normalized-segment TBC boundaries when more than one key exists.</param>
    /// <param name="cancellationToken">Cancels before conversion and between keys and component batches.</param>
    /// <exception cref="ArgumentNullException">A required input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The width is not positive or the interpolation is unsupported.</exception>
    /// <exception cref="ArgumentException">The immediate key shape or TBC declarations are inconsistent.</exception>
    /// <exception cref="NotSupportedException">
    ///     Output extent or a derivative cannot be represented without overflow or nonzero
    ///     underflow.
    /// </exception>
    /// <exception cref="ArithmeticException">TBC evaluation cannot represent an intermediate normalized tangent.</exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled.</exception>
    public static void Validate(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = ValidateShape(times, values, width, interpolation, parameters, endpoints);
        Traverse(times, values, width, interpolation, parameters, endpoints, null, cancellationToken);
    }

    /// <summary>Creates independent cubic derivative triples, or one held value for a singleton source.</summary>
    /// <param name="times">Validated finite, strictly increasing source seconds, including signed times.</param>
    /// <param name="values">Validated key-major Hermite incoming/value/outgoing triples or TBC values.</param>
    /// <param name="width">The positive complete component count per value and tangent.</param>
    /// <param name="interpolation">Hermite or component TBC interpolation.</param>
    /// <param name="parameters">One named parameter set per TBC key; null for Hermite.</param>
    /// <param name="endpoints">Explicit normalized-segment TBC boundaries when more than one key exists.</param>
    /// <param name="cancellationToken">Cancels before allocation and between keys and component batches.</param>
    /// <returns>
    ///     STEP and one value for a singleton; otherwise CUBICSPLINE with per-second derivatives.
    ///     Unused first incoming and last outgoing derivatives are zero. Source buffers remain unchanged.
    /// </returns>
    /// <exception cref="ArgumentNullException">A required input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The width is not positive or the interpolation is unsupported.</exception>
    /// <exception cref="ArgumentException">The immediate key shape or TBC declarations are inconsistent.</exception>
    /// <exception cref="NotSupportedException">
    ///     Output extent or a derivative cannot be represented without overflow or nonzero
    ///     underflow.
    /// </exception>
    /// <exception cref="ArithmeticException">TBC evaluation cannot represent an intermediate normalized tangent.</exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled; no incomplete output is returned.</exception>
    public static (SceneInterpolation Interpolation, float[] Values) Lower(IReadOnlyList<float> times,
        IReadOnlyList<float> values, int width, SceneInterpolation interpolation,
        IReadOnlyList<SceneTbcParameters>? parameters, SceneTbcEndpointTangents? endpoints,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var count = ValidateShape(times, values, width, interpolation, parameters, endpoints);
        var output = new float[count];
        Traverse(times, values, width, interpolation, parameters, endpoints, output, cancellationToken);
        return (times.Count == 1 ? SceneInterpolation.Step : SceneInterpolation.CubicSpline, output);
    }

    /// <summary>Checks immediate shape and output extent without rescanning validated source payloads.</summary>
    /// <param name="times">Original ordered key times.</param>
    /// <param name="values">Original key-major scalar payload.</param>
    /// <param name="width">Complete key component count.</param>
    /// <param name="interpolation">The requested source tangent policy.</param>
    /// <param name="parameters">Named TBC parameters, or null.</param>
    /// <param name="endpoints">Explicit TBC boundaries, or null.</param>
    /// <returns>The checked output scalar count.</returns>
    private static int ValidateShape(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints)
    {
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        if (interpolation is not (SceneInterpolation.Hermite or SceneInterpolation.Tbc))
        {
            throw new ArgumentOutOfRangeException(nameof(interpolation));
        }

        if (times.Count == 0)
        {
            throw new ArgumentException("Source conversion requires at least one key.", nameof(times));
        }

        var count = OutputCount(times.Count, width);
        var sourceCount = (long)times.Count * width * (interpolation == SceneInterpolation.Hermite ? 3 : 1);
        if (sourceCount != values.Count)
        {
            throw new ArgumentException("Source times and values must describe complete component keys.",
                nameof(values));
        }

        if (interpolation == SceneInterpolation.Hermite)
        {
            if (parameters is not null || endpoints is not null)
            {
                throw new ArgumentException("Hermite conversion cannot carry TBC declarations.", nameof(parameters));
            }
        }
        else
        {
            ArgumentNullException.ThrowIfNull(parameters);
            if (parameters.Count != times.Count || (times.Count > 1 && endpoints is null) ||
                (endpoints is not null &&
                 (endpoints.StartOutgoing.Count != width || endpoints.EndIncoming.Count != width)))
            {
                throw new ArgumentException(
                    "TBC conversion requires matching parameters and explicit multi-key boundaries.",
                    nameof(parameters));
            }
        }

        return count;
    }

    /// <summary>Checks array arithmetic before allocation and never truncates an oversized curve.</summary>
    /// <param name="keys">The positive source key count.</param>
    /// <param name="width">The positive complete component count.</param>
    /// <returns>The representable output scalar count.</returns>
    private static int OutputCount(int keys, int width)
    {
        var components = (long)keys * width;
        var stride = keys == 1 ? 1 : 3;
        if (components > Array.MaxLength / stride)
        {
            throw new NotSupportedException("The derived curve exceeds the supported float-array extent.");
        }

        return checked((int)(components * stride));
    }

    /// <summary>Shares admission and emission with constant auxiliary space per source component.</summary>
    /// <param name="times">Original finite ordered key times.</param>
    /// <param name="values">Original validated source components.</param>
    /// <param name="width">The complete value and tangent width.</param>
    /// <param name="interpolation">Hermite or TBC source semantics.</param>
    /// <param name="parameters">Original named TBC parameters, if applicable.</param>
    /// <param name="endpoints">Explicit normalized TBC boundary tangents, if applicable.</param>
    /// <param name="output">The checked private destination, or null for admission only.</param>
    /// <param name="cancellationToken">Cancels traversal before any incomplete result can escape.</param>
    private static void Traverse(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints,
        float[]? output, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var hermite = interpolation == SceneInterpolation.Hermite;
        if (times.Count == 1)
        {
            for (var component = 0; component < width; component++)
            {
                if ((component & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (output is not null)
                {
                    output[component] = values[(hermite ? width : 0) + component];
                }
            }

            return;
        }

        for (var key = 0; key < times.Count; key++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var component = 0; component < width; component++)
            {
                if ((component & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var pair = hermite
                    ? default
                    : SceneTbcTangents.GetComponent(times, values, width,
                        parameters!, endpoints, key, component, cancellationToken);
                var source = (key * (hermite ? 3 : 1) + (hermite ? 1 : 0)) * width + component;
                var input = key == 0
                    ? 0
                    : Derivative(hermite ? values[source - width] : pair.Incoming,
                        (double)times[key] - times[key - 1]);
                var exit = key == times.Count - 1
                    ? 0
                    : Derivative(hermite ? values[source + width] : pair.Outgoing,
                        (double)times[key + 1] - times[key]);
                if (output is null)
                {
                    continue;
                }

                var destination = (key * 3 + 1) * width + component;
                output[destination - width] = input;
                output[destination] = values[source];
                output[destination + width] = exit;
            }
        }
    }

    /// <summary>Converts one normalized tangent, refusing overflow and nonzero underflow instead of flattening the curve.</summary>
    /// <param name="tangent">The original finite normalized-segment tangent.</param>
    /// <param name="interval">The positive adjacent key interval in seconds.</param>
    /// <returns>The finite per-second Float32 derivative.</returns>
    internal static float Derivative(float tangent, double interval)
    {
        var result = (float)(tangent / interval);
#pragma warning disable S1244 // Exact zero detects representational underflow without rejecting valid small derivatives.
        if (!float.IsFinite(result) || (tangent != 0 && result == 0))
        {
            throw new NotSupportedException(
                "A normalized source tangent cannot be represented in float32 per-second units.");
        }
#pragma warning restore S1244
        return result;
    }
}
