// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.Mathematics;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1CornerTestScenes;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuTestScenes;
using Reference = Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuReference;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     Readbacks of corners a test source rewrites each frame through the PS1 GPU route's corner family, on WARP
///     (exact) and on the preferred adapter (one per channel).
/// </summary>
/// <remarks>
///     Frames are drawn side by side in one submission, each in its own rectangle and from its own frame slot, so every
///     frame's corners are written before the GPU reads any of them, as the host's slots guarantee.
/// </remarks>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ScenePs1CornerStreamsGpuTests
{
    private const string WindowsReason = "The PS1 GPU route requires Windows D3D12 and D3DCompiler.";
    private const int Size = 64;

    /// <summary>Reports whether native calls are available.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    ///     A test source moves one corner of one quad further right each frame, as clip positions of a rigid placement
    ///     (the node's world matrix times the view); the quad beside it is untouched and draws the stock family. Three
    ///     frames from three slots read back the moved quad and the untouched one where the CPU puts them.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true)]
    [InlineData(false)]
    public void OneCornerMovesEachFrame(bool warpOnly)
    {
        const int frames = 3;
        var document = TwoQuads();
        var pose = Rest(document);
        var moving = document.Meshes[0].Primitives[1];
        var source = new TestSource([new ScenePs1CornerTarget(0, 1, ScenePs1CornerChannels.ClipPosition)],
            (in ScenePs1CornerFrame frame) =>
            {
                var step = (int)Math.Round(frame.PresentationTimeSeconds * 60);
                for (var index = 0; index < frame.Corners.Length; index++)
                {
                    var position = frame.Primitive.Vertices[index].Position;
                    // The bottom-right corner moves eight pixels right a frame.
                    var moved = index == 2 ? position + new Vector3(step * 0.25f, 0, 0) : position;
                    frame.Corners[index].ClipPosition =
                        Vector4.Transform(new Vector4(moved, 1f), frame.World * frame.ViewProjection);
                }

                return true;
            });
        var plan = ScenePs1GpuRoutePlan.Create(document, source, ScenePs1GpuRouteOptions.Default);
        using var draw = new ScenePs1GpuDraw(warpOnly, plan, Size * frames, Size, new Color4(0, 0, 0, 1));
        using var streams = new ScenePs1CornerStreams(draw.Device, document, source, plan.CornerTargets, frames);
        for (var frame = 0; frame < frames; frame++)
        {
            draw.Viewport(frame * Size, 0, Size, Size);
            streams.BeginFrame(frame);
            draw.Draw(0, 0, 0, Matrix4x4.Identity, Posed(document.Meshes[0].Primitives[0]));
            var stream = streams.Stage(Placement(pose, 1, 0, 0, 1, frame / 60.0, Matrix4x4.Identity));
            draw.Draw(0, 1, 0, Matrix4x4.Identity, Posed(moving), corners: ScenePs1CornerChannels.ClipPosition,
                cornerStream: stream!.Value);
            streams.OnSubmissionOutcome(Core.Lifetime.SubmissionOutcome.Submitted);
        }

        var (color, _) = draw.Read();
        // Blue, green, red, alpha: the readback is BGRA.
        var still = (Reference.Byte5(16), Reference.Byte5(30), Reference.Byte5(4), (byte)255);
        var moved = (Reference.Byte5(2), Reference.Byte5(8), Reference.Byte5(30), (byte)255);
        for (var frame = 0; frame < frames; frame++)
        {
            // Pixel corners: top-left (16, 8), top-right (40, 8), bottom-right (40 + 8 frame, 32), bottom-left (16, 32).
            Vector2[] quad = [new(16, 8), new(40, 8), new(40 + 8 * frame, 32), new(16, 32)];
            var compared = 0;
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var pixel = Pixel(color, Size * frames, frame * Size + x, y);
                    var inStill = x is >= 8 and < 56 && y is >= 44 and < 56;
                    switch (Coverage(quad, x, y))
                    {
                        case true:
                            AssertPixel(warpOnly, moved, pixel, x, y);
                            compared++;
                            break;
                        case false when inStill:
                            AssertPixel(warpOnly, still, pixel, x, y);
                            break;
                        case false:
                            Assert.Equal((0, 0, 0, 255), pixel);
                            break;
                    }
                }
            }

            Assert.InRange(compared, 450, 900);
            // The moved corner's reach: right of the stock quad, inside this frame's.
            Assert.Equal(frame >= 2, Coverage(quad, 50, 30) == true);
        }

        Assert.Equal(new ScenePs1CornerStatistics(frames, frames, frames * 4, 0, 0), streams.Statistics);
        Assert.Equal(frames, source.Calls.Count);
    }

    /// <summary>
    ///     The THPS2 skb1/skny case: a sprite primitive whose source also pulses and wibbles. The source places each
    ///     corner with the CPU twin of NeversoftMultitool's sprite vertex stage (PsxSpriteCornerProjection.ExpandInClip)
    ///     and writes the frame's packet colour and a texel address moved by a whole texel, all in one write. Two frames
    ///     from two cameras read back the expanded board, not the head-on bake, in the texel and colour of each frame.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true)]
    [InlineData(false)]
    public void ASpriteThatPulsesAndWibblesDrawsAsTheReferenceSays(bool warpOnly)
    {
        const int frames = 2;
        const float cornerScale = 1.6f;
        const float aspectScale = 10485f / 6553f;
        // Two texels: the board shows the left one in frame 0 and, wibbled by one texel, the right one in frame 1.
        var image = Png(2, 1, static (x, _) => x == 0
            ? new ScenePaletteEntry(Expand5(20), Expand5(10), Expand5(5), 255)
            : new ScenePaletteEntry(Expand5(4), Expand5(25), Expand5(12), 255));
        // Anchor, mate and signed half-width of each corner: the board's axis runs from (0, 0, 0) up to (0, 1, 0).
        (Vector3 Anchor, Vector3 Mate, float HalfWidth)[] sprite =
        [
            (Vector3.Zero, Vector3.UnitY, -0.4f), (Vector3.Zero, Vector3.UnitY, 0.4f),
            (Vector3.UnitY, Vector3.Zero, -0.4f), (Vector3.UnitY, Vector3.Zero, 0.4f)
        ];
        Vector2[] texels = [new(0.1f, 0.25f), new(0.4f, 0.25f), new(0.4f, 0.75f), new(0.1f, 0.75f)];
        (byte R, byte G, byte B)[] pulse = [(128, 128, 128), (248, 64, 160)];
        // The posed positions are a bake off to the side, which must not be drawn.
        var bake = Primitive(0, [.. Enumerable.Range(0, 4).Select(index => new Corner(
            new Vector3(index is 1 or 2 ? 1.6f : 1f, index < 2 ? 0f : 1f, 0f), texels[index], (8, 8, 8), true,
            false))], QuadIndices(1));
        // A uniformly scaled node, so the rule's half-width scale (the length of the first row) is 1.5.
        var world = Matrix4x4.CreateScale(1.5f) * Matrix4x4.CreateTranslation(0.2f, 0, 0);
        var document = Document([Material("board", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false,
                true), 0)], [image], [new SceneMesh("board", [bake])], [new SceneNode("node", world, meshIndex: 0)]);
        var pose = Rest(document);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 3, 1, 0.5f, 50);
        Matrix4x4[] views =
        [
            Matrix4x4.CreateLookAt(new Vector3(0, 0.8f, 5), new Vector3(0.2f, 0.8f, 0), Vector3.UnitY) * projection,
            Matrix4x4.CreateLookAt(new Vector3(3, 1.6f, 4), new Vector3(0.2f, 0.8f, 0), Vector3.UnitY) * projection
        ];
        var all = ScenePs1CornerChannels.ClipPosition | ScenePs1CornerChannels.Color |
                  ScenePs1CornerChannels.TexCoord;
        var source = new TestSource([new ScenePs1CornerTarget(0, 0, all)], (in ScenePs1CornerFrame frame) =>
        {
            Assert.Equal(all, frame.Channels);
            var step = (int)Math.Round(frame.PresentationTimeSeconds * 60);
            var (r, g, b) = pulse[step];
            for (var index = 0; index < frame.Corners.Length; index++)
            {
                var (anchor, mate, halfWidth) = sprite[index];
                frame.Corners[index].ClipPosition = ExpandInClip(anchor, mate, halfWidth, frame.World,
                    frame.ViewProjection, cornerScale, aspectScale);
                frame.Corners[index].Color = new Vector4(r / 255f, g / 255f, b / 255f, 1f);
                frame.Corners[index].TexCoord = texels[index] + new Vector2(step * 0.5f, 0);
            }

            return true;
        });
        var plan = ScenePs1GpuRoutePlan.Create(document, source, ScenePs1GpuRouteOptions.Default);
        using var draw = new ScenePs1GpuDraw(warpOnly, plan, Size * frames, Size, new Color4(0, 0, 0, 1));
        using var streams = new ScenePs1CornerStreams(draw.Device, document, source, plan.CornerTargets, frames);
        for (var frame = 0; frame < frames; frame++)
        {
            draw.Viewport(frame * Size, 0, Size, Size);
            streams.BeginFrame(frame);
            var stream = streams.Stage(Placement(pose, 0, 0, 0, 0, frame / 60.0, views[frame], world));
            draw.Draw(0, 0, 0, views[frame], [.. bake.Vertices.Select(vertex => Vector3.Transform(vertex.Position,
                world))], corners: all, cornerStream: stream!.Value);
            streams.OnSubmissionOutcome(Core.Lifetime.SubmissionOutcome.Submitted);
        }

        var (color, _) = draw.Read();
        var texelBytes = new[]
        {
            (R: Expand5(20), G: Expand5(10), B: Expand5(5)), (R: Expand5(4), G: Expand5(25), B: Expand5(12))
        };
        for (var frame = 0; frame < frames; frame++)
        {
            // The board on screen, from the very clip positions the source wrote.
            var quad = sprite.Select(corner =>
            {
                var clip = ExpandInClip(corner.Anchor, corner.Mate, corner.HalfWidth, world, views[frame], cornerScale,
                    aspectScale);
                return new Vector2((clip.X / clip.W + 1) * 0.5f * Size, (1 - clip.Y / clip.W) * 0.5f * Size);
            }).ToArray();
            var bakeQuad = bake.Vertices.Select(vertex =>
            {
                var clip = Vector4.Transform(new Vector4(Vector3.Transform(vertex.Position, world), 1), views[frame]);
                return new Vector2((clip.X / clip.W + 1) * 0.5f * Size, (1 - clip.Y / clip.W) * 0.5f * Size);
            }).ToArray();
            var texel = texelBytes[frame];
            var (pr, pg, pb) = pulse[frame];
            var expected = (Reference.Byte5(Reference.Channel(true, false, false, texel.B, pb, 0, 0)),
                Reference.Byte5(Reference.Channel(true, false, false, texel.G, pg, 0, 0)),
                Reference.Byte5(Reference.Channel(true, false, false, texel.R, pr, 0, 0)), (byte)255);
            var compared = 0;
            var bakeOnly = 0;
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var pixel = Pixel(color, Size * frames, frame * Size + x, y);
                    switch (Coverage(quad, x, y))
                    {
                        case true:
                            AssertPixel(warpOnly, expected, pixel, x, y);
                            compared++;
                            break;
                        case false:
                            Assert.Equal((0, 0, 0, 255), pixel);
                            bakeOnly += Coverage(bakeQuad, x, y) == true ? 1 : 0;
                            break;
                    }
                }
            }

            Assert.InRange(compared, 150, Size * Size);
            Assert.InRange(bakeOnly, 50, Size * Size);
        }

        Assert.Equal(new ScenePs1CornerStatistics(frames, frames, frames * 4, 0, 0), streams.Statistics);
    }

    /// <summary>
    ///     O8, the inspection fill: an untextured quad facing the camera gains 0.4 of the brightest channel's headroom in
    ///     proportion to its packet colour, one turned sixty degrees away half that; without the fill the stock pixels
    ///     stand. The turned quad drawn again through the corner family, its clip positions and surface positions written
    ///     by a source, reads back the same.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true)]
    [InlineData(false)]
    public void TheInspectionFillLightsByFacing(bool warpOnly)
    {
        (byte R, byte G, byte B) packet = (160, 96, 48);
        var tan = MathF.Sqrt(3);
        // Facing: a quad at depth zero. Turned: x from 0.25 to 0.75 with z rising by tan(60) per unit of x.
        var facing = Primitive(0, [.. PixelQuad(Size, Size, 4, 8, 28, 56, 0)
            .Select(corner => new Corner(corner.Position, corner.TexCoord, packet, false, false))], QuadIndices(1));
        var turned = Primitive(0, [.. PixelQuad(Size, Size, 40, 8, 56, 56, 0).Select(corner => new Corner(
            corner.Position with { Z = (corner.Position.X - 0.5f) * tan }, corner.TexCoord, packet, false, false))],
            QuadIndices(1));
        var document = Document([Material("flat", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false,
                true), null)], [], [new SceneMesh("quads", [facing, turned])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var pose = Rest(document);
        // Orthographic: clip z is world z / 4 + 1/2; the eye is toward +Z.
        var view = Matrix4x4.Identity;
        view.M33 = 0.25f;
        view.M43 = 0.5f;
        var toward = new Vector4(0, 0, 1, 0);
        var source = new TestSource([new ScenePs1CornerTarget(0, 1, ScenePs1CornerChannels.ClipPosition)],
            (in ScenePs1CornerFrame frame) =>
            {
                for (var index = 0; index < frame.Corners.Length; index++)
                {
                    var position = Vector3.Transform(frame.Primitive.Vertices[index].Position, frame.World);
                    frame.Corners[index].ClipPosition = Vector4.Transform(new Vector4(position, 1), frame.ViewProjection);
                    frame.Corners[index].SurfacePosition = position;
                }

                return true;
            });
        var plan = ScenePs1GpuRoutePlan.Create(document, source, new ScenePs1GpuRouteOptions { InspectionFill = true });
        using var draw = new ScenePs1GpuDraw(warpOnly, plan, Size * 3, Size, new Color4(0, 0, 0, 1));
        using var streams = new ScenePs1CornerStreams(draw.Device, document, source, plan.CornerTargets, 1);
        // Frame 0: both quads with the fill; frame 1: both without; frame 2: the turned quad through the corner family.
        draw.Viewport(0, 0, Size, Size);
        draw.Draw(0, 0, 0, view, Posed(facing), fillView: toward);
        draw.Draw(0, 1, 0, view, Posed(turned), fillView: toward);
        draw.Viewport(Size, 0, Size, Size);
        draw.Draw(0, 0, 0, view, Posed(facing));
        draw.Draw(0, 1, 0, view, Posed(turned));
        draw.Viewport(2 * Size, 0, Size, Size);
        streams.BeginFrame(0);
        var stream = streams.Stage(Placement(pose, 1, 0, 0, 1, 0, view));
        draw.Draw(0, 1, 0, view, Posed(turned), corners: ScenePs1CornerChannels.ClipPosition,
            cornerStream: stream!.Value, fillView: toward);
        var (color, _) = draw.Read();

        var plain = (Reference.Byte5(packet.B / 8), Reference.Byte5(packet.G / 8), Reference.Byte5(packet.R / 8),
            (byte)255);
        var lit = Filled(packet, 1.0);
        var half = Filled(packet, 0.5);
        Assert.NotEqual(plain, lit);
        Assert.NotEqual(lit, half);
        for (var y = 10; y < 54; y++)
        {
            for (var x = 6; x < 26; x++)
            {
                AssertPixel(warpOnly, lit, Pixel(color, Size * 3, x, y), x, y);
                AssertPixel(warpOnly, plain, Pixel(color, Size * 3, Size + x, y), x, y);
            }

            for (var x = 42; x < 54; x++)
            {
                AssertPixel(warpOnly, half, Pixel(color, Size * 3, x, y), x, y);
                AssertPixel(warpOnly, plain, Pixel(color, Size * 3, Size + x, y), x, y);
                AssertPixel(warpOnly, half, Pixel(color, Size * 3, 2 * Size + x, y), x, y);
            }
        }

        return;

        static (byte, byte, byte, byte) Filled((byte R, byte G, byte B) packet, double facing)
        {
            // PSPs1GpuColor's fill on display values: 5-bit levels, then 0.4 facing of the headroom times the colour.
            var levels = new[] { packet.B / 8 / 31.0, packet.G / 8 / 31.0, packet.R / 8 / 31.0 };
            var colors = new[] { packet.B / 255.0, packet.G / 255.0, packet.R / 255.0 };
            var headroom = 1 - levels.Max();
            var bytes = levels.Select((level, index) =>
            {
                var value = (level + 0.4 * facing * headroom * colors[index]) * 255;
                // Keep the reference clear of a rounding boundary, where float and double may part.
                Assert.True(Math.Abs(value - Math.Floor(value) - 0.5) > 0.01, $"{value} is too near a boundary.");
                return (byte)Math.Round(value, MidpointRounding.ToEven);
            }).ToArray();
            return (bytes[0], bytes[1], bytes[2], 255);
        }
    }
}
