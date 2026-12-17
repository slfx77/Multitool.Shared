// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Collects retimed keys in strictly increasing Float32 output time and records how far each moved from its exact
///     instant.
/// </summary>
/// <remarks>
///     When a key rounds onto the previous key's Float32 time, equal values merge into one key (incoming tangent
///     from the earlier key, outgoing from the later one). Different values keep both keys: the earlier one moves one
///     Float32 step back, which is how a Loop wrap is represented, because emitted key times must increase strictly.
///     Dropping
///     either key instead would reshape the neighbouring segment, not merely shift a time. A predecessor with the same
///     held value can absorb a redundant held endpoint; otherwise an occupied preceding step refuses the channel.
/// </remarks>
public sealed class SceneClockKeyList
{
    private readonly bool _cubic;
    private readonly List<double> _exact = [];
    private readonly List<double[]?> _incoming = [];
    private readonly List<bool> _inserted = [];
    private readonly List<double[]?> _outgoing = [];
    private readonly List<SceneInterpolation>? _segmentPolicies;
    private readonly List<float> _times = [];
    private readonly List<double[]> _values = [];
    private readonly int _width;
    private double _errorUlp;

    /// <summary>Creates an empty list for one channel.</summary>
    /// <param name="width">Components per value.</param>
    /// <param name="cubic">Whether keys carry CUBICSPLINE tangents.</param>
    /// <param name="trackSegmentInterpolations">Retain per-interval policies and use LINEAR adjacent-time bridges.</param>
    public SceneClockKeyList(int width, bool cubic, bool trackSegmentInterpolations = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        _width = width;
        _cubic = cubic;
        _segmentPolicies = cubic && trackSegmentInterpolations ? [] : null;
    }

    /// <summary>The number of collected keys.</summary>
    public int Count => _times.Count;

    /// <summary>The last emitted Float32 time; the caller must first ensure Count is positive.</summary>
    public float LastTime => _times[^1];

    /// <summary>Appends one key, merging or separating it when it rounds onto the previous key's time.</summary>
    /// <param name="exact">The exact output time in double.</param>
    /// <param name="value">The value, owned by the list from now on.</param>
    /// <param name="incoming">The incoming tangent per output second, or null for zero.</param>
    /// <param name="outgoing">The outgoing tangent per output second, or null for zero.</param>
    /// <param name="inserted">Whether the value was evaluated at a clock boundary rather than copied from an authored key.</param>
    /// <param name="outgoingInterpolation">Optional policy toward the next key, used only by a policy-tracking collector.</param>
    /// <param name="emittedTime">An explicit sampled output instant; displacement is still measured against exact.</param>
    /// <exception cref="NotSupportedException">
    ///     The time is not a finite nonnegative Float32, or three distinct values meet
    ///     within one step.
    /// </exception>
    public void Push(double exact, double[] value, double[]? incoming, double[]? outgoing, bool inserted,
        SceneInterpolation? outgoingInterpolation = null, float? emittedTime = null)
    {
        if (!double.IsFinite(exact) || exact < 0 || exact > float.MaxValue)
        {
            throw new NotSupportedException("A retimed key time is not a finite nonnegative Float32 time.");
        }

        var policy = outgoingInterpolation ?? SceneInterpolation.CubicSpline;
        if (_segmentPolicies is not null && policy is not (SceneInterpolation.Linear or SceneInterpolation.CubicSpline))
        {
            throw new NotSupportedException(
                "A cubic key collector supports only LINEAR/CUBICSPLINE interval policies.");
        }

        var time = emittedTime ?? (float)exact;
        if (!float.IsFinite(time) || time < 0)
        {
            throw new NotSupportedException("An explicitly sampled key time is not a finite nonnegative Float32 time.");
        }

        var last = _times.Count - 1;
        if (last < 0 || time > _times[last])
        {
            Append(exact, time, value, incoming, outgoing, inserted, policy);
            return;
        }

        if (time < _times[last])
        {
            throw new InvalidOperationException("Retimed key times must not decrease.");
        }

        if (SameFloat(_values[last], value))
        {
            _outgoing[last] = _cubic ? outgoing : null;
            if (_segmentPolicies is not null)
            {
                _segmentPolicies[last] = policy;
            }

            _inserted[last] &= inserted;
            Note(Ulp(time, exact));
            return;
        }

        var moved = MathF.BitDecrement(time);
        if (last > 0 && _times[last - 1].Equals(moved) && SameFloat(_values[last - 1], _values[last]) &&
            HasHeldTangents(last - 1, CancellationToken.None))
        {
            // A held run occupying one Float32 instant needs only its start key. The redundant end key can
            // move onto that identical start without losing any representable sample or altering the earlier
            // segment. Keep the predecessor's incoming tangent and measure the displaced endpoint as usual.
            Note(Ulp(moved, _exact[last]));
            _inserted[last - 1] &= _inserted[last];
            RemoveRange(last, 1);
            Append(exact, time, value, incoming, outgoing, inserted, policy);
            return;
        }

        if (moved < 0 || (last > 0 && _times[last - 1] >= moved))
        {
            throw new NotSupportedException(
                "Retimed keys with different values meet within one Float32 step of output time, so they cannot be kept apart.");
        }

        _times[last] = moved;
        if (_segmentPolicies is not null)
        {
            _segmentPolicies[last] = SceneInterpolation.Linear;
            MarkAdjacentBridge(last);
        }

        Note(Ulp(moved, _exact[last]));
        Append(exact, time, value, incoming, outgoing, inserted, policy);
    }

