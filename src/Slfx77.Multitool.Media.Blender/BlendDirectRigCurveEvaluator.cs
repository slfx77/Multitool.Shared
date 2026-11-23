// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Evaluates one immutable stored pose property at Float32 Blender frame coordinates.</summary>
/// <remarks>
/// Models the free-handle, constant-extrapolation subset emitted by armature_actions.py at 32 FPS.
/// Includes the v5.1.1 free-handle minimum length, adjacent-key clipping, key-search tolerance,
/// and flat-curve shortcut. Monotone
/// time inversion uses bounded double bisection, not Blender's native cubic solver; results are
/// numerical candidate values, not a native arithmetic certificate or a whole-window bound.
/// </remarks>
internal sealed class BlendDirectRigCurveEvaluator
{
    private readonly float[] _frames;
    private readonly float[] _values;
    private readonly string[] _modes;
    private readonly float[] _leftFrames;
    private readonly float[] _rightFrames;
    private readonly float[] _leftValues;
    private readonly float[] _rightValues;
    private readonly float _duration;

    /// <summary>Copies importer controls and prepares the handle geometry used after native curve update.</summary>
    internal BlendDirectRigCurveEvaluator(BlendDirectRigChannel source, float duration, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!float.IsFinite(duration) || duration < 0 || !float.IsFinite(duration * FramesPerSecond))
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }
        _duration = duration;
        Joint = source.Joint;
        Offset = source.Property switch
        {
            "location" => 0,
            "rotation_quaternion" => 3,
            "scale" => 7,
            _ => throw new ArgumentException("Unknown direct pose property.", nameof(source))
        };
        Width = Offset == 3 ? 4 : 3;
        var count = source.Times.Count;
        if (source.Width != Width || count is < 1 or > BlendDirectRigChannelCurves.MaximumKeys ||
            source.Values.Count != (long)count * Width || source.SegmentInterpolations.Count != count - 1)
        {
            throw new ArgumentException("Incomplete direct pose controls.", nameof(source));
        }
        _frames = Copy(source.Times, FramesPerSecond, token);
        _values = Copy(source.Values, 1, token);
        _modes = source.SegmentInterpolations.ToArray();
        for (var key = 0; key < count; key++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Times[key] < 0 || source.Times[key] > duration ||
                (key > 0 && _frames[key] <= _frames[key - 1]))
            {
                throw new ArgumentException("Direct key frames must increase within their clip.", nameof(source));
            }
        }
        if (_modes.Any(static mode => mode is not ("CONSTANT" or "LINEAR" or "BEZIER")))
        {
            throw new ArgumentException("Unsupported direct curve interpolation.", nameof(source));
        }
        if (!_modes.Contains("BEZIER", StringComparer.Ordinal))
        {
            _leftFrames = _rightFrames = _leftValues = _rightValues = [];
            return;
        }
        if (source.HandleLeftTimes.Count != count || source.HandleRightTimes.Count != count ||
            source.HandleLeftValues.Count != _values.Length || source.HandleRightValues.Count != _values.Length)
        {
            throw new ArgumentException("Incomplete direct free handles.", nameof(source));
        }
        _leftFrames = Copy(source.HandleLeftTimes, FramesPerSecond, token);
        _rightFrames = Copy(source.HandleRightTimes, FramesPerSecond, token);
        _leftValues = Copy(source.HandleLeftValues, 1, token);
        _rightValues = Copy(source.HandleRightValues, 1, token);
        for (var key = 0; key < _modes.Length; key++)
        {
            if (_modes[key] == "BEZIER" && !(_frames[key] <= _rightFrames[key] &&
                _rightFrames[key] <= _leftFrames[key + 1] && _leftFrames[key + 1] <= _frames[key + 1]))
            {
                throw new ArgumentException("Direct Bezier frame handles must be ordered inside their segment.", nameof(source));
            }
        }
        PrepareFreeHandles(token);
    }

    internal const float FramesPerSecond = 32;
    internal BlendDirectRigClockBounds? MeasuredClocks { get; init; }
    internal int Joint { get; }
    internal int Offset { get; }
    internal int Width { get; }
    internal ReadOnlySpan<float> Frames => _frames;
    internal ReadOnlySpan<float> Values => _values;
    internal ReadOnlySpan<string> Modes => _modes;
    internal ReadOnlySpan<float> LeftFrames => _leftFrames;
    internal ReadOnlySpan<float> RightFrames => _rightFrames;
    internal ReadOnlySpan<float> LeftValues => _leftValues;
    internal ReadOnlySpan<float> RightValues => _rightValues;

    /// <summary>Encloses raw native scalar output over a closed original-time window, or reports a finite-arithmetic refusal.</summary>
    internal BlendDirectRigCurveRange Enclose(float startSeconds, float stopSeconds, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(startSeconds) || !float.IsFinite(stopSeconds) || startSeconds < 0 ||
            stopSeconds < startSeconds || stopSeconds > _duration)
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds), "The closed window must lie inside the original clip.");
        }
        return BlendDirectRigCurveRanges.Enclose(this, startSeconds * FramesPerSecond, stopSeconds * FramesPerSecond, token);
    }

    /// <summary>Writes one property without allocating, including constant extrapolation and fuzzy native key ownership.</summary>
    internal void Evaluate(float frame, Span<float> values)
    {
        var selected = Select(frame, out var exact);
        if (exact || selected == 0 || selected == _frames.Length)
        {
            _values.AsSpan(Math.Min(selected, _frames.Length - 1) * Width, Width).CopyTo(values);
            return;
        }
        var previous = selected - 1;
        var mode = _modes[previous];
        double parameter = 0;
        if (mode == "BEZIER")
        {
            // Handles inside the endpoint interval give a monotone cubic even if they cross.
            // Sixty-four bounded steps
            // also cover nearly flat time derivatives without an unbounded Newton iteration.
            double low = 0, high = 1;
            var firstFrame = Math.Clamp(_rightFrames[previous], _frames[previous], _frames[selected]);
            var secondFrame = Math.Clamp(_leftFrames[selected], _frames[previous], _frames[selected]);
            for (var iteration = 0; iteration < 64; iteration++)
            {
                var middle = (low + high) * .5;
                if (Cubic(_frames[previous], firstFrame, secondFrame, _frames[selected], middle) < frame)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }
            parameter = (float)((low + high) * .5);
        }
        for (var component = 0; component < Width; component++)
        {
            var start = _values[previous * Width + component];
            var end = _values[selected * Width + component];
            if (mode == "CONSTANT")
            {
                values[component] = start;
            }
            else if (mode == "LINEAR")
            {
                var change = end - start;
                var time = frame - _frames[previous];
                var duration = _frames[selected] - _frames[previous];
                values[component] = start + change * time / duration;
            }
            else
            {
                var firstHandle = _rightValues[previous * Width + component];
                var secondHandle = _leftValues[selected * Width + component];
                const float machineEpsilon = 1.1920928955078125e-7f;
                values[component] = Math.Abs(start - end) < machineEpsilon &&
                    Math.Abs(firstHandle - secondHandle) < machineEpsilon && Math.Abs(secondHandle - end) < machineEpsilon
                    ? start : (float)Cubic(start,
                        AdjustedHandle(previous, selected, component, _rightFrames, _rightValues),
                        AdjustedHandle(selected, previous, component, _leftFrames, _leftValues), end, parameter);
            }
        }
    }

    /// <summary>Models native free-handle storage, retaining original values for runtime clipping and flat-curve ownership.</summary>
    private void PrepareFreeHandles(CancellationToken token)
    {
        // Blender 5.1.1 curve.update() separates even FREE handles from their key by at least
        // 0.001 frame plus one Float32 step. This changes zero-length and very short handles.
        for (var key = 0; key < _frames.Length; key++)
        {
            token.ThrowIfCancellationRequested();
            _leftFrames[key] = Math.Min(_leftFrames[key], MathF.BitDecrement(_frames[key] - .001f));
            _rightFrames[key] = Math.Max(_rightFrames[key], MathF.BitIncrement(_frames[key] + .001f));
            if (!float.IsFinite(_leftFrames[key]) || !float.IsFinite(_rightFrames[key]))
            {
                throw new ArgumentException("Direct free handles exceed finite frame storage.");
            }
        }
    }

    /// <summary>Intersects an overlong tangent with the neighboring key's frame, preserving its slope.</summary>
    private float AdjustedHandle(int key, int neighbor, int component, float[] frames, float[] values)
    {
        var index = key * Width + component;
        var clipped = Math.Clamp(frames[key], Math.Min(_frames[key], _frames[neighbor]), Math.Max(_frames[key], _frames[neighbor]));
        if (clipped == frames[key])
        {
            return values[index];
        }
        var fraction = ((double)clipped - _frames[key]) / ((double)frames[key] - _frames[key]);
        return (float)((1 - fraction) * _values[index] + fraction * values[index]);
    }

    /// <summary>Owns exact endpoints before fuzzy lookup, then uses a bounded midpoint search with the native 0.0001-frame comparison.</summary>
    internal int Select(float frame, out bool exact)
    {
        const float tolerance = 1e-4f;
        exact = true;
        if (frame <= _frames[0])
        {
            return 0;
        }
        if (frame >= _frames[^1])
        {
            return _frames.Length - 1;
        }
        // Native constant extrapolation runs before fuzzy interpolation. In a segment shorter
        // than the fuzzy threshold, its exact final key still owns the final value.
        if (Math.Abs(frame - _frames[0]) <= tolerance)
        {
            return 0;
        }
        if (Math.Abs(frame - _frames[^1]) <= tolerance)
        {
            return _frames.Length - 1;
        }
        var low = 0;
        var high = _frames.Length;
        while (low <= high)
        {
            var middle = low + (high - low) / 2;
            if (Math.Abs(frame - _frames[middle]) <= tolerance)
            {
                return middle;
            }
            if (_frames[middle] < frame)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }
        exact = false;
        return low;
    }

    /// <summary>Evaluates a cubic in Bernstein form with bounded double arithmetic.</summary>
    private static double Cubic(double a, double b, double c, double d, double t)
    {
        var s = 1 - t;
        return s * s * s * a + 3 * s * s * t * b + 3 * s * t * t * c + t * t * t * d;
    }

    /// <summary>Copies finite controls with exactly one Float32 time multiplication, matching importer storage.</summary>
    private static float[] Copy(IReadOnlyList<float> source, float scale, CancellationToken token)
    {
        var result = new float[source.Count];
        for (var index = 0; index < result.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            result[index] = source[index] * scale;
            if (!float.IsFinite(result[index]))
            {
                throw new ArgumentException("Nonfinite direct curve storage.", nameof(source));
            }
        }
        return result;
    }
}
