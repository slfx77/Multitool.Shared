// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The material, texture-layer or node property addressed by an animation curve.</summary>
public enum ScenePropertyKind
{
    /// <summary>Three-component material base color, independent of alpha.</summary>
    MaterialBaseColor,

    /// <summary>Three-component material specular color.</summary>
    MaterialSpecularColor,

    /// <summary>Three-component source material ambient color.</summary>
    MaterialAmbientColor,

    /// <summary>Three-component material emissive color, independent of emissive strength.</summary>
    MaterialEmissiveColor,

    /// <summary>Scalar material alpha.</summary>
    MaterialAlpha,

    /// <summary>Scalar material emissive strength.</summary>
    MaterialEmissiveStrength,

    /// <summary>Scalar U offset of one material texture-layer occurrence.</summary>
    LayerOffsetU,

    /// <summary>Scalar V offset of one material texture-layer occurrence.</summary>
    LayerOffsetV,

    /// <summary>Scalar U scale of one material texture-layer occurrence.</summary>
    LayerScaleU,

    /// <summary>Scalar V scale of one material texture-layer occurrence.</summary>
    LayerScaleV,

    /// <summary>Scalar texture-layer rotation in radians.</summary>
    LayerRotation,

    /// <summary>Scalar node visibility with step interpolation and values of zero or one.</summary>
    NodeVisibility
}
