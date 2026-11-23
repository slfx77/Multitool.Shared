// SPDX-License-Identifier: 0BSD

#pragma warning disable S1244 // Exact affine constants and zero border derivatives are structural conditions.

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Validates affine matrix controls around the shared numeric native F-curve certificate.</summary>
/// <remarks>
///     All frame rounding, fuzzy lookup, chord loss and native evaluation arithmetic have one implementation
///     in BlendNumericDestinationCertificate. This wrapper preserves the exact structural affine lanes.
/// </remarks>
internal static class BlendMatrixDestinationCertificate
{
    private const int Width = 16;

    /// <summary>Maximum emitted matrix keys, shared with the scalar/vector certificate.</summary>
    internal const int MaximumKeys = BlendNumericDestinationCertificate.MaximumKeys;

    /// <summary>Owns emitted LINEAR/STEP affine controls and their independent native destination bounds.</summary>
    /// <param name="times">Finite increasing playback seconds, copied before publication.</param>
    /// <param name="values">Sixteen values per key, or incoming/value/outgoing cubic tuples.</param>
    /// <param name="interpolation">The input buffer layout and default outgoing policy.</param>
    /// <param name="segments">Optional outgoing policies; active cubic spans become measured endpoint chords.</param>
    /// <param name="token">Cancels private preparation and affine validation.</param>
    /// <param name="playbackDurationSeconds">Full playback extent including a held tail; null uses the last key.</param>
    /// <returns>Immutable matrix controls and destination evidence, without source approximation or acceptance.</returns>
    internal static BlendMatrixDestinationResult Prepare(
        IReadOnlyList<float> times, IReadOnlyList<float> values, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, CancellationToken token,
        float? playbackDurationSeconds = null)
    {
        var numeric = BlendNumericDestinationCertificate.Prepare(times, values, Width, interpolation, segments,
            token, playbackDurationSeconds);
        RequireAffine(numeric, values, interpolation, segments, token);
        var envelope = Affine(numeric.RuntimeEnvelope, token);
        token.ThrowIfCancellationRequested();
        return new BlendMatrixDestinationResult(numeric, envelope);
    }

    /// <summary>Retains the matrix source-envelope seam with structural border error excluded exactly as before.</summary>
    /// <param name="values">Validated stored affine matrix controls.</param>
    /// <param name="errors">Sixteen finite nonnegative errors; structural border errors do not apply.</param>
    /// <param name="token">Cancels each key visit and publication.</param>
    /// <returns>The shared midpoint-radius enclosure with exact affine border.</returns>
    internal static SceneAffineMatrixEnvelope Envelope(IReadOnlyList<float> values, double[] errors,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var componentErrors = new double[Width];
        for (var lane = 0; lane < Width; lane++)
        {
            componentErrors[lane] = (lane & 3) == 3 ? 0 : errors[lane];
        }

        return Affine(BlendNumericDestinationCertificate.Envelope(values, componentErrors, Width, token), token);
    }

    /// <summary>
    ///     Restores exact structural lanes after shared independent scalar arithmetic on already validated affine
    ///     controls.
    /// </summary>
    /// <param name="components">Sixteen component bounds from the shared numeric certificate.</param>
    /// <param name="token">Cancels fixed-size copying before publication.</param>
    /// <returns>An owned affine envelope without another evaluation or changed nonstructural bounds.</returns>
    internal static SceneAffineMatrixEnvelope Affine(IReadOnlyList<SceneClockInterval> components,
        CancellationToken token)
    {
        var lanes = new SceneClockInterval[Width];
        for (var lane = 0; lane < Width; lane++)
        {
            token.ThrowIfCancellationRequested();
            var structural = SceneClockInterval.Exact(lane == 15 ? 1 : 0);
            lanes[lane] = (lane & 3) == 3 ? structural : components[lane];
        }

        token.ThrowIfCancellationRequested();
        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Rejects perspective controls and active nonzero affine-border derivatives without changing input buffers.</summary>
    private static void RequireAffine(BlendNumericDestinationResult numeric, IReadOnlyList<float> values,
        SceneInterpolation interpolation, IReadOnlyList<SceneInterpolation>? segments, CancellationToken token)
    {
        for (var key = 0; key < numeric.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            for (var lane = 3; lane < Width; lane += 4)
            {
                if (numeric.Values[key * Width + lane] != (lane == 15 ? 1 : 0))
                {
                    throw new NotSupportedException(
                        "A Blender matrix destination requires finite affine matrix components.");
                }
            }

            if (key == numeric.Times.Count - 1 || interpolation != SceneInterpolation.CubicSpline ||
                (segments is not null && segments[key] != SceneInterpolation.CubicSpline))
            {
                continue;
            }

            for (var lane = 3; lane < Width; lane += 4)
            {
                if (values[(key * 3 + 2) * Width + lane] != 0 || values[(key + 1) * 3 * Width + lane] != 0)
                {
                    throw new NotSupportedException(
                        "A Blender matrix cubic has a nonfinite derivative or nonaffine border.");
                }
            }
        }
    }
}
#pragma warning restore S1244
