// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reports Granny polynomial storage separately from inclusive source-time boundary placement.</summary>
internal static class BlendAnimationGrannyFidelity
{
    /// <summary>Describes the same complete source-window lowering used by native channel creation.</summary>
    /// <param name="target">The original clip identity.</param>
    /// <param name="curve">A supported retained Granny translation or scale.</param>
    /// <param name="token">Cancels source-window discovery and certification.</param>
    /// <returns>Component bounds and, when nonzero, the separate source-time boundary-shift bound.</returns>
    internal static IEnumerable<ModelFidelityRow> Rows(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var source = BlendAnimationGrannyCurves.Source(curve, token);
        var feature = string.Create(CultureInfo.InvariantCulture,
            $"animation/{curve.SourceDomain}/{curve.SourceTrack}/granny");
        yield return new ModelFidelityRow(target, feature + "/components",
            source.MaximumNormalizedComponentError > 0
                ? ModelFidelityOutcome.Approximated
                : ModelFidelityOutcome.Converted,
            BlendReasonCodes.AnimationGrannyComponents,
            "Retained degree, raw controls, knots, terminal duration and knot-selection policy become native numeric F-curves over the playback window or the signed source range reached by the clocks. Polynomial storage has a conservative component bound; mixed segment policies preserve adjacent-Float32 boundary bridges. Original source data remains in action metadata. This bound excludes native key/handle rounding, runtime evaluation, clock arithmetic and world-transform amplification; applicable clock and native-ordinate rows report their separate bounds. No quaternion normalization or rotation-matrix fidelity is claimed.",
            new ModelFidelityBounds("Granny polynomial storage / max(1, source component control envelope)", "ratio",
                SceneGrannyComponentConversion.MaximumNormalizedComponentError,
                source.MaximumNormalizedComponentError));
        if (source.MaximumBoundaryShiftSeconds > 0)
        {
            yield return new ModelFidelityRow(target, feature + "/boundary-time", ModelFidelityOutcome.Approximated,
                BlendReasonCodes.AnimationGrannyBoundaryTime,
                "Inclusive degree-zero ownership becomes STEP transitions at the Float32 successor of each original knot. This is exact at finite Float32 source sample times, with each continuous-time boundary delayed by at most the reported source-time bound. It is not a bound on playback time after clock mapping or on the size of a discontinuous value jump. Original knots and inclusive selection remain in metadata.",
                new ModelFidelityBounds("inclusive Granny boundary placement in source time", "seconds",
                    source.MaximumBoundaryShiftSeconds, source.MaximumBoundaryShiftSeconds));
        }

        var bridged = SceneGrannyComponentBoundaries.MeasureBridgedIntervalSeconds(curve.TransformTrack!.GrannyCurve!,
            source.Times, source.Interpolation, source.SegmentInterpolations, token);
        if (bridged > 0)
        {
            yield return new ModelFidelityRow(target, feature + "/bridged-interval-time",
                ModelFidelityOutcome.Approximated,
                BlendReasonCodes.AnimationGrannyIntervalTime,
                "Between adjacent Float32 source times, native curves interpolate across a source jump or a quadratic interval whose continuous interior is not polynomial-certified. No finite Float32 sample lies inside that interval. This bound measures source-time interval width, not value error, world error or destination-clock displacement; ordinary continuous linear spans are excluded.",
                new ModelFidelityBounds("Granny adjacent source interval represented by a bridge", "seconds",
                    SceneClockPrecision.ImperceptibleTimeSeconds, bridged));
        }
    }
}
