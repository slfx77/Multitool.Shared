// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Owns the stored Float32 keys of one helper channel that a Granny 2 track lowers to exactly.</summary>
/// <remarks>
///     A CUBICSPLINE channel stores, for every key, the incoming tangent, the value and the outgoing tangent, as
///     <see cref="SceneTransformTrack" /> and glTF do. Tangents are per second. A LINEAR channel stores one value per
///     key. A four-lane channel is a rotation, which is normalized after interpolation.
/// </remarks>
internal sealed class ModelGltfGranny2SpanChannel
{
    /// <summary>Takes ownership of completed key arrays after checking their shape.</summary>
    /// <param name="times">Finite, nonnegative and strictly increasing key seconds.</param>
    /// <param name="values">Key-major components: in, value and out per cubic key, or one value per linear key.</param>
    /// <param name="width">Three for translation or scale, four for an XYZW rotation.</param>
    /// <param name="interpolation">LINEAR or CUBICSPLINE.</param>
    /// <exception cref="ArgumentNullException">An array is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The width or interpolation is not supported.</exception>
    /// <exception cref="ArgumentException">The times or the value count do not fit the interpolation.</exception>
    internal ModelGltfGranny2SpanChannel(float[] times, float[] values, int width, SceneInterpolation interpolation)
    {
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(values);
        if (width is not (3 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(width), "A helper channel has three or four lanes.");
        }

        if (interpolation is not (SceneInterpolation.Linear or SceneInterpolation.CubicSpline))
        {
            throw new ArgumentOutOfRangeException(nameof(interpolation),
                "A Granny 2 span channel is LINEAR or CUBICSPLINE.");
        }

        var cubic = interpolation == SceneInterpolation.CubicSpline;
        if (times.Length < (cubic ? 2 : 1) || values.Length != checked(times.Length * width * (cubic ? 3 : 1)))
        {
            throw new ArgumentException("The key values do not match the key times and interpolation.",
                nameof(values));
        }

        for (var key = 0; key < times.Length; key++)
        {
            if (!float.IsFinite(times[key]) || times[key] < 0 || (key > 0 && times[key] <= times[key - 1]))
            {
                throw new ArgumentException("Key times must be finite, nonnegative and strictly increasing.",
                    nameof(times));
            }
        }

        Times = Array.AsReadOnly(times);
        Values = Array.AsReadOnly(values);
        Width = width;
        Interpolation = interpolation;
    }

    /// <summary>The key seconds.</summary>
    internal IReadOnlyList<float> Times { get; }

    /// <summary>The key-major stored components, in the layout of <see cref="SceneTransformTrack.Values" />.</summary>
    internal IReadOnlyList<float> Values { get; }

    /// <summary>The number of lanes of one value.</summary>
    internal int Width { get; }

    /// <summary>LINEAR or CUBICSPLINE.</summary>
    internal SceneInterpolation Interpolation { get; }

    /// <summary>The retained bytes of this channel, charged to the plan's working allowance.</summary>
    internal long Bytes => checked(256L + sizeof(float) * ((long)Times.Count + Values.Count));

    /// <summary>Evaluates the stored keys by the glTF rule in binary64.</summary>
    /// <param name="seconds">The clip time; times outside the keys hold the first or last value.</param>
    /// <param name="result">Receives <see cref="Width" /> components; a rotation is returned at unit length.</param>
    /// <returns>Whether the result is finite and, for a rotation, has a nonzero length.</returns>
    /// <exception cref="ArgumentException">The destination does not have <see cref="Width" /> lanes.</exception>
    internal bool Sample(double seconds, Span<double> result)
    {
        if (result.Length != Width)
        {
            throw new ArgumentException("The destination must hold one value.", nameof(result));
        }

        var cubic = Interpolation == SceneInterpolation.CubicSpline;
        var upper = UpperBound(seconds);
        if (upper == 0 || upper == Times.Count)
        {
            Read(upper == 0 ? 0 : Times.Count - 1, cubic ? 1 : 0, result);
            return Finish(result);
        }

        var lower = upper - 1;
        var duration = (double)Times[upper] - Times[lower];
        var amount = (seconds - Times[lower]) / duration;
        Span<double> first = stackalloc double[Width];
        Span<double> last = stackalloc double[Width];
        Read(lower, cubic ? 1 : 0, first);
        Read(upper, cubic ? 1 : 0, last);
        if (cubic)
        {
            Span<double> outgoing = stackalloc double[Width];
            Span<double> incoming = stackalloc double[Width];
            Read(lower, 2, outgoing);
            Read(upper, 0, incoming);
            ModelGltfGranny2SpanMath.Hermite(first, outgoing, incoming, last, duration, amount, result);
            return Finish(result);
        }

        if (Width == 4)
        {
            return ModelGltfGranny2SpanMath.Slerp(first, last, amount, result);
        }

        for (var lane = 0; lane < Width; lane++)
        {
            result[lane] = (1 - amount) * first[lane] + amount * last[lane];
        }

        return Finish(result);
    }

    /// <summary>Finds the first key strictly later than a time, as the reread does.</summary>
    private int UpperBound(double seconds)
    {
        var lower = 0;
        var upper = Times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (Times[middle] <= seconds)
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

    /// <summary>Copies one stored vector of a key: part 0 is the in-tangent, 1 the value, 2 the out-tangent.</summary>
    private void Read(int key, int part, Span<double> destination)
    {
        var offset = Interpolation == SceneInterpolation.CubicSpline ? (key * 3 + part) * Width : key * Width;
        for (var lane = 0; lane < Width; lane++)
        {
            destination[lane] = Values[offset + lane];
        }
    }

    /// <summary>Normalizes a rotation and reports whether every component is finite.</summary>
    private bool Finish(Span<double> result)
    {
        if (Width == 4 && !ModelGltfGranny2SpanMath.Normalize(result))
        {
            return false;
        }

        foreach (var component in result)
        {
            if (!double.IsFinite(component))
            {
                return false;
            }
        }

        return true;
    }
}
