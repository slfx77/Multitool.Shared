// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     A material's PlayStation GPU program: how the console's rasterizer drew a textured or untextured packet, for a
///     PS1 GPU draw route.
/// </summary>
/// <remarks>
///     <para>
///         Per pixel: the packet colour (<see cref="PacketColorSemantic" />, four Float32 components holding the byte
///         values over 255, 128 meaning neutral) is interpolated in screen space; the texel is read at the texel address,
///         interpolated as <see cref="TexelAddresses" /> says from coordinate set 0 with no transform, at level 0 with
///         nearest sampling, and classed by its alpha (<see cref="ClassifyTexel" />); a textured corner modulates the texel's 5-bit channels by the packet colour
///         over 16 (floor), an untextured corner takes the packet colour; the 8-bit result is quantized to 5 bits after
///         adding the 4x4 dither matrix's value when <see cref="Dither" /> is set and the corner is textured or Gouraud
///         (<see cref="PrimitiveFlagsSemantic" />: textured, Gouraud, valid, as three Float32 components of 0 or 1).
///         On a surface with a <see cref="BlendRate" />, a semi-transparent texel (or every pixel of an untextured
///         surface) is blended by the rate on frame-buffer values; other texels draw solid.
///     </para>
///     <para>
///         <see cref="DisplayTarget" /> keeps the output in display encoding so the blend acts on the values the PS1
///         frame buffer holds; a program with a <see cref="BlendRate" /> needs it, and every program of one document
///         says the same (<see cref="ScenePs1GpuValidation" />).
///         The portable material is unchanged by the program: the stock path draws its own fallback. Ported from owned
///         NeversoftMultitool code (PsxV3StaticShader, PsxPacketBlend); see ScenePs1Gpu.NOTICE.md.
///     </para>
///     <para>
///         All of the above is the <see cref="ScenePs1GpuSurfaceKind.Packet" /> kind. A
///         <see cref="ScenePs1GpuSurfaceKind.Display" /> program (<see cref="CreateDisplay" />) draws a revision-6 (PC and
///         Dreamcast) surface as NeversoftMultitool's PsxV6StaticShader does: it reads COLOR_0 instead of the two
///         streams, converts it to display values per corner, interpolates them perspective-correct and multiplies the
///         texel, read through the material's own sampler, in display values; coverage is the material's Opaque or Mask
///         cutoff. It has perspective-correct texel addresses, no dither, no display target and no blend rate.
///     </para>
/// </remarks>
public sealed class ScenePs1GpuProgram
{
    /// <summary>The vertex stream of packet colours.</summary>
    public const string PacketColorSemantic = "shared.ps1-gpu.packet-color";

    /// <summary>The vertex stream of textured, Gouraud and valid flags.</summary>
    public const string PrimitiveFlagsSemantic = "shared.ps1-gpu.primitive-flags";

    /// <summary>Retains a program.</summary>
    /// <param name="rule">The provenance of the consumer's mapping of the game's draw onto this program.</param>
    /// <param name="texelAddresses">How texel addresses interpolate: screen-linear is the console's affine mapping.</param>
    /// <param name="dither">Whether the draw mode dithers (the DTD bit).</param>
    /// <param name="displayTarget">Whether the output stays display-encoded for frame-buffer blending.</param>
    /// <param name="blendRate">The semi-transparency equation, or null for an opaque surface.</param>
    /// <param name="kind">The arithmetic; a Display program states perspective-correct texel addresses and nothing else.</param>
    /// <exception cref="ArgumentNullException">The rule is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The interpolation, the rate or the kind is undefined.</exception>
    /// <exception cref="ArgumentException">
    ///     A Display program has screen-linear texel addresses, a dither, a display target or a blend rate.
    /// </exception>
    public ScenePs1GpuProgram(SceneMaterialRule rule, SceneTextureCoordinateInterpolation texelAddresses, bool dither,
        bool displayTarget, ScenePs1GpuBlendRate? blendRate = null,
        ScenePs1GpuSurfaceKind kind = ScenePs1GpuSurfaceKind.Packet)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (!Enum.IsDefined(texelAddresses))
        {
            throw new ArgumentOutOfRangeException(nameof(texelAddresses));
        }

        if (blendRate is { } rate && !Enum.IsDefined(rate))
        {
            throw new ArgumentOutOfRangeException(nameof(blendRate));
        }

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (kind == ScenePs1GpuSurfaceKind.Display &&
            (texelAddresses != SceneTextureCoordinateInterpolation.PerspectiveCorrect || dither || displayTarget ||
             blendRate is not null))
        {
            throw new ArgumentException(
                "A Display program interpolates texel addresses perspective-correct and has no dither, display target or blend rate.",
                nameof(kind));
        }

        Rule = rule;
        TexelAddresses = texelAddresses;
        Dither = dither;
        DisplayTarget = displayTarget;
        BlendRate = blendRate;
        Kind = kind;
    }

    /// <summary>The provenance of the mapping.</summary>
    public SceneMaterialRule Rule { get; }

    /// <summary>How texel addresses interpolate across a triangle.</summary>
    public SceneTextureCoordinateInterpolation TexelAddresses { get; }

    /// <summary>Whether the draw mode dithers textured and Gouraud corners.</summary>
    public bool Dither { get; }

    /// <summary>Whether the output stays display-encoded.</summary>
    public bool DisplayTarget { get; }

    /// <summary>The semi-transparency equation, or null for an opaque surface.</summary>
    public ScenePs1GpuBlendRate? BlendRate { get; }

    /// <summary>The arithmetic the route draws the surface with.</summary>
    public ScenePs1GpuSurfaceKind Kind { get; }

    /// <summary>Creates the program of a revision-6 (PC and Dreamcast) surface.</summary>
    /// <param name="rule">The provenance of the consumer's mapping of the game's draw onto this program.</param>
    /// <returns>A <see cref="ScenePs1GpuSurfaceKind.Display" /> program with perspective-correct texel addresses.</returns>
    /// <exception cref="ArgumentNullException">The rule is null.</exception>
    public static ScenePs1GpuProgram CreateDisplay(SceneMaterialRule rule)
    {
        return new ScenePs1GpuProgram(rule, SceneTextureCoordinateInterpolation.PerspectiveCorrect, false, false, null,
            ScenePs1GpuSurfaceKind.Display);
    }

    /// <summary>
    ///     Classes a texel of this surface's decoded image by its alpha code: the packet rule, which a Display program
    ///     keeps unchanged (its coverage is the material's Mask cutoff).
    /// </summary>
    /// <param name="alpha">The texel's 8-bit alpha.</param>
    /// <returns>
    ///     The class, or null for an alpha no PS1 texture decode writes for this surface. A portable image's opaque 255
    ///     reads as solid only on a surface without a <see cref="BlendRate" />: a semi-transparent surface needs the
    ///     runtime decode (0, 253, 254), as a portable image bakes its STP texels to other alphas, 255 included.
    /// </returns>
    public ScenePs1GpuTexelClass? ClassifyTexel(byte alpha) => alpha switch
    {
        0 => ScenePs1GpuTexelClass.Transparent,
        253 => ScenePs1GpuTexelClass.Solid,
        254 => ScenePs1GpuTexelClass.SemiTransparent,
        255 when BlendRate is null => ScenePs1GpuTexelClass.Solid,
        _ => null
    };
}
