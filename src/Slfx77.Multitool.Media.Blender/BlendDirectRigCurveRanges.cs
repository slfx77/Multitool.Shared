// SPDX-License-Identifier: 0BSD

using I = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Blender.BlendDirectRigRuntimeArithmetic;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Bounds the pinned Blender 5.1.1 free-handle scalar contract without assuming its cubic solver succeeds.</summary>
/// <remarks>Work is linear in intersected keys, with three or four result components. Bezier windows
/// retain entire intersected segments unless exact coefficient arithmetic proves the native linear-root
/// branch or a runtime measurement covers every applicable stored frame. Otherwise accepted roots may
/// lie in [-1e-10f, 1.000001f], and failure returns zero.
/// No unproved root residual is used to narrow that domain. Other native interpolation,
/// drivers, modifiers, cycle extrapolation, key edits after construction and other versions are outside
/// this contract. Binary32 nearest-even arithmetic permits gradual underflow or FTZ/DAZ.</remarks>
internal static class BlendDirectRigCurveRanges
{
    /// <summary>Encloses all scalar paths intersecting the closed frame interval, preserving exact key-owned windows.</summary>
    internal static BlendDirectRigCurveRange Enclose(BlendDirectRigCurveEvaluator curve, float start, float stop, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var first = curve.Select(start, out var firstExact);
        var last = curve.Select(stop, out var lastExact);
        var ranges = new I[curve.Width];
        if (first == last && firstExact && lastExact)
        {
            // Every branch of the midpoint lookup is monotone in frame. Its selected key's
            // fuzzy region is contiguous, even when neighboring fuzzy regions overlap.
            CopyKey(curve, first, ranges);
            return new(Array.AsReadOnly(ranges), false, false, null);
        }
        var seeded = false;
        var bezier = false;
        try
        {
            if (firstExact)
            {
                IncludeKey(curve, first, ranges, ref seeded);
            }
            if (lastExact)
            {
                IncludeKey(curve, last, ranges, ref seeded);
            }
            var begin = Math.Max(0, first - 1);
            var end = Math.Min(last, curve.Modes.Length);
            for (var segment = begin; segment < end; segment++)
            {
                token.ThrowIfCancellationRequested();
                var low = Math.Max(start, curve.Frames[segment]);
                var high = Math.Min(stop, curve.Frames[segment + 1]);
                if (low > high || (low.Equals(high) && (!start.Equals(stop) || firstExact)))
                {
                    continue;
                }
                var mode = curve.Modes[segment];
                if (mode == "CONSTANT")
                {
                    IncludeKey(curve, segment, ranges, ref seeded);
                }
                else
                {
                    var parameter = default(I);
                    var timeKnown = mode == "BEZIER" &&
                        (BlendDirectRigAffineTime.TryEnclose(curve.Frames[segment], curve.RightFrames[segment],
                            curve.LeftFrames[segment + 1], curve.Frames[segment + 1], low, high, out parameter) ||
                        (curve.MeasuredClocks?.TryEnclose(curve, segment, low, high, out parameter) ?? false));
                    for (var component = 0; component < curve.Width; component++)
                    {
                        I range;
                        if (mode == "LINEAR")
                        {
                            range = Linear(curve, segment, component, low, high);
                        }
                        else
                        {
                            var enclosed = Bezier(curve, segment, component, timeKnown ? parameter : null);
                            range = enclosed.Range;
                            bezier |= enclosed.SolverUncertain;
                        }
                        ranges[component] = seeded ? A.Union(ranges[component], range) : range;
                    }
                    seeded = true;
                }
                // A key can own nearby frames before its exact time. Retain both endpoints
                // whenever its Float32 subtraction can fall within the native fuzzy threshold.
                IncludeNearbyKey(curve, segment, start, stop, ranges, ref seeded);
                IncludeNearbyKey(curve, segment + 1, start, stop, ranges, ref seeded);
            }
            if (!seeded)
            {
                throw new ArithmeticException("No native scalar path was enclosed for the requested window.");
            }
            token.ThrowIfCancellationRequested();
            return new(Array.AsReadOnly(ranges), bezier, bezier, null);
        }
        catch (ArithmeticException error)
        {
            return new(Array.Empty<I>(), bezier, bezier, error.Message);
        }
    }

