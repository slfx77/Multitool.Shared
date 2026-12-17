// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.Mathematics;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1CornerTestScenes;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuTestScenes;
using Reference = Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuDisplayReference;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     Readbacks of the PS1 GPU route's display program (revision-6 surfaces) against its CPU twin
///     (<see cref="ScenePs1GpuDisplayReference" />), on WARP and on the preferred adapter.
/// </summary>
/// <remarks>
///     One document of three quads, drawn twice side by side from two frame slots: a textured Mask quad whose texels lie
///     above and below the cutoff, an oblique untextured quad with four linear corner colours, and a quad a corner source
///     recolours each frame. The Mask and recoloured quads are designed so every stored byte is a whole product, half a
///     byte from any rounding boundary: they are exact on WARP and within one on hardware, the float-to-sRGB tolerance
///     Direct3D grants it. The oblique quad's bytes depend on the rasterizer's interpolation, which the twin does not
///     reproduce bit for bit, so they are compared within one on both adapters.
/// </remarks>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ScenePs1GpuDisplayGpuTests
{
    private const string WindowsReason = "The PS1 GPU route requires Windows D3D12 and D3DCompiler.";
    private const int Size = 64;
    private const int Frames = 2;

    /// <summary>The Mask quad's display colour, whose products with the texels below are whole bytes (4/5 of them).</summary>
    private const int MaskLevel = 204;

    /// <summary>The 2x2 texels: the top row at or above the cutoff (alpha 255, 128), the bottom row below it (127, 0).</summary>
    private static readonly ScenePaletteEntry[] Texels =
    [
        new(255, 125, 50, 255), new(100, 200, 25, 128),
        new(75, 150, 225, 127), new(5, 245, 180, 0)
    ];

    /// <summary>The oblique quad's corners in NDC with their clip w, top-left, top-right, bottom-right, bottom-left.</summary>
    private static readonly (Vector2 Ndc, float W)[] Oblique =
    [
        (new Vector2(-0.9f, -0.05f), 1), (new Vector2(0.9f, -0.05f), 4), (new Vector2(0.9f, -0.95f), 4),
        (new Vector2(-0.9f, -0.95f), 1)
    ];

    /// <summary>The oblique quad's linear corner colours, in corner order.</summary>
    private static readonly Vector4[] ObliqueColors =
    [
        new(1f, 0f, 0.2f, 1f), new(0f, 1f, 0.9f, 1f), new(0.05f, 0.3f, 0f, 1f), new(0.6f, 0.05f, 1f, 1f)
    ];

    /// <summary>The display bytes the corner source writes, as linear colours, in each frame.</summary>
    private static readonly (byte R, byte G, byte B)[] FrameLevels = [(160, 90, 40), (40, 200, 120)];

    /// <summary>Reports whether native calls are available.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>The view that maps (x, y, z) to clip (x, y, z - 0.5, z): z is the corner's clip w.</summary>
    private static Matrix4x4 Receding => new(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 1, 0, 0, -0.5f, 0);

    /// <summary>
    ///     The three quads read back as the twin says: texels above the cutoff multiplied by the display colour and below
    ///     it not drawn; corner colours interpolated perspective-correct in display values, which differ from the affine
    ///     interpolation in most compared pixels; and the corner source's colour in place of COLOR_0, a new one each frame.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true)]
    [InlineData(false)]
    public void DisplaySurfacesDrawAsTheTwinSays(bool warpOnly)
    {
        var document = Fixture();
        var pose = Rest(document);
        var source = new TestSource([new ScenePs1CornerTarget(0, 2, ScenePs1CornerChannels.Color)],
            static (in ScenePs1CornerFrame frame) =>
            {
                var level = FrameLevels[(int)Math.Round(frame.PresentationTimeSeconds * 60)];
                var color = new Vector4(Reference.ToLinear(level.R / 255f), Reference.ToLinear(level.G / 255f),
                    Reference.ToLinear(level.B / 255f), 1f);
                for (var index = 0; index < frame.Corners.Length; index++)
                {
                    frame.Corners[index].Color = color;
                }

                return true;
            });
        var plan = ScenePs1GpuRoutePlan.Create(document, source, ScenePs1GpuRouteOptions.Default);
        Assert.Equal(ScenePs1GpuSurfaceKind.Display, plan.Kind);
        Assert.Equal(NativeSceneColorDomain.LinearLightSrgb, plan.ColorDomain);
        using var draw = new ScenePs1GpuDraw(warpOnly, plan, Size * Frames, Size, new Color4(0, 0, 0, 1));
        using var streams = new ScenePs1CornerStreams(draw.Device, document, source, plan.CornerTargets, Frames);
        var primitives = document.Meshes[0].Primitives;
        for (var frame = 0; frame < Frames; frame++)
        {
            draw.Viewport(frame * Size, 0, Size, Size);
            streams.BeginFrame(frame);
            draw.Draw(0, 0, 0, Matrix4x4.Identity, Posed(primitives[0]));
            draw.Draw(0, 1, 0, Receding, Posed(primitives[1]));
            var stream = streams.Stage(Placement(pose, 2, 0, 0, 2, frame / 60.0, Matrix4x4.Identity));
            draw.Draw(0, 2, 0, Matrix4x4.Identity, Posed(primitives[2]), corners: ScenePs1CornerChannels.Color,
                cornerStream: stream!.Value);
            streams.OnSubmissionOutcome(Core.Lifetime.SubmissionOutcome.Submitted);
        }

        var (color, _) = draw.Read();
        for (var frame = 0; frame < Frames; frame++)
        {
            CheckFrame(warpOnly, color, frame);
        }

        Assert.Equal(new ScenePs1CornerStatistics(Frames, Frames, Frames * 4, 0, 0), streams.Statistics);
        Assert.Equal(Frames, source.Calls.Count);
    }

    /// <summary>Replays two samples from the Neversoft v6 hardware capture through Shared's WARP display route.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void DisplaySurfacesMatchNeversoftCaptureSamplesOnWarp()
    {
        const int captureSize = 256;
        const int pulsedPrimitive = 2;
        var maskLevel = Reference.ToLinear(MaskLevel / 255f);
        var maskColor = new Vector4(maskLevel, maskLevel, maskLevel, 1f);
        var retainedColor = new Vector4(0.9f, 0.9f, 0.2f, 1f);
        ScenePrimitive[] quads =
        [
            DisplayQuad(0,
                [(new(-2.6f, 2.4f, 0), new(0, 0)), (new(-0.4f, 2.4f, 0), new(1, 0)),
                    (new(-0.4f, 0.2f, 0), new(1, 1)), (new(-2.6f, 0.2f, 0), new(0, 1))],
                [maskColor, maskColor, maskColor, maskColor]),
            DisplayQuad(1,
                [(new(-2.6f, -0.4f, 1.5f), Vector2.Zero), (new(2.6f, -0.4f, 1.5f), Vector2.Zero),
                    (new(2.6f, -2.6f, -8f), Vector2.Zero), (new(-2.6f, -2.6f, -8f), Vector2.Zero)],
                ObliqueColors),
            DisplayQuad(1,
                [(new(0.4f, 2.4f, 0), Vector2.Zero), (new(2.6f, 2.4f, 0), Vector2.Zero),
                    (new(2.6f, 0.2f, 0), Vector2.Zero), (new(0.4f, 0.2f, 0), Vector2.Zero)],
                [new(0.5f, 0.5f, 0.5f, 1f), new(0.2f, 0.6f, 0.9f, 1f), new(0.7f, 0.1f, 0.4f, 1f), retainedColor])
        ];
        var document = new ModelDocument("fixture", "Neversoft display capture",
            [new SceneDefinition("main", [0])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("quads", quads)],
            [
                Material("mask", ScenePs1GpuProgram.CreateDisplay(Rule), 0, SceneAlphaMode.Mask),
                Material("flat", ScenePs1GpuProgram.CreateDisplay(Rule), null)
            ],
            [new SceneImage("texels", Png(2, 2, static (x, y) => Texels[y * 2 + x]))],
            [new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge, SceneTextureFilter.Linear,
                SceneTextureFilter.Linear)]);
        var view = new Matrix4x4(1.7320509f, 0, 0, 0, 0, 1.7320509f, 0, 0, 0, 0, -1.001001f, -1, 0, 0, 5.905906f, 6);
        // Pulse inputs are the two sampled Neversoft CPU corner colours in display space.
        var source = new TestSource([new ScenePs1CornerTarget(0, pulsedPrimitive, ScenePs1CornerChannels.Color)],
            (in ScenePs1CornerFrame frame) =>
            {
                var initial = frame.PresentationTimeSeconds == 0;
                var first = initial ? FromDisplay(243.445f, 123.555f, 89.044f) : FromDisplay(196.161f, 136.216f, 169.177f);
                var gray = initial ? 152.701f : 88.764f;
                frame.Corners[0].Color = first;
                frame.Corners[1].Color = first;
                frame.Corners[2].Color = FromDisplay(gray, gray, gray);
                frame.Corners[3].Color = retainedColor;
                return true;
            });
        var plan = ScenePs1GpuRoutePlan.Create(document, source, ScenePs1GpuRouteOptions.Default);
        Assert.Equal(ScenePs1GpuSurfaceKind.Display, plan.Kind);
        var pose = Rest(document);
        var sampler = SceneDisplaySampler.Create(document.Samplers[0], NativeSceneDisplayFiltering.Declared);
        using var draw = new ScenePs1GpuDraw(true, plan, captureSize * Frames, captureSize, new Color4(0, 0, 0, 1),
            sampler);
        using var streams = new ScenePs1CornerStreams(draw.Device, document, source, plan.CornerTargets, Frames);
        for (var slot = 0; slot < Frames; slot++)
        {
            draw.Viewport(slot * captureSize, 0, captureSize, captureSize);
            streams.BeginFrame(slot);
            draw.Draw(0, 0, 0, view, Posed(quads[0]));
            draw.Draw(0, 1, 0, view, Posed(quads[1]));
            var time = slot == 0 ? 0 : 55 / 60.0;
            var stream = streams.Stage(Placement(pose, pulsedPrimitive, 0, 0, pulsedPrimitive, time, view));
            draw.Draw(0, pulsedPrimitive, 0, view, Posed(quads[pulsedPrimitive]),
                corners: ScenePs1CornerChannels.Color, cornerStream: stream!.Value);
            streams.OnSubmissionOutcome(Core.Lifetime.SubmissionOutcome.Submitted);
        }

        var (pixels, _) = draw.Read();
        for (var slot = 0; slot < Frames; slot++)
        {
            Check(slot, 60, 60, 176, 113, 39);
            Assert.Equal(((byte)0, (byte)0, (byte)0, (byte)255),
                Pixel(pixels, captureSize * Frames, slot * captureSize + 100, 60));
            Check(slot, 128, 150, 130, 123, 173);
        }

        Check(0, 160, 60, 224, 135, 104);
        Check(0, 200, 60, 220, 131, 106);
        Check(0, 160, 100, 224, 194, 121);
        Check(0, 200, 100, 179, 149, 136);
        Check(1, 160, 60, 175, 130, 150);
        Check(1, 200, 60, 168, 124, 148);
        Check(1, 160, 100, 198, 183, 127);
        Check(1, 200, 100, 122, 107, 110);

        void Check(int slot, int x, int y, byte red, byte green, byte blue)
        {
            var column = slot * captureSize + x;
            AssertNear((blue, green, red, 255), Pixel(pixels, captureSize * Frames, column, y), column, y);
        }

        static Vector4 FromDisplay(float red, float green, float blue)
        {
            return new Vector4(Reference.ToLinear(red / 255f), Reference.ToLinear(green / 255f),
                Reference.ToLinear(blue / 255f), 1);
        }
    }

    /// <summary>Checks one frame's rectangle: each quad's interior, and the background clear of every quad.</summary>
    private static void CheckFrame(bool warpOnly, byte[] color, int frame)
    {
        Vector2[] mask = [new(4, 4), new(28, 4), new(28, 28), new(4, 28)];
        Vector2[] recoloured = [new(36, 4), new(60, 4), new(60, 28), new(36, 28)];
        Vector2[] oblique =
        [
            .. Oblique.Select(static corner => (corner.Ndc * new Vector2(1, -1) + Vector2.One) * (Size / 2f))
        ];
        var display = Reference.ToDisplay(Reference.ToLinear(MaskLevel / 255f));
        var level = FrameLevels[frame];
        var recolour = (Designed(level.B), Designed(level.G), Designed(level.R), (byte)255);
        int drawn = 0, clipped = 0, recolouredPixels = 0, compared = 0, differing = 0;
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var pixel = Pixel(color, Size * Frames, frame * Size + x, y);
                var inMask = Coverage(mask, x, y);
                var inRecoloured = Coverage(recoloured, x, y);
                var inOblique = Coverage(oblique, x, y);
                if (inMask is null || inRecoloured is null || inOblique is null)
                {
                    continue;
                }

                if (inMask.Value)
                {
                    // Nearest texel of the 24-pixel quad; texel edges fall on pixel edges 16, half a pixel from any centre.
                    var texel = Texels[(y < 16 ? 0 : 2) + (x < 16 ? 0 : 1)];
                    if (texel.A < 128)
                    {
                        // Below the cutoff: clipped, so the clear colour is untouched on every adapter.
                        Assert.Equal(((byte)0, (byte)0, (byte)0, (byte)255), pixel);
                        clipped++;
                        continue;
                    }

                    var expected = (Reference.Stored(texel.B / 255f, display),
                        Reference.Stored(texel.G / 255f, display), Reference.Stored(texel.R / 255f, display), (byte)255);
                    Assert.Equal(((byte)(texel.B * 4 / 5), (byte)(texel.G * 4 / 5), (byte)(texel.R * 4 / 5), (byte)255),
                        expected);
                    AssertPixel(warpOnly, expected, pixel, x, y);
                    drawn++;
                }
                else if (inRecoloured.Value)
                {
                    AssertPixel(warpOnly, recolour, pixel, x, y);
                    recolouredPixels++;
                }
                else if (inOblique.Value)
                {
                    var (perspective, affine) = ObliqueExpected(x, y);
                    AssertNear(perspective, pixel, x, y);
                    compared++;
                    if (Math.Abs(perspective.Item1 - affine.Item1) >= 3 ||
                        Math.Abs(perspective.Item2 - affine.Item2) >= 3 ||
                        Math.Abs(perspective.Item3 - affine.Item3) >= 3)
                    {
                        differing++;
                    }
                }
                else
                {
                    Assert.Equal(((byte)0, (byte)0, (byte)0, (byte)255), pixel);
                }
            }
        }

        // 22 by 22 interior pixels of each pixel-aligned quad, half of the Mask quad's above the cutoff.
        Assert.Equal(242, drawn);
        Assert.Equal(242, clipped);
        Assert.Equal(484, recolouredPixels);
        Assert.InRange(compared, 1400, 1500);
        Assert.InRange(differing, 500, compared);
    }

    /// <summary>
    ///     The twin's BGRA bytes of the oblique quad at a pixel centre, interpolated perspective-correct (the program's)
    ///     and affinely (to show the two differ).
    /// </summary>
    private static ((byte, byte, byte, byte) Perspective, (byte, byte, byte, byte) Affine) ObliqueExpected(int x, int y)
    {
        var point = new Vector2((x + 0.5f) / (Size / 2f) - 1, 1 - (y + 0.5f) / (Size / 2f));
        foreach (var triangle in (int[][])[[0, 1, 2], [0, 2, 3]])
        {
            var a = Oblique[triangle[0]].Ndc;
            var b = Oblique[triangle[1]].Ndc;
            var c = Oblique[triangle[2]].Ndc;
            var area = Cross(b - a, c - a);
            double[] weights =
            [
                Cross(b - point, c - point) / area, Cross(c - point, a - point) / area,
                Cross(a - point, b - point) / area
            ];
            if (weights.Any(static weight => weight < -1e-9))
            {
                continue;
            }

            float[] w = [Oblique[triangle[0]].W, Oblique[triangle[1]].W, Oblique[triangle[2]].W];
            return (Bytes(weights, w, triangle, true), Bytes(weights, w, triangle, false));
        }

        throw new InvalidOperationException($"Pixel ({x}, {y}) lies in neither triangle of the oblique quad.");

        static (byte, byte, byte, byte) Bytes(double[] weights, float[] w, int[] triangle, bool perspective)
        {
            byte Channel(Func<Vector4, float> channel)
            {
                float[] values =
                [
                    Reference.ToDisplay(channel(ObliqueColors[triangle[0]])),
                    Reference.ToDisplay(channel(ObliqueColors[triangle[1]])),
                    Reference.ToDisplay(channel(ObliqueColors[triangle[2]]))
                ];
                return Reference.Stored(1f, (float)Reference.Interpolate(weights, w, values, perspective));
            }

            return (Channel(static color => color.Z), Channel(static color => color.Y), Channel(static color => color.X),
                (byte)255);
        }

        static double Cross(Vector2 left, Vector2 right)
        {
            return (double)left.X * right.Y - (double)left.Y * right.X;
        }
    }

    /// <summary>The byte a designed display level stores: the twin of the corner colour's round trip.</summary>
    private static byte Designed(byte level)
    {
        var stored = Reference.Stored(1f, Reference.ToDisplay(Reference.ToLinear(level / 255f)));
        Assert.Equal(level, stored);
        return stored;
    }

    /// <summary>Asserts a BGRA pixel within one per channel of the twin, alpha exact, on every adapter.</summary>
    private static void AssertNear((byte, byte, byte, byte) expected, (byte, byte, byte, byte) actual, int x, int y)
    {
        Assert.True(Math.Abs(expected.Item1 - actual.Item1) <= 1 && Math.Abs(expected.Item2 - actual.Item2) <= 1 &&
                    Math.Abs(expected.Item3 - actual.Item3) <= 1 && expected.Item4 == actual.Item4,
            $"Pixel ({x}, {y}) is {actual}, not {expected} within one.");
    }

    /// <summary>
    ///     The fixture: one node placing one mesh of three quads, each without packet streams: the Mask quad (material
    ///     0, pixels 4 to 28), the oblique quad (material 1, drawn by the receding view) and the recoloured quad
    ///     (material 1, pixels 36 to 60, stored COLOR_0 white so a missed corner colour shows).
    /// </summary>
    private static ModelDocument Fixture()
    {
        var image = Png(2, 2, static (x, y) => Texels[y * 2 + x]);
        var maskLinear = Reference.ToLinear(MaskLevel / 255f);
        var maskColor = new Vector4(maskLinear, maskLinear, maskLinear, 1f);
        var mask = DisplayQuad(0, PixelQuad(Size, Size, 4, 4, 28, 28, 0.5f),
            [maskColor, maskColor, maskColor, maskColor]);
        var oblique = DisplayQuad(1,
            [.. Oblique.Select(static corner => (new Vector3(corner.Ndc * corner.W, corner.W), Vector2.Zero))],
            ObliqueColors);
        var recoloured = DisplayQuad(1, PixelQuad(Size, Size, 36, 4, 60, 28, 0.5f),
            [Vector4.One, Vector4.One, Vector4.One, Vector4.One]);
        return Document(
            [
                Material("mask", ScenePs1GpuProgram.CreateDisplay(Rule), 0, SceneAlphaMode.Mask),
                Material("flat", ScenePs1GpuProgram.CreateDisplay(Rule), null)
            ],
            [image], [new SceneMesh("quads", [mask, oblique, recoloured])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
    }

    /// <summary>A quad of two triangles with its corners' linear COLOR_0 and no packet stream.</summary>
    private static ScenePrimitive DisplayQuad(int material, (Vector3 Position, Vector2 TexCoord)[] corners,
        Vector4[] colors)
    {
        return new ScenePrimitive("display",
            [.. corners.Select((corner, index) => new SceneVertex(corner.Position, Vector3.UnitZ, colors[index],
                corner.TexCoord))], QuadIndices(1), material);
    }
}
