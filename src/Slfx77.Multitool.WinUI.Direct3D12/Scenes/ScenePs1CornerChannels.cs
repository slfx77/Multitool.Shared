// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The corner values a corner source replaces on a primitive, each frame.</summary>
/// <remarks>
///     A channel that is not replaced draws from the stored streams as an untouched primitive does: the posed position
///     through the draw's view-projection, the packet colour stream and the posed texel address.
/// </remarks>
[Flags]
public enum ScenePs1CornerChannels
{
    /// <summary>Nothing; not a valid target.</summary>
    None = 0,

    /// <summary>The clip position the vertex stage outputs (<see cref="ScenePs1Corner.ClipPosition" />).</summary>
    ClipPosition = 1,

    /// <summary>The corner colour, read as the program kind says (<see cref="ScenePs1Corner.Color" />).</summary>
    Color = 2,

    /// <summary>The texel address (<see cref="ScenePs1Corner.TexCoord" />).</summary>
    TexCoord = 4
}
