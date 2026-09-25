// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Media.Models;

/// <summary>Collects retimed keys in strictly increasing Float32 output time and records how far each moved from its exact instant.</summary>
/// <remarks>When a key rounds onto the previous key's Float32 time, equal values merge into one key (incoming tangent
/// from the earlier key, outgoing from the later one). Different values keep both keys: the earlier one moves one
/// Float32 step back, which is how a Loop wrap is represented, since glTF key times must increase strictly. Dropping
/// either key instead would reshape the neighbouring segment, not merely shift a time. If the step before is already
/// occupied the channel is refused as unrepresentable.</remarks>
internal sealed class ModelGltfClockKeyList
{
    private readonly int _width;
    private readonly bool _cubic;
    private readonly List<double> _exact = [];
    private readonly List<float> _times = [];
    private readonly List<double[]> _values = [];
    private readonly List<double[]?> _incoming = [];
    private readonly List<double[]?> _outgoing = [];
    private readonly List<bool> _inserted = [];
    private double _errorUlp;

    /// <summary>Creates an empty list for one channel.</summary>
    /// <param name="width">Components per value.</param>
    /// <param name="cubic">Whether keys carry CUBICSPLINE tangents.</param>
    internal ModelGltfClockKeyList(int width, bool cubic)
    {
        _width = width;
        _cubic = cubic;
    }

    /// <summary>The number of collected keys.</summary>
    internal int Count => _times.Count;

    /// <summary>Appends one key, merging or separating it when it rounds onto the previous key's time.</summary>
    /// <param name="exact">The exact output time in double.</param>
    /// <param name="value">The value, owned by the list from now on.</param>
    /// <param name="incoming">The incoming tangent per output second, or null for zero.</param>
    /// <param name="outgoing">The outgoing tangent per output second, or null for zero.</param>
    /// <param name="inserted">Whether the value was evaluated at a clock boundary rather than copied from an authored key.</param>
    /// <exception cref="NotSupportedException">The time is not a finite nonnegative Float32, or three distinct values meet within one step.</exception>
    internal void Push(double exact, double[] value, double[]? incoming, double[]? outgoing, bool inserted)
    {
        if (!double.IsFinite(exact) || exact < 0 || exact > float.MaxValue)
            throw new NotSupportedException("A retimed key time is not a finite nonnegative Float32 time.");
        var time = (float)exact;
        var last = _times.Count - 1;
        if (last < 0 || time > _times[last])
        {
            Append(exact, time, value, incoming, outgoing, inserted);
            return;
        }
        if (time < _times[last]) throw new InvalidOperationException("Retimed key times must not decrease.");
        if (SameFloat(_values[last], value))
        {
            _outgoing[last] = _cubic ? outgoing : null;
            _inserted[last] &= inserted;
            Note(Ulp(time, exact));
            return;
        }
        var moved = MathF.BitDecrement(time);
        if (moved < 0 || last > 0 && _times[last - 1] >= moved)
            throw new NotSupportedException("Retimed keys with different values meet within one Float32 step of output time, so they cannot be kept apart.");
        _times[last] = moved;
        Note(Ulp(moved, _exact[last]));
        Append(exact, time, value, incoming, outgoing, inserted);
    }

    /// <summary>Ends a repeating STEP channel with a key at the window end, so the output clip spans the whole window.</summary>
    /// <param name="window">The output window end.</param>
    internal void Close(double window)
    {
        if (_times.Count == 0 || !((float)window > _times[^1])) return;
        Push(window, (double[])_values[^1].Clone(), null, null, true);
    }

    /// <summary>Removes leading and trailing keys that only repeat a held value, which a glTF sampler holds anyway.</summary>
    internal void TrimHolds()
    {
        while (_times.Count >= 2 && SameFloat(_values[0], _values[1]) && IsZero(_outgoing[0]) && IsZero(_incoming[1]))
            RemoveAt(0);
        while (_times.Count >= 2 && SameFloat(_values[^1], _values[^2]) && IsZero(_incoming[^1]) && IsZero(_outgoing[^2]))
            RemoveAt(_times.Count - 1);
    }

