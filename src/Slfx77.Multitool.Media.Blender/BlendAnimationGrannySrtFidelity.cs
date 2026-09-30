// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Keeps complete local SRT conversion evidence separate from clock, selector and hierarchy behavior.</summary>
internal static class BlendAnimationGrannySrtFidelity
{
    /// <summary>Reports the analytic conversion used for actual native matrix channels, without a world-space claim.</summary>
    /// <param name="target">The exact containing clip.</param>
    /// <param name="curve">The original typed matrix source and playback context.</param>
    /// <param name="token">Cancels source-window and optional clock certification.</param>
    /// <returns>Scoped ordinary-span bounds plus separate finite selector-bridge time and value bounds.</returns>
    internal static IEnumerable<ModelFidelityRow> Rows(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var source = BlendAnimationGrannySrtCurves.Source(curve, token);
        var feature = string.Create(CultureInfo.InvariantCulture,
            $"animation/{curve.SourceDomain}/{curve.SourceTrack}/granny-srt");
        const string scope = " These are local row-vector matrix components. Destination interpolation arithmetic, native key-search snapping, parent composition, action blending, affine factorization and vertex displacement are excluded; clock conversion is reported separately. Raw source scalar bits, independent domains and the target bind remain in action metadata.";
        yield return Bound(target, feature + "/components", BlendReasonCodes.AnimationGrannySrtComponents,
            "All sixteen lanes drive the existing native parent-inverse matrix path without TRS decomposition. The ordinary-span total includes qualified source arithmetic, Float32 endpoint storage and analytic second-derivative chord error. Selector bridges have separate complete value and time bounds and do not inherit the ordinary allowance." + scope,
            source.MaximumNormalizedComponentError);
        yield return Bound(target, feature + "/source-runtime", BlendReasonCodes.AnimationGrannySrtRuntime,
            "Qualified Granny 1.2b PC53 SRT arithmetic, including the source caller's Float32 time store, differs from the continuous reference by at most this bound. It is already included in the ordinary component total, not an additional charge." + scope,
            source.MaximumNormalizedRuntimeError);
        yield return Bound(target, feature + "/key-storage", BlendReasonCodes.AnimationGrannySrtStorage,
            "Analytically enclosed source endpoint values are stored as Float32. This bound is already included in the ordinary component total; source quaternion amplitudes and complete signed scale/shear are not replaced with normalized TRS." + scope,
            source.MaximumNormalizedStorageError);
        yield return Bound(target, feature + "/smooth-approximation", BlendReasonCodes.AnimationGrannySrtApproximation,
            "Each stable-selector span uses LINEAR matrix components with the analytic max-absolute-second-derivative times duration squared divided by eight bound. Adaptive refinement is bounded; no sample-fit certificate is substituted. This bound is included in the ordinary component total." + scope,
            source.MaximumNormalizedApproximationError);
        if (source.MaximumBoundaryShiftSeconds <= 0) yield break;

        yield return new ModelFidelityRow(target, feature + "/boundary-time", ModelFidelityOutcome.Approximated,
            BlendReasonCodes.AnimationGrannySrtBoundaryTime,
            "Adjacent Float32 selector crossings retain outgoing STEP policy. Holding the left endpoint delays the continuous source transition by at most this source-time width. This is not playback-time displacement after clocks or Blender key-search snapping.",
            new ModelFidelityBounds("Granny SRT selector bridge in source time", "seconds",
                SceneClockPrecision.ImperceptibleTimeSeconds, source.MaximumBoundaryShiftSeconds));
        var bridgeError = source.MaximumAbsoluteBridgeError;
        if (BlendAnimationClockCurves.HasClock(curve))
        {
            var output = BlendAnimationGrannySrtCurves.LowerClock(curve, token);
            var clockError = output.TimeTier.Used
                ? Math.Max(output.ValueError, output.TimeTier.ValueError) : output.ValueError;
            bridgeError = (SceneClockInterval.Exact(bridgeError) +
                           SceneClockInterval.Exact(clockError) / SceneClockInterval.Exact(output.Precision.Factor)).High;
        }
        yield return new ModelFidelityRow(target, feature + "/boundary-value", ModelFidelityOutcome.Approximated,
            BlendReasonCodes.AnimationGrannySrtBoundaryValue,
            "This complete absolute local-matrix component bound covers either side of a selector bridge, including source arithmetic, stored endpoints and any clock/time-tier conversion error. It is separate from and may exceed the ordinary 1e-6 component allowance. It excludes destination interpolation arithmetic, native key-search snapping and world or vertex amplification.",
            new ModelFidelityBounds("Granny SRT selector bridge local matrix components", "component units",
                bridgeError, bridgeError));
    }

    /// <summary>Creates an ordinary source-component row using the converter's unchanged normalized allowance.</summary>
    /// <param name="target">The exact clip identity.</param><param name="feature">The component scope.</param>
    /// <param name="reason">Stable machine identifier.</param><param name="description">The scope and exclusions.</param>
    /// <param name="error">The certified maximum over all applicable components and spans.</param>
    /// <returns>An exact conversion or bounded approximation row; no numeric bound is fabricated.</returns>
    private static ModelFidelityRow Bound(SceneElementRef target, string feature, string reason, string description,
        double error) => new(target, feature, error > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
        reason, description, new ModelFidelityBounds("local matrix component / max(1, its analytic source envelope)",
            "ratio", SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError, error));
}
