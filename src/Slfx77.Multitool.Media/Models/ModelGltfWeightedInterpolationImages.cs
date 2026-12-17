// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Forwards the retained GLB proof entry points to the shared portable numeric kernel.</summary>
internal static class ModelGltfWeightedInterpolationImages
{
    /// <summary>Intersects an admitted stored image with a correlated chord and explicit operation roundoff.</summary>
    /// <param name="original">The independently admitted Float32 output image, retained on optional failure.</param>
    /// <param name="amount">The actual fraction interval between zero and one for this execution.</param>
    /// <param name="first">Exact retained first Float32 lane.</param>
    /// <param name="last">Exact retained last Float32 lane, including its sign.</param>
    /// <param name="binary64">Whether complement, products and addition use binary64 before the final Float32 store.</param>
    /// <returns>A no-wider output image retaining independent stores and fused alternatives.</returns>
    /// <remarks>
    ///     The identity c*A+r*B = A+r*(B-A)+(c-(1-r))*A preserves the shared fraction.
    ///     Complement and both product losses remain separate. Binary32 addition is covered by the final monotone
    ///     store; binary64 addition retains its own allowance before that store. A removed fused-operation store
    ///     contributes zero and is therefore inside the same symmetric allowances.
    /// </remarks>
    internal static B Refine(B original, B amount, float first, float last, bool binary64)
    {
        return SceneTrsWeightedInterpolationImages.Refine(original, amount, first, last, binary64);
    }
}
