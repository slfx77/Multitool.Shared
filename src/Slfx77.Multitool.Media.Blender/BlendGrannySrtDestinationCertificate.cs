// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using static Slfx77.Multitool.Media.Blender.BlendGrannySrtDestinationArithmetic;

#pragma warning disable S1244 // Exact affine constants, zero derivatives and zero certified errors are structural conditions.

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Produces exactly the LINEAR/STEP matrix buffers whose native evaluation this certificate encloses.</summary>
/// <remarks>
///     The admitted destination is Blender 5.1.1, unmodified scalar F-curves at 32 fps with CONSTANT extrapolation,
///     as created by import_model.py. Native key search uses a Float32 1e-4-frame tolerance; see
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenkernel/intern/fcurve.cc .
///     Any nearby key can win the binary search. The variation bound therefore covers the full snap window,
///     including dense keys and STEP jumps, rather than assuming nearest-key selection. Float32 frame input
///     rounding is included. Retimed cubics become certified endpoint chords before import, avoiding assumptions
///     about native Bezier root solving. No source/clock metadata, importer schema or ordinary curve path changes.
///     Bounds apply before action blending, hierarchy composition, object factorization and vertex evaluation.
/// </remarks>
internal static class BlendGrannySrtDestinationCertificate
{
    internal const double MaximumNormalizedChordError = 1e-6;
    private const int Width = 16;

    /// <summary>Certifies source, clock and native destination losses without recursive lowering or sampled fitting.</summary>
    /// <param name="curve">The source-owned typed SRT channel with its original clip context.</param>
    /// <param name="token">Cancels conversion and each bounded traversal before publishing any buffers.</param>
    /// <returns>The final emitted controls, independent error charges and complete finite local enclosures.</returns>
    /// <exception cref="NotSupportedException">
    ///     The shape, finite arithmetic, chord allowance or work budget cannot be
    ///     certified.
    /// </exception>
    internal static BlendGrannySrtDestinationResult Analyze(BlendAnimationCurve curve, CancellationToken token)
    {
        var source = BlendAnimationGrannySrtCurves.Source(curve, token);
        IReadOnlyList<float> times = source.Times, values = source.Values;
        IReadOnlyList<SceneInterpolation>? segments = BlendAnimationGrannySrtCurves.Segments(source, token);
        var interpolation = SceneInterpolation.Linear;
        var clockError = 0d;
        if (BlendAnimationClockCurves.HasClock(curve))
        {
            var clock = BlendAnimationGrannySrtCurves.LowerClock(curve, source, token);
            times = clock.Times;
            values = clock.Values;
            segments = clock.SegmentInterpolations;
            interpolation = clock.Interpolation;
            var error = clock.TimeTier.Used ? Math.Max(clock.ValueError, clock.TimeTier.ValueError) : clock.ValueError;
            clockError = Add(Divide(error, clock.Precision.Factor),
                BlendAnimationGrannySrtCurves.ClockBridgeError(source, token));
        }

        return Prepare(source, times, values, interpolation, segments, clockError, token,
            curve.PlaybackDurationSeconds);
    }

    /// <summary>Certifies the actual post-clock buffers; also provides a focused seam for arithmetic regression tests.</summary>
    /// <param name="source">
    ///     The independently bounded source approximation, or a sampled one: its measured deviation is no bound, so the
    ///     source charge is zero and the complete local error states the destination losses only.
    /// </param>
    /// <param name="times">Playback seconds.</param>
    /// <param name="values">Sixteen values per key, or incoming/value/outgoing cubic tuples.</param>
    /// <param name="interpolation">The input buffer layout and default outgoing policy.</param>
    /// <param name="segments">Optional explicit outgoing policies.</param>
    /// <param name="clockError">Already proved absolute clock error.</param>
    /// <param name="token">Cancels private preparation.</param>
    /// <param name="playbackDurationSeconds">Full playback extent, including an endpoint-held tail; null uses the last key.</param>
    /// <returns>Immutable final keys and complete error evidence, only after every admission check passes.</returns>
    internal static BlendGrannySrtDestinationResult Prepare(SceneGranny1SrtComponentConversionResult source,
        IReadOnlyList<float> times, IReadOnlyList<float> values, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, double clockError, CancellationToken token,
        float? playbackDurationSeconds = null)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        if (!double.IsFinite(clockError) || clockError < 0)
        {
            throw new NotSupportedException(
                "A Blender Granny SRT destination has an unsupported shape or work extent.");
        }

        var destination = BlendMatrixDestinationCertificate.Prepare(times, values, interpolation, segments, token,
            playbackDurationSeconds);
        var magnitude = Math.Max(source.Magnitude, destination.Magnitude);
        if (Divide(destination.ChordAbsoluteError, magnitude) > MaximumNormalizedChordError)
        {
            throw new NotSupportedException(
                "A retimed Granny SRT cubic exceeds the separate 1e-6 destination chord allowance.");
        }

        var sourceError = source.IsCertified
            ? Math.Max(source.MaximumAbsoluteComponentError, source.MaximumAbsoluteBridgeError)
            : 0;
        var complete = Add(Add(sourceError, clockError), Add(destination.ChordAbsoluteError,
            Add(destination.EvaluationAbsoluteError, destination.SnapAbsoluteError)));
        if (!double.IsFinite(complete))
        {
            throw new NotSupportedException("A Granny SRT complete local error is nonfinite.");
        }

        var sourceEnvelope = BlendMatrixDestinationCertificate.Envelope(source.Values,
            Enumerable.Repeat(sourceError, Width).ToArray(), token);
        token.ThrowIfCancellationRequested();
        return new BlendGrannySrtDestinationResult(source, destination.Times, destination.Values,
            destination.SegmentInterpolations, sourceEnvelope, destination.RuntimeLocalEnvelope, sourceError,
            clockError, destination.ChordAbsoluteError, destination.EvaluationAbsoluteError,
            destination.SnapAbsoluteError, destination.MaximumPlaybackTimeErrorSeconds, magnitude, complete);
    }
}
#pragma warning restore S1244
