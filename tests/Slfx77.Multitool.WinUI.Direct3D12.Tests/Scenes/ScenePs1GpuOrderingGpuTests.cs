// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuGpuChecks;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuTestScenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     Draws ordered PS1 GPU documents through the route's production pipelines, constants and records, on WARP and on
///     the preferred adapter, and reads back each pixel's ordering key as its depth, bit for bit against the CPU key.
/// </summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ScenePs1GpuOrderingGpuTests
{
    /// <summary>Reports whether native calls are available.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    ///     With ordering, each pixel's depth is its top face's key: of two overlapping faces in one entry the smaller rank
    ///     covers the larger though it is drawn first, a face past the table's reach takes a far entry behind both, and the
    ///     sky's entry lies behind every face though the sky draws last. Every depth equals
    ///     <see cref="ScenePs1OrderingRule.Depth" /> of the CPU key of the face expected on top, bit for bit.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true)]
    [InlineData(false)]
    public void OrderingKeysPaintFacesInTheConsolesOrder(bool warpOnly)
    {
        var keys = PaintInOrder(warpOnly, new ScenePs1OrderingRule(Rule, 16, ScenePs1OrderingNegativeDepth.FirstEntry),
            Matrix4x4.CreateTranslation(1, 2, 3),
            [
                (8, 8, 40, 40, (255, 0, 0), 0, 0, 5), (24, 24, 56, 56, (0, 255, 0), 0, 0, 9),
                (0, 36, 64, 44, (0, 0, 255), 3062 - 3, 0, 1)
            ]);
        Assert.Equal(52u << ScenePs1OrderingRule.RankBits | 5, keys[0]);
        Assert.Equal(52u << ScenePs1OrderingRule.RankBits | 9, keys[1]);
        Assert.Equal((4096u + 405) << ScenePs1OrderingRule.RankBits | 1, keys[2]);
    }

    /// <summary>
    ///     A face's bias moves it in the table: biased by 40 raw units, a face reaching 160 (entry 40, in front) drops to
    ///     entry 50 behind an unbiased face reaching 168 (entry 42). A face behind the eye (reach -32) takes the last
    ///     entry (4095) under <see cref="ScenePs1OrderingNegativeDepth.LastEntry" />, behind both, with the sky behind
    ///     it. Every depth equals <see cref="ScenePs1OrderingRule.Depth" /> of the CPU key, bit for bit.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true)]
    [InlineData(false)]
    public void BiasAndTheLastEntryPlaceFacesAsTheConsoleDoes(bool warpOnly)
    {
        var keys = PaintInOrder(warpOnly, new ScenePs1OrderingRule(Rule, 16, ScenePs1OrderingNegativeDepth.LastEntry),
            Matrix4x4.Identity,
            [
                (8, 8, 40, 40, (255, 0, 0), 0.5f, 0, 3), (24, 24, 56, 56, (0, 255, 0), 0, 40, 2),
                (0, 36, 64, 44, (0, 0, 255), -12, 0, 1)
            ]);
        Assert.Equal(42u << ScenePs1OrderingRule.RankBits | 3, keys[0]);
        Assert.Equal(50u << ScenePs1OrderingRule.RankBits | 2, keys[1]);
        Assert.Equal(4095u << ScenePs1OrderingRule.RankBits | 1, keys[2]);
    }

    /// <summary>
    ///     Draws ordered quads (each face's record corners at its own placed z, its bias and rank) and then a full-screen
    ///     sky, from the eye (0, 0, -10) looking along +Z, and asserts every pixel: the first listed face covering it is
    ///     on top, its depth is the CPU key's depth bit for bit, and an uncovered pixel holds the sky's background key.
    /// </summary>
    /// <returns>The CPU key of each face.</returns>
    private static uint[] PaintInOrder(bool warpOnly, ScenePs1OrderingRule rule, Matrix4x4 world,
        (int Left, int Top, int Right, int Bottom, (byte R, byte G, byte B) Packet, float CornerZ, int Bias, int Rank)[]
            faces)
    {
        var eye = new Vector3(0, 0, -10);
        var forward = Vector3.UnitZ;
        var corners = new List<Corner>();
        var records = new List<float>();
        foreach (var face in faces)
        {
            var quad = PixelQuad(Size, Size, face.Left, face.Top, face.Right, face.Bottom, 0.5f);
            corners.AddRange(quad.Select(corner =>
                new Corner(corner.Position - world.Translation, corner.TexCoord, face.Packet, false, false)));
            var faceCorners = quad.SelectMany(corner => (float[])[corner.Position.X, corner.Position.Y, face.CornerZ])
                .ToArray();
            records.AddRange(faceCorners);
            records.AddRange(faceCorners);
        }

        var ordering = new ScenePs1Ordering(rule, records,
            faces.SelectMany(static face => (int[])[face.Bias, face.Bias]),
            faces.SelectMany(static face => (int[])[face.Rank, face.Rank]));
        var level = Primitive(0, corners, QuadIndices(faces.Length), ordering);
        var skyQuad = PixelQuad(Size, Size, 0, 0, Size, Size, 0.5f);
        var sky = Primitive(0, [.. skyQuad.Select(static corner =>
                new Corner(corner.Position, corner.TexCoord, (128, 128, 128), false, false))], QuadIndices(1),
            new ScenePs1Ordering(rule, new float[24], [0, 0], [0, 0]));
        var document = Document(
            [Material("ordered", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true), null)], [],
            [new SceneMesh("level", [level]), new SceneMesh("sky", [sky])],
            [
                new SceneNode("level", world, meshIndex: 0),
                new SceneNode("sky", Matrix4x4.Identity, meshIndex: 1, presentation: new SceneNodePresentation(true))
            ]);
        // The sky draws last, so its entry, not the draw order, keeps it behind.
        var (color, depth) = Render(warpOnly, document, (draw, plan) =>
        {
            Assert.True(plan.HasSky);
            draw.Draw(0, 0, 0, Matrix4x4.Identity,
                [.. level.Vertices.Select(vertex => Vector3.Transform(vertex.Position, world))], world, eye, forward);
            draw.Draw(1, 0, 1, Matrix4x4.Identity, [.. sky.Vertices.Select(static vertex => vertex.Position)],
                Matrix4x4.Identity, eye, forward);
        });

        var keys = Enumerable.Range(0, faces.Length)
            .Select(face => ordering.Key(face * 2, world, false, eye, forward)).ToArray();
        var skyKey = sky.Ps1Ordering!.Key(0, Matrix4x4.Identity, true, eye, forward);
        Assert.Equal((uint)rule.BackgroundEntry << ScenePs1OrderingRule.RankBits, skyKey);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var top = Array.FindIndex(faces, face =>
                    x >= face.Left && x < face.Right && y >= face.Top && y < face.Bottom);
                var expectedDepth = ScenePs1OrderingRule.Depth(top < 0 ? skyKey : keys[top]);
                Assert.True(BitConverter.SingleToUInt32Bits(expectedDepth) ==
                            BitConverter.SingleToUInt32Bits(depth[y * Size + x]),
                    $"Pixel ({x}, {y}) holds depth {depth[y * Size + x]}, not {expectedDepth} (face {top}).");
                AssertPixel(warpOnly,
                    top < 0
                        ? ((byte)132, (byte)132, (byte)132, (byte)255)
                        : (faces[top].Packet.B, faces[top].Packet.G, faces[top].Packet.R, (byte)255), color, x, y);
            }
        }

        return keys;
    }
}
