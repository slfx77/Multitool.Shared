// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The palette light route's portable declarations: program, root signature, input layouts and pipelines.</summary>
/// <remarks>
///     <para>
///         The root signature: 48 constants at b0, the arena as a root SRV at t0 (a ByteAddressBuffer) and the test
///         capture
///         buffer as a root UAV at u0, all visible to every stage, with the input assembler layout allowed. The route
///         binds a one-word UAV of its own when nothing captures, so production and the GPU tests run one root signature.
///     </para>
///     <para>
///         Pipelines vary by pass (color or inspection), winding (clockwise fronts), sidedness, wireframe and the input
///         layout signature. Depth tests LessEqual with writes, as the stock opaque path; blending is disabled explicitly
///         in both passes, because Vortice's Opaque preset enables One/Zero blending, which integer targets refuse.
///         Inspection culls as the color draw does and the shader discards the faces the inspection filter excludes.
///     </para>
/// </remarks>
internal static class ScenePaletteLightPipelines
{
    /// <summary>The exact manifest resource of the program.</summary>
    internal const string ResourceName = "Slfx77.Multitool.WinUI.Direct3D12.Scenes.ScenePaletteLight.hlsl";

    /// <summary>The vertex entry.</summary>
    internal const string VertexEntry = "VSPaletteLight";

    /// <summary>The color pixel entry.</summary>
    internal const string ColorEntry = "PSPaletteLight";

    /// <summary>The inspection pixel entry.</summary>
    internal const string InspectionEntry = "PSPaletteLightInspection";

    /// <summary>The vertex shader model.</summary>
    internal const string VertexProfile = "vs_5_1";

    /// <summary>The pixel shader model.</summary>
    internal const string PixelProfile = "ps_5_1";

    /// <summary>Root parameter of the constants.</summary>
    internal const uint ConstantsRootParameter = 0;

    /// <summary>Root parameter of the arena SRV.</summary>
    internal const uint ArenaRootParameter = 1;

    /// <summary>Root parameter of the capture UAV.</summary>
    internal const uint CaptureRootParameter = 2;

    /// <summary>Pipelines per input layout signature: two passes, two windings, sidedness and wireframe.</summary>
    internal const int VariantsPerSignature = 16;

    /// <summary>The compiler flags: the scene's strict policy.</summary>
    internal const ShaderFlags Flags = ShaderFlags.EnableStrictness | ShaderFlags.IeeeStrictness |
                                       ShaderFlags.OptimizationLevel3 | ShaderFlags.WarningsAreErrors;

    /// <summary>Describes the root signature.</summary>
    /// <returns>The description.</returns>
    internal static RootSignatureDescription1 CreateRootDescription()
    {
        RootParameter1[] parameters =
        [
            new(new RootConstants(0, 0, ScenePaletteLightConstants.Count), ShaderVisibility.All),
            new(RootParameterType.ShaderResourceView, new RootDescriptor1(0, 0, RootDescriptorFlags.DataStatic),
                ShaderVisibility.All),
            new(RootParameterType.UnorderedAccessView, new RootDescriptor1(0, 0, RootDescriptorFlags.DataVolatile),
                ShaderVisibility.All)
        ];
        return new RootSignatureDescription1(RootSignatureFlags.AllowInputAssemblerInputLayout, parameters, []);
    }

    /// <summary>The preprocessor definitions of one input layout signature's vertex shader.</summary>
    /// <param name="signature">The signature.</param>
    /// <returns>PL_INT0, PL_INT1 and PL_POSITION, each 0 or 1.</returns>
    internal static ShaderMacro[] Macros(int signature)
    {
        var (first, second, position) = ScenePaletteLightInputLayout.Decode(signature);
        return
        [
            new ShaderMacro("PL_INT0", first > 0 ? "1" : "0"), new ShaderMacro("PL_INT1", second > 0 ? "1" : "0"),
            new ShaderMacro("PL_POSITION", position ? "1" : "0")
        ];
    }

    /// <summary>Compiles one entry under the strict policy.</summary>
    /// <param name="source">The program text.</param>
    /// <param name="entryPoint">The entry.</param>
    /// <param name="profile">The profile.</param>
    /// <param name="macros">The definitions, or null.</param>
    /// <returns>The bytecode.</returns>
    internal static byte[] Compile(string source, string entryPoint, string profile,
        IReadOnlyList<ShaderMacro>? macros = null)
    {
        return ShaderCompiler.CompileSource(new ShaderSource(ResourceName, source), entryPoint, profile,
            macros: macros ?? Macros(0), flags: Flags);
    }

