// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using I = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Bounds original polynomial controls against the actual stored editable channel on one authored cell.</summary>
/// <remarks>The comparison includes mapped value/control storage and the real time warp caused by stored
/// Bezier handle abscissae. It excludes Blender's fuzzy key lookup, cubic solver and scalar arithmetic.
/// Query work is logarithmic in original and destination knot counts, with constant-size arithmetic.</remarks>
internal sealed class BlendDirectRigCurveBound
{
    private readonly SceneGrannyCurve? _curve;
    private readonly SceneGranny2Precision _precision;
    private readonly bool _quaternion;
    private readonly double[] _constant;
    private readonly float[] _fallback;
    private readonly BlendDirectRigChannel? _channel;
    private readonly Func<I[], I[]> _map;
    private readonly float _duration;

    /// <summary>Retains the exact converter-owned source, mapping and emitted property.</summary>
    internal BlendDirectRigCurveBound(SceneGrannyCurve? curve, SceneGranny2Precision precision, bool quaternion,
        IReadOnlyList<double> constant, IReadOnlyList<float> fallback, BlendDirectRigChannel? channel,
        float duration, Func<I[], I[]> map)
    {
        _curve = curve is { ControlPointCount: > 1 } ? curve : null;
        _precision = precision;
        _quaternion = quaternion;
        _constant = constant.ToArray();
        _fallback = fallback.ToArray();
        _channel = channel;
        _duration = duration;
        _map = map;
    }

    /// <summary>Returns a raw whole-window hull and separate mapped-property storage/time-warp error.</summary>
    internal (I[] Raw, double ControlError, double TimeWarpError) Enclose(float start, float stop, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var width = _constant.Length;
        var selected = _curve is null ? 0 : SceneGranny2CurveWindow.Select(_curve, stop, _precision);
        if (_curve is not null && start < _curve.Times[selected - 1])
        {
            throw new NotSupportedException("Split direct-conversion bounds at every original authored knot.");
        }
        var controls = Controls(start, stop, selected, token);
        var raw = Hull(controls, width);
        var fullStart = _curve is null ? start : Math.Max(0, _curve.Times[selected - 1]);
        var fullStop = _curve is null ? stop : Math.Min(_duration, _curve.Times[selected]);
        var full = MapControls(Controls(fullStart, fullStop, selected, token), width);
        double error;
        double timeWarpError = 0;
        if (_channel is null || _channel.Times.Count == 1)
        {
            var written = _channel?.Values ?? _fallback;
            error = 0;
            for (var control = 0; control < 3; control++)
            {
                for (var lane = 0; lane < width; lane++)
                {
                    error = Math.Max(error, (full[control * width + lane] - I.Exact(written[lane])).Magnitude());
                }
            }
        }
        else
        {
            (error, timeWarpError) = StoredCurveError(fullStart, fullStop, full, width);
        }
        // An original knot belongs to the preceding span. Retain that exact endpoint as well as the
        // following right-hand polynomial; producer admission never licenses us to drop its ownership.
        if (_curve is not null)
        {
            var initial = SceneGranny2CurveWindow.Select(_curve, start, _precision);
            if (initial != selected)
            {
                var point = Controls(start, start, initial, token);
                var mapped = _map(point.AsSpan(0, width).ToArray());
                var key = _channel is { Times.Count: > 1 } ? FindKey(_channel.Times, start) : 0;
                var written = _channel?.Values ?? _fallback;
                for (var lane = 0; lane < width; lane++)
                {
                    raw[lane] = Union(raw[lane], point[lane]);
                    error = Math.Max(error, (mapped[lane] - I.Exact(written[key * width + lane])).Magnitude());
                }
            }
        }
        token.ThrowIfCancellationRequested();
        return (raw, BlendDirectRigConversionMath.Finite(error), BlendDirectRigConversionMath.Finite(timeWarpError));
    }

    /// <summary>Changes the exact-real original quadratic to outward Bernstein controls, with unchanged boundary sign choice.</summary>
    private I[] Controls(float start, float stop, int selected, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var width = _constant.Length;
        var result = new I[3 * width];
        if (_curve is null || _curve.Degree == 0)
        {
            for (var lane = 0; lane < width; lane++)
            {
                var value = I.Exact(_curve is null ? _constant[lane] : _curve.ControlPoints[selected * width + lane]);
                result[lane] = result[width + lane] = result[2 * width + lane] = value;
            }
            return result;
        }
        Span<float> raw = stackalloc float[12];
        if (_quaternion)
        {
            SceneGranny2QuaternionSampler.Gather(_curve, selected, raw,
                new SceneGrannyCurveArithmetic(_precision == SceneGranny2Precision.Pc24));
        }
        else
        {
            for (var control = 0; control <= _curve.Degree; control++)
            {
                for (var lane = 0; lane < width; lane++)
                {
                    raw[control * width + lane] = _curve.ControlPoints[Math.Max(0, selected - _curve.Degree + control) * width + lane];
                }
            }
        }
        var firstTime = I.Exact(_curve.Times[selected - 1]);
        var lastTime = I.Exact(_curve.Times[selected]);
        var span = lastTime - firstTime;
        var u0 = (I.Exact(start) - firstTime) / span;
        var u1 = (I.Exact(stop) - firstTime) / span;
        for (var lane = 0; lane < width; lane++)
        {
            I first, middle, last;
            if (_curve.Degree == 1)
            {
                first = I.Exact(raw[lane]); last = I.Exact(raw[width + lane]);
                middle = Lerp(first, last, I.Exact(.5));
            }
            else
            {
                var earlier = I.Exact(_curve.Times[Math.Max(0, selected - 2)]);
                var next = I.Exact(_curve.Times[Math.Min(_curve.ControlPointCount - 1, selected + 1)]);
                first = Lerp(I.Exact(raw[lane]), I.Exact(raw[width + lane]), (firstTime - earlier) / (lastTime - earlier));
                middle = I.Exact(raw[width + lane]);
                last = Lerp(middle, I.Exact(raw[2 * width + lane]), span / (next - firstTime));
            }
            var a = Lerp(first, middle, u0); var b = Lerp(middle, last, u0);
            result[lane] = Lerp(a, b, u0);
            result[width + lane] = Lerp(a, b, u1);
            result[2 * width + lane] = Lerp(Lerp(first, middle, u1), Lerp(middle, last, u1), u1);
        }
        return result;
    }

