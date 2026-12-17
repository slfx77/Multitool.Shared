// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns emitted matrix controls and their destination-only Blender arithmetic evidence.</summary>
/// <remarks>No source curve, conversion error or source clock correspondence is inferred from these buffers.</remarks>
internal sealed class BlendMatrixDestinationResult
{
    /// <summary>Retains one shared numeric certificate and its already validated affine envelope.</summary>
    /// <param name="numeric">Immutable emitted controls and all native F-curve bounds.</param>
    /// <param name="envelope">The same component hull with exact affine structural lanes.</param>
    internal BlendMatrixDestinationResult(BlendNumericDestinationResult numeric, SceneAffineMatrixEnvelope envelope)
    {
        Numeric = numeric;
        RuntimeLocalEnvelope = envelope;
    }

    /// <summary>The single source-independent numeric certificate behind this affine wrapper.</summary>
    internal BlendNumericDestinationResult Numeric { get; }

    /// <summary>Immutable emitted playback-second keys.</summary>
    internal IReadOnlyList<float> Times => Numeric.Times;

    /// <summary>Immutable emitted row-major matrix components, sixteen per key.</summary>
    internal IReadOnlyList<float> Values => Numeric.Values;

    /// <summary>Immutable outgoing LINEAR or STEP policies.</summary>
    internal IReadOnlyList<SceneInterpolation> SegmentInterpolations => Numeric.SegmentInterpolations;

    /// <summary>Complete native arithmetic hull over the full playback extent.</summary>
    internal SceneAffineMatrixEnvelope RuntimeLocalEnvelope { get; }

    /// <summary>Absolute loss from replacing supplied cubic spans by endpoint chords; no acceptance threshold is implied.</summary>
    internal double ChordAbsoluteError => Numeric.ChordAbsoluteError;

    /// <summary>Maximum Float32 evaluation and direct-load flushing error against exact emitted chords.</summary>
    internal double EvaluationAbsoluteError => Numeric.EvaluationAbsoluteError;

    /// <summary>Maximum value displacement from frame rounding and fuzzy key selection over the full playback extent.</summary>
    internal double SnapAbsoluteError => Numeric.SnapAbsoluteError;

    /// <summary>Conservative frame-input rounding and fuzzy-search reach in playback seconds.</summary>
    internal double MaximumPlaybackTimeErrorSeconds => Numeric.MaximumPlaybackTimeErrorSeconds;

    /// <summary>Largest emitted or supplied cubic-control magnitude, with a normalization floor of one.</summary>
    internal double Magnitude => Numeric.Magnitude;

    /// <summary>The admitted complete playback end, including any endpoint-held tail.</summary>
    internal float PlaybackDurationSeconds => Numeric.PlaybackDurationSeconds;

    /// <summary>Per-lane native evaluation error, excluding input chord loss and separately enclosed time displacement.</summary>
    internal IReadOnlyList<double> NativeErrors => Numeric.NativeErrors;

    /// <summary>Encloses the actual emitted destination curve over one inclusive common output-time window.</summary>
    /// <param name="first">Finite nonnegative window start.</param>
    /// <param name="last">Finite end within the admitted playback extent.</param>
    /// <param name="token">Cancels search, key traversal and publication.</param>
    /// <param name="chargeWork">Optional persistent admission callback for actual search and local key work.</param>
    /// <returns>Native LINEAR/STEP values including frame rounding, fuzzy search and arithmetic loss.</returns>
    /// <remarks>
    ///     The window is expanded by the full playback time bound before enclosing emitted chords and STEP
    ///     jumps. Source correspondence and continuous-versus-stored source-time semantics remain caller obligations.
    ///     Work is O(log keys + 16 times intersecting keys), with fixed-size owned scratch.
    /// </remarks>
    internal SceneAffineMatrixEnvelope Enclose(float first, float last, CancellationToken token,
        Action<int>? chargeWork = null)
    {
        return BlendMatrixDestinationWindow.Enclose(this, first, last, token, chargeWork);
    }

    /// <summary>Retains an exact native constant load or one matrix F-curve chord with all execution displacement.</summary>
    /// <remarks>
    ///     A complete certain-key window whose every nonstructural lane is a singleton retains its actual
    ///     constant image, independently of neighboring nominal chord slopes. Otherwise nominal output seconds remain
    ///     the smooth parameter. Expanded lookup reach may cross continuous
    ///     neighboring LINEAR spans or endpoint holds; reached lane slopes enclose that displacement under the existing global
    ///     cap.
    ///     In that fallback, any reachable STEP span or nominal key crossing retains the existing range proof.
    /// </remarks>
    internal SceneTrsLocalMotion? TryCreateMotion(float first, float last, Action<int> chargeWork,
        CancellationToken token)
    {
        var constant = BlendNumericDestinationWindow.TryEncloseConstantAffine(this, first, last, chargeWork, token);
        if (constant is not null)
        {
            return SceneTrsLocalMotion.CreateConstant(constant, first, last, token);
        }

        var errors = TryEncloseMotionErrors(first, last, chargeWork, token, out var lower);
        if (errors is null)
        {
            return null;
        }

        chargeWork(16);
        token.ThrowIfCancellationRequested();
        var left = new float[16];
        var right = new float[16];
        for (var lane = 0; lane < 16; lane++)
        {
            left[lane] = Values[lower * 16 + lane];
            right[lane] = Values[(lower + 1) * 16 + lane];
        }

        return SceneTrsLocalMotion.CreateLinearMatrix(left, right, Times[lower], Times[lower + 1],
            first, last, errors, token);
    }

