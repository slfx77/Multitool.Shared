// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Builds the row of one clip whose Granny 1 tracks have no analytic certificate within the export allowance: how
///     many are written as exact knot spans and how many as sampled LINEAR keys, with the measured deviation.
/// </summary>
/// <remarks>
///     <para>
///         The 1e-6 normalized chord deviation is the target that places keys, the old certificate's internal budget,
///         not an acceptance criterion: the file is accepted by the saved-pose row, which measures vertex positions in
///         the saved file at 0.5 mm and alone decides Approximated or Degraded for it.
///     </para>
///     <para>
///         Converted when every such track is exact or constant. Approximated when every sampled track met the target at
///         its probes, with the measured deviation against the 1e-6 target, as the s12 Granny 2 row does when its
///         probes are within its allowance. Metadata, without bounds, when the lattice was as fine as the rule goes and
///         a probe stayed above the target: s12 calls that a stop and reports Degraded, but this measurement bounds
///         nothing the file shows, and a row that is Approximated must lie within its bound, so the measured value is
///         stated in the text. Degraded only when the lowering gave up: the 65,536-key bound or the plan's working
///         allowance stopped it, so the file holds fewer keys than the sampling asked for. No outcome refuses the file.
///     </para>
/// </remarks>
internal static class ModelGltfGranny1SampledRow
{
    /// <summary>The row's feature identity on the animation.</summary>
    internal const string FeatureId = "animation/granny1-tracks";

    /// <summary>Every uncertified track of the clip is written as exact knot spans or is constant.</summary>
    internal const string ExactReason = "animation.granny1-exact-spans";

    /// <summary>Some tracks are sampled LINEAR keys and all of them met the target at their probes.</summary>
    internal const string SampledReason = "animation.granny1-sampled";

    /// <summary>A sampled probe stayed above the target at lattice resolution: a stated measurement.</summary>
    internal const string MeasuredReason = "animation.granny1-sampled-measured";

    /// <summary>A key or work bound stopped the lowering, so the file holds fewer keys than it asked for.</summary>
    internal const string BudgetReason = "animation.granny1-key-budget";

    private const string Domain =
        "largest sampled deviation of the LINEAR local-matrix chord through the written keys from the qualified " +
        "runtime, per component over max(1, |component|)";

    private const int MaximumNamedTracks = 8;
    private const int MaximumQuotedLength = 512;

    /// <summary>Creates the clip's row from what each uncertified Granny 1 track became.</summary>
    /// <param name="clipIndex">The original clip ordinal.</param>
    /// <param name="outcomes">One entry per uncertified Granny 1 track of the clip, in track order.</param>
    /// <returns>The clip's row.</returns>
    /// <exception cref="ArgumentException">No outcome is given.</exception>
    internal static ModelFidelityRow Create(int clipIndex,
        IReadOnlyList<ModelGltfGranny1TrackLowering.Outcome> outcomes)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        if (outcomes.Count == 0)
        {
            throw new ArgumentException("A row needs at least one uncertified Granny 1 track.", nameof(outcomes));
        }

        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        var exact = outcomes.Count(static outcome => outcome.Exact);
        var keyed = outcomes.Where(static outcome => !outcome.Exact).ToArray();
        var description = Describe(outcomes, exact, keyed);
        if (keyed.Length == 0)
        {
            return new ModelFidelityRow(target, FeatureId, ModelFidelityOutcome.Converted, ExactReason, description);
        }

        var worst = keyed.Max(static outcome => outcome.Evidence.MaximumDeviation);
        var bounds = new ModelFidelityBounds(Domain, "ratio", SceneGranny1SrtSampledLowering.MaximumNormalizedDeviation,
            worst);
        if (keyed.Any(static outcome => outcome.GaveUp))
        {
            return new ModelFidelityRow(target, FeatureId, ModelFidelityOutcome.Degraded, BudgetReason, description,
                bounds);
        }

