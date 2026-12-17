// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     The portable declarations of the screen background pass: its program, root layout, pipeline state, image format,
///     texture capacity rule and draw recording.
/// </summary>
/// <remarks>
///     The renderer's pass and the WARP tests build from these same declarations, so the tests run the production root
///     signature, pipeline state and draw commands against the production shader. The pass draws one full-target
///     triangle with its own root signature (six 32-bit constants at b0: image width and height, content width and
///     height, content origin; one shader resource view at t0), no input layout, no sampler, no blending, depth test and
///     writes off
///     against the scene's bound D32 depth target, into the scene's sRGB color target at the scene's sample count.
/// </remarks>
internal static class SceneScreenBackgroundPipeline
{
    /// <summary>The exact manifest resource of the pass's program.</summary>
    internal const string ResourceName = "Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneScreenBackground.hlsl";

    /// <summary>The vertex entry: the scene's full-target triangle without a texture coordinate.</summary>
    internal const string VertexEntry = "VSScreenBackground";

    /// <summary>The pixel entry: one integer-mapped texel load per pixel.</summary>
    internal const string PixelEntry = "PSScreenBackground";

    /// <summary>The vertex shader model, as the scene's.</summary>
    internal const string VertexProfile = "vs_5_1";

    /// <summary>The pixel shader model, as the scene's.</summary>
    internal const string PixelProfile = "ps_5_1";

    /// <summary>Root parameter of the six 32-bit size and origin constants at b0.</summary>
    internal const uint ConstantsRootParameter = 0;

    /// <summary>Root parameter of the one-view table at t0.</summary>
    internal const uint ImageRootParameter = 1;

    /// <summary>The constants: image width and height, content width and height, content X and Y.</summary>
    internal const uint ConstantCount = 6;

    /// <summary>Texture capacity grows in whole 64-texel columns, so every capacity row is a whole 256-byte pitch.</summary>
    internal const int CapacityColumnAlignment = 64;

    /// <summary>Texture capacity grows in whole 16-row bands.</summary>
    internal const int CapacityRowAlignment = 16;

    /// <summary>The image texture's format: the consumer's display sRGB bytes, decoded on load and encoded on output.</summary>
    internal const Format TextureFormat = Format.R8G8B8A8_UNorm_SRgb;

    /// <summary>The one color target format the scene binds.</summary>
    internal const Format TargetFormat = Format.B8G8R8A8_UNorm_SRgb;

    /// <summary>The depth target format the scene binds while the pass draws; the pass neither tests nor writes it.</summary>
    internal const Format DepthFormat = Format.D32_Float;

