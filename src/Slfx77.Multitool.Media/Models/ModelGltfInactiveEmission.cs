// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Omits an inactive static multiplier only in the model-writer profile, retaining its exact source declaration.</summary>
internal static class ModelGltfInactiveEmission
{
    /// <summary>Finds exact black emission whose scalar has no effect and whose source declares no animation clips.</summary>
    /// <param name="plan">The unchanged source and original-to-output material identities.</param>
    /// <param name="prepared">The completed material lowering; property animation remains separate from its document.</param>
    /// <param name="token">Cancels source and output material traversal.</param>
    /// <returns>Original identities, output identities and exact scalars eligible for metadata-only retention.</returns>
    /// <remarks>
    ///     Any original clip or prepared property channel prevents this optimization, including non-emissive clips.
    ///     Only the existing exact ordinary-field transport row is eligible; prior loss descriptions and bounds survive.
    /// </remarks>
    internal static IReadOnlyList<(int SourceMaterial, int OutputMaterial, float Strength)> Find(ModelGlbPlan plan,
        ModelGltfLoweringResult prepared, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (plan.Document.Animations.Count != 0 || prepared.PropertyChannels.Count != 0)
        {
            return [];
        }

        var exactFields = new HashSet<int>();
        foreach (var row in prepared.Fidelity.Rows)
        {
            token.ThrowIfCancellationRequested();
            if (row.Target.Kind == SceneElementKind.Material && row.Target.Index is { } index &&
                row.FeatureId == "material/ordinary-fields" && row.Outcome == ModelFidelityOutcome.Exact &&
                row.ReasonCode == "material.fields-retained" && row.Bounds is null)
            {
                exactFields.Add(index);
            }
        }

        var result = new List<(int SourceMaterial, int OutputMaterial, float Strength)>();
        foreach (var originalIndex in plan.Draw.UsedMaterialIndices)
        {
            token.ThrowIfCancellationRequested();
            if (!exactFields.Contains(originalIndex))
            {
                continue;
            }

            var outputIndex = plan.Draw.MaterialMap[originalIndex];
            var original = plan.Document.Materials[originalIndex];
            var output = prepared.Document.Materials[outputIndex];
            if (output.Unlit || output.EmissiveFactor != Vector3.Zero || output.EmissiveStrength.Equals(1f) ||
                original.EmissiveFactor != Vector3.Zero || !original.EmissiveStrength.Equals(output.EmissiveStrength))
            {
                continue;
            }

            result.Add((originalIndex, outputIndex, original.EmissiveStrength));
        }

        return result;
    }

    /// <summary>
    ///     Replaces exact ordinary-field transport with the explicit inactive-scalar conversion at the same feature
    ///     identity.
    /// </summary>
    /// <param name="report">The completed lowering report, including each selected material's ordinary-field row.</param>
    /// <param name="entries">Static black material occurrences selected by <see cref="Find" />.</param>
    /// <param name="token">Cancels bounded report copying and row replacement.</param>
    /// <returns>
    ///     The original report when unchanged, otherwise the same feature set with exact source scalars retained as
    ///     metadata.
    /// </returns>
    internal static ModelFidelityReport ResolveFidelity(ModelFidelityReport report,
        IReadOnlyList<(int SourceMaterial, int OutputMaterial, float Strength)> entries, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (entries.Count == 0)
        {
            return report;
        }

        var resolved = new ModelGltfFidelityResolution(report, token);
        foreach (var entry in entries)
        {
            token.ThrowIfCancellationRequested();
            resolved.Replace(new ModelFidelityRow(
                new SceneElementRef(SceneElementKind.Material, entry.SourceMaterial), "material/ordinary-fields",
                ModelFidelityOutcome.Converted, "material.inactive-emissive-strength",
                string.Create(CultureInfo.InvariantCulture,
                    $"Original emissive factor [0,0,0] and emissive strength {entry.Strength:R} are retained here as metadata. ") +
                "With no source animation clips, the model-writer output omits the inactive strength extension " +
                "and uses its default 1; zero emitted light is unchanged. Other ordinary factors and sampling identities " +
                "are retained. Scalar round-trip through ordinary glTF and rendered game fidelity are not claimed."));
        }

        return resolved.Complete(token);
    }

    /// <summary>Removes only the selected inactive extension, leaving textures and all existing extras untouched.</summary>
    /// <param name="graph">The exclusively owned encoded graph, before carriers and file publication.</param>
    /// <param name="entries">The exact source-bound occurrences already recorded in the fidelity report.</param>
    /// <param name="token">Cancels between material occurrences.</param>
    /// <exception cref="InvalidDataException">The encoded material no longer matches the static admission.</exception>
    internal static void Apply(ModelRoot graph,
        IReadOnlyList<(int SourceMaterial, int OutputMaterial, float Strength)> entries, CancellationToken token)
    {
        foreach (var entry in entries)
        {
            token.ThrowIfCancellationRequested();
            var channel = graph.LogicalMaterials[entry.OutputMaterial].FindChannel("Emissive") ??
                          throw new InvalidDataException(
                              "The inactive emissive channel is missing from the encoded material.");
            if (channel.Color != new Vector4(0, 0, 0, 1) ||
                !channel.GetFactor("EmissiveStrength").Equals(entry.Strength))
            {
                throw new InvalidDataException("The encoded emission differs from its static source-bound admission.");
            }

            channel.SetFactor("EmissiveStrength", 1f);
        }
    }
}
