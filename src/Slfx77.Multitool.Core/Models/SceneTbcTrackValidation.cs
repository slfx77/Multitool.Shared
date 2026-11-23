// SPDX-License-Identifier: 0BSD

using static Slfx77.Multitool.Core.Models.SceneValidation;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks component TBC declarations without guessing endpoint or quaternion behavior.</summary>
internal static class SceneTbcTrackValidation
{
    /// <summary>Requires original parameters for each key and explicit boundary tangents when an interval exists.</summary>
    /// <param name="interpolation">The exact source policy.</param>
    /// <param name="keyCount">The source time count; ordinary value validation checks ordering and key width.</param>
    /// <param name="width">The complete scalar/vector or morph-target dimension.</param>
    /// <param name="parameters">Named original parameters in source key order.</param>
    /// <param name="endpoints">Explicit start-outgoing and end-incoming tangents in normalized-segment units.</param>
    /// <param name="cancellationToken">Cancels traversal of large parameter collections.</param>
    /// <exception cref="InvalidDataException">
    ///     Payloads belong to another policy, a parameter is missing or endpoint width is
    ///     wrong.
    /// </exception>
    internal static void Validate(SceneInterpolation interpolation, int keyCount, int width,
        IReadOnlyList<SceneTbcParameters>? parameters, SceneTbcEndpointTangents? endpoints,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (interpolation != SceneInterpolation.Tbc)
        {
            if (parameters is not null || endpoints is not null)
            {
                Fail("Only component TBC interpolation can declare TBC parameters or endpoints.");
            }

            return;
        }

        if (parameters is null || parameters.Count != keyCount)
        {
            Fail("A TBC curve requires exactly one named parameter set per key.");
        }

        foreach (var parameter in parameters!)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (parameter is null)
            {
                Fail("A TBC key is missing its named parameters.");
            }
        }

        if (keyCount > 1 && endpoints is null)
        {
            Fail("A multi-key TBC curve requires explicit boundary tangents; endpoint conventions are not inferred.");
        }

        if (endpoints is not null && (endpoints.StartOutgoing.Count != width || endpoints.EndIncoming.Count != width))
        {
            Fail("TBC boundary tangents must match the complete component domain.");
        }
    }
}
