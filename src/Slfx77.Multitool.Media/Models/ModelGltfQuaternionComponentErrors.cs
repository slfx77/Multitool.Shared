// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Retains quaternion component sensitivity through independently rounded source normalization and target
///     sanitation.
/// </summary>
/// <remarks>
///     The caller supplies a pointwise normalized common reference q=Q/|Q| and four qualified raw deviations
///     from Q. This helper does not infer common clocks, fractions, sine results or arithmetic executions.
///     The existing finite norm profile, source 32u64 normalization allowance and destination 64u32 allowance
///     remain intact. Only coordinate sensitivity and the source's final Float32 store become component-sized.
///     Each component is also intersected with the original Euclidean error and an integrated normalization
///     Jacobian row, since these proofs are independently valid. Work and auxiliary storage are O(1), with
///     exactly four quaternion components.
/// </remarks>
internal static class ModelGltfQuaternionComponentErrors
{
    /// <summary>
    ///     Bounds each source and destination quaternion component without spreading unrelated component roundoff into
    ///     every lane.
    /// </summary>
    /// <param name="reference">Four finite intervals of the same pointwise unit reference q=Q/|Q|.</param>
    /// <param name="norm">Positive exact-real norm interval of the common unnormalized Q.</param>
    /// <param name="rawErrors">
    ///     Four nonnegative absolute component deviations of each independent stored raw quaternion from
    ///     Q.
    /// </param>
    /// <param name="sourceErrors">Receives complete component errors after source binary64 normalization and Float32 stores.</param>
    /// <param name="destinationErrors">
    ///     Receives complete component errors for the proved target sanitation branch or both
    ///     possible branches.
    /// </param>
    /// <returns>
    ///     False with empty outputs if the fixed input shape, finite data or existing raw norm profile cannot be
    ///     admitted.
    /// </returns>
    /// <remarks>
    ///     For an actual raw p=Q+e, let E bound |e| and L=inf|Q|-E. Then
    ///     |normalize(p)_i-q_i| is at most (e_i+|q_i|E)/L, by separating numerator and norm changes.
    ///     The original Jacobian bound E/L is independently valid, so each lane uses their minimum.
    ///     A target that skips normalization instead differs by at most e_i+|q_i|*abs(|Q|-1).
    ///     Neither result follows from subtracting moving interval boxes or assuming source and target errors cancel.
    /// </remarks>
    internal static bool TryEnclose(IReadOnlyList<B> reference, B norm, ReadOnlySpan<double> rawErrors,
        out double[] sourceErrors, out double[] destinationErrors)
    {
        return SceneTrsQuaternionComponentErrors.TryEnclose(reference, norm, rawErrors, out sourceErrors,
            out destinationErrors);
    }
}
