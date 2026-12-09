// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuTestScenes;
using ScenePs1GpuReference = Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuReference;

namespace Slfx77.Multitool.WinUI.Direct3D12.HostTests.Scenes;

/// <summary>
///     A PS1 GPU document with a corner source, opened through Shared's own host: <see cref="NativeSceneCapture" />
///     admits the route from
///     <see cref="ScenePs1GpuRouteFactory.ForDocument(ModelDocument, Func{INativeScenePs1CornerSource}, ScenePs1GpuRouteOptions)" />,
///     whose supplier gives the route its own source, and runs its colour and inspection records, which enlist the
///     corner streams, ask the source for the touched placement with the host's pose and bind what it wrote.
/// </summary>
public sealed class ScenePs1CornerHostTests
{
    private const int Size = 64;

    /// <summary>Gets whether native Windows calls can execute; device failures are test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    ///     The source moves one corner of the second quad sixteen pixels right and changes its packet colour; the first
    ///     quad is untouched. The colour image shows the moved quad in the source's colour beside the stock one, and the
    ///     inspection image reports the touched primitive where only its moved corner reaches. Only the touched
    ///     placement is restaged, and the source saw the capture's view. The renderer selects a hardware adapter, so
    ///     channels may differ from the reference by one.
    /// </summary>
    /// <returns>A task that completes when the capture is checked.</returns>
    [Fact(Skip = "Requires Windows and a hardware Direct3D 12 adapter.", SkipUnless = nameof(IsWindows))]
    public async Task ASourceMovesACornerAndRecolorsItsPrimitiveInTheCapture()
    {
        var token = TestContext.Current.CancellationToken;
        var program = Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true);
        var still = Quad(8, 40, 56, 56, (32, 240, 128));
        var touched = Quad(8, 8, 40, 32, (8, 8, 8));
        var document = Document([Material("flat", program, null)], [], [new SceneMesh("quads", [still, touched])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var views = new List<Matrix4x4>();
        MovingSource? source = null;
        ScenePs1GpuRoute? route = null;
        // The supplier runs once per route, so the route owns the source it is given.
        var routes = ScenePs1GpuRouteFactory.ForDocument(document, () => source = new MovingSource(views),
            ScenePs1GpuRouteOptions.Default);

        var domain = ScenePs1GpuRouteFactory.ColorDomain(document);
        var appearance = new NativeSceneAppearance(new CameraPose(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(2, 1, 100), Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero);
        var request = new NativeSceneCaptureRequest(Size, Size, appearance)
        {
            ColorDomain = domain,
            IgnoreOutputAlpha = true,
            DepthFormat = NativeSceneDepthFormat.D32Float
        };
        await using var capture = new NativeSceneCapture();
        var result = await capture.CaptureWithInspectionAsync(_ => Task.FromResult(new NativeSceneInput(document, 0)
        {
            DrawRouteFactory = () => route = (ScenePs1GpuRoute)routes(),
            ColorDomain = domain
        }), request, token);

        var pixels = result.Color.Image.Pixels.ToArray();
        // RGBA: the source's colour inside the moved quad, also where only the moved corner reaches; the stock quad.
        var recolored = (ScenePs1GpuReference.Byte5(30), ScenePs1GpuReference.Byte5(8), ScenePs1GpuReference.Byte5(2));
        AssertPixel(pixels, 20, 20, recolored);
        AssertPixel(pixels, 50, 30, recolored);
        AssertPixel(pixels, 32, 48,
            (ScenePs1GpuReference.Byte5(4), ScenePs1GpuReference.Byte5(30), ScenePs1GpuReference.Byte5(16)));
        var at = (12 * Size + 50) * 4;
        Assert.Equal((0, 0, 0), (pixels[at], pixels[at + 1], pixels[at + 2]));

        var inspection = result.Inspection;
        var moved = 30 * Size + 50;
        Assert.NotEqual(0u, inspection.InstancePlusOne[moved]);
        Assert.Equal(1, inspection.Instances[(int)inspection.InstancePlusOne[moved] - 1].PrimitiveIndex);
        Assert.Equal(0u, inspection.InstancePlusOne[12 * Size + 50]);

        Assert.NotNull(route);
        Assert.NotNull(source);
        var statistics = route.CornerStatistics;
        Assert.InRange(statistics.Placements, 1, 4);
        Assert.Equal(statistics.Placements * 4, statistics.Corners);
        Assert.Equal(0, statistics.Omitted);
        Assert.InRange(statistics.Frames, 1, 4);
        Assert.Equal(statistics.Placements, source.Calls);
        Assert.All(views, static view => Assert.NotEqual(Matrix4x4.Identity, view));
    }

    /// <summary>A flat untextured quad over a pixel rectangle at depth zero.</summary>
    private static ScenePrimitive Quad(int left, int top, int right, int bottom, (byte R, byte G, byte B) packet)
    {
        return Primitive(0, [.. PixelQuad(Size, Size, left, top, right, bottom, 0)
            .Select(corner => new Corner(corner.Position, corner.TexCoord, packet, false, false))], QuadIndices(1));
    }

    /// <summary>Asserts one RGBA pixel's colour within the hardware tolerance, opaque.</summary>
    private static void AssertPixel(byte[] pixels, int x, int y, (byte R, byte G, byte B) expected)
    {
        var at = (y * Size + x) * 4;
        var actual = (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]);
        Assert.True(Math.Abs(expected.R - actual.Item1) <= 1 && Math.Abs(expected.G - actual.Item2) <= 1 &&
                    Math.Abs(expected.B - actual.Item3) <= 1 && actual.Item4 == 255,
            $"Pixel ({x}, {y}) is {actual}, not {expected} within one.");
    }

    /// <summary>Moves the second quad's bottom-right corner sixteen pixels right and paints it (240, 64, 16).</summary>
    private sealed class MovingSource(List<Matrix4x4> views) : INativeScenePs1CornerSource
    {
        /// <summary>Gets how many placements the source wrote.</summary>
        public int Calls { get; private set; }

        /// <inheritdoc />
        public IReadOnlyList<ScenePs1CornerTarget> Targets { get; } =
            [new(0, 1, ScenePs1CornerChannels.ClipPosition | ScenePs1CornerChannels.Color)];

        /// <inheritdoc />
        public bool Write(in ScenePs1CornerFrame frame)
        {
            Assert.Equal((0, 1), (frame.MeshIndex, frame.PrimitiveIndex));
            Calls++;
            views.Add(frame.ViewProjection);
            // The world positions the host posed, as a skinned or morphed placement must read them.
            var posed = frame.Pose.GetWorldPositions(frame.InstanceIndex).Span;
            Assert.Equal(frame.Corners.Length, posed.Length);
            for (var index = 0; index < frame.Corners.Length; index++)
            {
                // Sixteen pixels of a 64-pixel target two units wide.
                var moved = index == 2 ? posed[index] + new Vector3(0.5f, 0, 0) : posed[index];
                frame.Corners[index].ClipPosition = Vector4.Transform(new Vector4(moved, 1f), frame.ViewProjection);
                frame.Corners[index].Color = new Vector4(240 / 255f, 64 / 255f, 16 / 255f, 1f);
            }

            return true;
        }
    }
}
