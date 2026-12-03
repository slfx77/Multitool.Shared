// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.DXGI;
using Vortice.Mathematics;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.SceneShaderGpuHarness;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>
///     Draws the production scene entries on WARP at four samples with a horizontal alpha ramp across the Skate Park
///     cutoff of 200/255, under point sampling, in front of an opaque quad: an exact mask keeps every sample of a
///     texel at or above the cutoff and none below, writing depth there only; a smoothed mask keeps today's edge.
/// </summary>
/// <remarks>
///     Texels pair horizontally into derivative quads (190, 200), (200, 210), (199, 201) and (250, 255), so each
///     smoothed pixel asserted here has a known alpha derivative; the (199, 201) partner is partial and not asserted.
/// </remarks>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class SceneExactMaskGpuTests
{
    private const string WindowsReason = "The exact mask regression requires Windows D3D12 and D3DCompiler.";

    /// <summary>The alpha bytes of the ramp, one texel per pixel.</summary>
    private static readonly int[] AlphaBytes = [190, 200, 200, 210, 199, 201, 250, 255];

    /// <summary>Reports whether native calls are available; device and shader failures remain test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    ///     The resolved picture: red where every mask sample survived the depth test, blue where the rear quad shows
    ///     through every sample.
    /// </summary>
    /// <param name="exact">Whether the material declares the exact edge.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true)]
    [InlineData(false)]
    public void TheExactEdgeKeepsEveryCoveredSampleAtTheCutoff(bool exact)
    {
        var token = TestContext.Current.CancellationToken;
        var cutoff = Normalized(200);
        using var harness = new SceneShaderGpuHarness(FixtureVertex, "#define SCENE_SAMPLE_COUNT 4\n",
            AlphaBytes.Length, 2, Format.R8G8B8A8_UNorm, 4, true,
            new Dictionary<int, Vector4[]> { [0] = AlphaRow(AlphaBytes) }, new Color4(0, 0, 0, 1), token);
        var pipeline = harness.Pipeline("FixtureVS", "PSMain", Replace(), false, token);
        harness.Draw(pipeline, Constants(new Vector4(1, 0, 0, 1), 1, cutoff, .25f,
            exact ? SceneShaderConstants.ExactMaskEdgeBit : 0), 0, 0, AlphaBytes.Length, 2);
        harness.Draw(pipeline, Constants(new Vector4(0, 0, 1, 1), 0, cutoff, .75f, 0), 0, 0, AlphaBytes.Length, 2);

        var (pixels, pitch) = harness.Read<byte>();

        for (var row = 0; row < 2; row++)
        {
            for (var column = 0; column < AlphaBytes.Length; column++)
            {
                if (ExpectedMask(exact, column, cutoff) is not { } drawn)
                {
                    continue;
                }

                var at = row * pitch + column * 4;
                Assert.Equal(drawn ? new byte[] { 255, 0, 0 } : new byte[] { 0, 0, 255 }, pixels[at..(at + 3)]);
            }
        }
    }

    /// <summary>Inspection compares the cutoff exactly under either edge, so both declare the same selectable set.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void InspectionSelectsTheSameTexelsUnderEitherEdge()
    {
        var token = TestContext.Current.CancellationToken;
        var cutoff = Normalized(200);
        using var harness = new SceneShaderGpuHarness(FixtureVertex, string.Empty, AlphaBytes.Length, 2,
            Format.R32G32B32A32_UInt, 1, false, new Dictionary<int, Vector4[]> { [0] = AlphaRow(AlphaBytes) },
            new Color4(0, 0, 0, 0), token);
        var pipeline = harness.Pipeline("FixtureVS", "PSInspection", Replace(), false, token);
        harness.Draw(pipeline, Constants(Vector4.One, 1, cutoff, 0, 0, true), 0, 0, AlphaBytes.Length, 1);
        harness.Draw(pipeline, Constants(Vector4.One, 1, cutoff, 0, SceneShaderConstants.ExactMaskEdgeBit, true), 0,
            1, AlphaBytes.Length, 1);

        var (pixels, pitch) = harness.Read<uint>();

        for (var column = 0; column < AlphaBytes.Length; column++)
        {
            var kept = Normalized(AlphaBytes[column]) >= cutoff ? 1u : 0u;
            Assert.Equal(kept, pixels[column * 4 + 1]);
            Assert.Equal(kept, pixels[pitch + column * 4 + 1]);
        }
    }

    /// <summary>Whether a ramp pixel shows the mask in every sample, the rear quad in every sample, or neither.</summary>
    /// <param name="exact">Whether the exact edge is declared.</param>
    /// <param name="column">The pixel column, which is also its texel.</param>
    /// <param name="cutoff">The mask cutoff.</param>
    /// <returns>True for the mask, false for the rear quad, null for a smoothed partial pixel.</returns>
    private static bool? ExpectedMask(bool exact, int column, float cutoff)
    {
        if (exact)
        {
            return Normalized(AlphaBytes[column]) >= cutoff;
        }

        // Today's smoothed edge: no coverage at the cutoff itself where alpha varies, full coverage a derivative
        // width above it.
        return column switch
        {
            0 or 1 or 2 or 4 => false,
            3 or 6 or 7 => true,
            _ => null
        };
    }

    /// <summary>An unlit draw of one color, alpha mode, depth and draw bits.</summary>
    /// <param name="color">The material color.</param>
    /// <param name="mode">The shader alpha mode.</param>
    /// <param name="cutoff">The mask cutoff.</param>
    /// <param name="depth">The fixture triangle's depth.</param>
    /// <param name="drawBits">The draw bits.</param>
    /// <param name="inspection">Whether the instance identity lane is filled for inspection.</param>
    /// <returns>The complete constants.</returns>
    private static SceneShaderConstants Constants(Vector4 color, float mode, float cutoff, float depth, uint drawBits,
        bool inspection = false)
    {
        return new SceneShaderConstants(Matrix4x4.Identity, color, Vector4.Zero, Vector4.Zero,
            new Vector4(mode, cutoff, 1, 0),
            specularColor: inspection ? new Vector3(0, BitConverter.UInt32BitsToSingle(1), 0) : null,
            viewDepthOffset: new Vector4(depth, 0, 0, 0), drawBits: drawBits);
    }
}
