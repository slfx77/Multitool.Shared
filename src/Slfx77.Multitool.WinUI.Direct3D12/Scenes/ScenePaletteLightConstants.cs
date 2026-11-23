// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The palette light route's per-draw root constants (b0), packed exactly as ScenePaletteLight.hlsl reads them.</summary>
/// <remarks>
///     48 DWORDs: the draw's view-projection (16, row-major, row vectors), EngineFromWorld's three columns (12), the
///     uncorrected eye in world space and the draw flags (4), the uncorrected unit forward and the state index (4), the
///     eye in the engine frame and the material record offset (4), the primitive face table, placement face table and
///     placement light list offsets and the inspection instance word (4), the CPU-evaluated Instance row and post level,
///     the instance flags and the test capture width (4). With the arena's root SRV and the capture root UAV the root
///     signature uses 52 of Direct3D12's 64 DWORDs. The eye in the engine frame is computed once on the CPU, so the
///     shader and the reference evaluator read the same float32 coordinates.
/// </remarks>
internal static class ScenePaletteLightConstants
{
    /// <summary>The number of 32-bit root constants.</summary>
    internal const int Count = 48;

    /// <summary>Draw flag: inspection pass.</summary>
    internal const uint Inspection = 1;

    /// <summary>Draw flags bits 1 and 2: the inspection face filter (0 both, 1 front, 2 back).</summary>
    internal const int InspectionFacesShift = 1;

    /// <summary>Draw flag: perspective lens.</summary>
    internal const uint Perspective = 1 << 3;

    /// <summary>Draw flag: display-space output (DisplaySrgbOpaque): display bytes are written without the linear table.</summary>
    internal const uint DisplaySpace = 1 << 4;

    /// <summary>Draw flag: test-only capture of each pixel's evaluated inputs into the root UAV.</summary>
    internal const uint Capture = 1 << 5;

    /// <summary>Instance flag: an Instance row is supplied.</summary>
    internal const uint InstanceRowPresent = 1;

    /// <summary>Instance flag: an Instance post level is supplied (else no post at this instance).</summary>
    internal const uint InstanceLevelPresent = 2;

    /// <summary>The offset word meaning "none".</summary>
    internal const uint None = uint.MaxValue;

    /// <summary>Packs one draw's constants.</summary>
    /// <param name="viewProjection">The draw's (possibly corrected) world-to-clip transform.</param>
    /// <param name="engineFromWorld">The environment's similarity.</param>
    /// <param name="eyeWorld">The uncorrected eye.</param>
    /// <param name="forwardWorld">The uncorrected unit forward axis.</param>
    /// <param name="eyeEngine">The uncorrected eye in the engine frame, computed by the CPU.</param>
    /// <param name="drawFlags">The draw flags.</param>
    /// <param name="state">The frame's state index.</param>
    /// <param name="material">The material record's byte offset.</param>
    /// <param name="faceTable">The primitive face table's byte offset, or None.</param>
    /// <param name="placementFaces">The placement face table's byte offset, or None.</param>
    /// <param name="placementLights">The placement light list's byte offset, or None.</param>
    /// <param name="instanceWord">The inspection instance word (instance index plus one).</param>
    /// <param name="instanceRow">The CPU-evaluated Instance row.</param>
    /// <param name="instanceLevel">The CPU-evaluated Instance post level.</param>
    /// <param name="instanceFlags">The instance flags.</param>
    /// <param name="captureWidth">The capture target's width, zero without capture.</param>
    /// <returns>The 48 words.</returns>
    internal static uint[] Pack(Matrix4x4 viewProjection, Matrix4x4 engineFromWorld, Vector3 eyeWorld,
        Vector3 forwardWorld, Vector3 eyeEngine, uint drawFlags, uint state, uint material, uint faceTable,
        uint placementFaces, uint placementLights, uint instanceWord, int instanceRow, int instanceLevel,
        uint instanceFlags, uint captureWidth)
    {
        var words = new uint[Count];
        var m = viewProjection;
        float[] matrix =
        [
            m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43,
            m.M44
        ];
        for (var index = 0; index < 16; index++)
        {
            words[index] = BitConverter.SingleToUInt32Bits(matrix[index]);
        }

        var e = engineFromWorld;
        float[] columns =
        [
            e.M11, e.M21, e.M31, e.M41, e.M12, e.M22, e.M32, e.M42, e.M13, e.M23, e.M33, e.M43
        ];
        for (var index = 0; index < 12; index++)
        {
            words[16 + index] = BitConverter.SingleToUInt32Bits(columns[index]);
        }

        words[28] = BitConverter.SingleToUInt32Bits(eyeWorld.X);
        words[29] = BitConverter.SingleToUInt32Bits(eyeWorld.Y);
        words[30] = BitConverter.SingleToUInt32Bits(eyeWorld.Z);
        words[31] = drawFlags;
        words[32] = BitConverter.SingleToUInt32Bits(forwardWorld.X);
        words[33] = BitConverter.SingleToUInt32Bits(forwardWorld.Y);
        words[34] = BitConverter.SingleToUInt32Bits(forwardWorld.Z);
        words[35] = state;
        words[36] = BitConverter.SingleToUInt32Bits(eyeEngine.X);
        words[37] = BitConverter.SingleToUInt32Bits(eyeEngine.Y);
        words[38] = BitConverter.SingleToUInt32Bits(eyeEngine.Z);
        words[39] = material;
        words[40] = faceTable;
        words[41] = placementFaces;
        words[42] = placementLights;
        words[43] = instanceWord;
        words[44] = unchecked((uint)instanceRow);
        words[45] = unchecked((uint)instanceLevel);
        words[46] = instanceFlags;
        words[47] = captureWidth;
        return words;
    }
}