    /// <summary>Compares cubic Bernstein controls and adds the derivative times handle-time displacement.</summary>
    private (double Control, double TimeWarp) StoredCurveError(float start, float stop, I[] controls, int width)
    {
        var channel = _channel!;
        var index = FindKey(channel.Times, start);
        if (index + 1 >= channel.Times.Count || !channel.Times[index + 1].Equals(stop))
        {
            throw new NotSupportedException("The emitted channel and original authored cell do not correspond.");
        }
        var interpolation = channel.SegmentInterpolations[index];
        var delta = I.Exact(stop) - I.Exact(start);
        var expectedTimes = new[] { I.Exact(start), I.Exact(start) + delta / I.Exact(3),
            I.Exact(stop) - delta / I.Exact(3), I.Exact(stop) };
        double timeError = 0;
        if (interpolation == "BEZIER")
        {
            var right = channel.HandleRightTimes[index]; var left = channel.HandleLeftTimes[index + 1];
            if (right < start || left < right || stop < left)
            {
                throw new NotSupportedException("The emitted Bezier time curve is not monotone inside its original cell.");
            }
            timeError = Math.Max((I.Exact(right) - expectedTimes[1]).Magnitude(),
                (I.Exact(left) - expectedTimes[2]).Magnitude());
        }
        else if (interpolation is not ("LINEAR" or "CONSTANT"))
        {
            throw new NotSupportedException("The emitted direct channel has an unsupported interpolation policy.");
        }
        double error = 0;
        double warpError = 0;
        for (var lane = 0; lane < width; lane++)
        {
            var first = controls[lane];
            var middle = controls[width + lane];
            var last = controls[2 * width + lane];
            var ideal = new[] { first, (first + I.Exact(2) * middle) / I.Exact(3),
                (last + I.Exact(2) * middle) / I.Exact(3), last };
            var a = I.Exact(channel.Values[index * width + lane]);
            var b = I.Exact(channel.Values[(index + 1) * width + lane]);
            I[] written = interpolation switch
            {
                "BEZIER" => [a, I.Exact(channel.HandleRightValues[index * width + lane]),
                    I.Exact(channel.HandleLeftValues[(index + 1) * width + lane]), b],
                "LINEAR" => [a, (I.Exact(2) * a + b) / I.Exact(3), (a + I.Exact(2) * b) / I.Exact(3), b],
                _ => [a, a, a, a]
            };
            double controlError = 0;
            for (var control = 0; control < 4; control++)
            {
                controlError = Math.Max(controlError, (written[control] - ideal[control]).Magnitude());
            }
            if (interpolation == "CONSTANT")
            {
                controlError = Math.Max(controlError, (b - last).Magnitude());
            }
            var derivative = I.Exact(2) * I.Exact(Math.Max((middle - first).Magnitude(), (last - middle).Magnitude()));
            error = Math.Max(error, controlError);
            warpError = Math.Max(warpError, (derivative * I.Exact(timeError) / delta).High);
        }
        return (error, warpError);
    }

    /// <summary>Applies exactly the same affine or linear map to all three complete control vectors.</summary>
    private I[] MapControls(I[] controls, int width)
    {
        var result = new I[controls.Length];
        for (var control = 0; control < 3; control++)
        {
            _map(controls.AsSpan(control * width, width).ToArray()).CopyTo(result, control * width);
        }
        return result;
    }

    /// <summary>Retains the convex hull of every original Bernstein control.</summary>
    private static I[] Hull(I[] controls, int width)
    {
        var result = new I[width];
        for (var lane = 0; lane < width; lane++)
        {
            result[lane] = Union(Union(controls[lane], controls[width + lane]), controls[2 * width + lane]);
        }
        return result;
    }

    /// <summary>Finds an unchanged emitted key in logarithmic time; approximate correspondence is not admitted.</summary>
    private static int FindKey(IReadOnlyList<float> times, float time)
    {
        var low = 0; var high = times.Count - 1;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (times[middle] < time)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        if (!times[low].Equals(time))
        {
            throw new NotSupportedException("An original bound endpoint has no matching emitted key.");
        }
        return low;
    }

    /// <summary>Encloses an exact-real interpolation without assuming its interval parameter is a point.</summary>
    private static I Lerp(I first, I last, I amount) => (I.Exact(1) - amount) * first + amount * last;

    /// <summary>Includes both already outward intervals.</summary>
    private static I Union(I first, I last) => I.FromBounds(Math.Min(first.Low, last.Low), Math.Max(first.High, last.High));
}
