// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Evaluates component TBC tangents with explicit boundary values and interval-adjusted interior differences.</summary>
/// <remarks>
///     The interior formula follows the scalar and position CalculateDVals evidence retained in
///     BethesdaMultitool's tbc_engine_oracle receipt. The receipt does not prove engine endpoint or quaternion
///     Squad behavior. No endpoint neighbors are fabricated and no rotation interpretation is performed here.
/// </remarks>
public static class SceneTbcTangents
{
    /// <summary>Writes one key's incoming and outgoing tangents without allocating or changing the source track.</summary>
    /// <param name="times">Structurally validated finite, strictly increasing source times.</param>
    /// <param name="values">Structurally validated finite key-major values; exactly times.Count times componentCount scalars.</param>
    /// <param name="componentCount">The positive width of each key and tangent.</param>
    /// <param name="parameters">One immutable named parameter set per key.</param>
    /// <param name="endpoints">Explicit normalized-segment boundaries, required when sampling a boundary of a multi-key track.</param>
    /// <param name="keyIndex">The key whose tangents are requested.</param>
    /// <param name="incoming">At least componentCount writable elements, separate from inputs and outgoing storage.</param>
    /// <param name="outgoing">At least componentCount writable elements, separate from inputs and incoming storage.</param>
    /// <param name="cancellationToken">Cancels before evaluation and during component traversal.</param>
    /// <exception cref="ArgumentNullException">A required input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The width or key index is outside its valid range.</exception>
    /// <exception cref="ArgumentException">Immediate input shape, neighboring times or output storage are invalid.</exception>
    /// <exception cref="ArithmeticException">A tangent overflows Float32 or a nonzero tangent underflows to zero.</exception>
    /// <exception cref="OperationCanceledException">Evaluation was canceled.</exception>
    /// <remarks>
    ///     Callers must validate the immutable complete track once before evaluation and must not alias
    ///     destination storage with the source lists. This method checks immediate shape and the sampled neighborhood,
    ///     not all keys. It costs O(componentCount) time, O(1) auxiliary space and allocates nothing per call.
    ///     A single key yields zero tangents. The unused first incoming and final outgoing tangents are zero.
    ///     Trailing destination elements remain untouched; cancellation or invalid data can leave partial output.
    /// </remarks>
    public static void Get(IReadOnlyList<float> times, IReadOnlyList<float> values, int componentCount,
        IReadOnlyList<SceneTbcParameters> parameters, SceneTbcEndpointTangents? endpoints, int keyIndex,
        Span<float> incoming, Span<float> outgoing, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateShape(times, values, componentCount, parameters, keyIndex);
        if (incoming.Length < componentCount || outgoing.Length < componentCount)
        {
            throw new ArgumentException("TBC tangent destinations must contain the complete component vector.",
                nameof(incoming));
        }

        if (incoming[..componentCount].Overlaps(outgoing[..componentCount]))
        {
            throw new ArgumentException("TBC tangent destinations must not overlap.", nameof(outgoing));
        }

        for (var component = 0; component < componentCount; component++)
        {
            var pair = GetComponent(times, values, componentCount, parameters, endpoints, keyIndex, component,
                cancellationToken);
            incoming[component] = pair.Incoming;
            outgoing[component] = pair.Outgoing;
        }
    }

