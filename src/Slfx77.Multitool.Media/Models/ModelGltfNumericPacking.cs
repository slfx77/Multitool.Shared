// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Interval = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Packs independent numeric components using union knots and continuously certified polynomial subdivision.</summary>
/// <remarks>
///     Inputs normally have their clocks lowered; source-curve conversion may explicitly retain signed time.
///     Varying STEP and continuous components cannot share
///     one lossless interpolation policy. Cubic packing retains both one-sided derivatives at every union knot;
///     interval Bezier-control differences bound the additional absolute error without sampling a time grid.
/// </remarks>
internal static class ModelGltfNumericPacking
{
    /// <summary>The default additional absolute component-error allowance, separate from source/clock conversion.</summary>
    internal const double DefaultAllowedError = 0.0000005;

    /// <summary>The default numeric working limit, including borrowed inputs and two output copies.</summary>
    internal const long DefaultMaximumWorkingBytes = 128L * 1024 * 1024;

    /// <summary>Certifies or emits independent numeric components on one complete union-knot sampler.</summary>
    /// <param name="components">Borrowed source component mappings; output component identities must be unique.</param>
    /// <param name="outputWidth">Complete output width, including components retained at their rest defaults.</param>
    /// <param name="defaults">Exact rest vector, or null for zero in every untouched component.</param>
    /// <param name="emit">Whether to allocate and return numeric output after bounded admission.</param>
    /// <param name="token">Cancels source validation, knot collection, certification and emission.</param>
    /// <param name="keyCount">Complete union-knot count, suitable for the caller's document budget.</param>
    /// <param name="workingBytes">Conservative numeric bytes including input storage, union storage and two output copies.</param>
    /// <param name="maximumError">Maximum continuous absolute component error introduced by packing alone.</param>
    /// <param name="allowedError">Finite nonnegative absolute packing allowance.</param>
    /// <param name="maximumWorkingBytes">Positive caller limit on numeric working storage.</param>
    /// <param name="maximumKeys">Positive caller limit, no larger than the shared derived-key bound.</param>
    /// <param name="allowSignedTimes">Whether these are source-time curves whose common clock will be lowered after packing.</param>
    /// <returns>The read-only numeric output when emitting, otherwise null.</returns>
    /// <exception cref="InvalidDataException">An input shape, component mapping or standard numeric domain is invalid.</exception>
    /// <exception cref="NotSupportedException">Interpolation, extent, budget or precision cannot be preserved.</exception>
    internal static ModelGltfNumericCurve? Build(IReadOnlyList<ModelGltfNumericComponent> components,
        int outputWidth, IReadOnlyList<float>? defaults, bool emit, CancellationToken token,
        out int keyCount, out long workingBytes, out double maximumError,
        double allowedError = DefaultAllowedError, long maximumWorkingBytes = DefaultMaximumWorkingBytes,
        int maximumKeys = ModelGltfSplineBudget.MaximumKeys, bool allowSignedTimes = false)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(components);
        if (!double.IsFinite(allowedError) || allowedError < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(allowedError));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWorkingBytes);
        if (maximumKeys is < 1 or > ModelGltfSplineBudget.MaximumKeys)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumKeys));
        }

        if (outputWidth < 1 || components.Count == 0 || components.Count > outputWidth ||
            (defaults is not null && defaults.Count != outputWidth))
        {
            throw new InvalidDataException(
                "Numeric packing requires a positive complete width and distinct component mappings.");
        }

        if (8L * outputWidth > maximumWorkingBytes)
        {
            throw new NotSupportedException("Packed numeric components exceed the numeric working budget.");
        }

        var sources = Validate(components, outputWidth, maximumWorkingBytes, maximumKeys, allowSignedTimes, token,
            out var sourceBytes);
        var interpolation = Policy(components, token);
        var cubic = interpolation == SceneInterpolation.CubicSpline;
        var bytesPerKey = checked(8L * outputWidth * (cubic ? 3 : 1) + 80);
        var affordableKeys = Math.Min(maximumKeys, (maximumWorkingBytes - sourceBytes) / bytesPerKey);
        var knots = new SortedSet<float>();
        foreach (var curve in sources)
        {
            foreach (var time in curve.Times)
            {
                token.ThrowIfCancellationRequested();
                knots.Add(time);
                if (knots.Count > maximumKeys)
                {
                    throw new NotSupportedException("Numeric union knots exceed the derived output-key limit.");
                }

                if (knots.Count > affordableKeys)
                {
                    throw new NotSupportedException("Packed numeric components exceed the numeric working budget.");
                }
            }
        }

        keyCount = knots.Count;
        var extent = checked((long)keyCount * outputWidth * (cubic ? 3 : 1));
        // Two immutable output copies, source inputs and conservative union-tree/array storage coexist.
        workingBytes = checked(sourceBytes + extent * 8 + (long)keyCount * 80);
        if (extent > Array.MaxLength || workingBytes > maximumWorkingBytes)
        {
            throw new NotSupportedException("Packed numeric components exceed the numeric working budget.");
        }

        if (defaults is not null)
        {
            for (var component = 0; component < outputWidth; component++)
            {
                if ((component & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                if (!float.IsFinite(defaults[component]))
                {
                    throw new InvalidDataException("Numeric rest components must be finite.");
                }
            }
        }

        token.ThrowIfCancellationRequested();
        var times = knots.ToArray();
        var values = emit ? new float[(int)extent] : null;
        if (values is not null && defaults is not null)
        {
            for (var key = 0; key < keyCount; key++)
            {
                token.ThrowIfCancellationRequested();
                for (var component = 0; component < outputWidth; component++)
                {
                    if ((component & 1023) == 0)
                    {
                        token.ThrowIfCancellationRequested();
                    }

                    values[(key * (cubic ? 3 : 1) + (cubic ? 1 : 0)) * outputWidth + component] = defaults[component];
                }
            }
        }

        maximumError = 0;
        foreach (var source in components)
        {
            var component = source.OutputComponent;
            for (var key = 0; key < times.Length; key++)
            {
                token.ThrowIfCancellationRequested();
                var value = Sample(source, times[key], false, false);
                var rounded = Rounded(value);
                maximumError = Math.Max(maximumError, Difference(value, rounded));
                if (values is not null)
                {
                    var offset = (key * (cubic ? 3 : 1) + (cubic ? 1 : 0)) * outputWidth + component;
                    values[offset] = rounded;
                    if (cubic)
                    {
                        values[offset - outputWidth] = Rounded(Sample(source, times[key], true, true));
                        values[offset + outputWidth] = Rounded(Sample(source, times[key], true, false));
                    }
                }

                if (key + 1 < times.Length && interpolation != SceneInterpolation.Step)
                {
                    maximumError = Math.Max(maximumError, SegmentError(source, times[key], times[key + 1], cubic));
                }

                if (!double.IsFinite(maximumError) || maximumError > allowedError)
                {
                    throw new NotSupportedException(
                        "Numeric union-knot packing exceeds its reserved absolute component error.");
                }
            }
        }

        token.ThrowIfCancellationRequested();
        return values is null
            ? null
            : new ModelGltfNumericCurve(Array.AsReadOnly(times), Array.AsReadOnly(values), outputWidth, interpolation);
    }

    /// <summary>Checks immutable input extents and unique component destinations before allocating union storage.</summary>
    /// <param name="components">The source-to-output component declarations.</param>
    /// <param name="width">The complete positive output width.</param>
    /// <param name="maximumBytes">Caller working bound including all distinct borrowed inputs.</param>
    /// <param name="maximumKeys">Caller bound on one source and the eventual union.</param>
    /// <param name="allowSignedTimes">Whether source-time packing precedes common clock conversion.</param>
    /// <param name="token">Cancels validation of every component, source key and numeric payload.</param>
    /// <param name="bytes">Conservative source bytes, counting each borrowed curve identity once.</param>
    /// <returns>Distinct curve identities whose knots enter the union.</returns>
    private static HashSet<ModelGltfNumericCurve> Validate(IReadOnlyList<ModelGltfNumericComponent> components,
        int width, long maximumBytes, int maximumKeys, bool allowSignedTimes, CancellationToken token, out long bytes)
    {
        var sources = new HashSet<ModelGltfNumericCurve>();
        var outputs = new HashSet<int>();
        bytes = 0;
        foreach (var component in components)
        {
            token.ThrowIfCancellationRequested();
            var curve = component.Curve;
            if (curve is null || curve.Width is < 1 or > 4 ||
                (uint)component.SourceComponent >= (uint)curve.Width ||
                (uint)component.OutputComponent >= (uint)width ||
                !outputs.Add(component.OutputComponent))
            {
                throw new InvalidDataException(
                    "Numeric packing requires valid source components and unique output components.");
            }

            if (!sources.Add(curve))
            {
                continue;
            }

            if (curve.Interpolation is not (SceneInterpolation.Step or SceneInterpolation.Linear
                or SceneInterpolation.CubicSpline))
            {
                throw new NotSupportedException("Numeric packing requires standard STEP, LINEAR or CUBICSPLINE input.");
            }

            if (curve.Times.Count == 0 || (long)curve.Times.Count * curve.Width *
                (curve.Interpolation == SceneInterpolation.CubicSpline ? 3 : 1) != curve.Values.Count)
            {
                throw new InvalidDataException("Numeric input keys do not contain complete component vectors.");
            }

            if (curve.Times.Count > maximumKeys)
            {
                throw new NotSupportedException("Numeric source keys exceed the derived output-key limit.");
            }

            bytes = checked(bytes + 8L * (curve.Times.Count + (long)curve.Values.Count));
            if (bytes > maximumBytes)
            {
                throw new NotSupportedException("Numeric source curves exceed the numeric working budget.");
            }

            for (var key = 0; key < curve.Times.Count; key++)
            {
                token.ThrowIfCancellationRequested();
                var time = curve.Times[key];
                if (!float.IsFinite(time) || (!allowSignedTimes && time < 0) ||
                    (key > 0 && time <= curve.Times[key - 1]))
                {
                    throw new InvalidDataException(
                        "Numeric packing requires finite increasing keys; negative source times require explicit preclock packing.");
                }
            }

            for (var index = 0; index < curve.Values.Count; index++)
            {
                if ((index & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                if (!float.IsFinite(curve.Values[index]))
                {
                    throw new InvalidDataException("Numeric packing requires finite source values and derivatives.");
                }
            }
        }

        return sources;
    }

    /// <summary>Selects a policy capable of retaining every varying source component without smoothing STEP jumps.</summary>
    /// <param name="tracks">Only the mapped numeric components that contribute to output.</param>
    /// <param name="token">Cancels per-component constant detection.</param>
    /// <returns>The common standard interpolation policy.</returns>
    private static SceneInterpolation Policy(IReadOnlyList<ModelGltfNumericComponent> tracks, CancellationToken token)
    {
        bool step = false, continuous = false, cubic = false;
        foreach (var component in tracks)
        {
            token.ThrowIfCancellationRequested();
            var track = component.Curve;
            if (Held(component, token))
            {
                continue;
            }

            step |= track.Interpolation == SceneInterpolation.Step;
            continuous |= track.Interpolation != SceneInterpolation.Step;
            cubic |= track.Interpolation == SceneInterpolation.CubicSpline;
        }

        if (step && continuous)
        {
            throw new NotSupportedException(
                "Varying STEP and continuous numeric components cannot share one lossless sampler.");
        }

        return !continuous ? SceneInterpolation.Step :
            cubic ? SceneInterpolation.CubicSpline : SceneInterpolation.Linear;
    }

    /// <summary>Detects held values so a constant component does not impose STEP on other drivers.</summary>
    /// <param name="component">The exact mapped component; unselected source components are irrelevant.</param>
    /// <param name="token">Cancels key-value and active tangent inspection.</param>
    /// <returns>Whether endpoint holds and every interior polynomial are the same constant.</returns>
    private static bool Held(ModelGltfNumericComponent component, CancellationToken token)
    {
        var track = component.Curve;
        var width = track.Width;
        var source = component.SourceComponent;
        if (track.Times.Count == 1)
        {
            return true;
        }

        var cubic = track.Interpolation == SceneInterpolation.CubicSpline;
        var value = track.Values[(cubic ? width : 0) + source];
        for (var key = 0; key < track.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            if (!track.Values[(key * (cubic ? 3 : 1) + (cubic ? 1 : 0)) * width + source].Equals(value))
            {
                return false;
            }

            if (cubic && ((key > 0 && track.Values[key * 3 * width + source] != 0) ||
                          (key + 1 < track.Times.Count && track.Values[(key * 3 + 2) * width + source] != 0)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Certifies subdivision and Float32 storage by the convex hull of cubic Bezier differences.</summary>
    /// <param name="source">The exact source component for this output component.</param>
    /// <param name="first">The first union knot, already within a single source polynomial or hold.</param>
    /// <param name="second">The strictly later union knot.</param>
    /// <param name="cubic">Whether output stores both one-sided derivatives.</param>
    /// <returns>An outward-rounded absolute bound over the complete interval.</returns>
    private static double SegmentError(ModelGltfNumericComponent source, float first, float second, bool cubic)
    {
        var start = Sample(source, first, false, false);
        var end = Sample(source, second, false, true);
        var error = Math.Max(Difference(start, Rounded(start)), Difference(end, Rounded(end)));
        if (!cubic)
        {
            return error; // LINEAR subdivision has no interior controls beyond its two endpoints.
        }

        var exit = Sample(source, first, true, false);
        var input = Sample(source, second, true, true);
        var third = (Interval.Exact(second) - Interval.Exact(first)) / Interval.Exact(3);
        var originalFirst = start + third * exit;
        var originalSecond = end - third * input;
        var emittedFirst = Interval.Exact(Rounded(start)) + third * Interval.Exact(Rounded(exit));
        var emittedSecond = Interval.Exact(Rounded(end)) - third * Interval.Exact(Rounded(input));
        error = Math.Max(error, (originalFirst - emittedFirst).Magnitude());
        return Math.Max(error, (originalSecond - emittedSecond).Magnitude());
    }

    /// <summary>Rounds one enclosed value once, refusing overflow rather than emitting an invalid key.</summary>
    /// <param name="value">The continuously enclosed source value or derivative.</param>
    /// <returns>The finite output scalar selected by the shared emission and certification paths.</returns>
    private static float Rounded(Interval value)
    {
        var result = (float)value.Center();
        if (!float.IsFinite(result))
        {
            throw new NotSupportedException("A packed numeric value or derivative exceeds Float32 representation.");
        }

        return result;
    }

    /// <summary>Bounds the distance between an exact emitted Float32 number and an interval-enclosed source.</summary>
    /// <param name="value">The source enclosure before output rounding.</param>
    /// <param name="rounded">The exact emitted Float32 scalar.</param>
    /// <returns>Zero for identical exact values, otherwise an outward-rounded absolute error.</returns>
    private static double Difference(Interval value, float rounded)
    {
        return value.Low.Equals(rounded) && value.High.Equals(rounded)
            ? 0
            : (value - Interval.Exact(rounded)).Magnitude();
    }

    /// <summary>Encloses a lowered scalar's value or one-sided derivative, retaining endpoint holds.</summary>
    /// <param name="component">One component of a standard numeric curve.</param>
    /// <param name="time">An exact Float32 union knot.</param>
    /// <param name="derivative">Whether to return derivative per output second.</param>
    /// <param name="fromBelow">Selects the incoming side at an authored knot.</param>
    /// <returns>An outward-rounded enclosure of the real polynomial value.</returns>
    private static Interval Sample(ModelGltfNumericComponent component, float time, bool derivative, bool fromBelow)
    {
        var track = component.Curve;
        var width = track.Width;
        var source = component.SourceComponent;
        var times = track.Times;
        int low = 0, high = times.Count;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            if (times[mid] > time)
            {
                high = mid;
            }
            else
            {
                low = mid + 1;
            }
        }

        var upper = low;
        var cubic = track.Interpolation == SceneInterpolation.CubicSpline;
        var stride = cubic ? 3 : 1;
        var part = cubic ? 1 : 0;
        if (!derivative)
        {
            var exact = upper > 0 && times[upper - 1].Equals(time);
            if (track.Interpolation == SceneInterpolation.Step || upper == 0 || upper == times.Count || exact)
            {
                var key = Math.Max(0, upper - 1);
                if (fromBelow && exact && track.Interpolation == SceneInterpolation.Step)
                {
                    key = Math.Max(0, key - 1);
                }

                return Interval.Exact(track.Values[(key * stride + part) * width + source]);
            }
        }
        else
        {
            if (track.Interpolation == SceneInterpolation.Step || times.Count == 1)
            {
                return Interval.Exact(0);
            }

            if (fromBelow && upper > 0 && times[upper - 1].Equals(time))
            {
                upper--;
            }

            if (upper == 0 || upper == times.Count)
            {
                return Interval.Exact(0);
            }
        }

        var first = upper - 1;
        var duration = Interval.Exact(times[upper]) - Interval.Exact(times[first]);
        var u = (Interval.Exact(time) - Interval.Exact(times[first])) / duration;
        var a = Interval.Exact(track.Values[(first * stride + part) * width + source]);
        var b = Interval.Exact(track.Values[(upper * stride + part) * width + source]);
        if (!cubic)
        {
            return derivative ? (b - a) / duration : (Interval.Exact(1) - u) * a + u * b;
        }

        var outgoing = Interval.Exact(track.Values[(first * 3 + 2) * width + source]);
        var incoming = Interval.Exact(track.Values[upper * 3 * width + source]);
        var squared = u.Square();
        if (derivative)
        {
            return ((Interval.Exact(6) * squared - Interval.Exact(6) * u) * a +
                    (Interval.Exact(3) * squared - Interval.Exact(4) * u + Interval.Exact(1)) * duration * outgoing +
                    (Interval.Exact(-6) * squared + Interval.Exact(6) * u) * b +
                    (Interval.Exact(3) * squared - Interval.Exact(2) * u) * duration * incoming) / duration;
        }

        var cubed = squared * u;
        return (Interval.Exact(2) * cubed - Interval.Exact(3) * squared + Interval.Exact(1)) * a +
               (cubed - Interval.Exact(2) * squared + u) * duration * outgoing +
               (Interval.Exact(-2) * cubed + Interval.Exact(3) * squared) * b +
               (cubed - squared) * duration * incoming;
    }
}
