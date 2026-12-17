// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>One surface channel a layer blend changes; channels a blend does not list stay unchanged.</summary>
/// <remarks>
///     A blend of BaseColor changes red, green and blue; the accumulated alpha remains layer 0's. A blend of Normal
///     operates on the tangent X and Y and re-derives Z, except
///     <see cref="SceneMaterialLayerBlendOperation.NormalReoriented" />.
///     Emissive blends red, green and blue; every other channel is one scalar.
/// </remarks>
public enum SceneMaterialLayerChannel
{
    /// <summary>Base color red, green and blue.</summary>
    BaseColor = 0,

    /// <summary>The tangent-space normal.</summary>
    Normal = 1,

    /// <summary>Coverage.</summary>
    Opacity = 2,

    /// <summary>Roughness.</summary>
    Roughness = 3,

    /// <summary>Metalness.</summary>
    Metalness = 4,

    /// <summary>Ambient occlusion.</summary>
    Occlusion = 5,

    /// <summary>Emitted red, green and blue.</summary>
    Emissive = 6,

    /// <summary>Surface transmission.</summary>
    Transmission = 7,

    /// <summary>Height.</summary>
    Height = 8
}
