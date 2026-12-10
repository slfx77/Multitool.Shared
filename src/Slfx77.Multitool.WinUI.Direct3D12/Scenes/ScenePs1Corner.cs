// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.InteropServices;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One corner's replacements, as the corner stream stores them (<see cref="Stride" /> bytes).</summary>
/// <remarks>
///     <para>
///         Only the channels the target declares are read (<see cref="ScenePs1CornerChannels" />); the route clears the
///         others before the source writes. The values reach the vertex stage bit for bit: a replaced
///         <see cref="ClipPosition" /> is the vertex stage's output position itself, so a corner a source places with
///         the arithmetic of a GPU vertex stage (NeversoftMultitool's PsxSpriteCornerProjection.ExpandInClip) draws as
///         that stage draws it, and the corner colour and texel address are the floats the stored streams would hold.
///     </para>
///     <para>
///         <see cref="SurfacePosition" /> is the corner's world position for the inspection fill alone (O8,
///         <see cref="ScenePs1GpuRouteOptions.InspectionFill" />), read with a replaced clip position; the fill reads the
///         posed position otherwise.
///     </para>
/// </remarks>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public record struct ScenePs1Corner
{
    /// <summary>The bytes of one corner in the stream.</summary>
    public const int Stride = 52;

    /// <summary>The stream offset of <see cref="ClipPosition" />.</summary>
    internal const int ClipPositionOffset = 0;

    /// <summary>The stream offset of <see cref="Color" />.</summary>
    internal const int ColorOffset = 16;

    /// <summary>The stream offset of <see cref="TexCoord" />.</summary>
    internal const int TexCoordOffset = 32;

    /// <summary>The stream offset of <see cref="SurfacePosition" />.</summary>
    internal const int SurfacePositionOffset = 40;

    /// <summary>Gets or sets the clip position the vertex stage outputs, before the perspective divide.</summary>
    public Vector4 ClipPosition { get; set; }

    /// <summary>Gets or sets the corner colour, whose meaning depends on the primitive's program kind.</summary>
    /// <remarks>
    ///     For a packet program it is the packet colour the packet arithmetic reads, as the packet colour stream stores
    ///     it: byte values over 255, 128 neutral, interpolated in screen space. For a Display program (v6 PC and
    ///     Dreamcast surfaces) it is the portable linear colour that replaces COLOR_0 before the vertex stage converts it
    ///     to display values, which interpolate perspective-correct; a v6 colour pulse arrives through it.
    /// </remarks>
    public Vector4 Color { get; set; }

    /// <summary>Gets or sets the texel address, as the posed vertex stores it.</summary>
    public Vector2 TexCoord { get; set; }

    /// <summary>Gets or sets the world position the inspection fill reads with a replaced clip position (O8).</summary>
    public Vector3 SurfacePosition { get; set; }
}
