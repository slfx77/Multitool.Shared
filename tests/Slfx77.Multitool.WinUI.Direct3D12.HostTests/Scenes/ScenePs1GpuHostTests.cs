// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuTestScenes;
using SceneDrawOrder = Slfx77.Multitool.Core.Models.SceneDrawOrder;
using ScenePs1GpuReference = Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuReference;

namespace Slfx77.Multitool.WinUI.Direct3D12.HostTests.Scenes;

/// <summary>
///     A PS1 GPU document opened through Shared's own host: <see cref="NativeSceneCapture" /> prepares a
///     <see cref="NativeSceneInput" /> whose draw route factory is
///     <see cref="ScenePs1GpuRouteFactory.ForDocument(ModelDocument)" />, and the scene renderer admits the route and
///     runs its colour and inspection records.
/// </summary>
public sealed class ScenePs1GpuHostTests
{
    private const int Size = 64;

    /// <summary>Gets whether native Windows calls can execute; device failures are test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>A retained factory follows its viewer on the native route and preserves the inspected face.</summary>
    /// <returns>The three headless captures and their checks.</returns>
    [Fact(Skip = "Requires Windows and a hardware Direct3D 12 adapter.", SkipUnless = nameof(IsWindows))]
    public async Task PacketViewerCanRestoreFullColor()
    {
        var program = Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true);
        var quad = PixelQuad(Size, Size, 8, 8, 56, 56, 0);
        var primitive = Primitive(0, [.. quad.Select(static vertex =>
            new Corner(vertex.Position, vertex.TexCoord, (135, 63, 207), false, false))], QuadIndices(1));
        var document = Document([Material("packet", program, null)], [], [new SceneMesh("quad", [primitive])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var viewer = new ScenePs1GpuViewerSettings();
        var factory = ScenePs1GpuRouteFactory.ForDocument(document, null,
            new ScenePs1GpuRouteOptions { ViewerSettings = viewer });
        var appearance = new NativeSceneAppearance(new CameraPose(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(2, 1, 100), Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero);
        var request = new NativeSceneCaptureRequest(Size, Size, appearance)
        {
            ColorDomain = ScenePs1GpuRouteFactory.ColorDomain(document),
            IgnoreOutputAlpha = true,
            DepthFormat = NativeSceneDepthFormat.D32Float
        };
        await using var capture = new NativeSceneCapture();
        var full = (ScenePs1GpuReference.Unorm(135 / 248.0), ScenePs1GpuReference.Unorm(63 / 248.0),
            ScenePs1GpuReference.Unorm(207 / 248.0));
        await Check(full);
        viewer.SetOriginalHardware(false, true);
        await Check((ScenePs1GpuReference.Byte5(16), ScenePs1GpuReference.Byte5(7), ScenePs1GpuReference.Byte5(25)));
        viewer.SetOriginalHardware(false, false);
        await Check(full);

        async Task Check((byte R, byte G, byte B) expected)
        {
            var result = await capture.CaptureWithInspectionAsync(_ => Task.FromResult(new NativeSceneInput(document, 0)
            {
                DrawRouteFactory = factory,
                ColorDomain = request.ColorDomain
            }), request, TestContext.Current.CancellationToken);
            AssertPixel(result.Color.Image.Pixels.ToArray(), 22, 32, expected);
            Assert.Equal(1u, result.Inspection.InstancePlusOne[32 * Size + 22]);
            Assert.InRange(result.Inspection.TrianglePlusOne[32 * Size + 22], 1u, 2u);
        }
    }

    /// <summary>
    ///     A rate-0 window placed by the first node blends over the solid wall behind it, which the second node
    ///     places and Shared draws first by the window's packet blend draw order (priority 1, back to front). The
    ///     ranks disagree with the draw order and the geometry: of the wall's two faces in one entry, the second is
    ///     farther and drawn later, yet its smaller rank puts it on top, and the window covers it only by its nearer
    ///     entry. The wall node's world matrix moves the wall, so the picture needs Record's world rows, eye and
    ///     forward, each primitive's own first record and the ordered inspection program. The window's 2x1 image holds
    ///     a solid texel (253) and an STP texel (254), so Record runs its second draw step. The CPU keys of
    ///     <see cref="ScenePs1OrderingRule" /> give the order, and the inspection image shows the face they put on
    ///     top. The renderer selects a hardware adapter, so channels may differ from the reference by one (Direct3D's
    ///     conversion and blend tolerance); the WARP checks of the same program are exact.
    /// </summary>
    /// <returns>A task that completes when the capture is checked.</returns>
    [Fact(Skip = "Requires Windows and a hardware Direct3D 12 adapter.", SkipUnless = nameof(IsWindows))]
    public async Task WindowBlendsOverTheWallDrawnAfterItAndRanksOrderTheWall()
    {
        var token = TestContext.Current.CancellationToken;
        var rule = new ScenePs1OrderingRule(Rule, 16, ScenePs1OrderingNegativeDepth.FirstEntry);
        // Placed, the wall faces lie at z -0.09375 and -0.203125: reaches 161.5 and 163.25 from the eye, both entry
        // 40. Read without the wall's world matrix they would reach 163 and 164.75 (entries 40 and 41, so the first
        // face would cover the second), and the wall's first record, read under the window's world, reaches 163 at
        // rank 9, behind the second face.
        var wallWorld = Matrix4x4.CreateTranslation(0, 0, 0.09375f);
        Face[] wallFaces =
            [new(8, 8, 56, 28, (248, 8, 8), -0.1875f, 9), new(8, 20, 56, 56, (8, 248, 8), -0.296875f, 5)];
        Face[] windowFaces = [new(24, 36, 40, 48, (128, 128, 128), 5, 50)];
        var wall = Faces(0, rule, wallFaces, false);
        var window = Faces(1, rule, windowFaces, true);
        ScenePaletteEntry[] texels =
            [new(Expand5(4), Expand5(10), Expand5(28), 253), new(Expand5(30), Expand5(6), Expand5(18), 254)];
        var image = Png(2, 1, (x, _) => texels[x]);
        var solid = Material("wall", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true), null);
        var blended = Material("window", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true,
                ScenePs1GpuBlendRate.Average), 0, SceneAlphaMode.Mask,
            new SceneDrawOrder(1, SceneDrawSort.BackToFront));
        var document = Document([solid, blended], [image],
            [new SceneMesh("wall", [wall]), new SceneMesh("window", [window])],
            [new SceneNode("window", Matrix4x4.Identity, meshIndex: 1), new SceneNode("wall", wallWorld, meshIndex: 0)]);

        var eye = new Vector3(0, 0, 10);
        var forward = -Vector3.UnitZ;
        uint[] keys =
        [
            wall.Ps1Ordering!.Key(0, wallWorld, false, eye, forward),
            wall.Ps1Ordering.Key(2, wallWorld, false, eye, forward),
            window.Ps1Ordering!.Key(0, Matrix4x4.Identity, false, eye, forward)
        ];
        Assert.Equal(40u << ScenePs1OrderingRule.RankBits | 9, keys[0]);
        Assert.Equal(40u << ScenePs1OrderingRule.RankBits | 5, keys[1]);
        Assert.Equal(20u << ScenePs1OrderingRule.RankBits | 50, keys[2]);

        var domain = ScenePs1GpuRouteFactory.ColorDomain(document);
        Assert.Equal(NativeSceneColorDomain.DisplaySrgbOpaque, domain);
        var appearance = new NativeSceneAppearance(new CameraPose(eye, forward, Vector3.UnitY),
            CameraLens.Orthographic(2, 1, 100), Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero);
        var request = new NativeSceneCaptureRequest(Size, Size, appearance)
        {
            // The display domain's opaque capture; the ordered route draws on D32 depth only.
            ColorDomain = domain,
            IgnoreOutputAlpha = true,
            DepthFormat = NativeSceneDepthFormat.D32Float
        };
        await using var capture = new NativeSceneCapture();
        var result = await capture.CaptureWithInspectionAsync(_ => Task.FromResult(new NativeSceneInput(document, 0)
        {
            DrawRouteFactory = ScenePs1GpuRouteFactory.ForDocument(document),
            ColorDomain = domain
        }), request, token);

        var pixels = result.Color.Image.Pixels.ToArray();
        var inspection = result.Inspection;
        Assert.Equal(Size, result.Color.Image.Width);
        // Rows: the first face alone; both wall faces, the second on top by its rank; the window's solid texel drawn
        // solid and its STP texel averaged over the second face; the second face alone.
        var front = ScenePs1GpuReference.Byte5(31);
        var dim = ScenePs1GpuReference.Byte5(1);
        AssertPixel(pixels, 32, 12, (front, dim, dim));
        AssertPixel(pixels, 32, 24, (dim, front, dim));
        AssertPixel(pixels, 32, 52, (dim, front, dim));
        AssertPixel(pixels, 28, 42, (Solid(texels[0].R), Solid(texels[0].G), Solid(texels[0].B)));
        AssertPixel(pixels, 36, 42,
            (Blended(texels[1].R, dim), Blended(texels[1].G, front), Blended(texels[1].B, dim)));

        // The inspection pass draws every face with its key: the top face at each pixel is the smallest key covering it.
        (Face Face, int Node, int Triangle, uint Key)[] all =
        [
            (wallFaces[0], 1, 0, keys[0]), (wallFaces[1], 1, 2, keys[1]), (windowFaces[0], 0, 0, keys[2])
        ];
        foreach (var (x, y) in new[] { (32, 12), (32, 24), (28, 42), (36, 42), (32, 52) })
        {
            var top = all.Where(entry => entry.Face.Covers(x, y)).MinBy(static entry => entry.Key);
            var at = y * Size + x;
            Assert.NotEqual(0u, inspection.InstancePlusOne[at]);
            Assert.Equal(top.Node, inspection.Instances[(int)inspection.InstancePlusOne[at] - 1].NodeIndex);
            Assert.InRange(inspection.TrianglePlusOne[at], (uint)top.Triangle + 1, (uint)top.Triangle + 2);
        }

        Assert.Equal(0u, inspection.InstancePlusOne[2 * Size + 32]);
        return;

        // The window's texels under its neutral packet (128), undithered: drawn solid, or averaged over a back byte.
        static byte Solid(byte texel)
        {
            return ScenePs1GpuReference.Byte5(ScenePs1GpuReference.Channel(true, false, false, texel, 128, 0, 0));
        }

        static byte Blended(byte texel, byte back)
        {
            return ScenePs1GpuReference.Blend((int)ScenePs1GpuBlendRate.Average,
                ScenePs1GpuReference.Channel(true, false, false, texel, 128, 0, 0), back);
        }
    }