    /// <summary>Removes leading and trailing keys that only repeat a held value, which the lowered sampler holds anyway.</summary>
    /// <param name="token">Cancels the scan before the collected keys are changed.</param>
    public void TrimHolds(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var first = 0;
        var end = _times.Count;
        while (end - first >= 2 && SameFloat(_values[first], _values[first + 1], token)
                                && HasHeldTangents(first, token))
        {
            first++;
        }

        while (end - first >= 2 && SameFloat(_values[end - 1], _values[end - 2], token)
                                && HasHeldTangents(end - 2, token))
        {
            end--;
        }

        token.ThrowIfCancellationRequested();
        // Remove each range once: repeatedly removing the first key shifts every remaining list entry.
        RemoveRange(end, _times.Count - end);
        RemoveRange(0, first);
    }

    /// <summary>Produces the channel's key arrays and the largest key-time displacement.</summary>
    /// <param name="rotation">Whether values are quaternions.</param>
    /// <param name="unitTolerance">How far a CUBICSPLINE rotation key inserted at a boundary may be from unit length.</param>
    /// <param name="token">Cancels before allocation and while copying keys and their components.</param>
    /// <returns>Output times, key-major values (in/value/out triples for CUBICSPLINE) and the displacement in ulp.</returns>
    /// <exception cref="NotSupportedException">
    ///     A value is not a finite Float32, or a CUBICSPLINE rotation would need a
    ///     non-unit inserted key.
    /// </exception>
    public (float[] Times, float[] Values, double ErrorUlp) ToArrays(bool rotation, double unitTolerance,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var parts = _cubic ? 3 : 1;
        var times = new float[_times.Count];
        var values = new float[checked(_times.Count * _width * parts)];
        for (var key = 0; key < _times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            times[key] = _times[key];
            var offset = key * _width * parts;
            if (_cubic)
            {
                var incoming = _segmentPolicies is not null && key > 0 &&
                               _segmentPolicies[key - 1] == SceneInterpolation.Linear
                    ? null
                    : _incoming[key];
                var outgoing = _segmentPolicies is not null && key + 1 < _times.Count &&
                               _segmentPolicies[key] == SceneInterpolation.Linear
                    ? null
                    : _outgoing[key];
                Write(values, offset, incoming, token);
                Write(values, offset + _width, _values[key], token);
                Write(values, offset + 2 * _width, outgoing, token);
                if (rotation && _inserted[key] && Math.Abs(Length(_values[key]) - 1) > unitTolerance)
                {
                    throw new NotSupportedException(
                        "A CUBICSPLINE rotation cannot be divided at a clock boundary without a non-unit key value.");
                }
            }
            else
            {
                Write(values, offset, _values[key], token);
            }
        }

        token.ThrowIfCancellationRequested();
        return (times, values, _errorUlp);
    }

    /// <summary>Copies outgoing policies only when at least one interval overrides the cubic payload layout.</summary>
    /// <param name="token">Cancels traversal and publication.</param>
    /// <returns>One policy per surviving interval, or null for a uniform curve or a singleton.</returns>
    public SceneInterpolation[]? SegmentInterpolations(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_segmentPolicies is null || _times.Count <= 1)
        {
            return null;
        }

        var overrides = false;
        for (var index = 0; index + 1 < _times.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            overrides |= _segmentPolicies[index] != SceneInterpolation.CubicSpline;
        }

