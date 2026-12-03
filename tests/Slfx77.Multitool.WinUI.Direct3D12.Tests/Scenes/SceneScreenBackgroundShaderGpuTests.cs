// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;
using Xunit;
using Range = Vortice.Direct3D12.Range;
using ShaderResourceViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     Draws the production screen background program with the production root signature, pipeline description and draw
///     recording, and reads every pixel back.
/// </summary>
/// <remarks>
///     <para>
///         The program is read from the checkout and compiled with the scene's strict policy (the linked
///         <c>SceneShaderCompiler</c>); the root signature, pipeline state and draw come from the linked
///         <c>SceneScreenBackgroundPipeline</c>, so these cases run exactly what the renderer's pass records. The targets
///         mirror the scene's: typeless BGRA color with an sRGB view at one or four samples, a D32 depth target bound but
///         neither tested nor written, and the scene's sRGB resolve of four samples.
///     </para>
///     <para>
///         Every texel of the stretch images has its own color, so a pixel showing the wrong texel cannot pass. The
///         expectations come from <see cref="ScreenBackgroundSampling.SourceIndex" />, whose values its own suite pins
///         from the definition. The renderer's upload banks, content-key cache and command order need the Windows
///         renderer and are not run here.
///     </para>
/// </remarks>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class SceneScreenBackgroundShaderGpuTests
{
    private const string WindowsReason = "The screen background pass requires Windows D3D12 and D3DCompiler.";

    /// <summary>Reports whether native calls are available; Windows device and shader failures remain test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>The production background program uses inset-local pixels and leaves the full readback's bars black.</summary>
    /// <param name="width">Full target width.</param>
    /// <param name="height">Full target height.</param>
    /// <param name="samples">One or four color/depth samples.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(10, 4, 1)]
    [InlineData(10, 4, 4)]
    [InlineData(4, 10, 1)]
    [InlineData(4, 10, 4)]
    [InlineData(9, 4, 1)]
    [InlineData(9, 4, 4)]
    public void ContainedBackgroundKeepsBlackBarsAndTexelOrigin(int width, int height, int samples)
    {
        uint[] texels =
        [
            ScreenBackgroundPixels.Pack(255, 0, 0), ScreenBackgroundPixels.Pack(0, 255, 0),
            ScreenBackgroundPixels.Pack(0, 0, 255), ScreenBackgroundPixels.Pack(255, 255, 255)
        ];
        var pixels = Render(texels, 2, 2, width, height, (uint)samples, true, 1);
        Assert.Equal(width * height, pixels.Length);
        var left = (width - 4) / 2;
        var top = (height - 4) / 2;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var expected = x < left || x >= left + 4 || y < top || y >= top + 4
                    ? ScreenBackgroundPixels.Pack(0, 0, 0)
                    : texels[(y - top) / 2 * 2 + (x - left) / 2];
                Assert.Equal(expected, pixels[y * width + x]);
            }
        }
    }

    /// <summary>
    ///     Every target pixel shows exactly the texel <see cref="ScreenBackgroundSampling.SourceIndex" /> names on each axis:
    ///     enlarged, reduced, at the image's own size (an image computed at the viewport's size), portrait and at one and
    ///     four samples.
    /// </summary>
    /// <param name="imageWidth">The image width.</param>
    /// <param name="imageHeight">The image height.</param>
    /// <param name="targetWidth">The target width.</param>
    /// <param name="targetHeight">The target height.</param>
    /// <param name="samples">The target's sample count.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(3, 2, 1, 1, 1)]
    [InlineData(3, 2, 1, 1, 4)]
    [InlineData(3, 2, 17, 13, 1)]
    [InlineData(3, 2, 17, 13, 4)]
    [InlineData(17, 13, 17, 13, 4)]
    [InlineData(426, 400, 1920, 1080, 1)]
    [InlineData(426, 400, 1920, 1080, 4)]
    [InlineData(1920, 1080, 1920, 1080, 1)]
    [InlineData(1920, 1080, 1920, 1080, 4)]
    [InlineData(854, 480, 1080, 1920, 1)]
    [InlineData(4096, 1, 3840, 2160, 1)]
    public void StretchIsTheIntegerMap(int imageWidth, int imageHeight, int targetWidth, int targetHeight, int samples)
    {
        var texels = new uint[imageWidth * imageHeight];
        for (var index = 0; index < texels.Length; index++)
        {
            texels[index] = ScreenBackgroundPixels.Pack((byte)index, (byte)(index >> 8), (byte)(index >> 16));
        }

        var pixels = Render(texels, imageWidth, imageHeight, targetWidth, targetHeight, (uint)samples, true);
        var mismatches = 0;
        var first = "";
        for (var y = 0; y < targetHeight; y++)
        {
            var row = ScreenBackgroundSampling.SourceIndex(y, targetHeight, imageHeight);
            for (var x = 0; x < targetWidth; x++)
            {
                var expected =
                    texels[row * imageWidth + ScreenBackgroundSampling.SourceIndex(x, targetWidth, imageWidth)];
                var actual = pixels[y * targetWidth + x];
                if (actual == expected)
                {
                    continue;
                }

                if (mismatches++ == 0)
                {
                    first = $"pixel ({x}, {y}) shows 0x{actual:X8}, expected 0x{expected:X8}";
                }
            }
        }

        if (mismatches != 0)
        {
            Assert.Fail($"{mismatches} pixels differ from the integer map; first: {first}");
        }
    }

    /// <summary>
    ///     Every display byte of every channel comes back unchanged through the sRGB view, the sRGB target and the sRGB
    ///     resolve of four equal samples, on WARP and on the preferred adapter (a hardware one when present, else WARP).
    /// </summary>
    /// <param name="samples">The target's sample count.</param>
    /// <param name="warpOnly">Whether WARP is selected explicitly instead of preferring a hardware adapter.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(1, false)]
    [InlineData(4, false)]
    public void DisplayBytesSurviveTheSrgbRoundTrip(int samples, bool warpOnly)
    {
        var ramp = new uint[256 * 3];
        for (var value = 0; value < 256; value++)
        {
            ramp[value] = ScreenBackgroundPixels.Pack((byte)value, 0, 0);
            ramp[256 + value] = ScreenBackgroundPixels.Pack(0, (byte)value, 0);
            ramp[512 + value] = ScreenBackgroundPixels.Pack(0, 0, (byte)value);
        }

        var pixels = Render(ramp, 256, 3, 256, 3, (uint)samples, warpOnly);
        Assert.Equal(ramp, pixels);
    }

    /// <summary>
    ///     The pass's pipeline is opaque, depth-free and cull-free at the scene's color and depth formats, for both of the
    ///     scene's sample counts, and the production program compiles under the scene's strict warnings-as-errors policy.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void PipelineIsOpaqueDepthFreeAndCullFreeAtTheScenesFormats()
    {
        var token = TestContext.Current.CancellationToken;
        using var fixture = new ShaderPipelineGpuFixture(true);
        var pipelines = fixture.Own(new ShaderPipelineResources(fixture.Device, 2));
        pipelines.Initialize(
            new VersionedRootSignatureDescription(SceneScreenBackgroundPipeline.CreateRootDescription()),
            cancellationToken: token);
        var (vertex, pixel) = CompileProduction();
        uint[] sampleCounts = [1, 4];
        for (var slot = 0; slot < sampleCounts.Length; slot++)
        {
            var description = SceneScreenBackgroundPipeline.CreatePipelineDescription(pipelines.RootSignature, vertex,
                pixel, sampleCounts[slot]);
            Assert.False(description.DepthStencilState.DepthEnable);
            Assert.Equal(DepthWriteMask.Zero, description.DepthStencilState.DepthWriteMask);
            Assert.False(description.DepthStencilState.StencilEnable);
            Assert.Equal(CullMode.None, description.RasterizerState.CullMode);
            Assert.Equal(FillMode.Solid, description.RasterizerState.FillMode);
            Assert.False(description.BlendState.RenderTarget[0].BlendEnable);
            Assert.Equal(ColorWriteEnable.All, description.BlendState.RenderTarget[0].RenderTargetWriteMask);
            Format[] targets = [Format.B8G8R8A8_UNorm_SRgb];
            Assert.Equal(targets, description.RenderTargetFormats);
            Assert.Equal(Format.D32_Float, description.DepthStencilFormat);
            Assert.Equal(sampleCounts[slot], description.SampleDescription.Count);
            Assert.NotNull(pipelines.CreateGraphics(slot, description, token));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneScreenBackgroundPipeline.CreatePipelineDescription(pipelines.RootSignature, vertex, pixel, 2));
    }

    /// <summary>Uploads an image, draws the pass over a fresh target and reads the target back as packed RGBA pixels.</summary>
    /// <param name="texels">The image, packed rows of <see cref="ScreenBackgroundPixels.Pack" /> pixels.</param>
    /// <param name="imageWidth">The image width.</param>
    /// <param name="imageHeight">The image height.</param>
    /// <param name="targetWidth">The target width.</param>
    /// <param name="targetHeight">The target height.</param>
    /// <param name="samples">The target's sample count, one or four.</param>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    /// <param name="preferredAspectRatio">Optional contained framing; the full readback retains its black bars.</param>
    /// <returns>The target's pixels, top row first, in the layout of <see cref="ScreenBackgroundPixels.Pack" />.</returns>
    private static uint[] Render(uint[] texels, int imageWidth, int imageHeight, int targetWidth, int targetHeight,
        uint samples, bool warpOnly, double? preferredAspectRatio = null)
    {
        var token = TestContext.Current.CancellationToken;
        using var fixture = new ShaderPipelineGpuFixture(warpOnly);
        var device = fixture.Device;
        var commands = fixture.Commands;
        var pipelines = fixture.Own(new ShaderPipelineResources(device, 1));
        pipelines.Initialize(
            new VersionedRootSignatureDescription(SceneScreenBackgroundPipeline.CreateRootDescription()),
            cancellationToken: token);
        var (vertex, pixel) = CompileProduction();
        var pipeline = pipelines.CreateGraphics(0, SceneScreenBackgroundPipeline.CreatePipelineDescription(
            pipelines.RootSignature, vertex, pixel, samples), token);
        var views = fixture.Own(new ShaderDescriptorHeap(device,
            DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 1));
        views.Initialize(token);
        var view = fixture.Own(views.Allocate());
        UploadImage(fixture, texels, imageWidth, imageHeight, view.Cpu());

        var colorDescription = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, (uint)targetWidth,
            (uint)targetHeight, 1, 1, samples, 0, ResourceFlags.AllowRenderTarget);
        var color = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, colorDescription, ResourceStates.RenderTarget));
        var depth = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, ResourceDescription.Texture2D(Format.D32_Float, (uint)targetWidth, (uint)targetHeight, 1,
                1, samples, 0, ResourceFlags.AllowDepthStencil), ResourceStates.DepthWrite,
            new ClearValue(Format.D32_Float, 1f)));
        var colorViews = fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.RenderTargetView, 1, false));
        colorViews.Initialize(token);
        var colorView = fixture.Own(colorViews.Allocate());
        device.CreateRenderTargetView(color, new RenderTargetViewDescription
        {
            Format = SceneScreenBackgroundPipeline.TargetFormat,
            ViewDimension = samples > 1
                ? RenderTargetViewDimension.Texture2DMultisampled
                : RenderTargetViewDimension.Texture2D,
            Texture2D = new Texture2DRenderTargetView { MipSlice = 0, PlaneSlice = 0 }
        }, colorView.Cpu());
        var depthViews = fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.DepthStencilView, 1, false));
        depthViews.Initialize(token);
        var depthView = fixture.Own(depthViews.Allocate());
        device.CreateDepthStencilView(depth, new DepthStencilViewDescription
        {
            Format = Format.D32_Float,
            ViewDimension = samples > 1
                ? DepthStencilViewDimension.Texture2DMultisampled
                : DepthStencilViewDimension.Texture2D,
            Texture2D = new Texture2DDepthStencilView { MipSlice = 0 }
        }, depthView.Cpu());

        commands.SetDescriptorHeaps([views.Heap]);
        var framing = SceneViewportFraming.Resolve((uint)targetWidth, (uint)targetHeight, preferredAspectRatio);
        commands.RSSetViewport(new Viewport(framing.X, framing.Y, framing.Width, framing.Height, 0, 1));
        commands.RSSetScissorRect(targetWidth, targetHeight);
        commands.OMSetRenderTargets(colorView.Cpu(), depthView.Cpu());
        // The clear's alpha is zero and every texel's is 255, so a pixel the pass left undrawn cannot match.
        commands.ClearRenderTargetView(colorView.Cpu(), preferredAspectRatio.HasValue
            ? new Color4(0, 0, 0, 1)
            : new Color4(1, 0, 1, 0));
        commands.ClearDepthStencilView(depthView.Cpu(), ClearFlags.Depth, 1, 0);
        SceneScreenBackgroundPipeline.RecordDraw(commands, pipelines.RootSignature, pipeline, view.Gpu(),
            new ScreenBackgroundImage(imageWidth, imageHeight, 0), (uint)framing.Width, (uint)framing.Height,
            (uint)framing.X, (uint)framing.Y);
        return ReadBack(fixture, color, colorDescription, samples);
    }

    /// <summary>Uploads packed RGBA rows into a new sRGB texture and writes its view.</summary>
    /// <param name="fixture">The native lifetime owner.</param>
    /// <param name="texels">The packed rows.</param>
    /// <param name="width">The image width.</param>
    /// <param name="height">The image height.</param>
    /// <param name="view">The view slot in the shader-visible heap.</param>
    private static void UploadImage(ShaderPipelineGpuFixture fixture, uint[] texels, int width, int height,
        CpuDescriptorHandle view)
    {
        var device = fixture.Device;
        var description = ResourceDescription.Texture2D(SceneScreenBackgroundPipeline.TextureFormat, (uint)width,
            (uint)height, 1, 1);
        var texture = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, description, ResourceStates.CopyDest));
        var footprints = new PlacedSubresourceFootPrint[1];
        device.GetCopyableFootprints(description, 0, 1, 0, footprints, new uint[1], new ulong[1], out var bytes);
        var upload = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.UploadHeapProperties,
            HeapFlags.None, ResourceDescription.Buffer(bytes), ResourceStates.GenericRead));
        var stride = checked((int)(footprints[0].Footprint.RowPitch / sizeof(uint)));
        var mapped = upload.Map<uint>(0, checked((int)(bytes / sizeof(uint))));
        try
        {
            for (var y = 0; y < height; y++)
            {
                texels.AsSpan(y * width, width).CopyTo(mapped.Slice(y * stride, width));
            }
        }
        finally
        {
            upload.Unmap(0);
        }

        fixture.Commands.CopyTextureRegion(new TextureCopyLocation(texture), 0, 0, 0,
            new TextureCopyLocation(upload, footprints[0]));
        fixture.Commands.ResourceBarrierTransition(texture, ResourceStates.CopyDest,
            ResourceStates.PixelShaderResource);
        device.CreateShaderResourceView(texture, new ShaderResourceViewDescription
        {
            Format = SceneScreenBackgroundPipeline.TextureFormat,
            ViewDimension = ShaderResourceViewDimension.Texture2D,
            Shader4ComponentMapping = 5768,
            Texture2D = new Texture2DShaderResourceView { MipLevels = 1 }
        }, view);
    }

    /// <summary>Resolves four samples as the scene does, reads the target back and repacks its BGRA bytes.</summary>
    /// <param name="fixture">The native lifetime owner, still recording.</param>
    /// <param name="color">The drawn target, in the render-target state.</param>
    /// <param name="colorDescription">The target's description.</param>
    /// <param name="samples">The target's sample count.</param>
    /// <returns>The pixels, top row first, in the layout of <see cref="ScreenBackgroundPixels.Pack" />.</returns>
    private static uint[] ReadBack(ShaderPipelineGpuFixture fixture, ID3D12Resource color,
        ResourceDescription colorDescription, uint samples)
    {
        var device = fixture.Device;
        var commands = fixture.Commands;
        var width = checked((int)colorDescription.Width);
        var height = checked((int)colorDescription.Height);
        var source = color;
        var description = colorDescription;
        if (samples > 1)
        {
            // The scene's resolve: typeless BGRA resolved with the sRGB interpretation (SceneFrameTargets.ResolveTo).
            description = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, (uint)width, (uint)height, 1, 1);
            source = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
                HeapFlags.None, description, ResourceStates.ResolveDest));
            commands.ResourceBarrierTransition(color, ResourceStates.RenderTarget, ResourceStates.ResolveSource);
            commands.ResolveSubresource(source, 0, color, 0, SceneScreenBackgroundPipeline.TargetFormat);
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
        fixture.ExecuteAndWait();
        var mapped = readback.Map<byte>(0, checked((int)bytes));
        try
        {
            var pitch = checked((int)footprints[0].Footprint.RowPitch);
            var pixels = new uint[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    // The target stores blue, green, red, alpha; repack as red, green, blue, alpha.
                    var offset = y * pitch + x * 4;
                    pixels[y * width + x] = mapped[offset + 2] | ((uint)mapped[offset + 1] << 8) |
                                            ((uint)mapped[offset] << 16) | ((uint)mapped[offset + 3] << 24);
                }
            }

            return pixels;
        }
        finally
        {
            readback.Unmap(0, new Range(0, 0));
        }
    }

    /// <summary>Compiles the checkout's production program with the scene's strict policy.</summary>
    /// <returns>The vertex and pixel bytecode.</returns>
    private static (byte[] Vertex, byte[] Pixel) CompileProduction()
    {
        var source = ProductionSource();
        return (SceneShaderCompiler.Compile(SceneScreenBackgroundPipeline.ResourceName, source,
                SceneScreenBackgroundPipeline.VertexEntry, SceneScreenBackgroundPipeline.VertexProfile),
            SceneShaderCompiler.Compile(SceneScreenBackgroundPipeline.ResourceName, source,
                SceneScreenBackgroundPipeline.PixelEntry, SceneScreenBackgroundPipeline.PixelProfile));
    }

    /// <summary>Reads the actual checkout program, never a copy of it.</summary>
    /// <returns>The production HLSL text.</returns>
    /// <exception cref="FileNotFoundException">The source checkout is unavailable.</exception>
    private static string ProductionSource()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, "src", "Slfx77.Multitool.WinUI.Direct3D12", "Scenes", "Shaders",
                "SceneScreenBackground.hlsl");
            if (File.Exists(path))
            {
                return File.ReadAllText(path);
            }
        }

        throw new FileNotFoundException("The screen background tests require the checkout's production program.");
    }
}
