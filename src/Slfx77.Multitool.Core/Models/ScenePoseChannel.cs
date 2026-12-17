using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Samples validated scalar/vector channels without modifying keys or accumulating prior samples.</summary>
internal static class ScenePoseChannel
{
    /// <summary>Samples components, scaling per-second cubic derivatives while preserving normalized Hermite tangents.</summary>
    /// <param name="times">Strictly increasing source times.</param>
    /// <param name="values">Complete key-major vectors or incoming/value/outgoing triples.</param>
    /// <param name="interpolation">The validated policy.</param>
    /// <param name="seconds">A finite absolute time; standard channels hold at their endpoints.</param>
    /// <param name="destination">The entire vector to write into unpublished storage.</param>
    /// <param name="cancellationToken">Cancellation checked during large morph vectors.</param>
    internal static void Sample(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation, float seconds, Span<float> destination, CancellationToken cancellationToken)
    {
        if (interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step or SceneInterpolation.CubicSpline
            or SceneInterpolation.Hermite))
        {
            throw new NotSupportedException("Source-curve interpolation requires its explicit payload sampler.");
        }

        var upper = UpperBound(times, seconds);
        var cubic = interpolation is SceneInterpolation.CubicSpline or SceneInterpolation.Hermite;
        var width = destination.Length;
        var parts = cubic ? 3 : 1;
        var lower = Math.Max(0, upper - 1);
        if (upper == 0 || upper == times.Count || interpolation == SceneInterpolation.Step)
        {
            var offset = (lower * parts + (cubic ? 1 : 0)) * width;
            for (var component = 0; component < width; component++)
            {
                if ((component & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                destination[component] = values[offset + component];
            }

            return;
        }

        var duration = (double)times[upper] - times[lower];
        var tangentScale = interpolation == SceneInterpolation.CubicSpline ? duration : 1;
        var amount = ((double)seconds - times[lower]) / duration;
        var squared = amount * amount;
        var cubed = squared * amount;
        for (var component = 0; component < width; component++)
        {
            if ((component & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            double value;
            if (cubic)
            {
                var first = lower * 3 * width + component;
                var second = upper * 3 * width + component;
                value = (2 * cubed - 3 * squared + 1) * values[first + width]
                        + (cubed - 2 * squared + amount) * tangentScale * values[first + 2 * width]
                        + (-2 * cubed + 3 * squared) * values[second + width]
                        + (cubed - squared) * tangentScale * values[second];
            }
            else
            {
                value = (1 - amount) * values[lower * width + component] + amount * values[upper * width + component];
            }

            destination[component] = (float)value;
            if (!float.IsFinite(destination[component]))
            {
                throw new ArithmeticException("Animation sampling produced a non-finite component.");
            }
        }
    }

    /// <summary>
    ///     Samples a driven source component without promoting a constant to keys or replacing a keyed curve with its
    ///     fallback.
    /// </summary>
    /// <param name="track">The validated exact-width constant or keyed transform component.</param>
    /// <param name="seconds">Signed source time after explicit clocks.</param>
    /// <param name="destination">The complete vector in unpublished storage.</param>
    /// <param name="cancellationToken">Cancels source sampling before writing output.</param>
    internal static void SampleTransform(SceneTransformTrack track, float seconds, Span<float> destination,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (track.State == SceneAnimationChannelState.NotDriven)
        {
            throw new InvalidOperationException("An undriven channel does not supply a sample.");
        }

        if (track.State == SceneAnimationChannelState.Constant)
        {
            for (var index = 0; index < destination.Length; index++)
            {
                destination[index] = track.StaticValue![index];
            }
        }
        else if (track.GrannyCurve is { } granny)
        {
            granny.Sample(seconds, destination, cancellationToken);
        }
        else if (track.Spline is { } spline)
        {
            spline.Sample(seconds, destination, cancellationToken);
        }
        else if (track.Interpolation == SceneInterpolation.Tbc)
        {
            SampleTbc(track.Times, track.Values, track.TbcParameters!, track.TbcEndpoints, seconds, destination,
                cancellationToken);
        }
        else
        {
            Sample(track.Times, track.Values, track.Interpolation, seconds, destination, cancellationToken);
        }
    }

    /// <summary>Samples the original morph policy into unpublished weights without adding a second playback clock.</summary>
    /// <param name="track">A validated complete morph channel.</param>
    /// <param name="seconds">Finite source time after the existing clip and track clocks.</param>
    /// <param name="destination">Exactly one slot per morph target.</param>
    /// <param name="cancellationToken">Cancels component sampling.</param>
    internal static void SampleMorph(SceneMorphTrack track, float seconds, Span<float> destination,
        CancellationToken cancellationToken)
    {
        if (track.Interpolation == SceneInterpolation.Tbc)
        {
            SampleTbc(track.Times, track.Weights, track.TbcParameters!, track.TbcEndpoints, seconds, destination,
                cancellationToken);
        }
        else
        {
            Sample(track.Times, track.Weights, track.Interpolation, seconds, destination, cancellationToken);
        }
    }

    /// <summary>
    ///     Evaluates component TBC with supplied boundaries and nonuniform interior tangents in O(log keys + width) time
    ///     and O(1) scratch.
    /// </summary>
    /// <param name="times">Validated increasing source times.</param>
    /// <param name="values">Validated key-major scalar/vector components.</param>
    /// <param name="parameters">Named original parameter set for every key.</param>
    /// <param name="endpoints">Explicit normalized boundary tangents for every multi-key curve.</param>
    /// <param name="seconds">Finite source time, holding endpoint values outside the source interval.</param>
    /// <param name="destination">Exactly one complete component vector in unpublished workspace storage.</param>
    /// <param name="cancellationToken">Cancels between components; the pose evaluator owns atomic publication.</param>
    /// <exception cref="ArithmeticException">A tangent or resulting component cannot be represented as a finite Float32 value.</exception>
    internal static void SampleTbc(IReadOnlyList<float> times, IReadOnlyList<float> values,
        IReadOnlyList<SceneTbcParameters> parameters, SceneTbcEndpointTangents? endpoints,
        float seconds, Span<float> destination, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var upper = UpperBound(times, seconds);
        var lower = Math.Max(0, upper - 1);
        var width = destination.Length;
        if (upper == 0 || upper == times.Count)
        {
            for (var component = 0; component < width; component++)
            {
                if ((component & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                destination[component] = values[lower * width + component];
            }

            return;
        }

        var amount = ((double)seconds - times[lower]) / ((double)times[upper] - times[lower]);
        var squared = amount * amount;
        var cubed = squared * amount;
        for (var component = 0; component < width; component++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var outgoing = SceneTbcTangents.GetComponent(times, values, width, parameters, endpoints,
                lower, component, cancellationToken).Outgoing;
            var incoming = SceneTbcTangents.GetComponent(times, values, width, parameters, endpoints,
                upper, component, cancellationToken).Incoming;
            var value = (2 * cubed - 3 * squared + 1) * values[lower * width + component]
                        + (cubed - 2 * squared + amount) * outgoing
                        + (-2 * cubed + 3 * squared) * values[upper * width + component]
                        + (cubed - squared) * incoming;
            destination[component] = (float)value;
            if (!float.IsFinite(destination[component]))
            {
                throw new ArithmeticException("TBC sampling produced a nonfinite component.");
            }
        }
    }

    /// <summary>Uses the declared quaternion interpolation, retaining Gamebryo signs and ordinary linear shortest-path Slerp.</summary>
    /// <param name="track">A validated four-component rotation channel.</param>
    /// <param name="seconds">Finite absolute sample time.</param>
    /// <param name="cancellationToken">Cancellation observed while sampling.</param>
    /// <returns>A unit quaternion without changing source signs or tangent vectors.</returns>
    /// <exception cref="ArithmeticException">The sampled quaternion is zero or non-finite.</exception>
    internal static Quaternion SampleRotation(SceneTransformTrack track, float seconds,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var upper = UpperBound(track.Times, seconds);
        Quaternion result;
        if (track.Interpolation == SceneInterpolation.GamebryoSquad)
        {
            result = SceneGamebryoSquad.Sample(track, seconds, cancellationToken);
        }
        else if (track.State == SceneAnimationChannelState.Keyed &&
                 track.Interpolation is SceneInterpolation.Linear or SceneInterpolation.GamebryoCounterWarpedNlerp &&
                 upper > 0 && upper < track.Times.Count)
        {
            var lower = upper - 1;
            var amount = (float)(((double)seconds - track.Times[lower]) /
                                 ((double)track.Times[upper] - track.Times[lower]));
            var first = ReadRotation(track.Values, lower * 4);
            var second = ReadRotation(track.Values, upper * 4);
            result = track.Interpolation == SceneInterpolation.GamebryoCounterWarpedNlerp
                ? SceneGamebryoRotation.InterpolateComponents(first, second, amount)
                : Quaternion.Slerp(first, second, amount);
        }
        else if (track.State == SceneAnimationChannelState.Keyed &&
                 track.Interpolation == SceneInterpolation.GamebryoCounterWarpedNlerp)
        {
            result = ReadRotation(track.Values, Math.Max(0, upper - 1) * 4);
        }
        else
        {
            Span<float> vector = stackalloc float[4];
            SampleTransform(track, seconds, vector, cancellationToken);
            result = new Quaternion(vector[0], vector[1], vector[2], vector[3]);
        }

        return NormalizeRotation(result, cancellationToken);
    }

    /// <summary>Samples independent scalar axes and composes their declared X-then-Y-then-Z rotation.</summary>
    /// <param name="track">The validated scalar axis curves, retaining their independent interpolation and key times.</param>
    /// <param name="seconds">Signed source time after the clip and controller clocks.</param>
    /// <param name="cancellationToken">Cancels each curve and final quaternion publication.</param>
    /// <returns>A unit quaternion formed as qZ times qY times qX in Hamilton notation.</returns>
    /// <exception cref="NotSupportedException">The declared axis order is not implemented.</exception>
    /// <exception cref="ArithmeticException">An axis or the resulting rotation is not finite and representable.</exception>
    internal static Quaternion SampleEulerRotation(SceneEulerRotationTrack track, float seconds,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (track.Order != SceneEulerOrder.Xyz)
        {
            throw new NotSupportedException("The declared Euler order is not implemented.");
        }

        Span<float> angles = stackalloc float[3];
        track.X.Sample(seconds, angles[..1], cancellationToken);
        track.Y.Sample(seconds, angles.Slice(1, 1), cancellationToken);
        track.Z.Sample(seconds, angles.Slice(2, 1), cancellationToken);
        var x = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angles[0]);
        var y = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angles[1]);
        var z = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angles[2]);
        return NormalizeRotation(z * y * x, cancellationToken);
    }

    /// <summary>Normalizes a sampled rotation in double precision without changing its source representation.</summary>
    /// <param name="result">The finite quaternion candidate.</param>
    /// <param name="cancellationToken">Cancels before returning the completed sample.</param>
    /// <returns>A finite unit quaternion.</returns>
    /// <exception cref="ArithmeticException">The quaternion is zero or nonfinite.</exception>
    private static Quaternion NormalizeRotation(Quaternion result, CancellationToken cancellationToken)
    {
        var length = Math.Sqrt((double)result.X * result.X + (double)result.Y * result.Y +
                               (double)result.Z * result.Z + (double)result.W * result.W);
        if (!double.IsFinite(length) || length == 0)
        {
            throw new ArithmeticException("Animation sampling produced an undefined rotation.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new Quaternion((float)(result.X / length), (float)(result.Y / length), (float)(result.Z / length),
            (float)(result.W / length));
    }

    /// <summary>Reads one validated XYZW key without altering it.</summary>
    /// <param name="values">Complete source components.</param>
    /// <param name="offset">The key's first component.</param>
    /// <returns>The authored quaternion.</returns>
    private static Quaternion ReadRotation(IReadOnlyList<float> values, int offset)
    {
        return new Quaternion(values[offset], values[offset + 1], values[offset + 2], values[offset + 3]);
    }

    /// <summary>Finds the first key strictly later than the sample, preserving exact STEP boundaries.</summary>
    /// <param name="times">Validated increasing source times.</param>
    /// <param name="seconds">The finite sample time.</param>
    /// <returns>The next key index, or the key count.</returns>
    private static int UpperBound(IReadOnlyList<float> times, float seconds)
    {
        var lower = 0;
        var upper = times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] <= seconds)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower;
    }
}
