// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Core.Models.Export.SceneTrsBoundArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Shared ordinary source channel bounds on one previously admitted stable key branch.</summary>
/// <remarks>
///     Callers admit LINEAR, STEP or constant policies and split at original keys. These kernels do not
///     select a writer playback extent, lower channels or sanitize destination quaternions.
/// </remarks>
public static class SceneTrsSourceChannels
{
    /// <summary>Retains a moving vector reference and source binary64 interpolation/store evidence.</summary>
    /// <param name="track">Original admitted vector channel, or null for the authored rest value.</param>
    /// <param name="rest">Authored undriven vector.</param>
    /// <param name="first">Inclusive first stored time on the stable branch.</param>
    /// <param name="last">Inclusive final stored time on the same branch.</param>
    /// <param name="refineImages">Whether to intersect optional source images after source finite admission.</param>
    /// <returns>Owned common reference, source error and stored source images.</returns>
    public static (B[] Reference, double[] Errors, B[] Images) Vector(
        SceneTransformTrack? track, Vector3 rest, float first, float last, bool refineImages)
    {
        var values = new B[3];
        var errors = new double[3];
        if (track is null)
        {
            for (var lane = 0; lane < 3; lane++)
            {
                values[lane] = B.Exact(rest[lane]);
            }

            return (values, errors, values);
        }

        if (track.State == SceneAnimationChannelState.Constant)
        {
            for (var lane = 0; lane < 3; lane++)
            {
                values[lane] = B.Exact(track.StaticValue![lane]);
            }

            return (values, errors, values);
        }

        var upper = Upper(track.Times, first);
        var lower = Math.Max(0, upper - 1);
        if (upper == 0 || upper == track.Times.Count || track.Interpolation == SceneInterpolation.Step)
        {
            for (var lane = 0; lane < 3; lane++)
            {
                values[lane] = B.Exact(track.Values[lower * 3 + lane]);
            }

            return (values, errors, values);
        }

        var amount = Fraction(track.Times[lower], track.Times[upper], first, last);
        var images = new B[3];
        for (var lane = 0; lane < 3; lane++)
        {
            var a = track.Values[lower * 3 + lane];
            var b = track.Values[upper * 3 + lane];
            var evidence = SceneTrsVectorBounds.EncloseSource(a, b, amount);
            values[lane] = evidence.Reference;
            errors[lane] = evidence.Error;
            images[lane] = evidence.Image;
            if (refineImages && images[lane].Magnitude() <= float.MaxValue &&
                SceneTrsVectorBounds.TryImage((track.Times[lower], track.Times[upper]), (first, last),
                    (a, b), true, out var candidate))
            {
                images[lane] = Intersect(images[lane], candidate);
                errors[lane] = Math.Min(errors[lane], (images[lane] - values[lane]).Magnitude());
            }
        }

        return (values, errors, images);
    }

    /// <summary>Bounds actual source rotation, preserving held normalization and original raw interpolation.</summary>
    /// <param name="track">Original admitted rotation channel, or null for the authored rest quaternion.</param>
    /// <param name="rest">Authored undriven quaternion, which remains unnormalized.</param>
    /// <param name="first">First included stored time on the stable branch.</param>
    /// <param name="last">Last included stored time on the same branch.</param>
    /// <returns>Common reference, source vector error, pointwise reference norm and optional normalized/raw images.</returns>
    /// <exception cref="NotSupportedException">The source interpolation or normalization profile cannot be proved.</exception>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only equal stored endpoints select a held source sample; a tolerance could erase an interpolation interval.")]
    public static (B[] Reference, double Error, double ReferenceNorm, B[]? Images, B[] Raw) Rotation(
        SceneTransformTrack? track, Quaternion rest, float first, float last)
    {
        var upper = track is null ? 0 : Upper(track.Times, first);
        if (track is null || first.Equals(last) || track.State == SceneAnimationChannelState.Constant ||
            track.Interpolation == SceneInterpolation.Step || upper == 0 || upper == track.Times.Count)
        {
            var held = track is null ? rest : SceneTrsRotationBounds.NormalizeHeld(SampleRotation(track, first, false));
            B[] reference = [B.Exact(held.X), B.Exact(held.Y), B.Exact(held.Z), B.Exact(held.W)];
            return (reference, 0, SceneQuaternionGeometry.Norm(reference).High, reference, []);
        }

        var lower = upper - 1;
        var amount = Fraction(track.Times[lower], track.Times[upper], first, last);
        var error = A.FractionError(track.Times[lower], track.Times[upper]);
        var firstKey = ReadRotationKey(track.Values, lower);
        var lastKey = ReadRotationKey(track.Values, upper);
        var result = SceneTrsRotationBounds.Linear(firstKey, lastKey, amount, error);
        if (SceneTrsRotationImages.TryEncloseSource((track.Times[lower], track.Times[upper]),
                (first, last), firstKey, lastKey, out var images, out var raw))
        {
            return (result.Reference, result.SourceError, 1, images, raw);
        }

        return (result.Reference, result.SourceError, 1, null, []);
    }

