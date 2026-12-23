// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuGpuChecks;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuTestScenes;
using Color4 = Vortice.Mathematics.Color4;
using Reference = Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuReference;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     Draws planned PS1 GPU documents through the route's production pipelines, steps and constants, on WARP and on
///     the preferred adapter, and compares the pixels with the CPU reference of the same arithmetic; the ordered
///     readbacks are <see cref="ScenePs1GpuOrderingGpuTests" />.
/// </summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ScenePs1GpuGpuTests
{
    /// <summary>Reports whether native calls are available.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    ///     A receding textured quad reads back the reference pixel for pixel: perspective-correct texel addresses (v3,
    ///     sRGB target) or affine ones (v4, display target), 5-bit texels modulated by the packet colour, and the dither
    ///     pattern. Pixels within a hair of a triangle or texel edge are left out; the two interpolations differ in many
    ///     of the compared pixels, so each reference is checked against the right one.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    /// <param name="perspective">Whether the expected interpolation is perspective-correct.</param>
    /// <param name="overrideAffine">Force perspective sampling on an affine program using the viewer.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, true, true)]
    public void TexelAddressesFollowTheProgram(bool warpOnly, bool perspective, bool overrideAffine)
    {
        var image = Png(4, 4, static (x, y) =>
            new ScenePaletteEntry(Expand5(x * 8 + 3), Expand5(y * 8 + 5), Expand5((x + y) * 3 + 1), 255));
        var viewer = overrideAffine ? new ScenePs1GpuViewerSettings() : null;
        viewer?.SetOriginalHardware(warpedTextures: false, reducedColors: true);
        var program = Program(perspective && !overrideAffine
            ? SceneTextureCoordinateInterpolation.PerspectiveCorrect
            : SceneTextureCoordinateInterpolation.ScreenLinear, true, !perspective);
        // Corners in NDC with their clip w; the view maps (x, y, z) to clip (x, y, z - 0.5, z).
        (Vector2 Ndc, float W, Vector2 Uv)[] corners =
        [
            (new Vector2(-0.9f, -0.9f), 1, new Vector2(0, 1)), (new Vector2(0.9f, -0.9f), 3, new Vector2(1, 1)),
            (new Vector2(0.9f, 0.9f), 3, new Vector2(1, 0)), (new Vector2(-0.9f, 0.9f), 1, new Vector2(0, 0))
        ];
        var primitive = Primitive(0, [.. corners.Select(static corner => new Corner(
            new Vector3(corner.Ndc * corner.W, corner.W), corner.Uv, (128, 128, 128), true, false))], QuadIndices(1));
        var document = Document([Material("receding", program, 0)], [image], [new SceneMesh("quad", [primitive])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var view = Matrix4x4.Identity;
        view.M33 = 1;
        view.M43 = -0.5f;
        view.M34 = 1;
        view.M44 = 0;
        var (color, _) = Render(warpOnly, document, (draw, _) =>
            draw.Draw(0, 0, 0, view, [.. primitive.Vertices.Select(static vertex => vertex.Position)]), viewer: viewer);

        var texels = Texels(image);
        var compared = 0;
        var differing = 0;
        var background = Pixel(color, 0, 0);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var sample = Sample(corners, x, y, perspective);
                if (sample is null)
                {
                    continue;
                }

                if (sample.Value.Outside)
                {
                    Assert.Equal(background, Pixel(color, x, y));
                    continue;
                }

                var other = Sample(corners, x, y, !perspective);
                var (tx, ty) = sample.Value.Texel;
                var texel = texels[ty * 4 + tx];
                var expected = Expected(texel, x, y);
                AssertPixel(warpOnly, expected, color, x, y);
                compared++;
                if (other is { Outside: false } && other.Value.Texel != sample.Value.Texel)
                {
                    differing++;
                }
            }
        }

        Assert.InRange(compared, 2000, Size * Size);
        Assert.InRange(differing, 100, compared);
        return;

        static (byte, byte, byte, byte) Expected(ScenePaletteEntry texel, int x, int y)
        {
            return (Reference.Byte5(Reference.Channel(true, false, true, texel.B, 128, x, y)),
                Reference.Byte5(Reference.Channel(true, false, true, texel.G, 128, x, y)),
                Reference.Byte5(Reference.Channel(true, false, true, texel.R, 128, x, y)), 255);
        }
    }

    /// <summary>The viewer retains fractional modulation and skips dither on both kinds of packet.</summary>
    /// <param name="warpOnly">Whether to use WARP.</param>
    /// <param name="textured">Whether the draw modulates a five-bit texel.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void ViewerStartsWithFullColor(bool warpOnly, bool textured)
    {
        var image = Png(1, 1, static (_, _) => new ScenePaletteEntry(Expand5(19), Expand5(13), Expand5(31), 255));
        var primitive = Primitive(0, [.. PixelQuad(Size, Size, 0, 0, Size, Size, 0.5f).Select(corner =>
            new Corner(corner.Position, corner.TexCoord, (131, 61, 203), textured, true))], QuadIndices(1));
        var program = Program(SceneTextureCoordinateInterpolation.ScreenLinear, true, true);
        var document = Document([Material("full color", program, textured ? 0 : null)], textured ? [image] : [],
            [new SceneMesh("quad", [primitive])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var (color, _) = Render(warpOnly, document, (draw, _) =>
            draw.Draw(0, 0, 0, Matrix4x4.Identity, [.. primitive.Vertices.Select(static vertex => vertex.Position)]),
            viewer: new ScenePs1GpuViewerSettings());
        var expected = (Channel(31, 203), Channel(13, 61), Channel(19, 131), (byte)255);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                AssertPixel(warpOnly, expected, color, x, y);
            }
        }

        byte Channel(int texel, int packet) => Reference.Unorm((textured ? texel * packet / 16.0 : packet) / 248.0);
    }

    /// <summary>
    ///     An untextured Gouraud quad dithers by the 4x4 matrix at every pixel; a flat one beside it does not, and a
    ///     program without the dither bit dithers neither.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    /// <param name="dither">The program's dither bit.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void GouraudPacketsDitherByTheMatrix(bool warpOnly, bool dither)
    {
        (byte, byte, byte) packet = (130, 60, 203);
        var gouraud = PixelQuad(Size, Size, 0, 0, Size / 2, Size, 0.5f);
        var flat = PixelQuad(Size, Size, Size / 2, 0, Size, Size, 0.5f);
        var primitive = Primitive(0,
        [
            .. gouraud.Select(corner => new Corner(corner.Position, corner.TexCoord, packet, false, true)),
            .. flat.Select(corner => new Corner(corner.Position, corner.TexCoord, packet, false, false))
        ], QuadIndices(2));
        var document = Document(
            [Material("packets", Program(SceneTextureCoordinateInterpolation.ScreenLinear, dither, true), null)], [],
            [new SceneMesh("quads", [primitive])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var (color, _) = Render(warpOnly, document, (draw, _) =>
            draw.Draw(0, 0, 0, Matrix4x4.Identity, [.. primitive.Vertices.Select(static vertex => vertex.Position)]));
        var varied = new HashSet<(byte, byte, byte, byte)>();
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var shaded = x < Size / 2;
                var expected = (Byte(packet.Item3), Byte(packet.Item2), Byte(packet.Item1), (byte)255);
                AssertPixel(warpOnly, expected, color, x, y);
                if (shaded)
                {
                    varied.Add(expected);
                }

                continue;

                byte Byte(byte value)
                {
                    return Reference.Byte5(Reference.Channel(false, shaded, dither, 0, value, x, y));
                }
            }
        }

        Assert.Equal(dither, varied.Count > 1);
    }

    /// <summary>
    ///     An untextured quad blends over a known background by each of the four rates on display values: average through
    ///     half alpha, add, subtract the front from the back, add a quarter of the front; the alpha stays opaque.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    /// <param name="rate">The rate.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true, ScenePs1GpuBlendRate.Average)]
    [InlineData(true, ScenePs1GpuBlendRate.Add)]
    [InlineData(true, ScenePs1GpuBlendRate.Subtract)]
    [InlineData(true, ScenePs1GpuBlendRate.AddQuarter)]
    [InlineData(false, ScenePs1GpuBlendRate.Average)]
    [InlineData(false, ScenePs1GpuBlendRate.Add)]
    [InlineData(false, ScenePs1GpuBlendRate.Subtract)]
    [InlineData(false, ScenePs1GpuBlendRate.AddQuarter)]
    public void EachRateBlendsOverTheBackground(bool warpOnly, ScenePs1GpuBlendRate rate)
    {
        (byte R, byte G, byte B) front = (200, 100, 40);
        (byte R, byte G, byte B) back = (100, 150, 60);
        var quad = PixelQuad(Size, Size, 16, 16, 48, 48, 0.5f);
        var primitive = Primitive(0, [.. quad.Select(corner =>
            new Corner(corner.Position, corner.TexCoord, (front.R, front.G, front.B), false, false))], QuadIndices(1));
        var document = Document(
            [Material("blended", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true, rate), null)],
            [], [new SceneMesh("quad", [primitive])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var (color, _) = Render(warpOnly, document,
            (draw, _) => draw.Draw(0, 0, 0, Matrix4x4.Identity,
                [.. primitive.Vertices.Select(static vertex => vertex.Position)]),
            new Color4(back.R / 255f, back.G / 255f, back.B / 255f, 1));
        var expected = (Reference.Blend((int)rate, front.B / 8, back.B), Reference.Blend((int)rate, front.G / 8, back.G),
            Reference.Blend((int)rate, front.R / 8, back.R), (byte)255);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var inside = x is >= 16 and < 48 && y is >= 16 and < 48;
                AssertPixel(warpOnly, inside ? expected : (back.B, back.G, back.R, (byte)255), color, x, y);
            }
        }
    }

    /// <summary>
    ///     A semi-transparent textured surface draws twice: its solid texels (alpha 253) opaque, its STP texels (254)
    ///     averaged over the background, and its transparent texels (0) not at all.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true)]
    [InlineData(false)]
    public void SolidTexelsDrawSolidAndStpTexelsBlend(bool warpOnly)
    {
        ScenePaletteEntry[] row =
        [
            new(Expand5(28), Expand5(4), Expand5(12), 253), new(Expand5(20), Expand5(30), Expand5(2), 254),
            new(Expand5(31), Expand5(31), Expand5(31), 0), new(Expand5(6), Expand5(14), Expand5(26), 254)
        ];
        var image = Png(4, 1, (x, _) => row[x]);
        var quad = PixelQuad(Size, Size, 0, 0, Size, Size, 0.5f);
        var primitive = Primitive(0,
            [.. quad.Select(static corner => new Corner(corner.Position, corner.TexCoord, (128, 128, 128), true, false))],
            QuadIndices(1));
        var program = Program(SceneTextureCoordinateInterpolation.ScreenLinear, true, true,
            ScenePs1GpuBlendRate.Average);
        var document = Document([Material("stp", program, 0, SceneAlphaMode.Mask)], [image],
            [new SceneMesh("quad", [primitive])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        (byte R, byte G, byte B) back = (40, 80, 160);
        var (color, _) = Render(warpOnly, document,
            (draw, _) => draw.Draw(0, 0, 0, Matrix4x4.Identity,
                [.. primitive.Vertices.Select(static vertex => vertex.Position)]),
            new Color4(back.R / 255f, back.G / 255f, back.B / 255f, 1));
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var texel = row[x / 16];
                (byte, byte, byte, byte) expected = texel.A switch
                {
                    253 => (Solid(texel.B), Solid(texel.G), Solid(texel.R), 255),
                    254 => (Blended(texel.B, back.B), Blended(texel.G, back.G), Blended(texel.R, back.R), 255),
                    _ => (back.B, back.G, back.R, 255)
                };
                AssertPixel(warpOnly, expected, color, x, y);

                continue;

                byte Solid(byte value)
                {
                    return Reference.Byte5(Reference.Channel(true, false, true, value, 128, x, y));
                }

                byte Blended(byte value, byte behind)
                {
                    return Reference.Blend(0, Reference.Channel(true, false, true, value, 128, x, y), behind);
                }
            }
        }
    }

    /// <summary>A skinned triangle draws where Shared's pose puts it, not where its authored vertices lie.</summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true)]
    [InlineData(false)]
    public void PosedSkinnedTriangleDrawsWhereThePosePutsIt(bool warpOnly)
    {
        var token = TestContext.Current.CancellationToken;
        Corner[] corners =
        [
            new(new Vector3(-0.3f, -0.2f, 0.5f), Vector2.Zero, (255, 0, 0), false, false),
            new(new Vector3(0.1f, -0.2f, 0.5f), Vector2.Zero, (255, 0, 0), false, false),
            new(new Vector3(-0.1f, 0.2f, 0.5f), Vector2.Zero, (255, 0, 0), false, false)
        ];
        var primitive = Primitive(0, corners, [0, 1, 2],
            skin: new SceneSkinInfluences(1, [0, 0, 0], [1f, 1f, 1f]));
        var document = Document(
            [Material("skin", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true), null)], [],
            [new SceneMesh("skin", [primitive])],
            [
                new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("joint", Matrix4x4.CreateTranslation(0.5f, 0.25f, 0))
            ], [new SceneSkin("skin", [1], [Matrix4x4.Identity])]);
        // As a scene input with a draw route evaluates it: source materials and vertex attribute streams kept.
        var evaluator = ScenePoseEvaluator.CreateRetainingSourceGeometry(document, false, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var instance = Enumerable.Range(0, pose.Instances.Count).Single(index => pose.Instances[index].NodeIndex == 0);
        var posed = pose.GetWorldPositions(instance).ToArray();
        Assert.Equal(new Vector3(0.2f, 0.05f, 0.5f), posed[0], new Vector3Comparer(1e-6f));
        var (color, _) = Render(warpOnly, document, (draw, _) => draw.Draw(0, 0, 0, Matrix4x4.Identity, posed));
        // The posed centroid (0.4, 0.183) and the authored one (-0.1, -0.067) in pixels.
        Assert.Equal(((byte)0, (byte)0, (byte)255, (byte)255), Pixel(color, 44, 26));
        Assert.Equal(((byte)0, (byte)0, (byte)0, (byte)255), Pixel(color, 28, 34));
    }

    /// <summary>Decodes the fixture's image back to its texels.</summary>
    private static ScenePaletteEntry[] Texels(byte[] png)
    {
        using var stream = new MemoryStream(png, false);
        var decoded = Slfx77.Multitool.Media.Images.ImageFrameDecoder.Decode(stream, 1 << 20, 1024,
            TestContext.Current.CancellationToken);
        var pixels = decoded.Pixels.Span;
        var texels = new ScenePaletteEntry[decoded.Width * decoded.Height];
        for (var index = 0; index < texels.Length; index++)
        {
            texels[index] = new ScenePaletteEntry(pixels[index * 4], pixels[index * 4 + 1], pixels[index * 4 + 2],
                pixels[index * 4 + 3]);
        }

        return texels;
    }

    /// <summary>
    ///     Samples the receding quad at a pixel centre: outside (clear of every edge), inside with its 4x4 texel, or null
    ///     within a hair of a triangle edge or a texel edge.
    /// </summary>
    private static (bool Outside, (int X, int Y) Texel)? Sample((Vector2 Ndc, float W, Vector2 Uv)[] corners, int x,
        int y, bool perspective)
    {
        var point = new Vector2((x + 0.5f) / (Size / 2f) - 1, 1 - (y + 0.5f) / (Size / 2f));
        var near = false;
        foreach (var triangle in (int[][])[[0, 1, 2], [0, 2, 3]])
        {
            var a = corners[triangle[0]];
            var b = corners[triangle[1]];
            var c = corners[triangle[2]];
            var area = Cross(b.Ndc - a.Ndc, c.Ndc - a.Ndc);
            double[] weights =
            [
                Cross(b.Ndc - point, c.Ndc - point) / area, Cross(c.Ndc - point, a.Ndc - point) / area,
                Cross(a.Ndc - point, b.Ndc - point) / area
            ];
            // About a hundredth of a pixel, for the smallest edge's length.
            const double hair = 0.01 / (Size / 2.0) / 2.0;
            if (weights.Any(weight => weight < -hair))
            {
                continue;
            }

            if (weights.Any(weight => weight < hair))
            {
                near = true;
                continue;
            }

            double u = 0, v = 0, divisor = 0;
            for (var corner = 0; corner < 3; corner++)
            {
                var source = corners[triangle[corner]];
                var scale = perspective ? weights[corner] / source.W : weights[corner];
                u += scale * source.Uv.X;
                v += scale * source.Uv.Y;
                divisor += scale;
            }

            u = u / divisor * 4;
            v = v / divisor * 4;
            if (Math.Abs(u - Math.Round(u)) < 2e-3 || Math.Abs(v - Math.Round(v)) < 2e-3)
            {
                return null;
            }

            return (false, ((int)Math.Floor(u) & 3, (int)Math.Floor(v) & 3));
        }

        return near ? null : (true, default);

        static double Cross(Vector2 left, Vector2 right)
        {
            return (double)left.X * right.Y - (double)left.Y * right.X;
        }
    }

    /// <summary>Compares vectors within a tolerance.</summary>
    private sealed class Vector3Comparer(float tolerance) : IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 x, Vector3 y)
        {
            return Vector3.Distance(x, y) <= tolerance;
        }

        public int GetHashCode(Vector3 obj)
        {
            return 0;
        }
    }
}