    /// <summary>Produces the channel's key arrays and the largest key-time displacement.</summary>
    /// <param name="rotation">Whether values are quaternions.</param>
    /// <param name="unitTolerance">How far a CUBICSPLINE rotation key inserted at a boundary may be from unit length.</param>
    /// <returns>Output times, key-major values (in/value/out triples for CUBICSPLINE) and the displacement in ulp.</returns>
    /// <exception cref="NotSupportedException">A value is not a finite Float32, or a CUBICSPLINE rotation would need a non-unit inserted key.</exception>
    internal (float[] Times, float[] Values, double ErrorUlp) ToArrays(bool rotation, double unitTolerance)
    {
        var parts = _cubic ? 3 : 1;
        var values = new float[_times.Count * _width * parts];
        for (var key = 0; key < _times.Count; key++)
        {
            var offset = key * _width * parts;
            if (_cubic)
            {
                Write(values, offset, _incoming[key]);
                Write(values, offset + _width, _values[key]);
                Write(values, offset + 2 * _width, _outgoing[key]);
                if (rotation && _inserted[key] && Math.Abs(Length(_values[key]) - 1) > unitTolerance)
                    throw new NotSupportedException("A CUBICSPLINE rotation cannot be divided at a clock boundary without a non-unit key value.");
            }
            else Write(values, offset, _values[key]);
        }
        return (_times.ToArray(), values, _errorUlp);
    }

    /// <summary>Adds a key and its displacement.</summary>
    private void Append(double exact, float time, double[] value, double[]? incoming, double[]? outgoing, bool inserted)
    {
        _exact.Add(exact);
        _times.Add(time);
        _values.Add(value);
        _incoming.Add(_cubic ? incoming : null);
        _outgoing.Add(_cubic ? outgoing : null);
        _inserted.Add(inserted);
        Note(Ulp(time, exact));
    }

    /// <summary>Removes one key from every parallel list.</summary>
    private void RemoveAt(int index)
    {
        _exact.RemoveAt(index);
        _times.RemoveAt(index);
        _values.RemoveAt(index);
        _incoming.RemoveAt(index);
        _outgoing.RemoveAt(index);
        _inserted.RemoveAt(index);
    }

    /// <summary>Raises the recorded displacement.</summary>
    private void Note(double ulp) => _errorUlp = Math.Max(_errorUlp, ulp);

    /// <summary>The distance between an emitted Float32 time and its exact instant, in ulp of the emitted time.</summary>
    private static double Ulp(float time, double exact)
    {
        var difference = Math.Abs(time - exact);
#pragma warning disable S1244 // An exactly representable instant has no displacement; any tolerance would hide one.
        if (difference == 0) return 0;
#pragma warning restore S1244
        var magnitude = MathF.Abs(time);
        var unit = (double)MathF.BitIncrement(magnitude) - magnitude;
        return difference / unit;
    }

    /// <summary>Whether two values round to the same Float32 components.</summary>
    private static bool SameFloat(double[] left, double[] right)
    {
        for (var component = 0; component < left.Length; component++)
            if (BitConverter.SingleToInt32Bits((float)left[component]) != BitConverter.SingleToInt32Bits((float)right[component])) return false;
        return true;
    }

    /// <summary>Whether a tangent is absent or rounds to zero in every component.</summary>
    private static bool IsZero(double[]? tangent)
    {
        if (tangent is null) return true;
        foreach (var component in tangent)
            if (BitConverter.SingleToInt32Bits(MathF.Abs((float)component)) != 0) return false;
        return true;
    }

    /// <summary>The Euclidean length of a quaternion value.</summary>
    private static double Length(double[] value)
    {
        double squared = 0;
        foreach (var component in value) squared += component * component;
        return Math.Sqrt(squared);
    }

    /// <summary>Writes one value or tangent as Float32 components, zeros when absent.</summary>
    private void Write(float[] destination, int offset, double[]? source)
    {
        for (var component = 0; component < _width; component++)
        {
            var value = source is null ? 0f : (float)source[component];
            if (!float.IsFinite(value)) throw new NotSupportedException("A retimed key value is not a finite Float32 value.");
            destination[offset + component] = value;
        }
    }
}
