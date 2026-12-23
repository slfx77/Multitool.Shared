// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Packs the PS1 GPU route's root constants: the draw block and, for an ordered document, the ordering block.</summary>
/// <remarks>
///     Words 0 to 15 hold the view-projection matrix row by row; 16 the instance word (instance plus one), 17 the
///     inspection face filter, 18 the surface flags, 19 the alpha cutoff. Words 20 to 31 hold the placing node's world
///     matrix as the three rows of its transform (M11, M21, M31, M41, then the M*2 and M*3 columns), so the pixel stage
///     places a corner with the arithmetic of <see cref="Vector3.Transform(Vector3, Matrix4x4)" />; 32 to 35 the eye and
///     the rule's depth scale; 36 to 39 the forward axis and the far entries per doubling; 40 to 43 the primitive's first
///     record, the sky flag, the negative-depth rule and the background depth; 44 to 47 the entry count, the entry shift,
///     the far entries and the sky's entry; 48 to 51 the inspection fill's view direction (O8) and 52 the channels a
///     corner source replaces (<see cref="ScenePs1CornerChannels" />). The layout is the cbuffer of ScenePs1Gpu.hlsl and
///     of ScenePs1GpuDisplay.hlsl, which reads only the draw block, the surface flags (texture and mask) and word 52.
/// </remarks>
internal static class ScenePs1GpuConstants
{
    /// <summary>The root constant words.</summary>
    internal const int Count = 53;

    /// <summary>The surface reads its texture.</summary>
    internal const uint Textured = 1;

    /// <summary>The surface clips texels below its alpha cutoff (an alpha mode of Mask).</summary>
    internal const uint Mask = 2;

    /// <summary>The draw keeps only solid texels: the first pass of a semi-transparent textured surface.</summary>
    internal const uint SolidTexelsOnly = 4;

    /// <summary>The draw keeps only STP texels (alpha 254): the blended pass of a semi-transparent textured surface.</summary>
    internal const uint MarkedTexelsOnly = 8;

    /// <summary>The shader scales the front colour by a quarter (rate 3).</summary>
    internal const uint QuarterFront = 16;

    /// <summary>The shader writes half alpha (rate 0).</summary>
    internal const uint HalfAlpha = 32;

    /// <summary>Texel addresses interpolate perspective-correct; otherwise affinely, in screen space.</summary>
    internal const uint PerspectiveTexels = 64;

    /// <summary>The draw mode dithers textured and Gouraud corners.</summary>
    internal const uint Dither = 128;

    /// <summary>The output stays display-encoded for a UNORM target.</summary>
    internal const uint DisplayTarget = 256;

    /// <summary>The colour pass adds the inspection fill (O8, <see cref="ScenePs1GpuRouteOptions.InspectionFill" />).</summary>
    internal const uint InspectionFill = 512;

    /// <summary>Keep the modulated colour before dithering and the final five-bit channel cut.</summary>
    internal const uint FullColor = 1024;

    /// <summary>The word of the surface flags.</summary>
    internal const uint SurfaceFlagsWord = 18;

    private const int OrderingWord = 20;
    private const int FillWord = 48;
    private const int CornerWord = 52;

    /// <summary>The flags of a material's surface, before any pass flag.</summary>
    /// <param name="material">The material.</param>
    /// <param name="program">Its PS1 GPU program.</param>
    /// <returns>The flags; for a Display program the texture and mask alone, as NeversoftMultitool's v6 route writes them.</returns>
    internal static uint SurfaceFlags(SceneMaterial material, ScenePs1GpuProgram program)
    {
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(program);
        var coverage = (material.Texture is null ? 0u : Textured) |
                       (material.AlphaMode == SceneAlphaMode.Mask ? Mask : 0u);
        if (program.Kind == ScenePs1GpuSurfaceKind.Display)
        {
            return coverage;
        }

        return coverage |
               (program.TexelAddresses == SceneTextureCoordinateInterpolation.PerspectiveCorrect
                   ? PerspectiveTexels
                   : 0u) | (program.Dither ? Dither : 0u) | (program.DisplayTarget ? DisplayTarget : 0u);
    }

