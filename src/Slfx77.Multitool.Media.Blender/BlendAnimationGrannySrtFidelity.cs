// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Keeps complete local SRT conversion evidence separate from clock, selector and hierarchy behavior.</summary>
internal static class BlendAnimationGrannySrtFidelity
{
    /// <summary>States that a destination bound describes the planned 5.1.1 arithmetic, not the runtime.</summary>
    private const string PlannedArithmetic =
        " This bound is computed for the planned Blender 5.1.1 arithmetic; it states that plan, not a guarantee " +
        "about the Blender that writes the file. The saved file's sampled clip positions are measured in the " +
        "Blender that wrote it, which the export/blender-runtime row names.";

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
        if (source.Sampled is { } sampled)
        {
            foreach (var row in SampledRows(target, curve, feature, destination, sampled, token))
            {
                yield return row;
            }

            yield break;
        }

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
            "The planned Float32 LINEAR evaluation is bounded for product-first and quotient-first schedules, fused operations and subnormal flushing. Nonfinite intermediates or uncertified divisors refuse the complete export. STEP and constant endpoint loads retain their own storage/flush bound." +
            PlannedArithmetic,
            destination.EvaluationAbsoluteError);
        yield return new ModelFidelityRow(target, feature + "/destination-time", ModelFidelityOutcome.Approximated,
            BlendReasonCodes.AnimationGrannySrtDestinationTime,
            "This playback-time displacement includes Float32 evaluation-frame rounding at 32 fps and the native 1e-4-frame fuzzy key search, including its comparison rounding. Search may choose any nearby key; nearest-key behavior is not assumed." + PlannedArithmetic,
            new ModelFidelityBounds("native F-curve evaluation time", "seconds",
                destination.MaximumPlaybackTimeErrorSeconds,
                destination.MaximumPlaybackTimeErrorSeconds));
        yield return Absolute(target, feature + "/destination-snap", BlendReasonCodes.AnimationGrannySrtDestinationSnap,
            "Maximum LINEAR slope times the full native time displacement plus all STEP jumps in an overlapping two-radius key window bounds value loss. The result is capped by the complete emitted component range. Dense keys and discontinuities can exceed either smooth 1e-6 allowance; they remain explicitly bounded." + PlannedArithmetic,
            destination.SnapAbsoluteError);
        if (BlendAnimationClockCurves.HasClock(curve))
        {
            yield return Absolute(target, feature + "/clock-preparation",
                BlendReasonCodes.AnimationGrannySrtClockPreparation,
                "The clock converter receives LINEAR endpoint chords for source STEP selector bridges. Their complete endpoint variation is an additional local value loss, not an ordinary smooth-span error. Original source policies and both clocks remain in metadata.",
                BlendAnimationGrannySrtCurves.ClockBridgeError(source, token));
        }

        yield return Absolute(target, feature + "/complete-local", BlendReasonCodes.AnimationGrannySrtCompleteLocal,
            "The complete absolute local-matrix error adds source ordinary/selector conversion, clock/time-tier and clock bridge preparation, certified destination chords, native scalar evaluation, and fuzzy key/time rounding. It includes every local charge once and makes no world, action-blending, factorization or vertex claim. Native parent composition remains independently admitted." + PlannedArithmetic,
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

    /// <summary>
    ///     Reports a track lowered by measured deviation: one sampled source row and the unchanged destination rows. No
    ///     source runtime, storage, approximation, complete-local or bridge bound is claimed, because none exists.
    /// </summary>
    /// <remarks>
    ///     The 1e-6 normalized chord deviation places keys; it is not an acceptance, which the sampled saved-pose
    ///     position rows alone decide. The source row is Approximated when every probe met that target, Metadata without
    ///     bounds (the measured value stated) when an interval stayed above it at lattice resolution, and Degraded only
    ///     when the 65,536-key bound stopped the lowering, so the channel holds fewer keys than the sampling asked for.
    /// </remarks>
    private static IEnumerable<ModelFidelityRow> SampledRows(SceneElementRef target, BlendAnimationCurve curve,
        string feature, BlendGrannySrtDestinationResult destination, SceneGranny1SrtSampledEvidence sampled,
        CancellationToken token)
    {
        yield return SampledComponents(target, feature, sampled);
        yield return new ModelFidelityRow(target, feature + "/destination-chord", ModelFidelityOutcome.Approximated,
            BlendReasonCodes.AnimationGrannySrtDestinationChord,
            "Actual retimed cubic spans use an analytic Bernstein control-minus-chord bound before conversion to LINEAR. This separate destination 1e-6 allowance bounds the destination only; the sampled source has no bound to add it to.",
            new ModelFidelityBounds("destination chord / max(1, sampled key and cubic-control magnitude)", "ratio",
                BlendGrannySrtDestinationCertificate.MaximumNormalizedChordError,
                BlendGrannySrtDestinationArithmetic.Divide(destination.ChordAbsoluteError, destination.Magnitude)));
        yield return Absolute(target, feature + "/destination-evaluation",
            BlendReasonCodes.AnimationGrannySrtDestinationEvaluation,
            "The planned Float32 LINEAR evaluation is bounded for product-first and quotient-first schedules, fused operations and subnormal flushing. STEP and constant endpoint loads retain their own storage/flush bound." + PlannedArithmetic,
            destination.EvaluationAbsoluteError);
        yield return new ModelFidelityRow(target, feature + "/destination-time", ModelFidelityOutcome.Approximated,
            BlendReasonCodes.AnimationGrannySrtDestinationTime,
            "This playback-time displacement includes Float32 evaluation-frame rounding at 32 fps and the native 1e-4-frame fuzzy key search, including its comparison rounding. Search may choose any nearby key; nearest-key behavior is not assumed." + PlannedArithmetic,
            new ModelFidelityBounds("native F-curve evaluation time", "seconds",
                destination.MaximumPlaybackTimeErrorSeconds,
                destination.MaximumPlaybackTimeErrorSeconds));
        yield return Absolute(target, feature + "/destination-snap", BlendReasonCodes.AnimationGrannySrtDestinationSnap,
            "Maximum LINEAR slope times the full native time displacement plus all STEP jumps in an overlapping two-radius key window bounds value loss. The result is capped by the complete emitted component range. A sampled jump of two keys one Float32 step apart is inside that window and is charged in full." + PlannedArithmetic,
            destination.SnapAbsoluteError);
        if (BlendAnimationClockCurves.HasClock(curve))
        {
            token.ThrowIfCancellationRequested();
            yield return Absolute(target, feature + "/clock-preparation",
                BlendReasonCodes.AnimationGrannySrtClockPreparation,
                "The clock converter receives the sampled LINEAR keys; no STEP selector bridge exists to make LINEAR, so this charge is zero unless a source key policy changes.",
                BlendAnimationGrannySrtCurves.ClockBridgeError(destination.Source, token));
        }
    }

    /// <summary>Creates the sampled source row: within the key-placing target, a stated measurement, or a stopped budget.</summary>
    private static ModelFidelityRow SampledComponents(SceneElementRef target, string feature,
        SceneGranny1SrtSampledEvidence sampled)
    {
        var refusal = sampled.CertificateRefusal.Length <= 512
            ? sampled.CertificateRefusal
            : sampled.CertificateRefusal[..512] + "...";
        var description = string.Create(CultureInfo.InvariantCulture,
            $"The analytic certificate was not used for this channel (\"{refusal}\"), so no source bound is claimed and the export is not refused. All sixteen lanes are LINEAR keys sampled from the qualified Granny 1.2b runtime at Float32 times: the source knots, a jump as two keys one Float32 step apart, and cuts on a lattice of {SceneGranny1SrtSampledLowering.LatticeSteps:N0} equal steps of the window wherever the chord differed from the runtime by more than the target of {sampled.Allowance:R} of max(1, |component|) at a quarter, a half or three quarters of an interval. The target places keys; it is not an acceptance, which the sampled saved-pose position rows alone decide. {sampled.ProbeCount} probes; the largest measured deviation is {sampled.MaximumDeviation:R} at {sampled.WorstSeconds:R} s; {sampled.ResolutionIntervals} interval(s) stayed above the target at lattice resolution and {sampled.BudgetIntervals} where the 65,536-key bound was full. This is measured at the probes, not bounded between them; parent composition, action blending and vertex displacement are not covered here.");
        var bounds = new ModelFidelityBounds(
            "sampled LINEAR chord deviation of local matrix components / max(1, |component|)", "ratio",
            sampled.Allowance, sampled.MaximumDeviation);
        if (sampled.IsBudgetLimited)
        {
            return new ModelFidelityRow(target, feature + "/components", ModelFidelityOutcome.Degraded,
                BlendReasonCodes.AnimationGrannySrtSampledBudget, description, bounds);
        }

        return sampled.IsWithinAllowance
            ? new ModelFidelityRow(target, feature + "/components", ModelFidelityOutcome.Approximated,
                BlendReasonCodes.AnimationGrannySrtSampled, description, bounds)
            : new ModelFidelityRow(target, feature + "/components", ModelFidelityOutcome.Metadata,
                BlendReasonCodes.AnimationGrannySrtSampledMeasured, description);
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