    /// <summary>Executes a specified held or singleton raw rotation sample before consumer normalization.</summary>
    /// <param name="track">Original admitted ordinary channel.</param>
    /// <param name="seconds">Stored playback second.</param>
    /// <param name="binary32Time">Whether differences use Float32 and terminal holds execute the runtime interpolation.</param>
    /// <returns>The raw stored quaternion with its original amplitude retained.</returns>
    public static Quaternion SampleRotation(SceneTransformTrack track, float seconds, bool binary32Time)
    {
        if (track.State == SceneAnimationChannelState.Constant)
        {
            return ReadRotationKey(track.StaticValue!, 0);
        }

        var upper = Upper(track.Times, seconds);
        var lower = Math.Max(0, upper - 1);
        var first = ReadRotationKey(track.Values, lower);
        if (track.Interpolation != SceneInterpolation.Linear || track.Times.Count == 1)
        {
            return first;
        }

        if (upper == 0)
        {
            return binary32Time ? Quaternion.Slerp(first, ReadRotationKey(track.Values, 1), 0) : first;
        }

        if (upper == track.Times.Count)
        {
            return binary32Time ? Quaternion.Slerp(first, first, 0) : first;
        }

        var last = ReadRotationKey(track.Values, upper);
        var amount = binary32Time
            ? (seconds - track.Times[lower]) / (track.Times[upper] - track.Times[lower])
            : (float)(((double)seconds - track.Times[lower]) / ((double)track.Times[upper] - track.Times[lower]));
        return Quaternion.Slerp(first, last, amount);
    }

    /// <summary>Constructs an outward exact-time fraction without inferring clock conversion.</summary>
    /// <param name="firstKey">Original earlier key.</param>
    /// <param name="lastKey">Original later key.</param>
    /// <param name="first">First included time.</param>
    /// <param name="last">Final included time.</param>
    /// <returns>The complete exact-real stored-time fraction interval.</returns>
    public static B Fraction(float firstKey, float lastKey, float first, float last)
    {
        return (SceneTrsRotationBounds.Hull(first, last) - B.Exact(firstKey)) / (B.Exact(lastKey) - B.Exact(firstKey));
    }

    /// <summary>Finds the first strictly later retained key, preserving STEP ownership and endpoint holds.</summary>
    /// <param name="times">Original strictly increasing key seconds.</param>
    /// <param name="seconds">Stored playback time.</param>
    /// <returns>The first later index, or the count for a terminal hold.</returns>
    public static int Upper(IReadOnlyList<float> times, float seconds)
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

    /// <summary>Reads one retained XYZW key without normalization or sign rewriting.</summary>
    /// <param name="values">Original key-major components.</param>
    /// <param name="key">Admitted original key index.</param>
    /// <returns>The exact raw quaternion.</returns>
    public static Quaternion ReadRotationKey(IReadOnlyList<float> values, int key)
    {
        return new Quaternion(values[key * 4], values[key * 4 + 1], values[key * 4 + 2], values[key * 4 + 3]);
    }

    /// <summary>Intersects optional evidence while preserving the original proof on contradictory bounds.</summary>
    internal static B Intersect(B original, B candidate)
    {
        var low = Math.Max(original.Low, candidate.Low);
        var high = Math.Min(original.High, candidate.High);
        return low <= high ? B.FromBounds(low, high) : original;
    }
}
