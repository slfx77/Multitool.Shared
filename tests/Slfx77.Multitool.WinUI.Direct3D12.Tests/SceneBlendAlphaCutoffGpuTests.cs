// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.DXGI;
using Vortice.Mathematics;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.SceneShaderGpuHarness;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>
///     Draws the production scene shader on WARP with a declared blend cutoff: a texel below it is dropped in color and
///     inspection, one at it blends, an animated base alpha crosses it, the split passes and four samples agree, and an
///     undeclared draw blends every texel whatever its cutoff lane holds.
/// </summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class SceneBlendAlphaCutoffGpuTests
{
    private const string WindowsReason = "The blend cutoff regression requires Windows D3D12 and D3DCompiler.";

    private const string Wrapper = FixtureVertex + """

                                                   float4 FixtureShadePS(PixelInput input, bool frontFace : SV_IsFrontFace) : SV_Target
                                                   {
                                                       float coverage, maskCoverage;
                                                       float4 shaded = ShadeSurface(input, frontFace, coverage, maskCoverage);
                                                       return float4(shaded.rgb, coverage);
                                                   }

                                                   """;

    /// <summary>Alpha bytes around pro_adams' GEQUAL 16 and 32 of 255, ending opaque.</summary>
    private static readonly int[] AlphaBytes = [8, 15, 16, 17, 31, 32, 64, 255];

    /// <summary>Reports whether native calls are available; device and shader failures remain test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    ///     Rows: declared cutoff; undeclared with the same cutoff lane; the split opaque-then-soft passes; and a base alpha
    ///     of one half. A kept texel is red blended over blue by its effective alpha; a dropped one leaves the blue clear.
    /// </summary>
    /// <param name="samples">The shader's sample-count variant; the target itself has one sample.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(1)]
    [InlineData(4)]
    public void TheDeclaredCutoffDropsTexelsBelowItBeforeBlending(int samples)
    {
        var token = TestContext.Current.CancellationToken;
        var cutoff = Normalized(16);
        using var harness = new SceneShaderGpuHarness(Wrapper, $"#define SCENE_SAMPLE_COUNT {samples}\n",
            AlphaBytes.Length, 4, Format.R32G32B32A32_Float, 1, false,
            new Dictionary<int, Vector4[]> { [0] = AlphaRow(AlphaBytes) }, new Color4(0, 0, 1, 1), token);
        var pipeline = harness.Pipeline("FixtureVS", "FixtureShadePS", SourceOver(), false, token);
        var width = AlphaBytes.Length;
        harness.Draw(pipeline, Constants(2, cutoff, true, 1), 0, 0, width, 1);
        harness.Draw(pipeline, Constants(2, cutoff, false, 1), 0, 1, width, 1);
        harness.Draw(pipeline, Constants(SceneBlendFragmentPolicy.OpaqueOnlyShaderMode, cutoff, true, 1), 0, 2,
            width, 1);
        harness.Draw(pipeline, Constants(SceneBlendFragmentPolicy.SoftOnlyShaderMode, cutoff, true, 1), 0, 2,
            width, 1);
        harness.Draw(pipeline, Constants(2, cutoff, true, .5f), 0, 3, width, 1);

        var (pixels, pitch) = harness.Read<float>();

        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < width; column++)
            {
                var alpha = (row == 3 ? .5f : 1) * Normalized(AlphaBytes[column]);
                var kept = row == 1 || alpha >= cutoff;
                var at = row * pitch + column * 4;
                Assert.InRange(MathF.Abs(pixels[at] - (kept ? alpha : 0)), 0, 1e-6f);
                Assert.Equal(0, pixels[at + 1]);
                Assert.InRange(MathF.Abs(pixels[at + 2] - (kept ? 1 - alpha : 1)), 0, 1e-6f);
            }
        }

        // Equality blends: the texel at the cutoff and the half-alpha texel at twice it are both drawn.
        Assert.True(pixels[2 * 4] > 0);
        Assert.True(pixels[3 * pitch + 5 * 4] > 0);
    }

    /// <summary>Inspection drops exactly the texels the color pass drops, and an undeclared draw keeps every one.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void InspectionMatchesTheColorDiscard()
    {
        var token = TestContext.Current.CancellationToken;
        var cutoff = Normalized(16);
        using var harness = new SceneShaderGpuHarness(FixtureVertex, string.Empty, AlphaBytes.Length, 2,
            Format.R32G32B32A32_UInt, 1, false, new Dictionary<int, Vector4[]> { [0] = AlphaRow(AlphaBytes) },
            new Color4(0, 0, 0, 0), token);
        var pipeline = harness.Pipeline("FixtureVS", "PSInspection", Replace(), false, token);
        harness.Draw(pipeline, Inspection(cutoff, true), 0, 0, AlphaBytes.Length, 1);
        harness.Draw(pipeline, Inspection(cutoff, false), 0, 1, AlphaBytes.Length, 1);

        var (pixels, pitch) = harness.Read<uint>();

        for (var column = 0; column < AlphaBytes.Length; column++)
        {
            var kept = Normalized(AlphaBytes[column]) >= cutoff;
            Assert.Equal(kept ? 1u : 0u, pixels[column * 4]);
            Assert.Equal(kept ? 1u : 0u, pixels[column * 4 + 1]);
            Assert.Equal(1u, pixels[pitch + column * 4]);
            Assert.Equal(1u, pixels[pitch + column * 4 + 1]);
        }
    }

    /// <summary>
    ///     The production entry at four samples with dual-source coverage: a dropped texel leaves every sample's clear,
    ///     and a kept one changes them.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void FourSampleColorDropsTheSameTexels()
    {
        var token = TestContext.Current.CancellationToken;
        var cutoff = Normalized(16);
        using var harness = new SceneShaderGpuHarness(FixtureVertex, "#define SCENE_SAMPLE_COUNT 4\n",
            AlphaBytes.Length, 2, Format.R8G8B8A8_UNorm, 4, false,
            new Dictionary<int, Vector4[]> { [0] = AlphaRow(AlphaBytes) }, new Color4(0, 0, 1, 1), token);
        var pipeline = harness.Pipeline("FixtureVS", "PSMain", SourceOver(true), false, token);
        harness.Draw(pipeline, Constants(2, cutoff, true, 1), 0, 0, AlphaBytes.Length, 1);
        harness.Draw(pipeline, Constants(2, cutoff, false, 1), 0, 1, AlphaBytes.Length, 1);

        var (pixels, pitch) = harness.Read<byte>();

        for (var column = 0; column < AlphaBytes.Length; column++)
        {
            var kept = Normalized(AlphaBytes[column]) >= cutoff;
            var at = column * 4;
            if (kept)
            {
                Assert.InRange(pixels[at], (byte)(AlphaBytes[column] - 1), (byte)Math.Min(255, AlphaBytes[column] + 1));
            }
            else
            {
                Assert.Equal(new byte[] { 0, 0, 255 }, pixels[at..(at + 3)]);
            }

            Assert.InRange(pixels[pitch + at], (byte)(AlphaBytes[column] - 1),
                (byte)Math.Min(255, AlphaBytes[column] + 1));
        }
    }

    /// <summary>An unlit red draw of one alpha mode with an optional declared cutoff.</summary>
    /// <param name="mode">The shader alpha mode.</param>
    /// <param name="cutoff">The cutoff lane.</param>
    /// <param name="declared">Whether the blend cutoff bit is set.</param>
    /// <param name="baseAlpha">The material alpha multiplying the texture's.</param>
    /// <returns>The complete constants.</returns>
    private static SceneShaderConstants Constants(float mode, float cutoff, bool declared, float baseAlpha)
    {
        return new SceneShaderConstants(Matrix4x4.Identity, new Vector4(1, 0, 0, baseAlpha), Vector4.Zero,
            Vector4.Zero, new Vector4(mode, cutoff, 1, 0),
            drawBits: declared ? SceneShaderConstants.BlendAlphaCutoffBit : 0);
    }

    /// <summary>The inspection constants of instance zero for a blended draw, both faces queried.</summary>
    /// <param name="cutoff">The cutoff lane.</param>
    /// <param name="declared">Whether the blend cutoff bit is set.</param>
    /// <returns>The complete constants.</returns>
    private static SceneShaderConstants Inspection(float cutoff, bool declared)
    {
        return new SceneShaderConstants(Matrix4x4.Identity, Vector4.One, Vector4.Zero, Vector4.Zero,
            new Vector4(2, cutoff, 1, 0), specularColor: new Vector3(0, BitConverter.UInt32BitsToSingle(1), 0),
            drawBits: declared ? SceneShaderConstants.BlendAlphaCutoffBit : 0);
    }
}
