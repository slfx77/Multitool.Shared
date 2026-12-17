// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Wraps one shared numeric time-window certificate with the matrix's exact structural affine lanes.</summary>
internal static class BlendMatrixDestinationWindow
{
    /// <summary>Uses the common F-curve kernel while omitting only its previously validated structural affine lanes.</summary>
    /// <param name="result">The immutable affine destination preparation.</param>
    /// <param name="first">Inclusive playback start.</param>
    /// <param name="last">Inclusive playback end.</param>
    /// <param name="token">Cancels bounded key work and final affine publication.</param>
    /// <param name="chargeWork">Optional persistent admission callback passed through to the numeric traversal.</param>
    /// <returns>The native matrix envelope, including frame reach and each applicable component error.</returns>
    internal static SceneAffineMatrixEnvelope Enclose(BlendMatrixDestinationResult result, float first, float last,
        CancellationToken token, Action<int>? chargeWork = null)
    {
        return BlendNumericDestinationWindow.EncloseAffine(result, first, last, token, chargeWork);
    }
}
