// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Pixel baselines on WARP for the existing palette-light pipeline with and without a depth scale.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ScenePaletteLightDrawBaselineTests
{
    private const string NonLensSha256 = "6dd3b7b0ce68b15429c6df40c4a8e3348b28c8109b8afcccc2928fc4a27ca2a8";
    private const string LensedSha256 = "491bb182532c0a1f743ef3f465f1701255b76b10176f19194db2b252359c514b";
    private const int Width = 61;
    private const int Height = 49;

    /// <summary>Reports whether the Windows WARP and shader compiler APIs can be used.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Both SHA-256 literals cover the complete packed, top-down BGRA8 color image.</summary>
    [Fact(Skip = "This pixel baseline requires Windows WARP and D3DCompiler.", SkipUnless = nameof(IsWindows))]
    public void WarpColorsMatchTheNonLensAndLensedBaselines()
    {
        var plain = DrawBaseline(false);
        var lensed = DrawBaseline(true);

        AssertTextured(plain);
        AssertTextured(lensed);
        // At the right edge (world x=1.25, depth=2.5), projection alone gives x=42.75.
        // The active lens gives x=30.5+4+1.25*(13-2.5)=47.625. This pixel is inside just the lensed card.
        const int edgeAlpha = (24 * Width + 45) * 4 + 3;
        Assert.Equal((byte)0, plain[edgeAlpha]);
        Assert.Equal(byte.MaxValue, lensed[edgeAlpha]);

        var nonLensHash = Convert.ToHexStringLower(SHA256.HashData(plain));
        var lensedHash = Convert.ToHexStringLower(SHA256.HashData(lensed));
        Assert.True(nonLensHash == NonLensSha256 && lensedHash == LensedSha256,
            $"WARP {Width}x{Height} top-down BGRA8 SHA-256{Environment.NewLine}" +
            $"NonLensSha256 = {nonLensHash}{Environment.NewLine}LensedSha256 = {lensedHash}");
    }

    // The lens control tests also draw this exact card, whose default frames have package 1 literals.
    internal static byte[] DrawBaseline(bool useDepthScale, float fade = 0f, Vector3 ahead = default)
    {
        var (png, image, digest) = Png(8, 8, static (x, y) => (29 * x + 47 * y + 17) & 255);
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)]),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"));
        var environment = FixtureEnvironment([], [image]);
        var depthScale = new ScenePaletteLightDepthScale(strength: 1, referenceFocal: Height / 2f, clearance: 0,
            horizontalAlpha: 13, horizontalBeta: 1, verticalAlpha: 9, verticalBeta: 0.5f,
            endDepth: 6, nearDepth: 0.5f, shiftX: 4, shiftY: 2, up: Vector3.UnitY, rule: "fixture.draw-baseline");
        var lensedEnvironment = new ScenePaletteLightEnvironment(EnvironmentId, environment.EngineFromWorld,
            environment.States, environment.Tables, environment.Palettes, images: [image], depthScale: depthScale);

        var front = Quad(0);
        var card = new ScenePrimitive("sloped card", front.Vertices.Select(static vertex => vertex with
        {
            Position = new Vector3(vertex.Position.X * 1.25f, vertex.Position.Y, vertex.Position.X * 0.5f)
        }), front.Indices, 0);
        var eye = new Vector3(0, 0, 3);
        var view = Matrix4x4.CreateLookAt(eye, Vector3.Zero, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 2f, (float)Width / Height, 0.1f, 20f);
        var camera = new ScenePaletteLightGpuDraw.Camera(view * projection, eye, -Vector3.UnitZ, Perspective: true);
        return ScenePaletteLightGpuDraw.Draw(true, png, program, useDepthScale ? lensedEnvironment : environment,
            card, camera, Width, Height, 1, fade, ahead);
    }

    private static void AssertTextured(byte[] frame)
    {
        Assert.Equal(Width * Height * 4, frame.Length);
        var levels = new HashSet<byte>();
        for (var i = 0; i < frame.Length; i += 4)
        {
            if (frame[i + 3] == byte.MaxValue)
            {
                levels.Add(frame[i]);
            }
        }

        Assert.True(levels.Count >= 8, $"Expected the patterned card to render, got {levels.Count} gray levels.");
    }
}
