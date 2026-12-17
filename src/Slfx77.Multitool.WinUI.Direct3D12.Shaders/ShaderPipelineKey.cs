// SPDX-License-Identifier: 0BSD

using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Identifies one pipeline by its root signature, the exact bytes of each shader stage and every other field.</summary>
/// <remarks>
///     Every field the native creation reads is written in a fixed order. Variable-length parts carry their length and
///     an absent part is distinct from an empty one, so two keys are equal only when both descriptions are equal field
///     by field. Floating-point fields compare by bit pattern. Shader stages compare by the number a
///     <see cref="ShaderContentIdentities" /> table gives their exact bytes. The root signature is the library's number
///     for the exact root object; the description's own reference is not read. A cached pipeline blob is not part of
///     the key: the library never keeps a description that has one.
/// </remarks>
internal sealed class ShaderPipelineKey : IEquatable<ShaderPipelineKey>
{
    /// <summary>The blend states a description always carries, one per possible render target.</summary>
    internal const int RenderTargetSlots = 8;

    private const long AbsentPart = -1;
    private const long ComputeKind = 2;
    private const long GraphicsKind = 1;

    private readonly int _hash;
    private readonly string?[] _names;
    private readonly long[] _words;

    /// <summary>Retains the written fields and computes the hash once.</summary>
    /// <param name="words">Every numeric field in order.</param>
    /// <param name="names">Every semantic name in order.</param>
    private ShaderPipelineKey(List<long> words, List<string?> names)
    {
        _words = [.. words];
        _names = [.. names];
        var hash = new HashCode();
        foreach (var word in _words)
        {
            hash.Add(word);
        }

        foreach (var name in _names)
        {
            hash.Add(name, StringComparer.Ordinal);
        }

        _hash = hash.ToHashCode();
    }

    /// <summary>Builds the key of a graphics pipeline description.</summary>
    /// <param name="rootIdentity">The library's number for the description's root signature.</param>
    /// <param name="description">The complete description; it is read, never changed.</param>
    /// <param name="content">The table that numbers shader bytecode.</param>
    /// <returns>A key equal to another only when every field is equal.</returns>
    internal static ShaderPipelineKey ForGraphics(long rootIdentity, GraphicsPipelineStateDescription description,
        ShaderContentIdentities content)
    {
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(content);
        var words = new List<long>(160);
        var names = new List<string?>();
        words.Add(GraphicsKind);
        words.Add(rootIdentity);
        words.Add(content.GetOrAdd(description.VertexShader));
        words.Add(content.GetOrAdd(description.PixelShader));
        words.Add(content.GetOrAdd(description.DomainShader));
        words.Add(content.GetOrAdd(description.HullShader));
        words.Add(content.GetOrAdd(description.GeometryShader));
        AddStreamOutput(words, names, description.StreamOutput);
        AddBlend(words, description.BlendState);
        words.Add(description.SampleMask);
        AddRasterizer(words, description.RasterizerState);
        AddDepthStencil(words, description.DepthStencilState);
        AddInputLayout(words, names, description.InputLayout);
        words.Add((long)description.IndexBufferStripCutValue);
        words.Add((long)description.PrimitiveTopologyType);
        AddFormats(words, description.RenderTargetFormats);
        words.Add((long)description.DepthStencilFormat);
        words.Add(description.SampleDescription.Count);
        words.Add(description.SampleDescription.Quality);
        words.Add(description.NodeMask);
        words.Add((long)description.Flags);
        return new ShaderPipelineKey(words, names);
    }

    /// <summary>Builds the key of a compute pipeline description.</summary>
    /// <param name="rootIdentity">The library's number for the description's root signature.</param>
    /// <param name="description">The complete description; it is read, never changed.</param>
    /// <param name="content">The table that numbers shader bytecode.</param>
    /// <returns>A key equal to another only when every field is equal.</returns>
    internal static ShaderPipelineKey ForCompute(long rootIdentity, ComputePipelineStateDescription description,
        ShaderContentIdentities content)
    {
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(content);
        List<long> words =
        [
            ComputeKind, rootIdentity, content.GetOrAdd(description.ComputeShader), description.NodeMask,
            (long)description.Flags
        ];
        return new ShaderPipelineKey(words, []);
    }

