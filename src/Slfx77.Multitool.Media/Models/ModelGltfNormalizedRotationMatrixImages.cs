// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Forwards the retained GLB proof entry points to the shared portable numeric kernel.</summary>
internal static class ModelGltfNormalizedRotationMatrixImages
{
    /// <summary>The shared complete stored-tuple enumeration limit.</summary>
    internal const int MaximumTuples = SceneTrsNormalizedRotationMatrixImages.MaximumTuples;

    /// <summary>Encloses source quaternion normalization and matrix construction without first merging normalized components.</summary>
    /// <param name="raw">Exactly four finite intervals whose endpoints are stored Float32 components in XYZW order.</param>
    /// <param name="images">Receives sixteen owned matrix intervals after complete success, otherwise an empty array.</param>
    /// <param name="token">Cancels before admission, before each tuple, and before publishing the complete result.</param>
    /// <returns>Whether the entire stored domain fits the cap and every tuple has a supported finite source matrix image.</returns>
    /// <exception cref="OperationCanceledException">Cancellation was requested before completion.</exception>
    /// <remarks>
    ///     Both signed zero representations are retained wherever the numeric interval contains zero. Cardinality is
    ///     checked before multiplication, so neither enumeration nor budget admission can overflow. Unsupported norm
    ///     or matrix construction never publishes a partial union. Existing normalization and polynomial helpers retain
    ///     all their arithmetic and Float32 storage allowances for every enumerated tuple.
    /// </remarks>
    internal static bool TryEnclose(IReadOnlyList<B> raw, out B[] images, CancellationToken token = default)
    {
        return SceneTrsNormalizedRotationMatrixImages.TryEnclose(raw, out images, token);
    }
}
