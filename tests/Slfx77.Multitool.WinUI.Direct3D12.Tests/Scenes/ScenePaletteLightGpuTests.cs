// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;
using Range = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     Draws the production palette light program with the route's production root signature, pipelines, constants and
///     arena, on WARP and on the preferred adapter, and compares every pixel with the CPU evaluator run on the GPU's own
///     interpolated inputs (the test-only capture).
/// </summary>
/// <remarks>
///     The quad covers the whole target under an identity view-projection; EngineFromWorld scales world by 100 so the
///     integer kinds see whole engine units. Pixels whose analytic input lies near a floor boundary are not special: the
///     comparison uses the GPU's own captured floats, so the CPU floors exactly what the GPU floored.
/// </remarks>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ScenePaletteLightGpuTests
{
    private const string WindowsReason = "The palette light route requires Windows D3D12 and D3DCompiler.";
    private static readonly Format ColorFormat = Format.B8G8R8A8_UNorm_SRgb;

    /// <summary>Reports whether native calls are available.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    ///     Every display byte of every channel comes back unchanged through the linear table and the sRGB target, on WARP
    ///     and on the preferred adapter. Near miss: a table built from a 2.2 power misses at least one value.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(true)]
    [InlineData(false)]
    public void DisplayBytesSurviveTheLinearTable(bool warpOnly)
    {
        for (var channel = 0; channel < 3; channel++)
        {
            var entries = Enumerable.Range(0, 256).Select(value => new ScenePaletteEntry(
                (byte)(channel == 0 ? value : 0), (byte)(channel == 1 ? value : 0), (byte)(channel == 2 ? value : 0),
                255)).ToArray();
            var (png, image, digest) = Png(256, 1, static (x, _) => x);
            var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
                new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant,
                    [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)]),
                new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"));
            var environment = FixtureEnvironment([], [image], palette: Palette(entries));
            var frame = Draw(warpOnly, png, program, environment, 256, 1, 1);
            for (var x = 0; x < 256; x++)
            {
                Assert.Equal(entries[x] with { A = 255 }, frame.Pixel(x, 0));
            }
        }

        Assert.Contains(Enumerable.Range(0, 256), static value =>
            Math.Abs(Math.Pow(value / 255.0, 2.2) - ScenePaletteLightGpuData.SrgbToLinear(value)) > 1 / 512.0);
    }

    /// <summary>
    ///     A per-pixel octagonal ramp, a screen-linear vertex row and a quadratic falloff each equal the CPU evaluator on
    ///     the captured engine position, depth and interpolated light, pixel for pixel, at one and four samples.
    /// </summary>
    /// <param name="kind">0 ramp, 1 vertex, 2 quadratic.</param>
    /// <param name="samples">The sample count.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(0, 1)]
    [InlineData(0, 4)]
    [InlineData(1, 1)]
    [InlineData(1, 4)]
    [InlineData(2, 1)]
    public void KernelEqualsTheEvaluatorOnItsOwnInputs(int kind, int samples)
    {
        var (png, image, digest) = Png(16, 16, static (x, y) => (x * 16 + y) & 0x3F);
        var term = kind switch
        {
            0 => ScenePaletteLightTerm.OctagonalRampRow("lights", ScenePaletteLightValue.FromLiteral(13),
                ScenePaletteLightValue.FromLiteral(14), ScenePaletteLightValue.FromLiteral(13),
                ScenePaletteLightAxis.X, ScenePaletteLightAxis.Y),
            1 => ScenePaletteLightTerm.OctagonalStepRow("lights", ScenePaletteLightValue.FromLiteral(14),
                ScenePaletteLightValue.FromLiteral(13), ScenePaletteLightValue.FromLiteral(8),
                firstAxis: ScenePaletteLightAxis.X, secondAxis: ScenePaletteLightAxis.Y),
            _ => ScenePaletteLightTerm.QuadraticFalloff("lights", ScenePaletteLightFrame.World,
                SceneCompareFunction.LessEqual, ScenePaletteLightAccumulation.SumThenTruncate)
        };
        var evaluation = kind == 1 ? ScenePaletteLightEvaluation.Vertex : ScenePaletteLightEvaluation.Pixel;
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(evaluation, [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], [term],
                minimum: 0, maximum: 15),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift");
        var light = new ScenePaletteLight(new Vector3(30, 20, 0), 80, intensity: 15, slope: 15.0 / 6400);
        var environment = new ScenePaletteLightEnvironment(EnvironmentId, Matrix4x4.CreateScale(100),
            [new ScenePaletteLightState("default")], [ShiftTable("shift", 16)],
            [
                new ScenePaletteLightPalette("gray", Palette(Enumerable.Range(0, 256)
                    .Select(static i => new ScenePaletteEntry((byte)i, (byte)(255 - i), (byte)(i * 7), 255))))
            ],
            [new ScenePaletteLightSet("lights", [light])], images: [image]);
        var frame = Draw(true, png, program, environment, 64, 64, (uint)samples);
        var evaluator = new ScenePaletteLightEvaluator(environment);
        var mismatches = 0;
        for (var y = 0; y < 64; y++)
        {
            for (var x = 0; x < 64; x++)
            {
                var capture = frame.Capture(x, y);
                var point = new ScenePaletteLightPoint(capture.Engine, capture.Depth, Vector3.Zero);
                var row = kind == 1
                    ? evaluator.RowOfInterpolated(program.Row, capture.Light, point, 0)
                    : evaluator.RowOf(program.Row, evaluator.Light(program.Row, point, 0), point, 0);
                var expected = evaluator.Decode(program, evaluator.Code(program, (int)capture.Texel, row, 0), 0);
                if (row != capture.Row || (samples == 1 && expected != frame.Pixel(x, y)))
                {
                    mismatches++;
                }
            }
        }

        Assert.Equal(0, mismatches);
    }

    /// <summary>
    ///     At four samples the centroid-interpolated vertex light stays between its triangle's vertex values: rows past
    ///     the reachable ones hold a sentinel color that no resolved pixel shows.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void EdgePixelsNeverReachSentinelRows()
    {
        var (png, image, digest) = Png(4, 4, static (_, _) => 1);
        var input = new ScenePaletteLightInput("light", ScenePaletteLightInputDomain.Vertex,
            SceneAttributeComponentType.Int32);
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Vertex,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.FromInput(input))], shift: 8,
                interpolation: ScenePaletteLightInterpolation.Perspective, minimum: 0, maximum: 0x3FF),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "rows");
        var rows = new byte[8 * 256];
        for (var row = 0; row < 8; row++)
        {
            for (var index = 0; index < 256; index++)
            {
                rows[row * 256 + index] = (byte)(row < 4 ? row + 10 : 200);
            }
        }

        var table = new ScenePaletteLightTable("rows", ScenePaletteLightTableLayout.IndexRemap,
            new ScenePaletteTable("rows", "fixture", "fixture", rows));
        var environment = FixtureEnvironment([table], [image]);
        var frame = Draw(true, png, program, environment, 37, 23, 4, [0, 0x3FF, 0x3FF, 0]);
        for (var y = 0; y < 23; y++)
        {
            for (var x = 0; x < 37; x++)
            {
                Assert.NotEqual(new ScenePaletteEntry(200, 200, 200, 255), frame.Pixel(x, y));
            }
        }
    }

    /// <summary>
    ///     The per-draw Instance row the CPU computes drives the draw: the evaluator gives row 12 from the uncorrected eye
    ///     and the drawn pixel is row 12's color, so the GPU takes the packed row rather than evaluating its own.
    /// </summary>
    /// <remarks>
    ///     This proves only that the packed row reaches the pixel; the GPU never sees the eye here. Eye selection (the
    ///     uncorrected eye, not a sky or billboard node's corrected one) rests on the evaluator test
    ///     ScenePaletteLightEvaluatorTests.BillboardInstanceReadsTheUncorrectedEye and on the foundation's Windows
    ///     renderer gate (DESIGN 6.3, the billboard eye), since the route is not linked into these portable tests.
    /// </remarks>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void InstanceRowPackedByTheCpuDrivesTheDraw()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var term = ScenePaletteLightTerm.OctagonalStepRow("player", ScenePaletteLightValue.FromLiteral(14),
            ScenePaletteLightValue.FromLiteral(13), ScenePaletteLightValue.Zero);
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Instance,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], [term]),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift");
        var environment = FixtureEnvironment([ShiftTable("shift", 16)], [image],
        [
            new ScenePaletteLightSet("player",
                [new ScenePaletteLight(Vector3.Zero, 320, attachment: ScenePaletteLightAttachment.Eye)])
        ]);
        var evaluator = new ScenePaletteLightEvaluator(environment);
        var bearing = 340 / MathF.Sqrt(2);
        var point = ScenePaletteLightPoint.ForInstance(environment, Matrix4x4.Identity, Vector3.Zero,
            new Vector3(bearing, 0, bearing), -Vector3.UnitZ);
        var row = (int)evaluator.RowOf(program.Row, evaluator.Light(program.Row, point, 0), point, 0);
        Assert.Equal(12, row);
        var frame = Draw(true, png, program, environment, 4, 4, 1, instanceRow: row);
        Assert.Equal(new ScenePaletteEntry(12, 12, 12, 255), frame.Pixel(1, 1));
    }

    /// <summary>Both passes disable blending; inspection writes uint4 at one sample; sidedness and winding set culling.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void PipelinesDisableBlendingAndFollowSidedness()
    {
        using var fixture = new ShaderPipelineGpuFixture(true);
        var pipelines = fixture.Own(new ShaderPipelineResources(fixture.Device, 4));
        pipelines.Initialize(new VersionedRootSignatureDescription(ScenePaletteLightPipelines.CreateRootDescription()),
            cancellationToken: TestContext.Current.CancellationToken);
        var source = ScenePaletteLightShaderCompileTests.Source();
        var vertex = ScenePaletteLightPipelines.Compile(source, ScenePaletteLightPipelines.VertexEntry,
            ScenePaletteLightPipelines.VertexProfile);
        var color = ScenePaletteLightPipelines.Compile(source, ScenePaletteLightPipelines.ColorEntry,
            ScenePaletteLightPipelines.PixelProfile);
        var inspection = ScenePaletteLightPipelines.Compile(source, ScenePaletteLightPipelines.InspectionEntry,
            ScenePaletteLightPipelines.PixelProfile);
        var colorPipeline = ScenePaletteLightPipelines.Describe(pipelines.RootSignature, vertex, color, 0, false, true,
            false, false, 4, ColorFormat, Format.D32_Float);
        var inspectionPipeline = ScenePaletteLightPipelines.Describe(pipelines.RootSignature, vertex, inspection, 0,
            true, false, true, false, 4, ColorFormat, Format.D32_Float);
        Assert.False(colorPipeline.BlendState.RenderTarget[0].BlendEnable);
        Assert.False(inspectionPipeline.BlendState.RenderTarget[0].BlendEnable);
        Assert.Equal(CullMode.Back, colorPipeline.RasterizerState.CullMode);
        Assert.False(colorPipeline.RasterizerState.FrontCounterClockwise);
        Assert.Equal(CullMode.None, inspectionPipeline.RasterizerState.CullMode);
        Assert.Equal(1u, inspectionPipeline.SampleDescription.Count);
        Format[] integer = [Format.R32G32B32A32_UInt];
        Assert.Equal(integer, inspectionPipeline.RenderTargetFormats);
        var token = TestContext.Current.CancellationToken;
        Assert.NotNull(pipelines.CreateGraphics(0, colorPipeline, token));
        Assert.NotNull(pipelines.CreateGraphics(1, inspectionPipeline, token));
    }

    /// <summary>Draws one full-target quad of the program and reads back the color and the capture.</summary>
    private static Frame Draw(bool warpOnly, byte[] png, ScenePaletteLightProgram program,
        ScenePaletteLightEnvironment environment, int width, int height, uint samples, int[]? vertexLight = null,
        int instanceRow = 0)
    {
        var token = TestContext.Current.CancellationToken;
        using var fixture = new ShaderPipelineGpuFixture(warpOnly);
        var device = fixture.Device;
        var commands = fixture.Commands;
        var material = ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program, true);
        var streams = vertexLight is null ? null : new[] { Ints("light", SceneAttributeDomain.Vertex, 1, vertexLight) };
        var document = Document([material], [png], [Quad(0, streams)]);
        var layout = ScenePaletteLightInputLayout.Create(program);
        var data = ScenePaletteLightGpuData.Build(document, environment, [0], [(0, 0)], [], token);

        var pipelines = fixture.Own(new ShaderPipelineResources(device, 1));
        pipelines.Initialize(new VersionedRootSignatureDescription(ScenePaletteLightPipelines.CreateRootDescription()),
            cancellationToken: token);
        var source = ScenePaletteLightShaderCompileTests.Source();
        var vertex = ScenePaletteLightPipelines.Compile(source, ScenePaletteLightPipelines.VertexEntry,
            ScenePaletteLightPipelines.VertexProfile, ScenePaletteLightPipelines.Macros(layout.Signature));
        var pixel = ScenePaletteLightPipelines.Compile(source, ScenePaletteLightPipelines.ColorEntry,
            ScenePaletteLightPipelines.PixelProfile);
        var pipeline = pipelines.CreateGraphics(0, ScenePaletteLightPipelines.Describe(pipelines.RootSignature, vertex,
            pixel, layout.Signature, false, false, true, false, samples, ColorFormat, Format.D32_Float), token);

        var arena = Upload(fixture, data.Bytes);
        var posed = new byte[4 * NativeSceneVertexLayout.Stride];
        var quad = document.Meshes[0].Primitives[0];
        for (var index = 0; index < 4; index++)
        {
            var vertexData = quad.Vertices[index];
            var at = index * NativeSceneVertexLayout.Stride;
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at), vertexData.Position.X);
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at + 4), vertexData.Position.Y);
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at + 8), 0.5f);
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at + NativeSceneVertexLayout.BaseColorTexCoordOffset),
                vertexData.TexCoord.X);
            BinaryPrimitives.WriteSingleLittleEndian(
                posed.AsSpan(at + NativeSceneVertexLayout.BaseColorTexCoordOffset + 4), vertexData.TexCoord.Y);
        }

        var vertices = Upload(fixture, posed);
        var indices = new byte[24];
        int[] order = [0, 1, 2, 0, 2, 3];
        for (var index = 0; index < 6; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(indices.AsSpan(index * 4), order[index]);
        }

        var indexBuffer = Upload(fixture, indices);
        ID3D12Resource? lights = null;
        if (vertexLight is not null)
        {
            var bytes = new byte[16];
            for (var index = 0; index < 4; index++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(index * 4), vertexLight[index]);
            }

            lights = Upload(fixture, bytes);
        }

        var captureBytes = (ulong)(width * height * 32);
        var capture = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, ResourceDescription.Buffer(captureBytes, ResourceFlags.AllowUnorderedAccess),
            ResourceStates.UnorderedAccess));
        var colorDescription = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, (uint)width, (uint)height, 1, 1,
            samples, 0, ResourceFlags.AllowRenderTarget);
        var color = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, colorDescription, ResourceStates.RenderTarget));
        var depth = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, ResourceDescription.Texture2D(Format.D32_Float, (uint)width, (uint)height, 1, 1, samples, 0,
                ResourceFlags.AllowDepthStencil), ResourceStates.DepthWrite, new ClearValue(Format.D32_Float, 1f)));
        var colorViews = fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.RenderTargetView, 1, false));
        colorViews.Initialize(token);
        var colorView = fixture.Own(colorViews.Allocate());
        device.CreateRenderTargetView(color, new RenderTargetViewDescription
        {
            Format = ColorFormat,
            ViewDimension = samples > 1
                ? RenderTargetViewDimension.Texture2DMultisampled
                : RenderTargetViewDimension.Texture2D
        }, colorView.Cpu());
        var depthViews = fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.DepthStencilView, 1, false));
        depthViews.Initialize(token);
        var depthView = fixture.Own(depthViews.Allocate());
        device.CreateDepthStencilView(depth, new DepthStencilViewDescription
        {
            Format = Format.D32_Float,
            ViewDimension = samples > 1
                ? DepthStencilViewDimension.Texture2DMultisampled
                : DepthStencilViewDimension.Texture2D
        }, depthView.Cpu());

        commands.RSSetViewport(new Viewport(0, 0, width, height, 0, 1));
        commands.RSSetScissorRect(width, height);
        commands.OMSetRenderTargets(colorView.Cpu(), depthView.Cpu());
        commands.ClearRenderTargetView(colorView.Cpu(), new Color4(1, 0, 1, 0));
        commands.ClearDepthStencilView(depthView.Cpu(), ClearFlags.Depth, 1, 0);
        var words = ScenePaletteLightConstants.Pack(Matrix4x4.Identity, environment.EngineFromWorld, Vector3.Zero,
            -Vector3.UnitZ, Vector3.Zero, ScenePaletteLightConstants.Capture, 0, data.MaterialOffsets[0],
            data.FaceTables.TryGetValue((0, 0), out var faces) ? faces : ScenePaletteLightConstants.None,
            ScenePaletteLightConstants.None, ScenePaletteLightConstants.None, 1, instanceRow, 0,
            program.Row.Evaluation == ScenePaletteLightEvaluation.Instance
                ? ScenePaletteLightConstants.InstanceRowPresent
                : 0, (uint)width);
        commands.SetGraphicsRootSignature(pipelines.RootSignature);
        commands.SetPipelineState(pipeline);
        for (var index = 0; index < words.Length; index++)
        {
            commands.SetGraphicsRoot32BitConstant(ScenePaletteLightPipelines.ConstantsRootParameter, words[index],
                (uint)index);
        }

        commands.SetGraphicsRootShaderResourceView(ScenePaletteLightPipelines.ArenaRootParameter,
            arena.GPUVirtualAddress);
        commands.SetGraphicsRootUnorderedAccessView(ScenePaletteLightPipelines.CaptureRootParameter,
            capture.GPUVirtualAddress);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        commands.IASetVertexBuffers(0, new VertexBufferView(vertices.GPUVirtualAddress, (uint)posed.Length,
            (uint)NativeSceneVertexLayout.Stride));
        if (lights is not null)
        {
            commands.IASetVertexBuffers((uint)ScenePaletteLightInputLayout.IntegerSlot,
                new VertexBufferView(lights.GPUVirtualAddress, 16, 4));
        }

        commands.IASetIndexBuffer(new IndexBufferView(indexBuffer.GPUVirtualAddress, 24, Format.R32_UInt));
        commands.DrawIndexedInstanced(6, 1, 0, 0, 0);
        return ReadBack(fixture, color, colorDescription, samples, capture, captureBytes, width, height);
    }

    /// <summary>Copies bytes into a new upload-heap buffer.</summary>
    private static ID3D12Resource Upload(ShaderPipelineGpuFixture fixture, byte[] bytes)
    {
        var resource = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.UploadHeapProperties, HeapFlags.None,
            ResourceDescription.Buffer((ulong)Math.Max(bytes.Length, 16)),
            ResourceStates.GenericRead));
        var mapped = resource.Map<byte>(0, bytes.Length);
        try
        {
            bytes.CopyTo(mapped);
        }
        finally
        {
            resource.Unmap(0);
        }

        return resource;
    }

    /// <summary>Resolves, reads the color target and the capture back.</summary>
    private static Frame ReadBack(ShaderPipelineGpuFixture fixture, ID3D12Resource color,
        ResourceDescription colorDescription, uint samples, ID3D12Resource capture, ulong captureBytes, int width,
        int height)
    {
        var device = fixture.Device;
        var commands = fixture.Commands;
        var source = color;
        var description = colorDescription;
        if (samples > 1)
        {
            description = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, (uint)width, (uint)height, 1, 1);
            source = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
                HeapFlags.None, description, ResourceStates.ResolveDest));
            commands.ResourceBarrierTransition(color, ResourceStates.RenderTarget, ResourceStates.ResolveSource);
            commands.ResolveSubresource(source, 0, color, 0, ColorFormat);
            commands.ResourceBarrierTransition(source, ResourceStates.ResolveDest, ResourceStates.CopySource);
        }
        else
        {
            commands.ResourceBarrierTransition(color, ResourceStates.RenderTarget, ResourceStates.CopySource);
        }

        var footprints = new PlacedSubresourceFootPrint[1];
        device.GetCopyableFootprints(description, 0, 1, 0, footprints, new uint[1], new ulong[1], out var bytes);
        var readback = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.ReadbackHeapProperties,
            HeapFlags.None, ResourceDescription.Buffer(bytes), ResourceStates.CopyDest));
        commands.CopyTextureRegion(new TextureCopyLocation(readback, footprints[0]), 0, 0, 0,
            new TextureCopyLocation(source));
        commands.ResourceBarrierTransition(capture, ResourceStates.UnorderedAccess, ResourceStates.CopySource);
        var captureReadback = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.ReadbackHeapProperties, HeapFlags.None, ResourceDescription.Buffer(captureBytes),
            ResourceStates.CopyDest));
        commands.CopyBufferRegion(captureReadback, 0, capture, 0, captureBytes);
        fixture.ExecuteAndWait();
        var pitch = checked((int)footprints[0].Footprint.RowPitch);
        var pixels = readback.Map<byte>(0, checked((int)bytes)).ToArray();
        readback.Unmap(0, new Range(0, 0));
        var captured = captureReadback.Map<byte>(0, checked((int)captureBytes)).ToArray();
        captureReadback.Unmap(0, new Range(0, 0));
        return new Frame(pixels, pitch, captured, width);
    }

    /// <summary>A read-back frame.</summary>
    /// <param name="pixels">The BGRA rows.</param>
    /// <param name="pitch">The row pitch.</param>
    /// <param name="capture">The 32-byte capture records.</param>
    /// <param name="width">The width.</param>
    private sealed class Frame(byte[] pixels, int pitch, byte[] capture, int width)
    {
        /// <summary>One pixel's display color.</summary>
        internal ScenePaletteEntry Pixel(int x, int y)
        {
            var at = y * pitch + x * 4;
            return new ScenePaletteEntry(pixels[at + 2], pixels[at + 1], pixels[at], 255);
        }

        /// <summary>One pixel's captured inputs.</summary>
        internal (Vector3 Engine, float Depth, float Light, uint Texel, int Row) Capture(int x, int y)
        {
            var at = (y * width + x) * 32;
            var words = capture.AsSpan(at, 32);
            return (new Vector3(BinaryPrimitives.ReadSingleLittleEndian(words),
                    BinaryPrimitives.ReadSingleLittleEndian(words[4..]),
                    BinaryPrimitives.ReadSingleLittleEndian(words[8..])),
                BinaryPrimitives.ReadSingleLittleEndian(words[12..]),
                BinaryPrimitives.ReadSingleLittleEndian(words[16..]),
                BinaryPrimitives.ReadUInt32LittleEndian(words[20..]),
                BinaryPrimitives.ReadInt32LittleEndian(words[24..]));
        }
    }
}