        if (!overrides)
        {
            return null;
        }

        var result = new SceneInterpolation[_times.Count - 1];
        for (var index = 0; index < result.Length; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            result[index] = _segmentPolicies[index];
        }

        return result;
    }

    /// <summary>Marks an interval without a representable Float32 interior as a LINEAR bridge.</summary>
    /// <param name="key">The interval's ending key after insertion or displacement.</param>
    private void MarkAdjacentBridge(int key)
    {
        if (_segmentPolicies is not null && key > 0 && MathF.BitIncrement(_times[key - 1]).Equals(_times[key]))
        {
            _segmentPolicies[key - 1] = SceneInterpolation.Linear;
        }
    }

    /// <summary>Checks whether an equal-endpoint interval can be trimmed without changing its curve.</summary>
    /// <param name="key">The first key of the interval.</param>
    /// <param name="token">Cancels tangent traversal.</param>
    /// <returns>True for LINEAR overrides or for two zero cubic tangents.</returns>
    private bool HasHeldTangents(int key, CancellationToken token)
    {
        return (_segmentPolicies is not null && _segmentPolicies[key] == SceneInterpolation.Linear) ||
               (IsZero(_outgoing[key], token) && IsZero(_incoming[key + 1], token));
    }

    /// <summary>Adds a key and its displacement.</summary>
    private void Append(double exact, float time, double[] value, double[]? incoming, double[]? outgoing, bool inserted,
        SceneInterpolation policy)
    {
        _exact.Add(exact);
        _times.Add(time);
        _values.Add(value);
        _incoming.Add(_cubic ? incoming : null);
        _outgoing.Add(_cubic ? outgoing : null);
        _inserted.Add(inserted);
        _segmentPolicies?.Add(policy);
        MarkAdjacentBridge(_times.Count - 1);
        Note(Ulp(time, exact));
    }

    /// <summary>Removes one contiguous range from every parallel list with a single shift per list.</summary>
    private void RemoveRange(int index, int count)
    {
        if (count == 0)
        {
            return;
        }

        _exact.RemoveRange(index, count);
        _times.RemoveRange(index, count);
        _values.RemoveRange(index, count);
        _incoming.RemoveRange(index, count);
        _outgoing.RemoveRange(index, count);
        _inserted.RemoveRange(index, count);
        _segmentPolicies?.RemoveRange(index, count);
    }

    /// <summary>Raises the recorded displacement.</summary>
    private void Note(double ulp)
    {
        _errorUlp = Math.Max(_errorUlp, ulp);
    }

    /// <summary>The distance between an emitted Float32 time and its exact instant, in ulp of the emitted time.</summary>
    private static double Ulp(float time, double exact)
    {
        var difference = Math.Abs(time - exact);
#pragma warning disable S1244 // An exactly representable instant has no displacement; any tolerance would hide one.
        if (difference == 0)
        {
            return 0;
        }
#pragma warning restore S1244
        var magnitude = MathF.Abs(time);
        var unit = (double)MathF.BitIncrement(magnitude) - magnitude;
        return difference / unit;
    }

    /// <summary>Whether two values round to the same Float32 components.</summary>
    private static bool SameFloat(double[] left, double[] right, CancellationToken token = default)
    {
        for (var component = 0; component < left.Length; component++)
        {
            if ((component & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (BitConverter.SingleToInt32Bits((float)left[component]) !=
                BitConverter.SingleToInt32Bits((float)right[component]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether a tangent is absent or rounds to zero in every component.</summary>
    private static bool IsZero(double[]? tangent, CancellationToken token)
    {
        if (tangent is null)
        {
            return true;
        }

        for (var component = 0; component < tangent.Length; component++)
        {
            if ((component & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (BitConverter.SingleToInt32Bits(MathF.Abs((float)tangent[component])) != 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The Euclidean length of a quaternion value.</summary>
    private static double Length(double[] value)
    {
        double squared = 0;
        foreach (var component in value)
        {
            squared += component * component;
        }

        return Math.Sqrt(squared);
    }

    /// <summary>Writes one value or tangent as Float32 components, zeros when absent.</summary>
    private void Write(float[] destination, int offset, double[]? source, CancellationToken token)
    {
        for (var component = 0; component < _width; component++)
        {
            if ((component & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var value = source is null ? 0f : (float)source[component];
            if (!float.IsFinite(value))
            {
                throw new NotSupportedException("A retimed key value is not a finite Float32 value.");
            }

            destination[offset + component] = value;
        }
    }
}
