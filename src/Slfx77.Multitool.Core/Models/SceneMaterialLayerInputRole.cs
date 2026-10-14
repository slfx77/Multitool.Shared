// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The surface channel a layer input supplies; a layer holds at most one input per role except Other.</summary>
/// <remarks>
///     Scalar roles read the input's X component after swizzle. An absent role takes Shared's portable default:
///     base color (1, 1, 1, 1), flat normal, opacity 1, roughness 1, metalness 0, occlusion 1, emissive 0,
///     transmission 0 and height 0. A reader whose engine supplies another value for an absent input declares that
///     value as a constant input.
/// </remarks>
public enum SceneMaterialLayerInputRole
{
    /// <summary>The surface color, RGBA; the layer tint applies to it.</summary>
    BaseColor = 0,

    /// <summary>A tangent-space normal, decoded by the input's normal encoding.</summary>
    Normal = 1,

    /// <summary>Coverage, from X.</summary>
    Opacity = 2,

    /// <summary>Perceptual roughness, from X.</summary>
    Roughness = 3,

    /// <summary>Metalness, from X.</summary>
    Metalness = 4,

    /// <summary>Ambient occlusion, from X.</summary>
    Occlusion = 5,

    /// <summary>A height or displacement value, from X.</summary>
    Height = 6,

    /// <summary>Emitted color, from XYZ.</summary>
    Emissive = 7,

    /// <summary>Surface transmission, from X.</summary>
    Transmission = 8,

    /// <summary>A retained input with no Shared channel; evaluation ignores it and its source slot names it.</summary>
    Other = 9
}
