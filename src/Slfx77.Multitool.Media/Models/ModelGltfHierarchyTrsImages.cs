// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Forwards the retained GLB proof entry points to the shared portable numeric kernel.</summary>
internal static class ModelGltfHierarchyTrsImages
{
    /// <summary>Constructs stored local images without recentering them on a common ideal matrix.</summary>
    /// <param name="rotation">Four actual Float32 quaternion component envelopes after normalization, if any.</param>
    /// <param name="translation">Three actual stored translation envelopes.</param>
    /// <param name="scale">Three actual stored diagonal scale envelopes.</param>
    /// <param name="images">Receives sixteen actual matrix lanes or an empty array on failure.</param>
    /// <returns>Whether every declared polynomial and scale schedule has a finite stored image.</returns>
    internal static bool TryEnclose(IReadOnlyList<B> rotation, IReadOnlyList<B> translation,
        IReadOnlyList<B> scale, out B[] images)
    {
        return SceneTrsLocalImages.TryEnclose(rotation, translation, scale, out images);
    }

    /// <summary>Refines an admitted source local image while retaining normalization dependencies through matrix construction.</summary>
    /// <param name="original">Sixteen finite source local images already admitted by the original proof.</param>
    /// <param name="raw">Four stored source quaternion images before source normalization.</param>
    /// <param name="translation">Three unchanged stored source translation images.</param>
    /// <param name="scale">Three unchanged stored source scale images.</param>
    /// <param name="token">Cancels the bounded tuple enumeration before a result is returned.</param>
    /// <returns>A complete no-wider source image, or the unchanged original on unsupported arithmetic or tuple counts.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    /// <remarks>
    ///     The destination, reference-relative losses and previous branches are not modified. The capped
    ///     enumeration uses constant work and storage per local. No partial intersection is published.
    /// </remarks>
    internal static B[] RefineNormalizedSource(B[] original, IReadOnlyList<B> raw,
        IReadOnlyList<B> translation, IReadOnlyList<B> scale, CancellationToken token)
    {
        return SceneTrsLocalImages.RefineNormalizedSource(original, raw, translation, scale, token);
    }

    /// <summary>Expands a retained rotation reference by its independently qualified Euclidean runtime error.</summary>
    /// <param name="reference">The unchanged four-component reference enclosure.</param>
    /// <param name="error">Complete nonnegative runtime vector error, hence a bound on every component.</param>
    /// <returns>Conservative actual component envelopes, without another normalization or sample evaluation.</returns>
    internal static B[] RotationBox(IReadOnlyList<B> reference, double error)
    {
        return SceneTrsLocalImages.RotationBox(reference, error);
    }
}
