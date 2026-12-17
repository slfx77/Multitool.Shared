// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The PS1 GPU route's portable declarations: program, root signature, input layout and pipelines.</summary>
/// <remarks>
///     <para>
///         The root signature: <see cref="ScenePs1GpuConstants.Count" /> constants at b0 visible to every stage, the
///         base colour level 0 at t0 and its sampler at s0 as pixel tables (Shared's prepared views,
///         <c>NativeSceneDrawContext.BindBaseColorLevelZeroAndSampler</c>) and, for an ordered document, the
///         ordering records as a pixel root SRV at t1 (a StructuredBuffer). The input layout reads Shared's posed position
///         and base UV from slot 0, the packet colour stream from slot 1 and the primitive flag stream from slot 2. The
///         corner family (<see cref="CornerVertexEntry" />, <see cref="CornerInputElements" />) adds the corner
///         stream of a primitive a corner source touches at slot 3 (<see cref="ScenePs1Corner" />). A Display document
///         (<see cref="ScenePs1GpuSurfaceKind.Display" />) takes the display program's entries
///         (<see cref="DisplayResourceName" />) over the same root signature, slots and pipeline state; its input layout
///         reads Shared's posed position, linear COLOR_0 and base UV from slot 0 (<see cref="DisplayInputElements" />),
///         and its corner family adds the corner's clip position, colour and texel address at slot 3. It has no sky
///         layer (the plan refuses a sky node in a Display document), so its programs write no clip distance, as
///         NeversoftMultitool's v6 stage writes none.
///     </para>
///     <para>
///         A layer holds <see cref="VariantsPerLayer" /> pipelines: colour and inspection, each by winding, sidedness and
///         wireframe (as NeversoftMultitool's PsxV6StaticSceneRoute), then each blend rate by winding and sidedness. A
///         sky layer is the same set with depth clipping off (its clip distance keeps the near plane) and, without
///         ordering, no depth test or write, as the engine draws a background before the world. With ordering every
///         pipeline tests strictly less, the sky's included, and every pipeline but the blended ones writes depth; the
///         pixel stage writes each face's key as its depth. Blending: rate 0 averages through the shader's half alpha,
///         1 adds, 2 subtracts the front from the back, 3 adds the front the shader scaled by a quarter; the capture's
///         alpha stays opaque. Blending is disabled explicitly elsewhere, because Vortice's Opaque preset enables
///         One/Zero blending, which integer inspection targets refuse.
///     </para>
/// </remarks>
internal static class ScenePs1GpuPipelines
{
    /// <summary>The exact manifest resource of the program.</summary>
    internal const string ResourceName = "Slfx77.Multitool.WinUI.Direct3D12.Scenes.ScenePs1Gpu.hlsl";

    /// <summary>The vertex entry.</summary>
    internal const string VertexEntry = "VSPs1Gpu";

    /// <summary>The vertex entry of a primitive a corner source touches.</summary>
    internal const string CornerVertexEntry = "VSPs1GpuCorner";

    /// <summary>The colour pixel entry.</summary>
    internal const string ColorEntry = "PSPs1GpuColor";

    /// <summary>The inspection pixel entry.</summary>
    internal const string InspectionEntry = "PSPs1GpuInspection";

    /// <summary>The exact manifest resource of the display program (<see cref="ScenePs1GpuSurfaceKind.Display" />).</summary>
    internal const string DisplayResourceName = "Slfx77.Multitool.WinUI.Direct3D12.Scenes.ScenePs1GpuDisplay.hlsl";

    /// <summary>The display program's vertex entry.</summary>
    internal const string DisplayVertexEntry = "VSPs1GpuDisplay";

    /// <summary>The display program's vertex entry of a primitive a corner source touches.</summary>
    internal const string DisplayCornerVertexEntry = "VSPs1GpuDisplayCorner";

    /// <summary>The display program's colour pixel entry.</summary>
    internal const string DisplayColorEntry = "PSPs1GpuDisplay";

    /// <summary>The display program's inspection pixel entry.</summary>
    internal const string DisplayInspectionEntry = "PSPs1GpuDisplayInspection";

