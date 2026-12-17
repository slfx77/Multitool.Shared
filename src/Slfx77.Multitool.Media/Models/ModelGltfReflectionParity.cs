// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Uses the portable all-time transform proof for the final GLB hierarchy.</summary>
internal static class ModelGltfReflectionParity
{
    /// <summary>Includes all coordinate and affine parents already present in the emitted document.</summary>
    /// <param name="document">The structurally validated derived document after transform lowering.</param>
    /// <param name="token">Cancels hierarchy and curve traversal.</param>
    /// <returns>Positive or negative one per node, or zero when orientation is singular or unproved.</returns>
    internal static int[] Evaluate(ModelDocument document, CancellationToken token)
    {
        return SceneTransformOrientation.Evaluate(document, token: token);
    }
}
