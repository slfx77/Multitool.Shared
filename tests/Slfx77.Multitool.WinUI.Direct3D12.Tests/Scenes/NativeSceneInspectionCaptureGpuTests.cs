// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.DXGI;
using Vortice.Mathematics;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.SceneShaderGpuHarness;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;
using SceneDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     The whole-frame inspection capture's pixel rule, drawn with the production inspection shaders the way the
///     whole-frame pass draws them, read with the production decoder, and its step order taken from real draw orders.
/// </summary>
/// <remarks>
///     <para>
///         This project links portable renderer sources and does not reference the Windows renderer assembly, so
///         NativeSceneCapture, SceneRenderer and SceneInspectionFrameTargets are out of its reach. These tests drive the
///         parts of the pass that are within reach: PSInspection through the scene shader harness and
///         PSPaletteLightInspection through the route's production pipeline description and constants, each drawn as the
///         pass draws (one clear, one depth buffer shared by every node, the color pass's framing as the viewport); the
///         production <see cref="NativeSceneInspectionImage.Decode" /> at the adapter's own row pitch; and the production
///         <see cref="SceneInspectionFrameOrder" /> on real <see cref="SceneDrawOrder" /> updates.
///     </para>
///     <para>
///         Byte-equal color between CaptureWithReportAsync and CaptureWithInspectionAsync, agreement with the renderer's
///         own click pass, the budget refusal and cancellation run on the Windows renderer in the ControlGallery stage
///         WorldViewerProbeSceneInspection.
///     </para>
/// </remarks>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class NativeSceneInspectionCaptureGpuTests
{
    private const string WindowsReason = "Inspection drawing requires Windows D3D12 and D3DCompiler.";
    private const int Width = 8;
    private const int Height = 4;
    private const float Near = .25f;
    private const float Far = .75f;

    /// <summary>Reports whether native calls are available; device and shader failures remain test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    ///     Two overlapping nodes over one shared depth buffer: every overlapping pixel names the nearer node whichever is
    ///     drawn first, and swapping their depths swaps the answer.
    /// </summary>
    /// <param name="nearFirst">Whether the nearer node is drawn first.</param>
    /// <param name="swapDepths">Whether node two, not node one, is the nearer.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void OneSharedDepthNamesTheNearerNodeInEitherDrawOrder(bool nearFirst, bool swapDepths)
    {
        var token = TestContext.Current.CancellationToken;
        var image = DrawNodes(Overlap(nearFirst, swapDepths), true, token);
        var nearer = swapDepths ? 2u : 1u;
        var depthOfOne = swapDepths ? Far : Near;
        var depthOfTwo = swapDepths ? Near : Far;
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var index = y * Width + x;
                var expected = nearer;
                if (x < 2)
                {
                    expected = 1;
                }
                else if (x >= 6)
                {
                    expected = 2;
                }

                Assert.Equal(expected, image.InstancePlusOne[index]);
                Assert.Equal(1u, image.TrianglePlusOne[index]);
                Assert.Equal(expected == 1u ? depthOfOne : depthOfTwo, image.Depth[index], 1e-6f);
            }
        }
    }

    /// <summary>
    ///     Control: the click pass's fresh depth per node, used over a whole frame, names the node drawn last instead of
    ///     the nearer one, so the occlusion test fails for a pass that does not share depth.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void FreshDepthPerNodeNamesTheLastNodeDrawnInstead()
    {
        var token = TestContext.Current.CancellationToken;
        // Without shared depth each node is tested only against itself, exactly as a per-node depth clear leaves it.
        var perNode = DrawNodes(Overlap(true, false), false, token);
        var shared = DrawNodes(Overlap(true, false), true, token);
        Assert.Equal(2u, perNode.InstancePlusOne[3]);
        Assert.Equal(1u, shared.InstancePlusOne[3]);
    }

    /// <summary>
    ///     A masked texel below its cutoff shows the opaque node behind it, even when that node is drawn later, and the
    ///     letterbox bars outside the color pass's framing stay cleared in all three values.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void MaskHolesShowTheSurfaceBehindAndBarsStayCleared()
    {
        var token = TestContext.Current.CancellationToken;
        const int width = 12;
        var framing = SceneViewportFraming.Resolve(width, Height, 1);
        Assert.Equal((4, 0, 4, Height), (framing.X, framing.Y, framing.Width, framing.Height));
        using var harness = new SceneShaderGpuHarness(FixtureVertex, string.Empty, width, Height,
            Format.R32G32B32A32_UInt, 1, true, new Dictionary<int, Vector4[]> { [0] = AlphaRow(255, 0, 255, 255) },
            new Color4(0, 0, 0, 0), token);
        var pipeline = harness.Pipeline("FixtureVS", "PSInspection", Replace(), false, token);
        // The masked front node first: its hole writes no depth, so the opaque node drawn after it shows there.
        harness.Draw(pipeline, Constants(1, Near, 1, .5f), framing.X, framing.Y, framing.Width, framing.Height);
        harness.Draw(pipeline, Constants(2, Far), framing.X, framing.Y, framing.Width, framing.Height);
        var (pixels, pitch) = harness.Read<byte>();
        var image = NativeSceneInspectionImage.Decode(pixels, 0, pitch, width, Height, Instances(2), token);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = y * width + x;
                if (!framing.Contains(x + .5, y + .5))
                {
                    Assert.Equal(0u, image.InstancePlusOne[index]);
                    Assert.Equal(0u, image.TrianglePlusOne[index]);
                    Assert.Equal(0u, BitConverter.SingleToUInt32Bits(image.Depth[index]));
                    continue;
                }

                var hole = x - framing.X == 1;
                Assert.Equal(hole ? 2u : 1u, image.InstancePlusOne[index]);
                Assert.Equal(hole ? Far : Near, image.Depth[index], 1e-6f);
            }
        }
    }

    /// <summary>
    ///     The palette route's inspection entry names the draw's packed instance word at every covered pixel, the quad's
    ///     two triangles as 1 and 2 on either side of its diagonal, and nothing at the color-keyed texels the color pass
    ///     discards, on WARP and on the preferred adapter.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true)]
    [InlineData(false)]
    public void PaletteInspectionNamesTheDrawAndBothTriangles(bool warpOnly)
    {
        var token = TestContext.Current.CancellationToken;
        const int size = 8;
        const uint instancePlusOne = 5;
        var (png, image, digest) = Png(size, size, static (x, y) => (x, y) is (1, 5) or (6, 4) ? 0 : 9);
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)]),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), transparentIndex: 0);
        var inspection = ScenePaletteLightInspectionDraw.Inspect(warpOnly, png, program,
            FixtureEnvironment([], [image]), size, instancePlusOne, Instances((int)instancePlusOne), token);
        var keyed = 0;
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var index = y * size + x;
                if ((x, y) is (1, 5) or (6, 4))
                {
                    Assert.Equal(0u, inspection.InstancePlusOne[index]);
                    Assert.Equal(0u, inspection.TrianglePlusOne[index]);
                    keyed++;
                    continue;
                }

                Assert.Equal(instancePlusOne, inspection.InstancePlusOne[index]);
                Assert.Equal(.5f, inspection.Depth[index], 1e-6f);
                // Pixel centres on the diagonal follow the rasterizer's tie rule and are not asserted.
                if (x + y != size - 1)
                {
                    Assert.Equal(x + y > size - 1 ? 1u : 2u, inspection.TrianglePlusOne[index]);
                }
            }
        }

        Assert.Equal(2, keyed);
    }

    /// <summary>
    ///     Agreement with click picking: at every pixel the whole-frame id equals the nearest hit among separate passes of
    ///     each node with fresh depth, which is what the click pass draws and then orders by distance.
    /// </summary>
    /// <remarks>The nodes are drawn nearest first, so draw order alone would name the farthest; the control shows it.</remarks>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void WholeFrameIdsEqualTheNearestHitOfSeparateNodePasses()
    {
        var token = TestContext.Current.CancellationToken;
        (uint Id, int X, int Width, float Depth)[] nodes = [(3, 4, 4, .1f), (2, 2, 4, .3f), (1, 0, Width, .5f)];
        var frame = DrawNodes(nodes, true, token);
        var control = DrawNodes(nodes, false, token);
        var separate = nodes.Select(node => DrawNodes([node], true, token)).ToArray();
        var disagreements = 0;
        for (var index = 0; index < Width * Height; index++)
        {
            var nearest = separate.Where(pass => pass.InstancePlusOne[index] != 0).MinBy(pass => pass.Depth[index]);
            Assert.NotNull(nearest);
            Assert.Equal(nearest.InstancePlusOne[index], frame.InstancePlusOne[index]);
            Assert.Equal(nearest.Depth[index], frame.Depth[index]);
            if (control.InstancePlusOne[index] != nearest.InstancePlusOne[index])
            {
                disagreements++;
            }
        }

        Assert.True(disagreements > 0, "Without one shared depth buffer the frame must disagree with click picking.");
    }

    /// <summary>
    ///     The steps are the color pass's draws in its order, without the sky; a stock sky adds no depth clear. Hidden
    ///     nodes are left out by the order itself and, should an order still list them, by the steps.
    /// </summary>
    [Fact]
    public void StepsFollowTheColorOrderWithoutSkyOrHiddenNodes()
    {
        var token = TestContext.Current.CancellationToken;
        var (pose, presentation, order) = Ordered(false);
        Assert.Equal([2, 0, 1], order.Indices.ToArray());
        Assert.Equal([0, 1], SceneInspectionFrameOrder.Create(order, pose, presentation, token));
        // Control: without the view layout the sky node is not known to be sky and would be drawn.
        Assert.Equal([2, 0, 1], SceneInspectionFrameOrder.Create(order, pose, null, token));
        // An order updated without the view layout lists the hidden node's draws 3 and 4; the steps still drop them.
        order.Update(new SceneRenderParameters(OrderCamera(), Vector3.Zero, Vector3.UnitY, 1, Vector3.Zero), null,
            token);
        Assert.Equal([2, 0, 1, 3, 4], order.Indices.ToArray());
        Assert.Equal([0, 1], SceneInspectionFrameOrder.Create(order, pose, presentation, token));
    }

    /// <summary>
    ///     A declared background phase keeps the color pass's one depth clear before the first world draw, while the
    ///     background itself stays out of the ids, as it stays out of click picking.
    /// </summary>
    [Fact]
    public void StepsKeepTheBackgroundDepthClearBeforeTheFirstWorldDraw()
    {
        var (pose, presentation, order) = Ordered(true);
        Assert.True(order.HasBackgroundPhase);
        Assert.Equal([2, 0, 1], order.Indices.ToArray());
        Assert.Equal([SceneInspectionFrameOrder.DepthClear, 0, 1], SceneInspectionFrameOrder.Create(order, pose,
            presentation, TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneInspectionFrameOrder.Create(order, pose, presentation, cancellation.Token));
    }

    /// <summary>
    ///     The decoder reads padded rows from the top at the given offset, keeps cleared pixels at zero and a surface on
    ///     the near plane as drawn, copies the instance table, and refuses every incoherent pixel or layout.
    /// </summary>
    [Fact]
    public void DecodeReadsPaddedRowsFromTheTopAndRefusesIncoherentPixels()
    {
        var token = TestContext.Current.CancellationToken;
        const int offset = 512;
        const int pitch = 64;
        var rows = Rows(offset, pitch);
        ScenePoseInstance[] table = [new(0, 0, 0, null), new(4, 1, 2, null)];
        var image = NativeSceneInspectionImage.Decode(rows, offset, pitch, 3, 2, table, token);
        Assert.Equal((3, 2), (image.Width, image.Height));
        Assert.Equal([2u, 0, 1, 1, 2, 0], image.InstancePlusOne);
        Assert.Equal([3u, 0, 1, 7, 2, 0], image.TrianglePlusOne);
        Assert.Equal([.25f, 0, 1, 0, .5f, 0], image.Depth);
        table[1] = new ScenePoseInstance(9, 9, 9, null);
        Assert.Equal(new ScenePoseInstance(4, 1, 2, null), image.Instances[1]);

        Assert.Throws<InvalidDataException>(() => Decode(Rows(offset, pitch, (1, 0, 1, 0, 0)), table, token));
        Assert.Throws<InvalidDataException>(() => Decode(Rows(offset, pitch, (0, 3, 1, Bits(.5f), Bits(.5f))),
            table, token));
        Assert.Throws<InvalidDataException>(() => Decode(Rows(offset, pitch, (0, 1, 1, Bits(1.5f), Bits(1.5f))),
            table, token));
        Assert.Throws<InvalidDataException>(() => Decode(Rows(offset, pitch, (1, 0, 0, 0, 1)), table, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NativeSceneInspectionImage.Decode(rows, offset, 47, 3, 2, table, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NativeSceneInspectionImage.Decode(rows.AsSpan(0, offset + pitch + 47), offset, pitch, 3, 2, table, token));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            NativeSceneInspectionImage.Decode(rows, offset, pitch, 3, 2, table, cancellation.Token));
    }

    /// <summary>The public constructor adopts the arrays, copies the table and checks lengths and every pixel.</summary>
    [Fact]
    public void ConstructorAdoptsArraysAndRefusesIncoherentPixels()
    {
        uint[] instances = [1, 0];
        uint[] triangles = [4, 0];
        float[] depths = [.5f, 0];
        ScenePoseInstance[] table = [new(0, 0, 0, null)];
        var image = new NativeSceneInspectionImage(2, 1, instances, triangles, depths, table);
        Assert.Same(instances, image.InstancePlusOne);
        Assert.Same(triangles, image.TrianglePlusOne);
        Assert.Same(depths, image.Depth);
        Assert.NotSame(table, image.Instances);
        Assert.Throws<ArgumentException>(() =>
            new NativeSceneInspectionImage(2, 1, [1, 0, 0], triangles, depths, table));
        Assert.Throws<ArgumentException>(() => new NativeSceneInspectionImage(2, 1, [1, 0], [4, 0], [.5f, .5f], table));
        Assert.Throws<ArgumentException>(() => new NativeSceneInspectionImage(2, 1, [2, 0], [4, 0], [.5f, 0], table));
        Assert.Throws<ArgumentException>(() => new NativeSceneInspectionImage(2, 1, [1, 0], [0, 0], [.5f, 0], table));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new NativeSceneInspectionImage(0, 1, [], [], [], table));
    }

    /// <summary>Node one covers columns 0 to 5 and node two columns 2 to 7, in the requested order and depths.</summary>
    /// <param name="nearFirst">Whether the nearer node is drawn first.</param>
    /// <param name="swapDepths">Whether node two is the nearer.</param>
    /// <returns>The nodes in draw order.</returns>
    private static (uint Id, int X, int Width, float Depth)[] Overlap(bool nearFirst, bool swapDepths)
    {
        var one = (Id: 1u, X: 0, Width: 6, Depth: swapDepths ? Far : Near);
        var two = (Id: 2u, X: 2, Width: 6, Depth: swapDepths ? Near : Far);
        var near = swapDepths ? two : one;
        var far = swapDepths ? one : two;
        return nearFirst ? [near, far] : [far, near];
    }

    /// <summary>Draws each node as one covering triangle in its own viewport and decodes the integer target.</summary>
    /// <param name="nodes">Instance word, left column, width and depth of each node, in draw order.</param>
    /// <param name="sharedDepth">Whether one depth buffer is shared by every node, as the whole-frame pass shares it.</param>
    /// <param name="token">Cancellation while compiling and decoding.</param>
    /// <returns>The decoded image.</returns>
    private static NativeSceneInspectionImage DrawNodes(IEnumerable<(uint Id, int X, int Width, float Depth)> nodes,
        bool sharedDepth, CancellationToken token)
    {
        using var harness = new SceneShaderGpuHarness(FixtureVertex, string.Empty, Width, Height,
            Format.R32G32B32A32_UInt, 1, sharedDepth, new Dictionary<int, Vector4[]>(), new Color4(0, 0, 0, 0), token);
        var pipeline = harness.Pipeline("FixtureVS", "PSInspection", Replace(), false, token);
        foreach (var node in nodes)
        {
            harness.Draw(pipeline, Constants(node.Id, node.Depth), node.X, 0, node.Width, Height);
        }

        var (pixels, pitch) = harness.Read<byte>();
        return NativeSceneInspectionImage.Decode(pixels, 0, pitch, Width, Height, Instances(3), token);
    }

    /// <summary>An unlit inspection draw of one instance word at one depth, opaque or masked.</summary>
    /// <param name="instancePlusOne">The instance word the draw writes.</param>
    /// <param name="depth">The fixture triangle's depth.</param>
    /// <param name="mode">The shader alpha mode: zero opaque, one mask.</param>
    /// <param name="cutoff">The mask cutoff.</param>
    /// <returns>The complete constants.</returns>
    private static SceneShaderConstants Constants(uint instancePlusOne, float depth, float mode = 0, float cutoff = 0)
    {
        return new SceneShaderConstants(Matrix4x4.Identity, Vector4.One, Vector4.Zero, Vector4.Zero,
            new Vector4(mode, cutoff, 1, 0),
            specularColor: new Vector3(0, BitConverter.UInt32BitsToSingle(instancePlusOne), 0),
            viewDepthOffset: new Vector4(depth, 0, 0, 0));
    }

    /// <summary>A placeholder instance table of the given length; these draws index it only by number.</summary>
    /// <param name="count">The number of instances.</param>
    /// <returns>The table.</returns>
    private static ScenePoseInstance[] Instances(int count)
    {
        return Enumerable.Range(0, count).Select(static node => new ScenePoseInstance(node, 0, 0, null)).ToArray();
    }

    /// <summary>
    ///     Orders a world node of two triangles, a sky node of one and a hidden node of two, seen from in front, with or
    ///     without the sky declared as the schedule's background phase.
    /// </summary>
    /// <param name="background">Whether the sky is the declared background phase.</param>
    /// <returns>The pose, its updated view layout and the updated draw order.</returns>
    private static (ScenePoseWorkspace Pose, ScenePresentationWorkspace Presentation, SceneDrawOrder Order) Ordered(
        bool background)
    {
        var token = TestContext.Current.CancellationToken;
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var document = new ModelDocument("inspection", "order", [new SceneDefinition("scene", [0, 1, 2])],
            [
                new SceneNode("world", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("sky", Matrix4x4.Identity, meshIndex: 1, presentation: new SceneNodePresentation(true)),
                new SceneNode("hidden", Matrix4x4.Identity, meshIndex: 0) { Visible = false }
            ],
            [
                new SceneMesh("world",
                [
                    new ScenePrimitive("first", vertices, [0, 1, 2], 0),
                    new ScenePrimitive("second", vertices, [0, 1, 2], 0)
                ]),
                new SceneMesh("sky", [new ScenePrimitive("sky", vertices, [0, 1, 2], 0)])
            ], [new SceneMaterial("opaque", Vector4.One)], [], []);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(5, pose.Instances.Count);
        Assert.Equal(new ScenePoseInstance(1, 1, 0, null), pose.Instances[2]);
        var presentation = ScenePresentationWorkspace.CreateForPose(pose);
        var frame = OrderCamera();
        presentation.Update(pose, frame, token);
        var order = new SceneDrawOrder(pose, presentation,
            drawSchedule: background ? new NativeSceneDrawSchedule(document, 0, [], [2]) : null);
        order.Update(new SceneRenderParameters(frame, Vector3.Zero, Vector3.UnitY, 1, Vector3.Zero), presentation,
            token);
        return (pose, presentation, order);
    }

    /// <summary>A perspective camera five units in front of the order fixture, looking at it.</summary>
    /// <returns>The camera frame.</returns>
    private static CameraFrame OrderCamera()
    {
        return new CameraFrame(new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, .1f, 100), 1);
    }

    /// <summary>
    ///     Copied rows of a three-by-two target at an offset and pitch, with 0xFF in every byte outside the pixels;
    ///     one pixel of the top row can be replaced to make the copy incoherent.
    /// </summary>
    /// <param name="offset">The top row's byte offset.</param>
    /// <param name="pitch">The row pitch.</param>
    /// <param name="replacements">(x, instance word, triangle word, depth bits, raster bits) for top-row pixels.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Rows(int offset, int pitch,
        params (int X, uint Instance, uint Triangle, uint Depth, uint Raster)[] replacements)
    {
        var rows = new byte[offset + pitch * 2];
        Array.Fill(rows, (byte)0xFF);
        (uint, uint, uint, uint)[] pixels =
        [
            (2, 3, Bits(.25f), Bits(.25f)), (0, 0, 0, 0), (1, 1, Bits(1), Bits(1)),
            (1, 7, 0, 0), (2, 2, Bits(.5f), Bits(.5f)), (0, 0, 0, 0)
        ];
        foreach (var changed in replacements)
        {
            pixels[changed.X] = (changed.Instance, changed.Triangle, changed.Depth, changed.Raster);
        }

        for (var index = 0; index < pixels.Length; index++)
        {
            var at = offset + index / 3 * pitch + index % 3 * 16;
            var (instance, triangle, depth, raster) = pixels[index];
            BinaryPrimitives.WriteUInt32LittleEndian(rows.AsSpan(at), instance);
            BinaryPrimitives.WriteUInt32LittleEndian(rows.AsSpan(at + 4), triangle);
            BinaryPrimitives.WriteUInt32LittleEndian(rows.AsSpan(at + 8), depth);
            BinaryPrimitives.WriteUInt32LittleEndian(rows.AsSpan(at + 12), raster);
        }

        return rows;
    }

    /// <summary>Decodes the three-by-two test rows at offset 512 and pitch 64.</summary>
    /// <param name="rows">The bytes.</param>
    /// <param name="table">The instance table.</param>
    /// <param name="token">Cancellation.</param>
    /// <returns>The image.</returns>
    private static NativeSceneInspectionImage Decode(byte[] rows, ScenePoseInstance[] table, CancellationToken token)
    {
        return NativeSceneInspectionImage.Decode(rows, 512, 64, 3, 2, table, token);
    }

    /// <summary>The IEEE bits of a single.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The bits.</returns>
    private static uint Bits(float value)
    {
        return BitConverter.SingleToUInt32Bits(value);
    }
}
