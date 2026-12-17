// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Completes a native Granny 2 destination after its clips were lowered to standard channels: it adds the generated
///     normal-only morphs and certifies the rest pose. It proves and refuses no clip and keeps every transform key;
///     only the generated normal weights are refined.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="ModelGltfLowering" /> has already written every clip with standard playback as translation,
///         rotation and scale channels: exact knot spans for a Granny 2 track that converts exactly, and the planned
///         native-key factors for every other track. This step keeps those keys. The clip positions are measured later
///         in the saved file by <see cref="ModelGlbSavedPoseAcceptance" />, which reports the file as Degraded when a
///         vertex is farther from its source than the limit.
///     </para>
///     <para>
///         The generated normal morphs move no vertex, since their position deltas are zero. Their weight channels are
///         sampled at the clip's own transform key times and at both ends of the clip, then at the times
///         <see cref="ModelGltfGranny2NormalRefinement" /> adds inside spans where LINEAR weights leave the corrected
///         normal beyond its allowance; the saved-pose normal row measures the result. The rest certificate and its
///         work budget are unchanged, so a native model keeps its proven rest rows.
///     </para>
/// </remarks>
internal static class ModelGltfGranny2DestinationCompletion
{
    /// <summary>Adds the generated normal morphs and measures the rest pose of a lowered native destination.</summary>
    /// <param name="plan">The original source, its draw maps and the planned native-key factors.</param>
    /// <param name="derived">The lowered destination, with its helper topology and standard clip channels.</param>
    /// <param name="map">The exact original-to-prepared clip correspondence.</param>
    /// <param name="token">Cancels normal preparation and the rest measurement.</param>
    /// <returns>The destination with any generated normal morphs, and the completed rest rows.</returns>
    /// <exception cref="NotSupportedException">
    ///     A clip with standard playback has no destination animation, the normal correction exceeds its allowance or
    ///     the rest pose exceeds its fixed bound.
    /// </exception>
    internal static (ModelDocument Document, IReadOnlyList<ModelFidelityRow> Rows) Apply(ModelGlbPlan plan,
        ModelDocument derived, ModelGltfAnimationMap map, CancellationToken token)
    {
        var context = new ModelGltfGranny2StaticEvidence(plan, derived, token);
        try
        {
            RequireEveryClip(plan, map, token);
            var normals = new ModelGltfGranny2NormalCorrection(plan, context.ChargeRefinementWork, token);
            derived = normals.Prepare(derived, map, token);
            context.NormalCorrection = normals;
            var rows = context.MeasureRest(derived, token);
            token.ThrowIfCancellationRequested();
            return (derived, rows);
        }
        catch (Exception failure) when (failure is OperationCanceledException or NotSupportedException)
        {
            if (!failure.Data.Contains(ModelGltfHierarchyProgress.DataKey))
            {
                context.Progress.Attach(failure);
            }

            throw;
        }
    }

    /// <summary>Refuses a clip with standard playback that lowering left without a destination animation.</summary>
    /// <param name="plan">The original source clips.</param>
    /// <param name="map">The exact original-to-prepared clip correspondence.</param>
    /// <param name="token">Cancels the clip traversal.</param>
    /// <exception cref="NotSupportedException">A clip with standard playback has no prepared animation.</exception>
    private static void RequireEveryClip(ModelGlbPlan plan, ModelGltfAnimationMap map, CancellationToken token)
    {
        for (var clip = 0; clip < plan.Document.Animations.Count; clip++)
        {
            token.ThrowIfCancellationRequested();
            if (map.PreparedIndex(clip) is null &&
                ModelGltfTransformChannels.HasStandardPlayback(plan.Document.Animations[clip], token))
            {
                throw new NotSupportedException(
                    "An original geometry clip has no destination animation; partial clip publication is refused.");
            }
        }
    }
}