        return keyed.All(static outcome => outcome.Evidence.IsWithinAllowance)
            ? new ModelFidelityRow(target, FeatureId, ModelFidelityOutcome.Approximated, SampledReason, description,
                bounds)
            : new ModelFidelityRow(target, FeatureId, ModelFidelityOutcome.Metadata, MeasuredReason, description);
    }

    /// <summary>Writes the row's statement: counts, rules, the worst measurement and the named tracks.</summary>
    private static string Describe(IReadOnlyList<ModelGltfGranny1TrackLowering.Outcome> outcomes, int exact,
        IReadOnlyList<ModelGltfGranny1TrackLowering.Outcome> keyed)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture,
            $"{outcomes.Count} Granny 1 matrix track(s) of this clip have no analytic local certificate within the export allowance of {SceneGranny1SrtComponentConversion.MaximumCertifiedKeys:N0} keys and {SceneGranny1SrtComponentConversion.MaximumCertifiedAttempts:N0} interval attempts; the first refusal reads: \"{Quote(outcomes[0].Evidence.CertificateRefusal)}\" ");
        text.Append("Their local matrices were sampled from the qualified Granny 1.2b runtime at Float32 times, no file is refused for it, and the saved-pose row states the measured vertex distance of the written file. ");
        if (exact != 0)
        {
            text.Append(CultureInfo.InvariantCulture,
                $"{exact} track(s) are written exactly as CUBICSPLINE knot spans of their helper node, translation and rotation, whose tangents a reader must apply; the rotation cubic keeps the direction of the blended quaternion at every time, exact up to Float32 storage and the runtime's own Float32 time store. ");
        }

        if (keyed.Count != 0)
        {
            var worst = keyed.MaxBy(static outcome => outcome.Evidence.MaximumDeviation);
            var resolution = keyed.Sum(static outcome => outcome.Evidence.ResolutionIntervals);
            var budget = keyed.Sum(static outcome => outcome.Evidence.BudgetIntervals);
            var gaveUp = keyed.Count(static outcome => outcome.GaveUp);
            text.Append(CultureInfo.InvariantCulture,
                $"{keyed.Count} track(s) are written as LINEAR helper factors at keys placed by measured deviation: the clip's knots, a jump as two keys one Float32 step apart, and cuts on a lattice of {SceneGranny1SrtSampledLowering.LatticeSteps:N0} equal Float32 steps of the window wherever the LINEAR matrix chord differed from the runtime by more than the target of {SceneGranny1SrtSampledLowering.MaximumNormalizedDeviation:R} of max(1, |component|) at a quarter, a half or three quarters of an interval. The target places keys; it is not an acceptance, which the saved-pose row alone decides. ");
            text.Append(CultureInfo.InvariantCulture,
                $"The largest measured deviation is {worst.Evidence.MaximumDeviation:R}, track {worst.TrackIndex} (node {worst.NodeIndex}) at {worst.Evidence.WorstSeconds:R} s; {resolution} interval(s) stayed above the target at lattice resolution, {budget} where the 65,536-key bound was full, and {gaveUp} track(s) kept only their knots because the measured keys did not fit the plan's working allowance. The deviation is measured at the probes, not bounded between them, and the helper factors interpolate between the same keys along the shortest arc. ");
        }

        var named = Math.Min(outcomes.Count, MaximumNamedTracks);
        text.Append("Tracks: ");
        for (var index = 0; index < named; index++)
        {
            var outcome = outcomes[index];
            if (index != 0)
            {
                text.Append("; ");
            }

            text.Append(CultureInfo.InvariantCulture, $"track {outcome.TrackIndex} (node {outcome.NodeIndex}) ");
            if (outcome.Exact)
            {
                text.Append("exact spans");
            }
            else if (outcome.Refusal is null)
            {
                text.Append(CultureInfo.InvariantCulture, $"constant, {outcome.KeyCount} keys");
            }
            else
            {
                text.Append(CultureInfo.InvariantCulture,
                    $"{outcome.KeyCount} sampled keys, deviation {outcome.Evidence.MaximumDeviation:R}, not exact because: {Quote(outcome.Refusal)}");
            }
        }

        if (outcomes.Count > named)
        {
            text.Append(CultureInfo.InvariantCulture, $"; and {outcomes.Count - named} more");
        }

        text.Append('.');
        return text.ToString();
    }

    /// <summary>Bounds a quoted message.</summary>
    private static string Quote(string message)
    {
        return message.Length <= MaximumQuotedLength ? message : message[..MaximumQuotedLength] + "...";
    }
}