    /// <summary>The input elements of a signature: the posed position and base UV, then the bound streams.</summary>
    /// <param name="signature">The signature.</param>
    /// <returns>The elements.</returns>
    internal static InputElementDescription[] InputElements(int signature)
    {
        var (first, second, position) = ScenePaletteLightInputLayout.Decode(signature);
        var elements = new List<InputElementDescription>
        {
            new("POSITION", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.PositionOffset, 0),
            new("TEXCOORD", 0, Format.R32G32_Float, NativeSceneVertexLayout.BaseColorTexCoordOffset, 0)
        };
        if (first > 0)
        {
            elements.Add(new InputElementDescription("PALINT", 0, IntegerFormat(first), 0,
                ScenePaletteLightInputLayout.IntegerSlot));
        }

        if (second > 0)
        {
            elements.Add(new InputElementDescription("PALINT", 1, IntegerFormat(second), 0,
                ScenePaletteLightInputLayout.IntegerSlot + 1));
        }

        if (position)
        {
            elements.Add(new InputElementDescription("PALPOS", 0, Format.R32G32B32_Float, 0,
                ScenePaletteLightInputLayout.PositionSlot));
        }

        return [.. elements];
    }

    /// <summary>The pipeline slot of a variant.</summary>
    /// <param name="signatureIndex">The signature's index among the route's signatures.</param>
    /// <param name="inspection">Whether the pass is inspection.</param>
    /// <param name="clockwise">Whether clockwise triangles are front-facing.</param>
    /// <param name="doubleSided">Whether both faces draw.</param>
    /// <param name="wireframe">Whether the draw is wireframe.</param>
    /// <returns>The slot.</returns>
    internal static int Slot(int signatureIndex, bool inspection, bool clockwise, bool doubleSided, bool wireframe)
    {
        return signatureIndex * VariantsPerSignature + (inspection ? 8 : 0) + (clockwise ? 4 : 0) +
               (doubleSided ? 2 : 0) + (wireframe ? 1 : 0);
    }

    /// <summary>Describes one pipeline.</summary>
    /// <param name="rootSignature">The root signature.</param>
    /// <param name="vertexShader">The signature's vertex bytecode.</param>
    /// <param name="pixelShader">The pass's pixel bytecode.</param>
    /// <param name="signature">The input layout signature.</param>
    /// <param name="inspection">Whether the pass is inspection.</param>
    /// <param name="clockwise">Whether clockwise triangles are front-facing.</param>
    /// <param name="doubleSided">Whether both faces draw.</param>
    /// <param name="wireframe">Whether the draw is wireframe.</param>
    /// <param name="sampleCount">The color sample count (inspection always one).</param>
    /// <param name="colorFormat">The color target's view format.</param>
    /// <param name="depthFormat">The depth target's format.</param>
    /// <returns>The description.</returns>
    internal static GraphicsPipelineStateDescription Describe(ID3D12RootSignature rootSignature, byte[] vertexShader,
        byte[] pixelShader, int signature, bool inspection, bool clockwise, bool doubleSided, bool wireframe,
        uint sampleCount, Format colorFormat, Format depthFormat)
    {
        ArgumentNullException.ThrowIfNull(rootSignature);
        var samples = inspection ? 1u : sampleCount;
        var blend = new BlendDescription { AlphaToCoverageEnable = false, IndependentBlendEnable = false };
        blend.RenderTarget[0] = new RenderTargetBlendDescription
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
        return new GraphicsPipelineStateDescription
        {
            RootSignature = rootSignature,
            VertexShader = vertexShader,
            PixelShader = pixelShader,
            BlendState = blend,
            RasterizerState = new RasterizerDescription
            {
                FillMode = wireframe ? FillMode.Wireframe : FillMode.Solid,
                CullMode = wireframe || doubleSided ? CullMode.None : CullMode.Back,
                FrontCounterClockwise = !clockwise, DepthClipEnable = true, MultisampleEnable = samples > 1,
                AntialiasedLineEnable = wireframe && samples == 1
            },
            DepthStencilState = new DepthStencilDescription
            {
                DepthEnable = true, DepthWriteMask = DepthWriteMask.All, DepthFunc = ComparisonFunction.LessEqual,
                StencilEnable = false
            },
            InputLayout = new InputLayoutDescription(InputElements(signature)),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = [inspection ? Format.R32G32B32A32_UInt : colorFormat],
            DepthStencilFormat = depthFormat,
            SampleDescription = new SampleDescription(samples, 0),
            SampleMask = uint.MaxValue
        };
    }

    /// <summary>The signed integer format of a component count.</summary>
    /// <param name="components">One to four.</param>
    /// <returns>The format.</returns>
    private static Format IntegerFormat(int components)
    {
        return components switch
        {
            1 => Format.R32_SInt,
            2 => Format.R32G32_SInt,
            3 => Format.R32G32B32_SInt,
            _ => Format.R32G32B32A32_SInt
        };
    }
}