    /// <summary>Bounds linear evaluation on the actual subwindow, including each scalar operation's rounding.</summary>
    private static I Linear(BlendDirectRigCurveEvaluator curve, int segment, int component, float low, float high)
    {
        var first = I.Exact(curve.Values[segment * curve.Width + component]);
        var last = I.Exact(curve.Values[(segment + 1) * curve.Width + component]);
        var elapsed = A.Subtract(I.FromBounds(low, high), I.Exact(curve.Frames[segment]));
        var duration = A.Subtract(I.Exact(curve.Frames[segment + 1]), I.Exact(curve.Frames[segment]));
        if (!(duration.Low > 0))
        {
            throw new ArithmeticException("A native linear duration may flush to zero; a finite interpolation divisor is not proved.");
        }
        return A.Add(first, A.Divide(A.Multiply(A.Subtract(last, first), elapsed), duration));
    }

    /// <summary>Encloses corrected value controls, flat-curve early return, all accepted roots and solver-failure zero.</summary>
    private static (I Range, bool SolverUncertain) Bezier(BlendDirectRigCurveEvaluator curve, int segment, int component, I? parameter)
    {
        var next = segment + 1;
        var first = curve.Values[segment * curve.Width + component];
        var last = curve.Values[next * curve.Width + component];
        var rawRight = curve.RightValues[segment * curve.Width + component];
        var rawLeft = curve.LeftValues[next * curve.Width + component];
        var flat = FlatBezier(first, rawRight, rawLeft, last);
        if (flat.Certain)
        {
            return (I.Exact(first), false);
        }
        var right = A.ClipHandle(curve.Frames[segment], curve.Frames[next], curve.RightFrames[segment], first,
            rawRight);
        var left = A.ClipHandle(curve.Frames[next], curve.Frames[segment], curve.LeftFrames[next], last,
            rawLeft);
        if (parameter is { } proved)
        {
            var range = A.BezierAtParameters(I.Exact(first), right, left, I.Exact(last), proved);
            // A branch whose three rounded differences could all be near zero may still
            // return the first key before root evaluation; preserve that separate image.
            return (flat.Possible ? A.Union(I.Exact(first), range) : range, false);
        }
        return (A.Union(I.Exact(first), A.Bezier(I.Exact(first), right, left, I.Exact(last))), true);
    }

    private static bool NearZero(I value, double epsilon) => value.Low < epsilon && value.High > -epsilon;

    internal static (bool Certain, bool Possible) FlatBezier(float first, float right, float left, float last)
    {
        const double epsilon = 1d / 8_388_608;
        var endpoints = A.Subtract(I.Exact(first), I.Exact(last));
        var handles = A.Subtract(I.Exact(right), I.Exact(left));
        var final = A.Subtract(I.Exact(left), I.Exact(last));
        return (endpoints.Magnitude() < epsilon && handles.Magnitude() < epsilon && final.Magnitude() < epsilon,
            NearZero(endpoints, epsilon) && NearZero(handles, epsilon) && NearZero(final, epsilon));
    }

    private static void IncludeNearbyKey(BlendDirectRigCurveEvaluator curve, int key, float start, float stop, I[] ranges, ref bool seeded)
    {
        var margin = (double)MathF.BitIncrement(1e-4f);
        var frame = (double)curve.Frames[key];
        if (frame >= (double)start - margin && frame <= (double)stop + margin)
        {
            IncludeKey(curve, key, ranges, ref seeded);
        }
    }

    private static void IncludeKey(BlendDirectRigCurveEvaluator curve, int key, I[] ranges, ref bool seeded)
    {
        for (var component = 0; component < curve.Width; component++)
        {
            var value = I.Exact(curve.Values[key * curve.Width + component]);
            ranges[component] = seeded ? A.Union(ranges[component], value) : value;
        }
        seeded = true;
    }

    private static void CopyKey(BlendDirectRigCurveEvaluator curve, int key, I[] ranges)
    {
        for (var component = 0; component < curve.Width; component++)
        {
            ranges[component] = I.Exact(curve.Values[key * curve.Width + component]);
        }
    }
}