    /// <summary>Computes one component's tangent pair without allocating a vector or retaining source references.</summary>
    /// <param name="times">Structurally validated finite, strictly increasing source times.</param>
    /// <param name="values">Structurally validated finite key-major values.</param>
    /// <param name="componentCount">The positive width of each complete key.</param>
    /// <param name="parameters">One immutable named parameter set per key.</param>
    /// <param name="endpoints">Explicit normalized-segment boundary vectors; required at multi-key boundaries.</param>
    /// <param name="keyIndex">The exact key to evaluate.</param>
    /// <param name="componentIndex">The component within that key.</param>
    /// <param name="cancellationToken">Cancels before evaluation or before returning the completed pair.</param>
    /// <returns>The incoming and outgoing normalized-segment tangents; unused boundary tangents are zero.</returns>
    /// <exception cref="ArgumentNullException">A required list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Width, key index or component index is invalid.</exception>
    /// <exception cref="ArgumentException">Immediate shape, endpoint values or neighboring times are invalid.</exception>
    /// <exception cref="ArithmeticException">A tangent overflows Float32 or a nonzero tangent underflows to zero.</exception>
    /// <exception cref="OperationCanceledException">Evaluation was canceled.</exception>
    /// <remarks>
    ///     Requires the same immutable validated source contract as Get. Time and auxiliary space are
    ///     O(1), independent of key count and vector width. No endpoint convention or quaternion semantics are inferred.
    /// </remarks>
    public static (float Incoming, float Outgoing) GetComponent(IReadOnlyList<float> times, IReadOnlyList<float> values,
        int componentCount, IReadOnlyList<SceneTbcParameters> parameters, SceneTbcEndpointTangents? endpoints,
        int keyIndex, int componentIndex, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateShape(times, values, componentCount, parameters, keyIndex);
        if (componentIndex < 0 || componentIndex >= componentCount)
        {
            throw new ArgumentOutOfRangeException(nameof(componentIndex));
        }

        if (times.Count == 1)
        {
            return (0, 0);
        }

        if (keyIndex == 0 || keyIndex == times.Count - 1)
        {
            if (endpoints is null || endpoints.StartOutgoing.Count != componentCount)
            {
                throw new ArgumentException(
                    "A multi-key boundary requires explicit tangents matching the component count.", nameof(endpoints));
            }

            cancellationToken.ThrowIfCancellationRequested();
            return keyIndex == 0
                ? (0, endpoints.StartOutgoing[componentIndex])
                : (endpoints.EndIncoming[componentIndex], 0);
        }

        var previousLength = (double)times[keyIndex] - times[keyIndex - 1];
        var nextLength = (double)times[keyIndex + 1] - times[keyIndex];
        if (!double.IsFinite(previousLength) || !double.IsFinite(nextLength) || previousLength <= 0 || nextLength <= 0)
        {
            throw new ArgumentException("TBC neighboring times must be finite and strictly increasing.", nameof(times));
        }

        var parameter = parameters[keyIndex] ??
                        throw new ArgumentException("TBC parameters cannot contain null entries.", nameof(parameters));
        var factor = (1d - parameter.Tension) * .5d;
        var plusBias = 1d + parameter.Bias;
        var minusBias = 1d - parameter.Bias;
        var plusContinuity = 1d + parameter.Continuity;
        var minusContinuity = 1d - parameter.Continuity;
        var incomingPrevious = factor * minusContinuity * plusBias;
        var incomingNext = factor * plusContinuity * minusBias;
        var outgoingPrevious = factor * plusContinuity * plusBias;
        var outgoingNext = factor * minusContinuity * minusBias;
        var totalLength = previousLength + nextLength;
        var incomingScale = 2d * previousLength / totalLength;
        var outgoingScale = 2d * nextLength / totalLength;
        var at = keyIndex * componentCount + componentIndex;
        var previousDifference = (double)values[at] - values[at - componentCount];
        var nextDifference = (double)values[at + componentCount] - values[at];
        var enteringValue = (incomingPrevious * previousDifference + incomingNext * nextDifference) * incomingScale;
        var leavingValue = (outgoingPrevious * previousDifference + outgoingNext * nextDifference) * outgoingScale;
        var entering = (float)enteringValue;
        var leaving = (float)leavingValue;
#pragma warning disable S1244 // Exact zero detects representational underflow; an epsilon would discard valid small tangents.
        if (!float.IsFinite(entering) || !float.IsFinite(leaving) ||
            (enteringValue != 0d && entering == 0f) || (leavingValue != 0d && leaving == 0f))
        {
            throw new ArithmeticException(
                "TBC evaluation produced a tangent outside the nonzero finite Float32 range.");
        }
#pragma warning restore S1244
        cancellationToken.ThrowIfCancellationRequested();
        return (entering, leaving);
    }

    /// <summary>Checks constant-time structural prerequisites without rescanning the complete track.</summary>
    /// <param name="times">The source times.</param>
    /// <param name="values">The key-major values.</param>
    /// <param name="componentCount">The requested component width.</param>
    /// <param name="parameters">The per-key parameters.</param>
    /// <param name="keyIndex">The requested key.</param>
    private static void ValidateShape(IReadOnlyList<float> times, IReadOnlyList<float> values, int componentCount,
        IReadOnlyList<SceneTbcParameters> parameters, int keyIndex)
    {
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(componentCount);
        if (keyIndex < 0 || keyIndex >= times.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(keyIndex));
        }

        if ((long)times.Count * componentCount != values.Count || parameters.Count != times.Count)
        {
            throw new ArgumentException("TBC times, values and parameters must describe the same complete keys.",
                nameof(values));
        }
    }
}