    /// <summary>Describes the pass's own root signature.</summary>
    /// <returns>Six pixel-stage constants at b0 and a pixel-stage table of one view at t0, with no samplers.</returns>
    internal static RootSignatureDescription1 CreateRootDescription()
    {
        var constants = new RootParameter1(new RootConstants(0, 0, ConstantCount), ShaderVisibility.Pixel);
        var image = new RootParameter1(new RootDescriptorTable1(
            new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0)), ShaderVisibility.Pixel);
        return new RootSignatureDescription1(RootSignatureFlags.None, [constants, image], []);
    }

    /// <summary>Describes the pass's one pipeline state for the scene's targets.</summary>
    /// <param name="rootSignature">The root signature created from <see cref="CreateRootDescription" />.</param>
    /// <param name="vertexShader"><see cref="VertexEntry" /> bytecode, from the <c>neutral</c> pack or a test's compile.</param>
    /// <param name="pixelShader"><see cref="PixelEntry" /> bytecode, from the <c>neutral</c> pack or a test's compile.</param>
    /// <param name="sampleCount">The scene's admitted color and depth sample count, one or four.</param>
    /// <param name="depthFormat">Exact depth storage shared by the bound view and pipeline.</param>
    /// <returns>A complete opaque, depth-free, cull-free triangle pipeline description.</returns>
    /// <exception cref="ArgumentNullException">The root signature is null.</exception>
    /// <exception cref="ArgumentException">A bytecode is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The sample count is neither one nor four.</exception>
    internal static GraphicsPipelineStateDescription CreatePipelineDescription(ID3D12RootSignature rootSignature,
        ReadOnlyMemory<byte> vertexShader, ReadOnlyMemory<byte> pixelShader, uint sampleCount,
        NativeSceneDepthFormat depthFormat = NativeSceneDepthFormat.D32Float)
    {
        ArgumentNullException.ThrowIfNull(rootSignature);
        if (vertexShader.IsEmpty)
        {
            throw new ArgumentException("The vertex bytecode is empty.", nameof(vertexShader));
        }

        if (pixelShader.IsEmpty)
        {
            throw new ArgumentException("The pixel bytecode is empty.", nameof(pixelShader));
        }

        if (sampleCount is not (1 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleCount));
        }

        return new GraphicsPipelineStateDescription
        {
            RootSignature = rootSignature,
            VertexShader = vertexShader,
            PixelShader = pixelShader,
            BlendState = CreateOpaqueBlend(),
            RasterizerState = new RasterizerDescription
            {
                FillMode = FillMode.Solid, CullMode = CullMode.None, FrontCounterClockwise = true,
                DepthClipEnable = true, MultisampleEnable = sampleCount > 1, AntialiasedLineEnable = false
            },
            DepthStencilState = new DepthStencilDescription
            {
                DepthEnable = false, DepthWriteMask = DepthWriteMask.Zero, DepthFunc = ComparisonFunction.LessEqual,
                StencilEnable = false
            },
            InputLayout = new InputLayoutDescription(Array.Empty<InputElementDescription>()),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = [TargetFormat],
            DepthStencilFormat = NativeSceneDepthPolicy.TargetFormat(depthFormat),
            SampleDescription = new SampleDescription(sampleCount, 0),
            SampleMask = uint.MaxValue
        };
    }

    /// <summary>
    ///     One target written as is: blending disabled, every channel written. Built explicitly, as the scene's own opaque
    ///     state is (<c>SceneBlendStates.Create</c>), because Vortice's <c>BlendDescription.Opaque</c>
    ///     enables blending with One and Zero factors.
    /// </summary>
    /// <returns>The opaque blend description.</returns>
    private static BlendDescription CreateOpaqueBlend()
    {
        var result = new BlendDescription { AlphaToCoverageEnable = false, IndependentBlendEnable = false };
        result.RenderTarget[0] = new RenderTargetBlendDescription
        {
            BlendEnable = false,
            SourceBlend = Blend.One,
            DestinationBlend = Blend.Zero,
            BlendOperation = BlendOperation.Add,
            SourceBlendAlpha = Blend.One,
            DestinationBlendAlpha = Blend.Zero,
            BlendOperationAlpha = BlendOperation.Add,
            RenderTargetWriteMask = ColorWriteEnable.All
        };
        return result;
    }

    /// <summary>Records the pass's draw over the targets, viewport and scissor the caller has already bound.</summary>
    /// <param name="commands">The open recorder, with the descriptor heap holding <paramref name="view" /> bound.</param>
    /// <param name="rootSignature">The pass's root signature.</param>
    /// <param name="pipeline">The pass's pipeline state.</param>
    /// <param name="view">The shader-visible view of the image texture, which may be larger than the image.</param>
    /// <param name="image">The described image, whose size the texels are mapped over.</param>
    /// <param name="targetWidth">The bound target's width in pixels.</param>
    /// <param name="targetHeight">The bound target's height in pixels.</param>
    /// <param name="targetX">Content origin X in complete-target pixels.</param>
    /// <param name="targetY">Content origin Y in complete-target pixels.</param>
    /// <remarks>The root signature changes, so the caller restores its own bindings before any further draw.</remarks>
    /// <exception cref="ArgumentException">The image is <c>default</c>.</exception>
    internal static void RecordDraw(ID3D12GraphicsCommandList commands, ID3D12RootSignature rootSignature,
        ID3D12PipelineState pipeline, GpuDescriptorHandle view, ScreenBackgroundImage image, uint targetWidth,
        uint targetHeight, uint targetX = 0, uint targetY = 0)
    {
        if (!image.IsValid)
        {
            throw new ArgumentException("The screen background image has no size.", nameof(image));
        }

        commands.SetGraphicsRootSignature(rootSignature);
        commands.SetGraphicsRoot32BitConstant(ConstantsRootParameter, (uint)image.Width, 0);
        commands.SetGraphicsRoot32BitConstant(ConstantsRootParameter, (uint)image.Height, 1);
        commands.SetGraphicsRoot32BitConstant(ConstantsRootParameter, targetWidth, 2);
        commands.SetGraphicsRoot32BitConstant(ConstantsRootParameter, targetHeight, 3);
        commands.SetGraphicsRoot32BitConstant(ConstantsRootParameter, targetX, 4);
        commands.SetGraphicsRoot32BitConstant(ConstantsRootParameter, targetY, 5);
        commands.SetGraphicsRootDescriptorTable(ImageRootParameter, view);
        commands.SetPipelineState(pipeline);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        commands.DrawInstanced(3, 1, 0, 0);
    }

    /// <summary>Grows one axis of the image texture's capacity so it holds a required length.</summary>
    /// <param name="current">The current capacity, zero before the first image.</param>
    /// <param name="required">The described image length, 1 to <see cref="ScreenBackgroundImage.MaximumDimension" />.</param>
    /// <param name="alignment">The axis alignment, a positive divisor of the image limit.</param>
    /// <returns>
    ///     The current capacity when it already holds the length; otherwise the larger of the length aligned up and the
    ///     current capacity grown by a quarter and aligned up, never beyond the image limit.
    /// </returns>
    /// <remarks>
    ///     Capacity only grows. Growing by at least a quarter keeps a window dragged larger, whose image follows the
    ///     viewport, from replacing the texture on every frame of the drag.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">An argument is outside its range.</exception>
    internal static int GrowCapacity(int current, int required, int alignment)
    {
        if (alignment < 1 || ScreenBackgroundImage.MaximumDimension % alignment != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(alignment));
        }

        if (current < 0 || current > ScreenBackgroundImage.MaximumDimension || current % alignment != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(current));
        }

        if (required is < 1 or > ScreenBackgroundImage.MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(required));
        }

        if (required <= current)
        {
            return current;
        }

        var grown = Math.Max(AlignUp(required, alignment), AlignUp(current + current / 4, alignment));
        return Math.Min(grown, ScreenBackgroundImage.MaximumDimension);
    }

    /// <summary>Rounds a nonnegative length up to a multiple of a positive alignment.</summary>
    /// <param name="length">The length.</param>
    /// <param name="alignment">The alignment.</param>
    /// <returns>The smallest multiple of the alignment at least the length.</returns>
    private static int AlignUp(int length, int alignment)
    {
        return (length + alignment - 1) / alignment * alignment;
    }
}