    /// <summary>The vertex shader model.</summary>
    internal const string VertexProfile = "vs_5_1";

    /// <summary>The pixel shader model.</summary>
    internal const string PixelProfile = "ps_5_1";

    /// <summary>The definition that adds the pixel stage's ordering-key depth output.</summary>
    internal const string OrderingDefinition = "PS1_ORDERING";

    /// <summary>Root parameter of the constants.</summary>
    internal const uint ConstantsRootParameter = 0;

    /// <summary>Root parameter of the base colour table.</summary>
    internal const uint TextureRootParameter = 1;

    /// <summary>Root parameter of the sampler table.</summary>
    internal const uint SamplerRootParameter = 2;

    /// <summary>Root parameter of the ordering records, present only in an ordered route's signature.</summary>
    internal const uint RecordsRootParameter = 3;

    /// <summary>The input slot of the packet colour stream.</summary>
    internal const int PacketColorSlot = 1;

    /// <summary>The input slot of the primitive flag stream.</summary>
    internal const int PrimitiveFlagsSlot = 2;

    /// <summary>The input slot of the corner stream.</summary>
    internal const int CornerSlot = 3;

    /// <summary>Pipelines per layer: 8 colour and 8 inspection variants, then 4 per blend rate.</summary>
    internal const int VariantsPerLayer = 32;

    private const int InspectionVariants = 8;
    private const int BlendVariants = 16;

    /// <summary>Gets the input elements: posed position and base UV, packet colour, primitive flags.</summary>
    internal static InputElementDescription[] InputElements { get; } =
    [
        new("POSITION", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.PositionOffset, 0),
        new("TEXCOORD", 0, Format.R32G32_Float, NativeSceneVertexLayout.BaseColorTexCoordOffset, 0),
        new("COLOR", 1, Format.R32G32B32A32_Float, 0, PacketColorSlot),
        new("TEXCOORD", 1, Format.R32G32B32_Float, 0, PrimitiveFlagsSlot)
    ];

    /// <summary>Gets the corner family's input elements: the stock ones, then one corner of the corner stream.</summary>
    internal static InputElementDescription[] CornerInputElements { get; } =
    [
        .. InputElements,
        new("TEXCOORD", 5, Format.R32G32B32A32_Float, ScenePs1Corner.ClipPositionOffset, CornerSlot),
        new("COLOR", 5, Format.R32G32B32A32_Float, ScenePs1Corner.ColorOffset, CornerSlot),
        new("TEXCOORD", 6, Format.R32G32_Float, ScenePs1Corner.TexCoordOffset, CornerSlot),
        new("TEXCOORD", 7, Format.R32G32B32_Float, ScenePs1Corner.SurfacePositionOffset, CornerSlot)
    ];

    /// <summary>Gets the display family's input elements: posed position, linear COLOR_0 and base UV, all from slot 0.</summary>
    internal static InputElementDescription[] DisplayInputElements { get; } =
    [
        new("POSITION", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.PositionOffset, 0),
        new("COLOR", 0, Format.R32G32B32A32_Float, NativeSceneVertexLayout.ColorOffset, 0),
        new("TEXCOORD", 0, Format.R32G32_Float, NativeSceneVertexLayout.BaseColorTexCoordOffset, 0)
    ];

    /// <summary>Gets the display corner family's input elements: the display ones, then one corner of the corner stream.</summary>
    internal static InputElementDescription[] DisplayCornerInputElements { get; } =
    [
        .. DisplayInputElements,
        new("TEXCOORD", 5, Format.R32G32B32A32_Float, ScenePs1Corner.ClipPositionOffset, CornerSlot),
        new("COLOR", 5, Format.R32G32B32A32_Float, ScenePs1Corner.ColorOffset, CornerSlot),
        new("TEXCOORD", 6, Format.R32G32_Float, ScenePs1Corner.TexCoordOffset, CornerSlot)
    ];

