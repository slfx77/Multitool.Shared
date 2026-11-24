// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Plans one Granny 1 matrix track of a GLB export: certified factors when they complete, otherwise sampled.</summary>
/// <remarks>
///     <para>
///         A track whose window certified (<see cref="ModelGltfAnimatedAffineOrigin.Granny1Certified" />) keeps the
///         existing path: chord-certified two-TRS factors, the destination TRS certificate and its per-track rows. When
///         any of those refuses for a reason other than the caller's work accounting, the track is lowered by measured
///         deviation instead, so a refused certificate never refuses the file.
///     </para>
///     <para>
///         A sampled track the exact spans can take (<see cref="ModelGltfGranny1SpanLowering.Refusal" /> is null) is
///         factored at its knots only, which fix its constant factors, and written as CUBICSPLINE knot spans. Any other
///         sampled track is factored at its measured keys (<see cref="SceneGranny1SrtSampledLowering" />) and written
///         as LINEAR helper factors. When those keys do not fit the plan's 128 MiB working allowance, the track keeps
///         the keys reached without cuts, its knots and jumps, and the clip's row is Degraded: the bounded fallback.
///         The clip's row (<see cref="ModelGltfGranny1SampledRow" />) reports every such track; the saved-pose row
///         measures the file.
///     </para>
/// </remarks>
internal static class ModelGltfGranny1TrackLowering
{
    /// <summary>Plans the track and returns it with its rows and the plan's retained bytes after it.</summary>
    /// <param name="clipIndex">The original clip ordinal.</param>
    /// <param name="trackIndex">The original matrix track ordinal.</param>
    /// <param name="clip">The original clip.</param>
    /// <param name="track">The Granny 1 matrix track.</param>
    /// <param name="input">The prepared input, certified or sampled.</param>
    /// <param name="feature">The track's certified feature identity.</param>
    /// <param name="retainedBytes">The plan's retained bytes before this track.</param>
    /// <param name="chargeWork">Optional persistent work accounting; its refusals propagate.</param>
    /// <param name="workRejected">Whether the accounting has refused work, so a refusal is not a certificate's.</param>
    /// <param name="token">Cancels every stage.</param>
    /// <returns>The planned track, its certified rows (none when sampled), the clip-row outcome when sampled, and bytes.</returns>
    /// <exception cref="NotSupportedException">
    ///     Even the knots alone do not fit the working allowance, the source is out of domain, or work was refused.
    /// </exception>
    internal static (ModelGltfGrannySrtTrack Track, IReadOnlyList<ModelFidelityRow> Rows, Outcome? Outcome,
        long RetainedBytes) Lower(int clipIndex, int trackIndex, SceneAnimation clip, SceneMatrixTrack track,
            ModelGltfAnimatedAffineInput input, string feature, long retainedBytes, Action<int>? chargeWork,
            Func<bool> workRejected, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(workRejected);
        if (input.Origin == ModelGltfAnimatedAffineOrigin.Granny1Certified)
        {
            try
            {
                var certified = ModelGltfAnimatedAffineConversion.Lower(input, retainedBytes, chargeWork, token);
                var bytes = Require(checked(retainedBytes + ModelGltfGrannySrtAnimation.FactorBytes(certified)));
                var destination = ModelGltfTrsDestinationCertificate.Analyze(certified, token);
                var rows = ModelGltfGrannySrtFidelity.Rows(clipIndex, feature, destination, token).ToArray();
                return (new ModelGltfGrannySrtTrack(clipIndex, trackIndex, track, destination), rows, null, bytes);
            }
            catch (NotSupportedException certificate) when (!workRejected())
            {
                input = ModelGltfGrannySrtInput.PrepareSampled(clip, track, certificate.Message,
                    SceneGranny1SrtSampledLowering.LatticeSteps, token);
            }
        }

        var reason = (input.Granny1Samples?.Sampled ??
                      throw new ArgumentException("A Granny 1 track needs a certified or sampled Granny 1 input.",
                          nameof(input))).CertificateRefusal;
        var duration = (float)ModelGltfGrannySrtInput.Window(clip, token).Seconds;
        var refusal = ModelGltfGranny1SpanLowering.Refusal(clip, track, duration, token);
        if (refusal is null)
        {
            // The spans replace the keys, so the knots alone are factored: they fix the constant factors and keep
            // the plan small. A constant track's knot keys are already exact.
            var knots = ModelGltfGrannySrtInput.PrepareSampled(clip, track, reason, 0, token);
            var seeds = ModelGltfAnimatedAffineConversion.LowerNativeCandidate(knots, retainedBytes, chargeWork, token);
            var seeded = Require(checked(retainedBytes + ModelGltfGrannySrtAnimation.FactorBytes(seeds)));
            var spans = ModelGltfGranny1SpanLowering.TryLower(clip, track, seeds, duration, chargeWork, token,
                out refusal);
            if (spans is null && refusal is null)
            {
                return (new ModelGltfGrannySrtTrack(clipIndex, trackIndex, track, seeds),
                    Array.Empty<ModelFidelityRow>(), Entry(trackIndex, track, false, null, seeds), seeded);
            }

            if (spans is not null &&
                checked(seeded + spans.Bytes) <= ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
            {
                return (new ModelGltfGrannySrtTrack(clipIndex, trackIndex, track, seeds, spans),
                    Array.Empty<ModelFidelityRow>(), Entry(trackIndex, track, true, null, seeds),
                    checked(seeded + spans.Bytes));
            }

            refusal ??= "The exact span channels do not fit the 128 MiB working allowance beside the plan.";
        }

        ModelGltfAnimatedAffineResult factors;
        long next;
        var gaveUp = false;
        try
        {
            if (input.Granny1Samples!.Sampled!.LatticeSteps == 0)
            {
                input = ModelGltfGrannySrtInput.PrepareSampled(clip, track, reason,
                    SceneGranny1SrtSampledLowering.LatticeSteps, token);
            }

            factors = ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input, retainedBytes, chargeWork, token);
            next = Require(checked(retainedBytes + ModelGltfGrannySrtAnimation.FactorBytes(factors)));
        }
        catch (NotSupportedException budget) when (!workRejected())
        {
            // The bounded fallback: the knots and jumps alone. The lowering gave up, so the clip's row is Degraded.
            var knots = ModelGltfGrannySrtInput.PrepareSampled(clip, track, reason, 0, token);
            factors = ModelGltfAnimatedAffineConversion.LowerNativeCandidate(knots, retainedBytes, chargeWork, token);
            next = Require(checked(retainedBytes + ModelGltfGrannySrtAnimation.FactorBytes(factors)));
            refusal = refusal + " The measured keys did not fit (" + budget.Message + "); the knots alone are kept.";
            gaveUp = true;
        }

        return (new ModelGltfGrannySrtTrack(clipIndex, trackIndex, track, factors), Array.Empty<ModelFidelityRow>(),
            Entry(trackIndex, track, false, refusal, factors, gaveUp), next);
    }

