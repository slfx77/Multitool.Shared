using System.Runtime.InteropServices;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Copies one rasterized identity and normalized depth without interpreting its source indices.</summary>
/// <param name="InstancePlusOne">One-based source draw identity; zero identifies a cleared pixel.</param>
/// <param name="TrianglePlusOne">One-based triangle identity within that draw; zero identifies a cleared pixel.</param>
/// <param name="Depth">Finite hardware depth in the inclusive zero-to-one interval, or zero for a cleared pixel.</param>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal readonly record struct SceneInspectionPixel(uint InstancePlusOne, uint TrianglePlusOne, float Depth)
{
    /// <summary>The exact managed result payload charged for every prepared readback slot.</summary>
    internal const int ByteLength = 12;

    /// <summary>Validates the entire integer target record before exposing any identity or depth.</summary>
    /// <param name="instancePlusOne">Raw first integer channel.</param>
    /// <param name="trianglePlusOne">Raw second integer channel.</param>
    /// <param name="depthBits">IEEE single-precision depth stored without numeric conversion in the third channel.</param>
    /// <param name="reserved">The reserved fourth channel, required to remain zero.</param>
    /// <returns>A coherent hit or the all-zero clear sentinel; callers still validate identities against their source.</returns>
    /// <exception cref="InvalidDataException">A partial sentinel, nonzero reserved channel or invalid depth was read.</exception>
    internal static SceneInspectionPixel Decode(uint instancePlusOne, uint trianglePlusOne, uint depthBits,
        uint reserved)
    {
        if (reserved != 0)
            throw new InvalidDataException("The inspection pixel contains an unsupported reserved value.");
        if (instancePlusOne == 0 || trianglePlusOne == 0)
        {
            if (instancePlusOne != 0 || trianglePlusOne != 0 || depthBits != 0)
                throw new InvalidDataException("The inspection pixel contains an incomplete clear sentinel.");
            return default;
        }

        var depth = BitConverter.UInt32BitsToSingle(depthBits);
        if (!float.IsFinite(depth) || depth is < 0 or > 1)
            throw new InvalidDataException("The inspection pixel depth is not finite normalized hardware depth.");
        return new SceneInspectionPixel(instancePlusOne, trianglePlusOne, depth);
    }
}
