// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Interval = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Preserves numeric Granny source data and lowers its analytic spans into standard GLB playback.</summary>
internal static class ModelGltfGrannyNumeric
{
    /// <summary>Certifies complete playback before publication and charges every derived key to the document budget.</summary>
    internal static IReadOnlyList<ModelFidelityRow> Plan(SceneAnimation clip, SceneTransformTrack track,
        int clipIndex, int trackIndex, double outputFactor, ModelGltfSplineBudget budget,
        List<string> limitations, CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        var feature = "animation/transform-tracks/" + trackIndex.ToString(CultureInfo.InvariantCulture) + "/granny";
        try
        {
            var prepared = Prepare(clip, track, outputFactor, token);
            budget.Reserve(prepared.Track.Times.Count);
            budget.ReserveMorphBytes(checked(2L * sizeof(float) *
                                             (prepared.Track.Times.Count + prepared.Track.Values.Count)));
            var rows = new List<ModelFidelityRow>
            {
                new(target, feature,
                    prepared.ValueError > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
                    "animation.granny-converted",
                    "Analytic Granny component spans become standard keys over the admitted clip interval. The Bernstein certificate includes Float32 polynomial storage, composed-clock value error and mixed-interval cubic fitting on certified polynomial spans. Adjacent Float32 intervals with source jumps or quadratic chord substitution have no representable interior source sample; their continuous-interior approximation is bounded separately in time, not by this component certificate. Source-sampler arithmetic, destination evaluation and amplification by parent transforms or geometry are excluded. Exact degree, knots, controls, terminal duration and selection policy remain in source-indexed metadata; standard GLB readback plays the derived keys without reapplying the source clock.",
                    new ModelFidelityBounds(prepared.Precision.Domain, prepared.Precision.Unit,
                        prepared.ValueLimit, prepared.ValueError))
            };
            if (clip.Clock is not null || track.Clock is not null)
            {
                rows.Add(new ModelFidelityRow(target, feature + "/clock",
                    prepared.ClockErrorUlp > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
                    "animation.granny-clock-retimed",
                    "The composed clip and track clocks are applied once to the signed reached source hull. The standard channel contains nonnegative destination times and no remaining source clock.",
                    new ModelFidelityBounds("destination key-time placement", "ulp", 2, prepared.ClockErrorUlp)));
            }

            if (prepared.TimeTier.Used)
            {
                rows.Add(new ModelFidelityRow(target, feature + "/clock-time", ModelFidelityOutcome.Approximated,
                    "animation.granny-clock-time-approximated",
                    "The established visual time tier admits an affine approximation of Float32 source-clock steps. Its induced component error is included in the sibling value row.",
                    new ModelFidelityBounds("source clock time: Float32 versus affine", "seconds",
                        prepared.TimeTier.TimeBoundSeconds, prepared.TimeTier.TimeErrorSeconds)));
            }

            if (prepared.BoundaryShiftSeconds > 0)
            {
                rows.Add(TimeRow(target, feature + "/inclusive-boundary", "animation.granny-inclusive-boundary",
                    "Inclusive degree-zero ownership is exact at finite Float32 source times. A continuous destination changes at the next Float32 time, delaying the transition by at most this source-time bound; this is not component-storage error.",
                    prepared.BoundaryShiftSeconds));
            }

            if (prepared.BridgeSeconds > 0)
            {
                rows.Add(TimeRow(target, feature + "/boundary-bridge", "animation.granny-boundary-bridge",
                    "Genuine source jumps and quadratic intervals without a representable interior Float32 sample use a linear chord between their retained endpoint samples. A continuous destination may interpolate an instantaneous jump or replace a curved interior there. The bound measures the complete interval width in source seconds, not amplitude error or destination-clock displacement; ordinary continuous linear intervals do not incur this approximation.",
                    prepared.BridgeSeconds));
            }

            return rows;
        }
        catch (Exception exception) when (exception is NotSupportedException or ArithmeticException
                                              or InvalidDataException)
        {
            limitations.Add(exception.Message);
            return
            [
                new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                    "animation.granny-unrepresentable", exception.Message)
            ];
        }
    }

    /// <summary>Lowers the reached source interval, preserving mixed policies until the final standard-sampler fitting.</summary>
    internal static ModelGltfGrannyNumericResult Prepare(SceneAnimation clip, SceneTransformTrack track,
        double outputFactor, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var curve = track.GrannyCurve ??
                    throw new NotSupportedException("A Granny track requires its retained numeric payload.");
        var clocked = clip.Clock is not null || track.Clock is not null;
        if (clocked && clip.DurationSeconds is not null)
        {
            throw new NotSupportedException(
                "An authored duration combined with an animation clock requires separate timeline admission.");
        }

        var window = ModelGltfClockLowering.Window(clip, token);
        if (!clocked && clip.DurationSeconds is { } duration)
        {
            window = (duration, false, true);
        }

        var failure = SceneClockConversion.PlaybackWindowFailure(window);
        if (failure is not null)
        {
            throw new NotSupportedException(failure);
        }

        var reached = clocked
            ? SceneClockSampling.ReachedRange(clip.Clock, track.Clock, (float)window.Seconds,
                SceneGrannyComponentConversion.MaximumKeys, token)
            : (Minimum: 0f, Maximum: (float)window.Seconds);
        var lowered = SceneGrannyComponentConversion.LowerWindow(curve, reached.Minimum, reached.Maximum, token);
        var bridgeSeconds = SceneGrannyComponentBoundaries.MeasureBridgedIntervalSeconds(curve, lowered.Times,
            lowered.Interpolation, lowered.SegmentInterpolations, token);
        if (lowered.MaximumBoundaryShiftSeconds > SceneClockPrecision.ImperceptibleTimeSeconds ||
            bridgeSeconds > SceneClockPrecision.ImperceptibleTimeSeconds)
        {
            throw new NotSupportedException(
                "A Granny source-boundary transition exceeds the supported sub-millisecond time allowance.");
        }

        var translation = track.Property == SceneTransformProperty.Translation;
        var factor = translation
            ? Math.BitIncrement(Math.BitIncrement(Math.Sqrt(3)) * outputFactor)
            : Math.BitIncrement(1 / lowered.Magnitude);
        var precision = new SceneClockPrecision(translation ? 0.0005 : 0.000001,
            translation
                ? "Granny local translation after output-unit scale"
                : "Granny local scale component / max(1, source key magnitude)",
            translation ? "meters" : "ratio", factor, false, false,
            UpperProduct(lowered.MaximumAbsoluteComponentError, factor));
        if (!precision.Admits(0))
        {
            throw new NotSupportedException(
                "Granny polynomial storage exceeds the declared local-component allowance.");
        }

        var times = lowered.Times;
        var values = lowered.Values;
        var interpolation = lowered.Interpolation;
        var policies = lowered.SegmentInterpolations;
        var clockError = 0d;
        var errorUlp = 0d;
        var tier = default(SceneClockTimeTier);
        if (clocked)
        {
            var retimed = SceneClockConversion.RetimeSegmentsWithEvidence(times, values, curve.ComponentCount,
                interpolation, policies, false, false, false, clip.Clock, track.Clock, window,
                precision.WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds), token,
                SceneGrannyComponentConversion.MaximumKeys);
            times = retimed.Times;
            values = retimed.Values;
            interpolation = retimed.Interpolation;
            policies = retimed.SegmentInterpolations;
            clockError = retimed.ValueError;
            errorUlp = retimed.ErrorUlp;
            tier = retimed.TimeTier;
        }

        if (times.Length == 1 && window.Seconds > times[0])
        {
            // A constant source still needs an ending standard key to carry the admitted clip interval.
            times = [times[0], (float)window.Seconds];
            values = [.. values, .. values];
            policies = null;
        }

        var fittingError = FitLinearSegments(times, values, curve.ComponentCount, interpolation, policies, token);
        var valueError = Sum(precision.Combined(Math.Max(clockError, tier.ValueError)),
            UpperProduct(fittingError, factor));
        var valueLimit =
            tier.Used ? Math.Max(precision.Maximum, precision.Combined(tier.ValueBound)) : precision.Maximum;
        if (!double.IsFinite(valueError) || valueError > valueLimit || !double.IsFinite(errorUlp) || errorUlp > 2)
        {
            throw new NotSupportedException(
                "Granny clock or mixed-interval fitting exceeds its declared error allowance.");
        }

        token.ThrowIfCancellationRequested();
        return new ModelGltfGrannyNumericResult(new SceneTransformTrack(track.NodeIndex, track.Property,
                times, values, interpolation), precision, valueError, valueLimit, errorUlp, tier,
            lowered.MaximumBoundaryShiftSeconds, bridgeSeconds);
    }

    /// <summary>Fits linear segments with independent cubic endpoint tangents and an outward Bernstein error bound.</summary>
    /// <remarks>Only owned derived tangent lanes change. Nonfinite slopes refuse rather than changing source jumps.</remarks>
    private static double FitLinearSegments(float[] times, float[] values, int width,
        SceneInterpolation interpolation, SceneInterpolation[]? policies, CancellationToken token)
    {
        if (policies is null)
        {
            return 0;
        }

        if (policies.Length != times.Length - 1)
        {
            throw new InvalidDataException("Granny mixed interpolation has an inconsistent segment count.");
        }

        var error = 0d;
        for (var segment = 0; segment < policies.Length; segment++)
        {
            token.ThrowIfCancellationRequested();
            if (policies[segment] == interpolation)
            {
                continue;
            }

            if (interpolation != SceneInterpolation.CubicSpline || policies[segment] != SceneInterpolation.Linear)
            {
                throw new NotSupportedException(
                    "Granny mixed interpolation cannot be represented by one standard GLB sampler.");
            }

            var duration = Interval.Exact(times[segment + 1]) - Interval.Exact(times[segment]);
            for (var component = 0; component < width; component++)
            {
                var first = values[(segment * 3 + 1) * width + component];
                var second = values[((segment + 1) * 3 + 1) * width + component];
                var slope = 0f;
#pragma warning disable S1244 // Exactly equal endpoint components have zero slope and error; a tolerance would erase a real source delta.
                if (!first.Equals(second))
#pragma warning restore S1244
                {
                    var delta = Interval.Exact(second) - Interval.Exact(first);
                    slope = (float)(delta / duration).Center();
                    if (!float.IsFinite(slope))
                    {
                        throw new NotSupportedException(
                            "A Granny discontinuity bridge requires a nonfinite Float32 cubic derivative.");
                    }

                    error = Math.Max(error,
                        ((delta - Interval.Exact(slope) * duration) / Interval.Exact(3)).Magnitude());
                }

                values[(segment * 3 + 2) * width + component] = slope;
                values[(segment + 1) * 3 * width + component] = slope;
            }
        }

        return error;
    }

    /// <summary>Retains every source scalar and its interpretation without reapplying it to standard GLB readback.</summary>
    internal static JsonObject Descriptor(SceneGrannyCurve curve, CancellationToken token)
    {
        return new JsonObject
        {
            ["version"] = 1, ["degree"] = curve.Degree, ["componentCount"] = curve.ComponentCount,
            ["controlPointCount"] = curve.ControlPointCount, ["curveDurationSeconds"] = curve.CurveDurationSeconds,
            ["knotSelection"] = curve.KnotSelection.ToString(), ["times"] = Scalars(curve.Times, token),
            ["controlPoints"] = Scalars(curve.ControlPoints, token)
        };
    }

    /// <summary>Copies finite original scalars into metadata while observing cancellation before each append.</summary>
    private static JsonArray Scalars(IReadOnlyList<float> values, CancellationToken token)
    {
        var result = new JsonArray();
        foreach (var value in values)
        {
            token.ThrowIfCancellationRequested();
            result.Add(JsonValue.Create(value));
        }

        return result;
    }

    /// <summary>Reports a source-time transition extent independently of component and clock-value bounds.</summary>
    private static ModelFidelityRow TimeRow(SceneElementRef target, string feature, string code, string handling,
        double error)
    {
        return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Approximated, code, handling,
            new ModelFidelityBounds("Granny source-boundary time", "seconds",
                SceneClockPrecision.ImperceptibleTimeSeconds, error));
    }

    /// <summary>Preserves zero and otherwise rounds a nonnegative product outward.</summary>
    private static double UpperProduct(double left, double right)
    {
        return left <= 0 || right <= 0 ? 0 : Math.BitIncrement(left * right);
    }

    /// <summary>Combines independent same-domain error bounds without losing a nonzero rounded contribution.</summary>
    private static double Sum(double first, double second)
    {
        if (first <= 0)
        {
            return second;
        }

        return second <= 0 ? first : Math.BitIncrement(first + second);
    }
}
