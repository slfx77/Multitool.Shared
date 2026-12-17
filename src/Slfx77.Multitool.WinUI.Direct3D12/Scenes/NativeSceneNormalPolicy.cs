// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Declares whether an application draw consumes posed normals independently of material lighting.</summary>
public enum NativeSceneNormalPolicy
{
    /// <summary>Retains ordinary material admission, including zero normal buffers for unlit surfaces.</summary>
    Material,

    /// <summary>Evaluates the source primitive's existing normal policy even when its material is unlit.</summary>
    /// <remarks>
    ///     Flat, missing, singular and unsupported source directions retain their diagnostic outcomes.
    ///     This does not create authored normals, normalize directions or change the material or lighting model.
    /// </remarks>
    Source
}
