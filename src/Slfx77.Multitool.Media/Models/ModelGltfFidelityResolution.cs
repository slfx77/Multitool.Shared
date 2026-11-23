// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Resolves a plan's fixed feature identities without adding, losing or reordering rows.</summary>
internal sealed class ModelGltfFidelityResolution
{
    private readonly ModelFidelityReport _planned;
    private readonly Dictionary<(SceneElementRef, string), ModelFidelityRow> _rows = [];

    /// <summary>Retains the bounded plan and indexes its already unique feature keys.</summary>
    /// <param name="planned">The original writer report.</param>
    /// <param name="token">Cancels indexing.</param>
    internal ModelGltfFidelityResolution(ModelFidelityReport planned, CancellationToken token)
    {
        _planned = planned;
        foreach (var row in planned.Rows)
        {
            token.ThrowIfCancellationRequested();
            _rows.Add((row.Target, row.FeatureId), row);
        }
    }

    /// <summary>Updates one existing feature after its conversion or sample measurement.</summary>
    /// <param name="row">The original-indexed replacement, never an output-indexed identity.</param>
    /// <exception cref="InvalidDataException">A lowerer returns an unplanned feature.</exception>
    internal void Replace(ModelFidelityRow row)
    {
        var key = (row.Target, row.FeatureId);
        if (!_rows.ContainsKey(key))
        {
            throw new InvalidDataException("GLB preparation returned an unplanned fidelity feature.");
        }

        _rows[key] = row;
    }

    /// <summary>Reconstructs the original order and requires every planned calculation to have finished.</summary>
    /// <param name="token">Cancels report copying.</param>
    /// <returns>The complete resolved report with the same exact feature identities.</returns>
    /// <exception cref="InvalidDataException">Any sample-dependent feature is still pending.</exception>
    internal ModelFidelityReport Complete(CancellationToken token)
    {
        var result = new ModelFidelityReport(_planned.Rows.Select(row => _rows[(row.Target, row.FeatureId)]), token);
        if (result.PendingCount != 0)
        {
            throw new InvalidDataException("GLB preparation left unresolved fidelity measurements.");
        }

        return result;
    }
}
