// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Declares the immutable depth representation shared by a scene's color and inspection passes.</summary>
public enum NativeSceneDepthFormat
{
    /// <summary>Preserves the existing 32-bit floating-point depth target and its raster bias units.</summary>
    D32Float,

    /// <summary>Uses normalized 24-bit integer depth with an unused eight-bit stencil component.</summary>
    /// <remarks>
    ///     Application pipelines must use the matching format exposed by the draw context. Integer depth bias is measured
    ///     in D24 units; choosing this format does not establish another GPU's interpolation or quantization behavior.
    /// </remarks>
    D24UnormS8
}