    /// <summary>Builds a track's clip-row entry from the factors it keeps and the conversion that placed their keys.</summary>
    private static Outcome Entry(int trackIndex, SceneMatrixTrack track, bool exact, string? refusal,
        ModelGltfAnimatedAffineResult factors, bool gaveUp = false)
    {
        var evidence = factors.Input.Granny1Samples?.Sampled ??
                       throw new ArgumentException("Sampled factors need their sampled conversion.", nameof(factors));
        return new Outcome(trackIndex, track.NodeIndex, exact, refusal, factors.Times.Count, evidence,
            gaveUp || evidence.IsBudgetLimited);
    }

    /// <summary>Requires the plan's retained bytes to stay within the working allowance.</summary>
    /// <exception cref="NotSupportedException">The allowance is exceeded.</exception>
    private static long Require(long bytes)
    {
        return bytes <= ModelGltfAnimatedAffineConversion.MaximumWorkingBytes
            ? bytes
            : throw new NotSupportedException(
                "The combined animated affine plan exceeds its 128 MiB working allowance.");
    }

    /// <summary>What one sampled Granny 1 track of a clip became, for the clip's row.</summary>
    /// <param name="TrackIndex">The original matrix track ordinal.</param>
    /// <param name="NodeIndex">The track's original node.</param>
    /// <param name="Exact">Whether the track is written as exact knot-span channels.</param>
    /// <param name="Refusal">Why the spans could not take it, or null when exact or constant.</param>
    /// <param name="KeyCount">The number of LINEAR factor keys kept for the track.</param>
    /// <param name="Evidence">The sampled lowering's measured deviation and the certificate's refusal.</param>
    /// <param name="GaveUp">
    ///     Whether a key or work bound stopped the lowering (the 65,536-key bound, or the plan allowance that left only
    ///     the knots), so the file holds fewer keys than the sampling asked for.
    /// </param>
    internal readonly record struct Outcome(int TrackIndex, int NodeIndex, bool Exact, string? Refusal, int KeyCount,
        SceneGranny1SrtSampledEvidence Evidence, bool GaveUp);
}