    /// <summary>One ordered quad: its pixel rectangle, packet colour, z in its primitive's space and rank.</summary>
    private readonly record struct Face(int Left, int Top, int Right, int Bottom, (byte R, byte G, byte B) Packet,
        float CornerZ, int Rank)
    {
        /// <summary>Whether the face covers a pixel centre.</summary>
        public bool Covers(int x, int y)
        {
            return x >= Left && x < Right && y >= Top && y < Bottom;
        }
    }

    /// <summary>A flat packet primitive of quads, with ordering records at each face's corners and rank.</summary>
    private static ScenePrimitive Faces(int material, ScenePs1OrderingRule rule, IReadOnlyList<Face> faces,
        bool textured)
    {
        var corners = new List<Corner>();
        var records = new List<float>();
        foreach (var face in faces)
        {
            var quad = PixelQuad(Size, Size, face.Left, face.Top, face.Right, face.Bottom, face.CornerZ);
            corners.AddRange(quad.Select(corner =>
                new Corner(corner.Position, corner.TexCoord, face.Packet, textured, false)));
            var faceCorners = quad.SelectMany(static corner =>
                (float[])[corner.Position.X, corner.Position.Y, corner.Position.Z]).ToArray();
            records.AddRange(faceCorners);
            records.AddRange(faceCorners);
        }

        var ordering = new ScenePs1Ordering(rule, records, Enumerable.Repeat(0, faces.Count * 2),
            faces.SelectMany(static face => (int[])[face.Rank, face.Rank]));
        return Primitive(material, corners, QuadIndices(faces.Count), ordering);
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
}