    /// <summary>Writes the draw block.</summary>
    /// <param name="words">The constants.</param>
    /// <param name="viewProjection">The draw's view-projection.</param>
    /// <param name="instanceWord">The instance index plus one.</param>
    /// <param name="inspectionFaces">The inspection face filter.</param>
    /// <param name="alphaCutoff">The material's alpha cutoff.</param>
    internal static void WriteDraw(Span<uint> words, Matrix4x4 viewProjection, uint instanceWord,
        uint inspectionFaces, float alphaCutoff)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(words.Length, Count, nameof(words));
        ReadOnlySpan<float> matrix =
        [
            viewProjection.M11, viewProjection.M12, viewProjection.M13, viewProjection.M14,
            viewProjection.M21, viewProjection.M22, viewProjection.M23, viewProjection.M24,
            viewProjection.M31, viewProjection.M32, viewProjection.M33, viewProjection.M34,
            viewProjection.M41, viewProjection.M42, viewProjection.M43, viewProjection.M44
        ];
        for (var index = 0; index < matrix.Length; index++)
        {
            words[index] = BitConverter.SingleToUInt32Bits(matrix[index]);
        }

        words[16] = instanceWord;
        words[17] = inspectionFaces;
        words[19] = BitConverter.SingleToUInt32Bits(alphaCutoff);
    }

    /// <summary>Writes the surface flags of one pass.</summary>
    /// <param name="words">The constants.</param>
    /// <param name="flags">The flags.</param>
    internal static void WriteSurface(Span<uint> words, uint flags)
    {
        words[(int)SurfaceFlagsWord] = flags;
    }

    /// <summary>Writes the ordering block of one placed primitive.</summary>
    /// <param name="words">The constants.</param>
    /// <param name="rule">The document's rule.</param>
    /// <param name="world">The placing node's world matrix.</param>
    /// <param name="eye">The uncorrected eye.</param>
    /// <param name="forward">The uncorrected forward axis.</param>
    /// <param name="firstRecord">The primitive's first record.</param>
    /// <param name="sky">Whether the placing node is a sky node.</param>
    internal static void WriteOrdering(Span<uint> words, ScenePs1OrderingRule rule, Matrix4x4 world, Vector3 eye,
        Vector3 forward, uint firstRecord, bool sky)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentOutOfRangeException.ThrowIfLessThan(words.Length, Count, nameof(words));
        ReadOnlySpan<float> values =
        [
            world.M11, world.M21, world.M31, world.M41,
            world.M12, world.M22, world.M32, world.M42,
            world.M13, world.M23, world.M33, world.M43,
            eye.X, eye.Y, eye.Z, rule.DepthScale,
            forward.X, forward.Y, forward.Z, rule.FarEntriesPerDoubling
        ];
        for (var index = 0; index < values.Length; index++)
        {
            words[OrderingWord + index] = BitConverter.SingleToUInt32Bits(values[index]);
        }

        var at = OrderingWord + values.Length;
        words[at] = firstRecord;
        words[at + 1] = sky ? 1u : 0u;
        words[at + 2] = rule.NegativeDepth == ScenePs1OrderingNegativeDepth.LastEntry ? 1u : 0u;
        words[at + 3] = unchecked((uint)rule.BackgroundDepth);
        words[at + 4] = (uint)rule.EntryCount;
        words[at + 5] = (uint)rule.EntryShift;
        words[at + 6] = (uint)rule.FarEntries;
        words[at + 7] = (uint)rule.BackgroundEntry;
    }

    /// <summary>Writes the inspection fill's view (O8).</summary>
    /// <param name="words">The constants.</param>
    /// <param name="viewDirection">The corrected eye (W one) or direction toward it (W zero).</param>
    internal static void WriteFill(Span<uint> words, Vector4 viewDirection)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(words.Length, Count, nameof(words));
        words[FillWord] = BitConverter.SingleToUInt32Bits(viewDirection.X);
        words[FillWord + 1] = BitConverter.SingleToUInt32Bits(viewDirection.Y);
        words[FillWord + 2] = BitConverter.SingleToUInt32Bits(viewDirection.Z);
        words[FillWord + 3] = BitConverter.SingleToUInt32Bits(viewDirection.W);
    }

    /// <summary>Writes the channels a corner source replaces on the primitive (none for an untouched one).</summary>
    /// <param name="words">The constants.</param>
    /// <param name="channels">The channels.</param>
    internal static void WriteCorners(Span<uint> words, ScenePs1CornerChannels channels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(words.Length, Count, nameof(words));
        words[CornerWord] = (uint)channels;
    }
}
