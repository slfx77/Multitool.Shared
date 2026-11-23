// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Reports authored sampling behavior that standard glTF sampler fields cannot reproduce.</summary>
internal static class ModelGltfSamplerFidelity
{
    /// <summary>Retains the requested cap in an explicit loss row without refusing an existing export.</summary>
    /// <param name="source">The original sampler identities, before resource selection or compaction.</param>
    /// <param name="token">Cancellation checked between samplers.</param>
    /// <returns>One degraded row per anisotropy declaration; no numerical appearance bound is invented.</returns>
    internal static IEnumerable<ModelFidelityRow> Rows(ModelDocument source, CancellationToken token)
    {
        for (var index = 0; index < source.Samplers.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Samplers[index].Anisotropy is not { } anisotropy)
            {
                continue;
            }

            var maximum = anisotropy.Maximum?.ToString(CultureInfo.InvariantCulture) ?? "unspecified";
            yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Sampler, index),
                "filter/anisotropy", ModelFidelityOutcome.Degraded, "sampler.anisotropy-standard-unsupported",
                $"Authored anisotropy with maximum {maximum} has no standard glTF sampler representation. " +
                "Existing wrap, minification and magnification fields are emitted unchanged where the sampler survives selection. " +
                "The request is recorded in this loss report, not applied by a glTF sampling extension. " +
                "Appearance loss is unbounded and rendered fidelity remains unqualified.");
        }
    }
}
