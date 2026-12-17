// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Declares the immutable color arithmetic and output contract of a complete native scene.</summary>
public enum NativeSceneColorDomain
{
    /// <summary>Shaders output linear light; sRGB target views blend in linear light and store display-encoded RGB.</summary>
    LinearLightSrgb,

    /// <summary>Application shaders output display-encoded RGB and blend those values directly into UNORM targets.</summary>
    /// <remarks>
    ///     Requires complete application draw-route coverage and opaque output. Transparent captures, screen backgrounds,
    ///     stock transmission and stock split-blend passes are unsupported. Output bytes remain display-encoded sRGB;
    ///     this declaration neither changes source attributes nor establishes a game's shader or framebuffer semantics.
    /// </remarks>
    DisplaySrgbOpaque
}