    /// <summary>Compares every written field.</summary>
    /// <param name="other">Another key.</param>
    /// <returns>True when both keys hold the same fields.</returns>
    public bool Equals(ShaderPipelineKey? other)
    {
        return other is not null && _hash == other._hash && _words.AsSpan().SequenceEqual(other._words) &&
               _names.AsSpan().SequenceEqual(other._names, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        return Equals(obj as ShaderPipelineKey);
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return _hash;
    }

    /// <summary>Writes the stream-output declaration, or marks it absent.</summary>
    /// <param name="words">Numeric fields.</param>
    /// <param name="names">Semantic names.</param>
    /// <param name="streamOutput">The declaration, or null.</param>
    private static void AddStreamOutput(List<long> words, List<string?> names, StreamOutputDescription? streamOutput)
    {
        if (streamOutput is null)
        {
            words.Add(AbsentPart);
            return;
        }

        var elements = streamOutput.Elements;
        words.Add(elements is null ? AbsentPart : elements.Length);
        foreach (var element in elements ?? [])
        {
            words.Add(element.Stream);
            names.Add(element.SemanticName);
            words.Add(element.SemanticIndex);
            words.Add(element.StartComponent);
            words.Add(element.ComponentCount);
            words.Add(element.OutputSlot);
        }

        var strides = streamOutput.Strides;
        words.Add(strides is null ? AbsentPart : strides.Length);
        foreach (var stride in strides ?? [])
        {
            words.Add(stride);
        }

        words.Add(streamOutput.RasterizedStream);
    }

    /// <summary>Writes the coverage flags and all eight render-target blend states.</summary>
    /// <param name="words">Numeric fields.</param>
    /// <param name="blend">The blend declaration.</param>
    private static void AddBlend(List<long> words, BlendDescription blend)
    {
        words.Add(blend.AlphaToCoverageEnable ? 1 : 0);
        words.Add(blend.IndependentBlendEnable ? 1 : 0);
        for (var index = 0; index < RenderTargetSlots; index++)
        {
            var target = blend.RenderTarget[index];
            words.Add(target.BlendEnable ? 1 : 0);
            words.Add(target.LogicOpEnable ? 1 : 0);
            words.Add((long)target.SourceBlend);
            words.Add((long)target.DestinationBlend);
            words.Add((long)target.BlendOperation);
            words.Add((long)target.SourceBlendAlpha);
            words.Add((long)target.DestinationBlendAlpha);
            words.Add((long)target.BlendOperationAlpha);
            words.Add((long)target.LogicOp);
            words.Add((long)target.RenderTargetWriteMask);
        }
    }

    /// <summary>Writes every rasterizer field, floating-point values by bit pattern.</summary>
    /// <param name="words">Numeric fields.</param>
    /// <param name="rasterizer">The rasterizer declaration.</param>
    private static void AddRasterizer(List<long> words, RasterizerDescription rasterizer)
    {
        words.Add((long)rasterizer.FillMode);
        words.Add((long)rasterizer.CullMode);
        words.Add(rasterizer.FrontCounterClockwise ? 1 : 0);
        words.Add(rasterizer.DepthBias);
        words.Add(BitConverter.SingleToInt32Bits(rasterizer.DepthBiasClamp));
        words.Add(BitConverter.SingleToInt32Bits(rasterizer.SlopeScaledDepthBias));
        words.Add(rasterizer.DepthClipEnable ? 1 : 0);
        words.Add(rasterizer.MultisampleEnable ? 1 : 0);
        words.Add(rasterizer.AntialiasedLineEnable ? 1 : 0);
        words.Add(rasterizer.ForcedSampleCount);
        words.Add((long)rasterizer.ConservativeRaster);
    }

    /// <summary>Writes every depth and stencil field, including both faces' stencil operations.</summary>
    /// <param name="words">Numeric fields.</param>
    /// <param name="depthStencil">The depth-stencil declaration.</param>
    private static void AddDepthStencil(List<long> words, DepthStencilDescription depthStencil)
    {
        words.Add(depthStencil.DepthEnable ? 1 : 0);
        words.Add((long)depthStencil.DepthWriteMask);
        words.Add((long)depthStencil.DepthFunc);
        words.Add(depthStencil.StencilEnable ? 1 : 0);
        words.Add(depthStencil.StencilReadMask);
        words.Add(depthStencil.StencilWriteMask);
        AddStencilFace(words, depthStencil.FrontFace);
        AddStencilFace(words, depthStencil.BackFace);
    }

    /// <summary>Writes one face's stencil operations and comparison.</summary>
    /// <param name="words">Numeric fields.</param>
    /// <param name="face">The face's declaration.</param>
    private static void AddStencilFace(List<long> words, DepthStencilOperationDescription face)
    {
        words.Add((long)face.StencilFailOp);
        words.Add((long)face.StencilDepthFailOp);
        words.Add((long)face.StencilPassOp);
        words.Add((long)face.StencilFunc);
    }

    /// <summary>Writes the vertex input declaration, or marks it absent.</summary>
    /// <param name="words">Numeric fields.</param>
    /// <param name="names">Semantic names.</param>
    /// <param name="layout">The input layout, or null.</param>
    private static void AddInputLayout(List<long> words, List<string?> names, InputLayoutDescription? layout)
    {
        if (layout is null)
        {
            words.Add(AbsentPart);
            return;
        }

        var elements = layout.Elements;
        words.Add(elements is null ? AbsentPart - 1 : elements.Length);
        foreach (var element in elements ?? [])
        {
            names.Add(element.SemanticName);
            words.Add(element.SemanticIndex);
            words.Add((long)element.Format);
            words.Add(element.Slot);
            words.Add(element.AlignedByteOffset);
            words.Add((long)element.Classification);
            words.Add(element.InstanceDataStepRate);
        }
    }

    /// <summary>Writes the render-target formats with their count, or marks them absent.</summary>
    /// <param name="words">Numeric fields.</param>
    /// <param name="formats">The formats, or null.</param>
    private static void AddFormats(List<long> words, Format[]? formats)
    {
        words.Add(formats is null ? AbsentPart : formats.Length);
        foreach (var format in formats ?? [])
        {
            words.Add((long)format);
        }
    }
}
