// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Reports source, ideal helper, qualified local runtime, transition and clock errors without implying hierarchy
///     or skin fidelity.
/// </summary>
internal static class ModelGltfGrannySrtFidelity
{
    /// <summary>Publishes independently scoped bounds from exactly the factor buffers used by the writer.</summary>
    /// <param name="clip">Original source clip ordinal.</param>
    /// <param name="feature">Original source feature path.</param>
    /// <param name="destination">Completed source-qualified destination evidence.</param>
    /// <param name="token">Cancels before evidence access and during interval traversal.</param>
    /// <returns>Scoped fidelity rows for a certified Granny 1 input or an ordinary singleton matrix.</returns>
    /// <exception cref="NotSupportedException">The input is an unqualified candidate or lacks its required source evidence.</exception>
    internal static IEnumerable<ModelFidelityRow> Rows(int clip, string feature,
        ModelGltfTrsDestinationResult destination, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var factors = destination.Factors;
        if (!factors.Input.HasSourceEvidence)
        {
            throw new NotSupportedException(
                "Raw candidate helper factors cannot publish source-qualified fidelity rows.");
        }

        var target = new SceneElementRef(SceneElementKind.Animation, clip);
        var source = factors.Input.GrannySource;
        var prefix = factors.Input.Origin switch
        {
            ModelGltfAnimatedAffineOrigin.SingletonMatrix => "animation.singleton-matrix",
            ModelGltfAnimatedAffineOrigin.Granny1Certified => "animation.granny-srt",
            _ => throw new NotSupportedException("This helper origin has no qualified source fidelity classification.")
        };
        if (factors.Input.Origin == ModelGltfAnimatedAffineOrigin.SingletonMatrix)
        {
            yield return Row(target, feature + "/source", prefix + "-local",
                "The ordinary source sampler returns its sole authored matrix at every finite source time. Exact copied STEP keys retain that value throughout the output clip; the original node rest, source key time, interpolation and matrix remain separate. No source interpolation or storage loss is introduced.",
                "source singleton local matrix component error", "component units", 0, 0);
        }
        else
        {
            if (source is null)
            {
                throw new NotSupportedException(
                    "Certified Granny helper fidelity requires its original source conversion evidence.");
            }

            yield return Row(target, feature + "/source", prefix + "-local",
                "Raw signed quaternion amplitudes and complete scale/shear use the qualified source evaluator. The continuous local matrix conversion includes source runtime, Float32 key storage and analytic chord approximation. It excludes clocks, factorization, destination arithmetic and hierarchy.",
                "source local matrix component / certified analytic magnitude", "ratio",
                SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError,
                source.MaximumNormalizedComponentError);
        }

        var factor = factors.FirstPoint.MaximumAbsoluteFactorError / factors.FirstPoint.ReferenceMagnitude;
        double transition = 0, outputWidth = 0;
        foreach (var segment in factors.Segments)
        {
            token.ThrowIfCancellationRequested();
            if (segment.MaximumBoundaryShiftSeconds > 0)
            {
                transition = Math.Max(transition, segment.MaximumAbsoluteBridgedComponentError);
                outputWidth = Math.Max(outputWidth, segment.MaximumBoundaryShiftSeconds);
            }
            else
            {
                factor = Math.Max(factor,
                    Math.BitIncrement(segment.MaximumAbsoluteFactorError / segment.ReferenceMagnitude));
            }
        }

        yield return Row(target, feature + "/factors", prefix + "-two-trs",
            "The original node and appended parent retain independently certified stored factors. Smooth intervals bound ideal shortest normalized quaternion SLERP and real linear scale/translation against the analytic matrix chord. This allowance is additional to source conversion; destination runtime and parent composition remain separate.",
            "ideal helper local matrix component / certified source magnitude", "ratio",
            ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError, factor);
        yield return Row(target, feature + "/destination-runtime", prefix + "-destination-runtime",
            $"Additional local transform evaluation error under {ModelGltfTrsDestinationCertificate.RuntimeProfile}. " +
            "Stored-time division, Quaternion.Slerp, conditional quaternion normalization, Vector3.Lerp and local matrix construction are included. " +
            "This qualifies the pinned SharpGLTF/.NET 10 arithmetic only; other viewers, factor multiplication, hierarchy, output coordinates and skinning are not certified.",
            "additional exact-product local component error from destination factor evaluation", "component units",
            destination.MaximumAbsoluteDestinationError, destination.MaximumAbsoluteDestinationError);
        yield return Row(target, feature + "/ordinary-local", prefix + "-ordinary-local",
            "The complete ordinary-span local bound retains source, clock, stored-factor, ideal interpolation and qualified destination evaluation errors. " +
            "The source and ideal-factor 1e-6 allowances remain separate. This is an absolute component bound before rounded factor multiplication, hierarchy and geometry propagation.",
            "ordinary local source-to-destination exact-product component error", "component units",
            destination.MaximumAbsoluteOrdinaryLocalError, destination.MaximumAbsoluteOrdinaryLocalError);
        if (source is { MaximumBoundaryShiftSeconds: > 0 })
        {
            yield return Row(target, feature + "/source-selector-time", "animation.granny-srt-source-selector-time",
                "The original selector bridge width is retained in source seconds, independently of output clocks.",
                "source selector bridge width", "seconds", SceneClockPrecision.ImperceptibleTimeSeconds,
                source.MaximumBoundaryShiftSeconds);
        }

        if (outputWidth > 0)
        {
            yield return Row(target, feature + "/output-selector-time", "animation.granny-srt-output-selector-time",
                "A selector transition uses an explicit continuous matrix/helper bridge. Its output-time interval has this width; no ordinary smooth-value allowance is claimed within that interval.",
                "output selector transition width", "seconds", SceneClockPrecision.ImperceptibleTimeSeconds,
                outputWidth);
            yield return Row(target, feature + "/selector-value", "animation.granny-srt-selector-value",
                "The complete conservative transition amplitude includes source selector error, held-to-linear matrix adaptation, clock error and the full ideal helper interpolation envelope. It is separate from ordinary 1e-6 bounds and excludes destination runtime and hierarchy.",
                "selector transition local matrix components", "component units", transition, transition);
            yield return Row(target, feature + "/selector-runtime-value", "animation.granny-srt-selector-runtime-value",
                "The selector-transition bound includes the earlier source, clock and ideal-factor amplitude plus qualified destination local evaluation. " +
                "It does not claim the ordinary smooth-span allowance or include rounded factor multiplication, hierarchy or geometry.",
                "selector local source-to-destination exact-product component error", "component units",
                destination.MaximumAbsoluteBridgeLocalError, destination.MaximumAbsoluteBridgeLocalError);
        }

        if (factors.Input.MaximumAbsoluteClockError > 0 || factors.Input.ClockTimeTier is not null)
        {
            var error = factors.Input.MaximumAbsoluteClockError;
            yield return Row(target, feature + "/clock-value", "animation.granny-srt-clock-value",
                "The existing numeric clock certificate retimes all sixteen matrix lanes before helper factoring, including its independently admitted visual-time tier. Source errors remain retained separately; the original source result is never relabeled with output times.",
                "additional clock local matrix component error", "component units", error, error);
            yield return Row(target, feature + "/clock-key-time", "animation.granny-srt-clock-key-time",
                "Output key placement retains the clock converter's independent Float32 time-displacement evidence.",
                "output key time displacement", "ulp", SceneClockConversion.MaximumKeyTimeErrorUlp,
                factors.Input.MaximumClockKeyErrorUlp);
        }
    }

    /// <summary>Creates a finite scoped conversion row without calling a bound a rendered measurement.</summary>
    private static ModelFidelityRow Row(SceneElementRef target, string feature, string reason, string description,
        string domain, string unit, double maximum, double observed)
    {
        return new ModelFidelityRow(target, feature,
            observed > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted, reason, description,
            new ModelFidelityBounds(domain, unit, maximum, observed));
    }
}