    /// <summary>Encloses actual destination execution error around one smooth nominal chord.</summary>
    /// <param name="first">Common output-second start of the nominal window.</param>
    /// <param name="last">Common output-second end inside the same LINEAR chord.</param>
    /// <param name="chargeWork">Persistent work admission for searches and reached spans.</param>
    /// <param name="token">Cancels search and fixed-size error preparation.</param>
    /// <param name="lower">The nominal chord's left key when preparation succeeds.</param>
    /// <returns>Sixteen separately enclosed native and time-displacement errors, or no smooth witness.</returns>
    /// <remarks>
    ///     Every LINEAR span touched by the expanded time reach contributes its lane slope. Endpoint holds
    ///     have zero slope. Native arithmetic error and the original global displacement cap remain unchanged.
    /// </remarks>
    internal double[]? TryEncloseMotionErrors(float first, float last, Action<int> chargeWork, CancellationToken token,
        out int lower)
    {
        token.ThrowIfCancellationRequested();
        lower = 0;
        if (first >= last || Times.Count < 2 || first < Times[0] || last > Times[^1])
        {
            return null;
        }

        var upper = Times.Count - 1;
        while (lower + 1 < upper)
        {
            chargeWork(1);
            token.ThrowIfCancellationRequested();
            var middle = lower + (upper - lower) / 2;
            if (Times[middle] <= first)
            {
                lower = middle;
            }
            else
            {
                upper = middle;
            }
        }

        if (last > Times[lower + 1] || SegmentInterpolations[lower] != SceneInterpolation.Linear)
        {
            return null;
        }

        var reach = SceneClockInterval.Exact(MaximumPlaybackTimeErrorSeconds);
        var reachableFirst = (SceneClockInterval.Exact(first) - reach).Low;
        var reachableLast = (SceneClockInterval.Exact(last) + reach).High;
        var slopes = new double[16];
        var reachableKey = lower;
        while (reachableKey > 0)
        {
            chargeWork(1);
            token.ThrowIfCancellationRequested();
            if (Times[reachableKey] < reachableFirst)
            {
                break;
            }

            reachableKey--;
        }

        for (var key = reachableKey; key < SegmentInterpolations.Count; key++)
        {
            chargeWork(1);
            token.ThrowIfCancellationRequested();
            if (Times[key] > reachableLast)
            {
                break;
            }

            if (Times[key + 1] < reachableFirst)
            {
                continue;
            }

            if (SegmentInterpolations[key] != SceneInterpolation.Linear)
            {
                return null;
            }

            var duration = SceneClockInterval.Exact(Times[key + 1]) - SceneClockInterval.Exact(Times[key]);
            for (var lane = 0; lane < 16; lane++)
            {
                var a = Values[key * 16 + lane];
                var b = Values[(key + 1) * 16 + lane];
                if (a.Equals(b))
                {
                    continue;
                }

                var slope = ((SceneClockInterval.Exact(b) - SceneClockInterval.Exact(a)) / duration).Magnitude();
                slopes[lane] = Math.Max(slopes[lane], slope);
            }
        }

        chargeWork(16);
        token.ThrowIfCancellationRequested();
        var errors = new double[16];
        for (var lane = 0; lane < 16; lane++)
        {
            // The affine wrapper already proved constant structural controls and exact discarded borders.
            // A continuous lane varies by at most its maximum reached slope times the complete time reach.
            // Constant lanes incur no timing loss merely because another matrix lane moves. The original
            // global variation certificate is retained as an independent no-larger cap, not replaced.
            var displacement = slopes[lane].Equals(0d) ? 0 : (SceneClockInterval.Exact(slopes[lane]) * reach).High;
            var snap = Math.Min(displacement, SnapAbsoluteError);
            errors[lane] = (lane & 3) == 3 || (snap.Equals(0d) && NativeErrors[lane].Equals(0d))
                ? 0
                : (SceneClockInterval.Exact(NativeErrors[lane]) + SceneClockInterval.Exact(snap)).High;
        }

        return errors;
    }
}
