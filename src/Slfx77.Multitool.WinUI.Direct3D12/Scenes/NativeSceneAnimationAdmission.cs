// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Separates numeric animation sampling from the native renderer's implemented update paths.</summary>
public static class NativeSceneAnimationAdmission
{
    /// <summary>Refuses property curves until native material, UV and visibility updates consume the published values.</summary>
    /// <param name="document">The immutable scene, including mixed supported/unsupported clips.</param>
    /// <param name="cancellationToken">Cancellation checked between source clips.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="NotSupportedException">Property animation would be omitted by native preparation.</exception>
    /// <exception cref="OperationCanceledException">Admission was canceled.</exception>
    public static void Validate(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var clip in document.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (clip.PropertyTracks.Count != 0)
                throw new NotSupportedException("Native property animation requires material, texture-layer and visibility update integration.");
        }
    }
}
