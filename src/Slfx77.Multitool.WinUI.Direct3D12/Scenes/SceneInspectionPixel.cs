using System.Runtime.InteropServices;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Copies one rasterized identity with independent original projected and actual depth-test values.</summary>
/// <param name="InstancePlusOne">One-based source draw identity; zero identifies a cleared pixel.</param>
/// <param name="TrianglePlusOne">One-based triangle identity within that draw; zero identifies a cleared pixel.</param>
/// <param name="Depth">Original projected depth in the inclusive zero-to-one interval, used for posed hit coordinates.</param>
/// <param name="RasterDepth">Actual normalized depth used by the raster depth test, including an admitted view offset.</param>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal readonly record struct SceneInspectionPixel(
    uint InstancePlusOne,
    uint TrianglePlusOne,
    float Depth,
    float RasterDepth)
{
    /// <summary>The exact managed result payload charged for every prepared readback slot.</summary>
    internal const int ByteLength = 16;

    /// <summary>Retains the existing unbiased pixel construction with identical projected and tested depths.</summary>
    /// <param name="instancePlusOne">One-based source draw identity, or zero for a clear.</param>
    /// <param name="trianglePlusOne">One-based source triangle identity, or zero for a clear.</param>
    /// <param name="depth">The original projected and tested depth; decoder validation remains explicit.</param>
    internal SceneInspectionPixel(uint instancePlusOne, uint trianglePlusOne, float depth)
        : this(instancePlusOne, trianglePlusOne, depth, depth)
    {
    }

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
        {
            throw new InvalidDataException("The inspection pixel contains an unsupported reserved value.");
        }

        return DecodeDepthPair(instancePlusOne, trianglePlusOne, depthBits, depthBits);
    }

    /// <summary>Validates the revised four-channel protocol without conflating posed coordinates and raster priority.</summary>
    /// <param name="instancePlusOne">Raw one-based original draw identity.</param>
    /// <param name="trianglePlusOne">Raw one-based original triangle identity.</param>
    /// <param name="depthBits">Exact original projected depth bits from the third channel.</param>
    /// <param name="rasterDepthBits">Exact depth-test bits from the fourth channel.</param>
    /// <returns>A coherent independent depth pair or the all-zero clear sentinel.</returns>
    /// <exception cref="InvalidDataException">Either depth is invalid or any clear-sentinel channel is inconsistent.</exception>
    internal static SceneInspectionPixel DecodeDepthPair(uint instancePlusOne, uint trianglePlusOne, uint depthBits,
        uint rasterDepthBits)
    {
        if (instancePlusOne == 0 || trianglePlusOne == 0)
        {
            if (instancePlusOne != 0 || trianglePlusOne != 0 || depthBits != 0 || rasterDepthBits != 0)
            {
                throw new InvalidDataException("The inspection pixel contains an incomplete clear sentinel.");
            }

            return default;
        }

        var depth = BitConverter.UInt32BitsToSingle(depthBits);
        var rasterDepth = BitConverter.UInt32BitsToSingle(rasterDepthBits);
        if (!float.IsFinite(depth) || depth is < 0 or > 1 ||
            !float.IsFinite(rasterDepth) || rasterDepth is < 0 or > 1)
        {
            throw new InvalidDataException("The inspection pixel depths must be finite normalized values.");
        }

        return new SceneInspectionPixel(instancePlusOne, trianglePlusOne, depth, rasterDepth);
    }
}
