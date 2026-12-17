// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Assigns each stock world draw to one ordered pass.</summary>
/// <remarks>
///     Passes run in ascending order. The Blend and Effect passes are each sorted back to front. Display-blended Additive
///     and Subtractive draws join the Blend pass, so they interleave with Blend by depth, as an ordering table does.
///     Additive and Subtractive draws that blend in linear light keep their separate pass after Blend.
/// </remarks>
internal static class SceneDrawPasses
{
    /// <summary>Opaque and masked surfaces, and draws without a material.</summary>
    internal const byte Opaque = 0;

    /// <summary>Transmissive opaque or masked surfaces, drawn after the opaque snapshot.</summary>
    internal const byte Transmission = 1;

    /// <summary>Blend surfaces and display-blended Additive and Subtractive effects, sorted back to front.</summary>
    internal const byte Blend = 2;

    /// <summary>Additive and Subtractive effects that blend in linear light, sorted back to front after Blend.</summary>
    internal const byte Effect = 3;

    /// <summary>Selects the pass of one stock draw from its material.</summary>
    /// <param name="material">The draw's material, or null for the default opaque surface.</param>
    /// <param name="displayBlend">Whether the material is declared for display-encoded blending.</param>
    /// <returns>One of the four pass constants.</returns>
    /// <remarks>The caller places application-scheduled draws itself. Time and space are constant.</remarks>
    internal static byte Select(SceneMaterial? material, bool displayBlend)
    {
        if (material is null)
        {
            return Opaque;
        }

        return material.AlphaMode switch
        {
            SceneAlphaMode.Blend => Blend,
            SceneAlphaMode.Additive or SceneAlphaMode.Subtractive => displayBlend ? Blend : Effect,
            _ => material.TransmissionFactor > 0 ? Transmission : Opaque
        };
    }
}
