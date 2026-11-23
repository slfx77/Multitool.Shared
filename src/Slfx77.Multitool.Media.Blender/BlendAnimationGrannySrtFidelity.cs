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
    /// <param name="preparation">Optional plan owner retaining the exact buffers admission validated.</param>
    /// <returns>Scoped ordinary-span bounds plus separate finite selector-bridge time and value bounds.</returns>
    internal static IEnumerable<ModelFidelityRow> Rows(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token, BlendGrannySrtPreparation? preparation = null)
    {
        var destination = preparation?.Get(curve, token) ?? BlendGrannySrtDestinationCertificate.Analyze(curve, token);
        var source = destination.Source;
        var feature = string.Create(CultureInfo.InvariantCulture,
            $"animation/{curve.SourceDomain}/{curve.SourceTrack}/granny-srt");
        const string scope =
            " These source bounds cover local row-vector matrix components. Destination arithmetic and key-search snapping have separate rows and join the complete-local bound; parent composition, action blending, affine factorization and vertex displacement remain excluded. Raw source scalar bits, independent domains and the target bind remain in action metadata.";
        yield return Bound(target, feature + "/components", BlendReasonCodes.AnimationGrannySrtComponents,
            "All sixteen lanes drive the existing native parent-inverse matrix path without TRS decomposition. The ordinary-span total includes qualified source arithmetic, Float32 endpoint storage and analytic second-derivative chord error. Selector bridges have separate complete value and time bounds and do not inherit the ordinary allowance." +
            scope,
            source.MaximumNormalizedComponentError);
        yield return Bound(target, feature + "/source-runtime", BlendReasonCodes.AnimationGrannySrtRuntime,
            "Qualified Granny 1.2b PC53 SRT arithmetic, including the source caller's Float32 time store, differs from the continuous reference by at most this bound. It is already included in the ordinary component total, not an additional charge." +
            scope,
            source.MaximumNormalizedRuntimeError);
        yield return Bound(target, feature + "/key-storage", BlendReasonCodes.AnimationGrannySrtStorage,
            "Analytically enclosed source endpoint values are stored as Float32. This bound is already included in the ordinary component total; source quaternion amplitudes and complete signed scale/shear are not replaced with normalized TRS." +
            scope,
            source.MaximumNormalizedStorageError);
        yield return Bound(target, feature + "/smooth-approximation", BlendReasonCodes.AnimationGrannySrtApproximation,
            "Each stable-selector span uses LINEAR matrix components with the analytic max-absolute-second-derivative times duration squared divided by eight bound. Adaptive refinement is bounded; no sample-fit certificate is substituted. This bound is included in the ordinary component total." +
            scope,
            source.MaximumNormalizedApproximationError);
        yield return new ModelFidelityRow(target, feature + "/destination-chord", ModelFidelityOutcome.Approximated,
            BlendReasonCodes.AnimationGrannySrtDestinationChord,
            "Actual retimed cubic spans use an analytic Bernstein control-minus-chord bound before conversion to LINEAR. This separate destination 1e-6 allowance does not replace the source allowance or imply their sum is at most 1e-6. The native Bezier root solver is not used.",
            new ModelFidelityBounds("destination chord / max(1, certified source and cubic-control magnitude)", "ratio",
                BlendGrannySrtDestinationCertificate.MaximumNormalizedChordError,
                BlendGrannySrtDestinationArithmetic.Divide(destination.ChordAbsoluteError, destination.Magnitude)));
        yield return Absolute(target, feature + "/destination-evaluation",
            BlendReasonCodes.AnimationGrannySrtDestinationEvaluation,
            "Blender 5.1.1 Float32 LINEAR arithmetic is bounded for product-first and quotient-first schedules, fused operations and subnormal flushing. Nonfinite intermediates or uncertified divisors refuse the complete export. STEP and constant endpoint loads retain their own storage/flush bound.",
            destination.EvaluationAbsoluteError);
        yield return new ModelFidelityRow(target, feature + "/destination-time", ModelFidelityOutcome.Approximated,
            BlendReasonCodes.AnimationGrannySrtDestinationTime,
            "This playback-time displacement includes Float32 evaluation-frame rounding at 32 fps and the native 1e-4-frame fuzzy key search, including its comparison rounding. Search may choose any nearby key; nearest-key behavior is not assumed.",
            new ModelFidelityBounds("native F-curve evaluation time", "seconds",
                destination.MaximumPlaybackTimeErrorSeconds,
                destination.MaximumPlaybackTimeErrorSeconds));
        yield return Absolute(target, feature + "/destination-snap", BlendReasonCodes.AnimationGrannySrtDestinationSnap,
            "Maximum LINEAR slope times the full native time displacement plus all STEP jumps in an overlapping two-radius key window bounds value loss. The result is capped by the complete emitted component range. Dense keys and discontinuities can exceed either smooth 1e-6 allowance; they remain explicitly bounded.",
            destination.SnapAbsoluteError);
        if (BlendAnimationClockCurves.HasClock(curve))
        {
            yield return Absolute(target, feature + "/clock-preparation",
                BlendReasonCodes.AnimationGrannySrtClockPreparation,
                "The clock converter receives LINEAR endpoint chords for source STEP selector bridges. Their complete endpoint variation is an additional local value loss, not an ordinary smooth-span error. Original source policies and both clocks remain in metadata.",
                BlendAnimationGrannySrtCurves.ClockBridgeError(source, token));
        }

        yield return Absolute(target, feature + "/complete-local", BlendReasonCodes.AnimationGrannySrtCompleteLocal,
            "The complete absolute local-matrix error adds source ordinary/selector conversion, clock/time-tier and clock bridge preparation, certified destination chords, native scalar evaluation, and fuzzy key/time rounding. It includes every local charge once and makes no world, action-blending, factorization or vertex claim. Native parent composition remains independently admitted.",
            destination.CompleteAbsoluteLocalError);
        if (source.MaximumBoundaryShiftSeconds <= 0)
        {
            yield break;
        }

        yield return new ModelFidelityRow(target, feature + "/boundary-time", ModelFidelityOutcome.Approximated,
            BlendReasonCodes.AnimationGrannySrtBoundaryTime,
            "The source conversion retains outgoing STEP at adjacent Float32 selector crossings. Holding the left endpoint delays the continuous source transition by at most this source-time width; clock preparation can replace it with a separately bounded LINEAR bridge. This is not playback-time displacement after clocks or Blender key-search snapping.",
            new ModelFidelityBounds("Granny SRT selector bridge in source time", "seconds",
                SceneClockPrecision.ImperceptibleTimeSeconds, source.MaximumBoundaryShiftSeconds));
        var bridgeError = source.MaximumAbsoluteBridgeError;
        if (BlendAnimationClockCurves.HasClock(curve))
        {
            bridgeError = (SceneClockInterval.Exact(bridgeError) +
                           SceneClockInterval.Exact(destination.ClockAbsoluteError)).High;
        }

        yield return new ModelFidelityRow(target, feature + "/boundary-value", ModelFidelityOutcome.Approximated,
            BlendReasonCodes.AnimationGrannySrtBoundaryValue,
            "This complete absolute local-matrix component bound covers either side of a selector bridge, including source arithmetic, stored endpoints and any clock/time-tier conversion error. It is separate from and may exceed the ordinary 1e-6 component allowance. It excludes destination interpolation arithmetic, native key-search snapping and world or vertex amplification.",
            new ModelFidelityBounds("Granny SRT selector bridge local matrix components", "component units",
                bridgeError, bridgeError));
    }

    /// <summary>Reports a finite complete absolute loss without mislabeling it as an ordinary normalized allowance.</summary>
    private static ModelFidelityRow Absolute(SceneElementRef target, string feature, string reason,
        string description, double error)
    {
        return new ModelFidelityRow(target, feature,
            error > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted, reason, description,
            new ModelFidelityBounds("local matrix components", "component units", error, error));
    }

    /// <summary>Creates an ordinary source-component row using the converter's unchanged normalized allowance.</summary>
    /// <param name="target">The exact clip identity.</param>
    /// <param name="feature">The component scope.</param>
    /// <param name="reason">Stable machine identifier.</param>
    /// <param name="description">The scope and exclusions.</param>
    /// <param name="error">The certified maximum over all applicable components and spans.</param>
    /// <returns>An exact conversion or bounded approximation row; no numeric bound is fabricated.</returns>
    private static ModelFidelityRow Bound(SceneElementRef target, string feature, string reason, string description,
        double error)
    {
        return new ModelFidelityRow(target, feature,
            error > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
            reason, description, new ModelFidelityBounds(
                "local matrix component / max(1, its analytic source envelope)",
                "ratio", SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError, error));
    }
}
