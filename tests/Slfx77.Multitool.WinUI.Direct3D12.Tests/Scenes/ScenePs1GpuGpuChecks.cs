// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.Mathematics;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     What the PS1 GPU readback tests share: the target size, the plan-draw-read round trip through the WARP harness
///     and the pixel checks.
/// </summary>
internal static class ScenePs1GpuGpuChecks
{
    /// <summary>The skip reason of a readback test off Windows.</summary>
    internal const string WindowsReason = "The PS1 GPU route requires Windows D3D12 and D3DCompiler.";

    /// <summary>The square target's edge in pixels.</summary>
    internal const int Size = 64;

    /// <summary>Validates a document as a scene input with a route does, plans it, draws it and reads it back.</summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    /// <param name="document">The document.</param>
    /// <param name="record">Records the draws on the harness.</param>
    /// <param name="clear">The clear colour; opaque black when null.</param>
    /// <param name="viewer">Live viewer choices, or null for the console reference.</param>
    /// <returns>The BGRA colour bytes and the depth values, row by row.</returns>
    internal static (byte[] Color, float[] Depth) Render(bool warpOnly, ModelDocument document,
        Action<ScenePs1GpuDraw, ScenePs1GpuRoutePlan> record, Color4? clear = null,
        ScenePs1GpuViewerSettings? viewer = null)
    {
        _ = ScenePoseEvaluator.CreateRetainingSourceGeometry(document, false, TestContext.Current.CancellationToken);
        var plan = ScenePs1GpuRoutePlan.Create(document, null, new ScenePs1GpuRouteOptions { ViewerSettings = viewer });
        Assert.False(plan.IsEmpty);
        using var draw = new ScenePs1GpuDraw(warpOnly, plan, Size, Size, clear ?? new Color4(0, 0, 0, 1));
        record(draw, plan);
        return draw.Read();
    }

    /// <summary>
    ///     Asserts one BGRA pixel: exact on WARP; on the preferred adapter each channel within one of the reference, the
    ///     float-to-UNORM conversion and blending tolerance Direct3D grants hardware (0.6 ULP), which can round a
    ///     5-bit level such as 20/31 (164.52) down. A 5-bit level stays recoverable: levels are eight bytes apart.
    /// </summary>
    /// <param name="warpOnly">Whether WARP drew the pixels.</param>
    /// <param name="expected">The expected blue, green, red and alpha bytes.</param>
    /// <param name="color">The BGRA colour bytes.</param>
    /// <param name="x">The pixel column.</param>
    /// <param name="y">The pixel row.</param>
    internal static void AssertPixel(bool warpOnly, (byte, byte, byte, byte) expected, byte[] color, int x, int y)
    {
        var actual = Pixel(color, x, y);
        var tolerance = warpOnly ? 0 : 1;
        Assert.True(Math.Abs(expected.Item1 - actual.Item1) <= tolerance &&
                    Math.Abs(expected.Item2 - actual.Item2) <= tolerance &&
                    Math.Abs(expected.Item3 - actual.Item3) <= tolerance && expected.Item4 == actual.Item4,
            $"Pixel ({x}, {y}) is {actual}, not {expected}{(warpOnly ? "" : " within one")}.");
    }

    /// <summary>Reads one BGRA pixel.</summary>
    /// <param name="color">The BGRA colour bytes.</param>
    /// <param name="x">The pixel column.</param>
    /// <param name="y">The pixel row.</param>
    /// <returns>The blue, green, red and alpha bytes.</returns>
    internal static (byte, byte, byte, byte) Pixel(byte[] color, int x, int y)
    {
        var at = (y * Size + x) * 4;
        return (color[at], color[at + 1], color[at + 2], color[at + 3]);
    }
}