    /// <summary>The definitions of a pixel entry; the vertex entry takes none.</summary>
    /// <param name="ordering">Whether the document is ordered.</param>
    /// <returns>PS1_ORDERING=1 for an ordered document, otherwise none.</returns>
    internal static ShaderMacro[] Macros(bool ordering)
    {
        return ordering ? [new ShaderMacro(OrderingDefinition, "1")] : [];
    }

    /// <summary>Describes the root signature.</summary>
    /// <param name="ordering">Whether the records root SRV is present.</param>
    /// <returns>The description.</returns>
    internal static RootSignatureDescription1 CreateRootDescription(bool ordering)
    {
        var parameters = new List<RootParameter1>
        {
            new(new RootConstants(0, 0, ScenePs1GpuConstants.Count), ShaderVisibility.All),
            new(new RootDescriptorTable1(new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0)),
                ShaderVisibility.Pixel),
            new(new RootDescriptorTable1(new DescriptorRange1(DescriptorRangeType.Sampler, 1, 0)),
                ShaderVisibility.Pixel)
        };
        if (ordering)
        {
            parameters.Add(new RootParameter1(RootParameterType.ShaderResourceView,
                new RootDescriptor1(1, 0, RootDescriptorFlags.DataStatic), ShaderVisibility.Pixel));
        }

