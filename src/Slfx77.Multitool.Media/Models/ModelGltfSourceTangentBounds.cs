// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains the glTF tangent-certificate API while sharing the complete analytic proof with Core.</summary>
internal static class ModelGltfSourceTangentBounds
{
    /// <summary>Bounds the actual normalized-tangent derivative conversion without allocating output arrays.</summary>
    /// <param name="times">Validated finite, ordered source key times.</param>
    /// <param name="values">Original Hermite triples or TBC key values.</param>
    /// <param name="width">Complete component count.</param>
    /// <param name="interpolation">The original Hermite or TBC policy.</param>
    /// <param name="parameters">Original named TBC parameters when applicable.</param>
    /// <param name="endpoints">Explicit original TBC boundary tangents.</param>
    /// <param name="rotation">Whether normalized quaternion angular error is required.</param>
    /// <param name="componentError">The absolute component error, without output-unit scaling.</param>
    /// <param name="angularError">The normalized orientation error in degrees.</param>
    /// <param name="token">Cancels segment and component traversal.</param>
    /// <returns>False when derivative representation or quaternion conditioning cannot be certified.</returns>
    internal static bool TryError(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints, bool rotation,
        out double componentError, out double angularError, CancellationToken token)
    {
        return SceneSourceTangentBounds.TryError(times, values, width, interpolation, parameters, endpoints,
            rotation, out componentError, out angularError, token);
    }
}
