// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Prepares one actual output-time matrix channel while preserving its independent analytic source result.</summary>
/// <remarks>
///     The source window is lowered by <see cref="SceneGranny1SrtComponentConversion.LowerForExport" />: certified when
///     the certificate completes within its small export allowance, otherwise by measured deviation. A certified window
///     keeps its qualified input; a sampled one becomes a candidate input whose factors carry no source bound, and the
///     saved file is measured instead.
/// </remarks>
internal static class ModelGltfGrannySrtInput
{
    /// <summary>Certifies reached source time, explicit selector adaptation and existing clock conversion before factoring.</summary>
    /// <param name="clip">The original clip.</param>
    /// <param name="track">The Granny 1 matrix track of that clip.</param>
    /// <param name="token">Cancels lowering, retiming and publication.</param>
    /// <returns>A qualified input for a certified window, or a <see cref="ModelGltfAnimatedAffineOrigin.Granny1Sampled" /> one.</returns>
    internal static ModelGltfAnimatedAffineInput Prepare(SceneAnimation clip, SceneMatrixTrack track,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var source = track.GrannySrt ??
                     throw new ArgumentException("A typed Granny SRT source is required.", nameof(track));
        var clocked = clip.Clock is not null || track.Clock is not null;
        var window = Window(clip, token);
        var range = Range(clip, track, window, clocked, token);
        var local = SceneGranny1SrtComponentConversion.LowerForExport(source, range.Minimum, range.Maximum, token);
        if (!local.IsCertified)
        {
            return Sampled(clip, track, local, window, clocked, token);
        }

        if (local.MaximumBoundaryShiftSeconds > SceneClockPrecision.ImperceptibleTimeSeconds)
        {
            throw new NotSupportedException("A Granny SRT source selector bridge exceeds the admitted time allowance.");
        }

        if (!clocked)
        {
            return Unclocked(local, token);
        }

        // The numeric clock implementation consumes a uniform LINEAR carrier. Each source selector bridge
        // becomes an explicitly bounded matrix chord, rather than an unsupported mixed sampler masquerading as LINEAR.
        var factor = Math.BitIncrement(1 / local.Magnitude);
        var prior = local.MaximumAbsoluteComponentError > 0
            ? Math.BitIncrement(local.MaximumAbsoluteComponentError * factor)
            : 0;
        var precision = new SceneClockPrecision(SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError,
                "Granny local matrix components / certified source magnitude", "ratio", factor, false, false, prior)
            .WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds);
        var output = SceneClockConversion.RetimeKeysWithEvidence(local.Times, local.Values, 16,
            SceneInterpolation.Linear, false, false, false, clip.Clock, track.Clock, window, precision, token,
            ModelGltfAnimatedAffineConversion.MaximumKeys, ModelGltfAnimatedAffineConversion.MaximumWorkingBytes / 2);
        if (output.Interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step))
        {
            throw new NotSupportedException("Granny matrix clock lowering did not produce an ordinary matrix chord.");
        }

        var clockError = (Bound.Exact(Math.Max(output.ValueError, output.TimeTier.ValueError)) /
                          Bound.Exact(factor)).High;
        var segments = new ModelGltfAnimatedAffineInputSegment[Math.Max(0, output.Times.Length - 1)];
        for (var index = 0; index < segments.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var first = output.Times[index];
            var last = output.Times[index + 1];
            var bridge = ReachedBridge(local, clip.Clock, track.Clock, first, last, token);
            var width = bridge > 0 ? (Bound.Exact(last) - Bound.Exact(first)).High : 0;
            if (width > SceneClockPrecision.ImperceptibleTimeSeconds)
            {
                throw new NotSupportedException(
                    "A retimed Granny selector transition exceeds the output-time allowance.");
            }

            var ordinary = (Bound.Exact(local.MaximumAbsoluteComponentError) + Bound.Exact(clockError)).High;
            var bridgeError = bridge > 0 ? (Bound.Exact(bridge) + Bound.Exact(clockError)).High : 0;
            segments[index] = new ModelGltfAnimatedAffineInputSegment(-1, output.Interpolation,
                ordinary, bridgeError, width, local.Magnitude,
                bridge > 0 && output.Interpolation == SceneInterpolation.Linear);
        }

        return new ModelGltfAnimatedAffineInput(local, Array.AsReadOnly(output.Times), Array.AsReadOnly(output.Values),
            Array.AsReadOnly(segments), clockError, output.ErrorUlp, output.TimeTier);
    }

    /// <summary>
    ///     Lowers a track by measured deviation: after its certified factors or destination could not be completed, at
    ///     its knots alone for a track its exact spans will replace, or at its knots alone as the bounded fallback.
    /// </summary>
    /// <param name="clip">The original clip.</param>
    /// <param name="track">The Granny 1 matrix track of that clip.</param>
    /// <param name="reason">Why the certified path was left, quoted in the conversion's evidence.</param>
    /// <param name="latticeSteps">
    ///     <see cref="SceneGranny1SrtSampledLowering.LatticeSteps" /> to cut intervals, or zero for the knots alone.
    /// </param>
    /// <param name="token">Cancels lowering and retiming.</param>
    /// <returns>A <see cref="ModelGltfAnimatedAffineOrigin.Granny1Sampled" /> input.</returns>
    internal static ModelGltfAnimatedAffineInput PrepareSampled(SceneAnimation clip, SceneMatrixTrack track,
        string reason, int latticeSteps, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var source = track.GrannySrt ??
                     throw new ArgumentException("A typed Granny SRT source is required.", nameof(track));
        var clocked = clip.Clock is not null || track.Clock is not null;
        var window = Window(clip, token);
        var range = Range(clip, track, window, clocked, token);
        var local = SceneGranny1SrtSampledLowering.Lower(source, range.Minimum, range.Maximum, reason, latticeSteps,
            token);
        return Sampled(clip, track, local, window, clocked, token);
    }

    /// <summary>Uses authored duration for ordinary clips and the existing common clock policy for clocked clips.</summary>
    internal static (double Seconds, bool Repeats, bool Commensurate) Window(SceneAnimation clip,
        CancellationToken token)
    {
        var result = SceneClockConversion.PlaybackWindow(clip, token);
        var clocked = ModelGltfClockLowering.HasClock(clip, token) ||
                      clip.MatrixTracks.Any(static track => track.Clock is not null);
        if (!clocked && clip.DurationSeconds is { } duration)
        {
            result = (duration, false, true);
        }

        if (SceneClockConversion.PlaybackWindowFailure(result) is { } failure)
        {
            throw new NotSupportedException(failure);
        }

        if (clocked && clip.DurationSeconds is not null)
        {
            throw new NotSupportedException(
                "The authored Granny clip duration conflicts with its declared clock window.");
        }

        return result;
    }

    /// <summary>The source window an output window reaches, through the clocks when there are any.</summary>
    private static (float Minimum, float Maximum) Range(SceneAnimation clip, SceneMatrixTrack track,
        (double Seconds, bool Repeats, bool Commensurate) window, bool clocked, CancellationToken token)
    {
        return clocked
            ? SceneClockSampling.ReachedRange(clip.Clock, track.Clock, (float)window.Seconds,
                ModelGltfAnimatedAffineConversion.MaximumKeys, token)
            : (0f, (float)window.Seconds);
    }

    /// <summary>
    ///     Wraps sampled keys as a candidate input: unclocked keys are already output times; clocked keys are retimed
    ///     by the existing clock conversion with no prior source bound, since the sampled keys have none.
    /// </summary>
    private static ModelGltfAnimatedAffineInput Sampled(SceneAnimation clip, SceneMatrixTrack track,
        SceneGranny1SrtComponentConversionResult local, (double Seconds, bool Repeats, bool Commensurate) window,
        bool clocked, CancellationToken token)
    {
        if (!clocked)
        {
            return new ModelGltfAnimatedAffineInput(track, local, local.Times, local.Values, token);
        }

        var factor = Math.BitIncrement(1 / local.Magnitude);
        var precision = new SceneClockPrecision(SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError,
                "Granny local matrix components / sampled key magnitude", "ratio", factor, false, false, 0)
            .WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds);
        var output = SceneClockConversion.RetimeKeysWithEvidence(local.Times, local.Values, 16,
            SceneInterpolation.Linear, false, false, false, clip.Clock, track.Clock, window, precision, token,
            ModelGltfAnimatedAffineConversion.MaximumKeys, ModelGltfAnimatedAffineConversion.MaximumWorkingBytes / 2);
        if (output.Interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step))
        {
            throw new NotSupportedException("Granny matrix clock lowering did not produce an ordinary matrix chord.");
        }

        return new ModelGltfAnimatedAffineInput(track, local, Array.AsReadOnly(output.Times),
            Array.AsReadOnly(output.Values), token);
    }

    /// <summary>Retains exact interval association while replacing only explicit source selector holds with matrix bridges.</summary>
    private static ModelGltfAnimatedAffineInput Unclocked(SceneGranny1SrtComponentConversionResult source,
        CancellationToken token)
    {
        var segments = new ModelGltfAnimatedAffineInputSegment[source.Segments.Count];
        for (var index = 0; index < segments.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var segment = source.Segments[index];
            var bridge = segment.IsSelectorBridge;
            segments[index] = new ModelGltfAnimatedAffineInputSegment(index, SceneInterpolation.Linear,
                segment.MaximumAbsoluteComponentError, bridge ? BridgeError(source, index) : 0,
                segment.MaximumBoundaryShiftSeconds, segment.ReferenceMagnitude, bridge);
        }

        return new ModelGltfAnimatedAffineInput(source, source.Times, source.Values, Array.AsReadOnly(segments));
    }

    /// <summary>Includes the complete stored endpoint jump when a held selector interval becomes a continuous chord.</summary>
    private static double BridgeError(SceneGranny1SrtComponentConversionResult source, int index)
    {
        var jump = 0d;
        for (var lane = 0; lane < 16; lane++)
        {
            jump = Math.Max(jump, (Bound.Exact(source.Values[(index + 1) * 16 + lane]) -
                                   Bound.Exact(source.Values[index * 16 + lane])).Magnitude());
        }

        return (Bound.Exact(source.Segments[index].MaximumAbsoluteBridgeError) + Bound.Exact(jump)).High;
    }

    /// <summary>Conservatively associates a retimed interval with every selector bridge reached by its exact source clocks.</summary>
    private static double ReachedBridge(SceneGranny1SrtComponentConversionResult source,
        SceneAnimationClock? clipClock, SceneAnimationClock? trackClock, float first, float last,
        CancellationToken token)
    {
        var error = 0d;
        foreach (var range in SceneClockSampling.MonotoneRanges(clipClock, trackClock, first, last,
                     ModelGltfAnimatedAffineConversion.MaximumKeys, token))
        {
            var a = SceneClockSampling.Map(clipClock, trackClock, range.First);
            var b = SceneClockSampling.Map(clipClock, trackClock, range.Last);
            var low = Math.Min(a, b);
            var high = Math.Max(a, b);
            // Binary search limits work to source intervals intersecting this actual monotone reached range.
            var left = 0;
            var right = source.Segments.Count;
            while (left < right)
            {
                var middle = left + (right - left) / 2;
                if (source.Segments[middle].StopSeconds <= low)
                {
                    left = middle + 1;
                }
                else
                {
                    right = middle;
                }
            }

            for (var index = left; index < source.Segments.Count && source.Segments[index].StartSeconds < high; index++)
            {
                token.ThrowIfCancellationRequested();
                if (source.Segments[index].IsSelectorBridge)
                {
                    error = Math.Max(error, BridgeError(source, index));
                }
            }
        }

        return error;
    }
}