        return new RootSignatureDescription1(RootSignatureFlags.AllowInputAssemblerInputLayout, [.. parameters], []);
    }

    /// <summary>The variant of an unblended colour or inspection draw.</summary>
    /// <param name="inspection">Whether the pass is inspection.</param>
    /// <param name="clockwise">Whether clockwise triangles are front-facing.</param>
    /// <param name="doubleSided">Whether both faces draw.</param>
    /// <param name="wireframe">Whether the draw is wireframe.</param>
    /// <returns>The variant within a layer.</returns>
    internal static int Variant(bool inspection, bool clockwise, bool doubleSided, bool wireframe)
    {
        return (inspection ? InspectionVariants : 0) | (clockwise ? 1 : 0) | (doubleSided ? 2 : 0) |
               (wireframe ? 4 : 0);
    }

    /// <summary>The variant of a blended draw.</summary>
    /// <param name="rate">The blend rate.</param>
    /// <param name="clockwise">Whether clockwise triangles are front-facing.</param>
    /// <param name="doubleSided">Whether both faces draw.</param>
    /// <returns>The variant within a layer.</returns>
    internal static int BlendVariant(ScenePs1GpuBlendRate rate, bool clockwise, bool doubleSided)
    {
        return BlendVariants + (int)rate * 4 + (clockwise ? 1 : 0) + (doubleSided ? 2 : 0);
    }

    /// <summary>The blend rate of a variant.</summary>
    /// <param name="variant">The variant within a layer.</param>
    /// <returns>The rate, or null for an unblended variant.</returns>
    internal static ScenePs1GpuBlendRate? RateOf(int variant)
    {
        return variant >= BlendVariants ? (ScenePs1GpuBlendRate)((variant - BlendVariants) / 4) : null;
    }

    /// <summary>Whether a variant is an inspection pipeline.</summary>
    /// <param name="variant">The variant within a layer.</param>
    /// <returns>True for 8 to 15.</returns>
    internal static bool IsInspection(int variant)
    {
        return variant is >= InspectionVariants and < BlendVariants;
    }

    /// <summary>Describes one pipeline.</summary>
    /// <param name="rootSignature">The route's root signature.</param>
    /// <param name="vertexShader">The vertex bytecode.</param>
    /// <param name="pixelShader">The variant's pixel bytecode: inspection for 8 to 15, colour otherwise.</param>
    /// <param name="variant">The variant within a layer.</param>
    /// <param name="ordering">Whether the document is ordered: strict test and key depth.</param>
    /// <param name="sky">Whether the layer draws sky nodes.</param>
    /// <param name="sampleCount">The colour sample count (inspection always one).</param>
    /// <param name="colorFormat">The colour target's view format.</param>
    /// <param name="depthFormat">The depth target's format.</param>
    /// <param name="corners">Whether the vertex shader is the corner entry, which reads the corner stream.</param>
    /// <param name="display">Whether the shaders are the display program's, which read COLOR_0 from slot 0.</param>
    /// <returns>The description.</returns>
    internal static GraphicsPipelineStateDescription Describe(ID3D12RootSignature rootSignature,
        ReadOnlyMemory<byte> vertexShader, ReadOnlyMemory<byte> pixelShader, int variant, bool ordering, bool sky,
        uint sampleCount, Format colorFormat, Format depthFormat, bool corners = false, bool display = false)
    {
        ArgumentNullException.ThrowIfNull(rootSignature);
        ArgumentOutOfRangeException.ThrowIfNegative(variant);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(variant, VariantsPerLayer);
        var inspection = IsInspection(variant);
        var rate = RateOf(variant);
        var wireframe = rate is null && (variant & 4) != 0;
        var samples = inspection ? 1u : sampleCount;
        var blend = new BlendDescription { AlphaToCoverageEnable = false, IndependentBlendEnable = false };
        blend.RenderTarget[0] = rate switch
        {
            null => new RenderTargetBlendDescription
            {
                BlendEnable = false,
                SourceBlend = Blend.One,
                DestinationBlend = Blend.Zero,
                BlendOperation = BlendOperation.Add,
                SourceBlendAlpha = Blend.One,
                DestinationBlendAlpha = Blend.Zero,
                BlendOperationAlpha = BlendOperation.Add,
                RenderTargetWriteMask = ColorWriteEnable.All
            },
            { } blended => new RenderTargetBlendDescription
            {
                BlendEnable = true,
                SourceBlend = blended == ScenePs1GpuBlendRate.Average ? Blend.SourceAlpha : Blend.One,
                DestinationBlend = blended == ScenePs1GpuBlendRate.Average ? Blend.InverseSourceAlpha : Blend.One,
                BlendOperation = blended == ScenePs1GpuBlendRate.Subtract
                    ? BlendOperation.RevSubtract
                    : BlendOperation.Add,
                SourceBlendAlpha = Blend.Zero,
                DestinationBlendAlpha = Blend.One,
                BlendOperationAlpha = BlendOperation.Add,
                RenderTargetWriteMask = ColorWriteEnable.All
            }
        };
        var depthTested = ordering || !sky;
        return new GraphicsPipelineStateDescription
        {
            RootSignature = rootSignature,
            VertexShader = vertexShader,
            PixelShader = pixelShader,
            BlendState = blend,
            RasterizerState = new RasterizerDescription
            {
                FillMode = wireframe ? FillMode.Wireframe : FillMode.Solid,
                CullMode = wireframe || (variant & 2) != 0 ? CullMode.None : CullMode.Back,
                FrontCounterClockwise = (variant & 1) == 0,
                DepthClipEnable = !sky,
                MultisampleEnable = samples > 1,
                AntialiasedLineEnable = wireframe && samples == 1
            },
            DepthStencilState = new DepthStencilDescription
            {
                // Blended texels are tested against the solid scene and leave its depth for the layers behind them.
                DepthEnable = depthTested,
                DepthWriteMask = rate is null && depthTested ? DepthWriteMask.All : DepthWriteMask.Zero,
                DepthFunc = ordering ? ComparisonFunction.Less : ComparisonFunction.LessEqual,
                StencilEnable = false
            },
            InputLayout = new InputLayoutDescription(Layout(corners, display)),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = [inspection ? Format.R32G32B32A32_UInt : colorFormat],
            DepthStencilFormat = depthFormat,
            SampleDescription = new SampleDescription(samples, 0),
            SampleMask = uint.MaxValue
        };
    }

    /// <summary>The input elements of a family.</summary>
    /// <param name="corners">Whether the vertex shader reads the corner stream.</param>
    /// <param name="display">Whether the vertex shader is the display program's.</param>
    /// <returns>The elements.</returns>
    private static InputElementDescription[] Layout(bool corners, bool display)
    {
        if (display)
        {
            return corners ? DisplayCornerInputElements : DisplayInputElements;
        }

        return corners ? CornerInputElements : InputElements;
    }
}
