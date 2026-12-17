// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The drawn graph's use of alpha, independent of an image's storage declaration.</summary>
internal enum BlendImageAlphaRoute
{
    /// <summary>No portable-only image interpretation, including explicit source-layer algebra.</summary>
    NoBlend,

    /// <summary>The portable Blend or Additive graph consumes base-color alpha without an alpha test.</summary>
    PortableBlend,

    /// <summary>An enabled affine render-state equation reads the stored texel.</summary>
    RenderStateBlend,

    /// <summary>An enabled explicit or portable-mask alpha test reads the stored texel.</summary>
    AlphaTest
}
