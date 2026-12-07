// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Reflection;
using SharpGen.Runtime;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Proves that a pipeline key changes with every field native creation reads, so a reused pipeline is exact.</summary>
/// <remarks>
///     The field-level tests enumerate the binding's own fields by reflection and change each one, so a field added by a
///     later binding version that the key does not read fails here instead of silently sharing a pipeline.
/// </remarks>
public sealed class ShaderPipelineKeyTests
{
    private const long Root = 1;

    /// <summary>Two descriptions built separately with equal fields and equal shader bytes have equal keys.</summary>
    [Fact]
    public void SeparatelyBuiltEqualDescriptionsHaveEqualKeys()
    {
        var content = new ShaderContentIdentities();
        var first = ShaderPipelineKey.ForGraphics(Root, Baseline(), content);
        var second = ShaderPipelineKey.ForGraphics(Root, Baseline(), content);
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.False(first.Equals(null));
        Assert.Equal(2, content.Count);
    }

    /// <summary>Every blend field, of every one of the eight render-target slots, is part of the key.</summary>
    [Fact]
    public void EveryBlendFieldChangesTheKey()
    {
        AssertEveryLeafIsKeyed(BaselineBlend(), blend => Baseline(description => description.BlendState = blend),
            2 + ShaderPipelineKey.RenderTargetSlots * 10);
    }

    /// <summary>Every rasterizer field is part of the key, floating-point fields by bit pattern.</summary>
    [Fact]
    public void EveryRasterizerFieldChangesTheKey()
    {
        AssertEveryLeafIsKeyed(BaselineRasterizer(),
            rasterizer => Baseline(description => description.RasterizerState = rasterizer), 11);
    }

    /// <summary>Every depth and stencil field, including both faces, is part of the key.</summary>
    [Fact]
    public void EveryDepthStencilFieldChangesTheKey()
    {
        AssertEveryLeafIsKeyed(BaselineDepthStencil(),
            depthStencil => Baseline(description => description.DepthStencilState = depthStencil), 14);
    }

    /// <summary>Both multisample fields are part of the key.</summary>
    [Fact]
    public void EverySampleFieldChangesTheKey()
    {
        AssertEveryLeafIsKeyed(new SampleDescription(1, 0),
            sample => Baseline(description => description.SampleDescription = sample), 2);
    }

    /// <summary>Every field of a vertex input element, including its semantic name, is part of the key.</summary>
    [Fact]
    public void EveryInputElementFieldChangesTheKey()
    {
        AssertEveryLeafIsKeyed(BaselineInputElement(),
            element => Baseline(description => description.InputLayout = new InputLayoutDescription([element])), 7);
    }

    /// <summary>Every field of a stream-output element, including its semantic name, is part of the key.</summary>
    [Fact]
    public void EveryStreamOutputElementFieldChangesTheKey()
    {
        AssertEveryLeafIsKeyed(BaselineStreamElement(), element => Baseline(description =>
            description.StreamOutput = new StreamOutputDescription([element]) { Strides = [16] }), 6);
    }

    /// <summary>The root, each shader stage and every other description field are part of the key.</summary>
    /// <param name="change">The single part that differs from the baseline description.</param>
    [Theory]
    [InlineData("root")]
    [InlineData("vertex")]
    [InlineData("pixel")]
    [InlineData("domain")]
    [InlineData("hull")]
    [InlineData("geometry")]
    [InlineData("stages-swapped")]
    [InlineData("vertex-one-byte")]
    [InlineData("stream-absent")]
    [InlineData("stream-elements-absent")]
    [InlineData("stream-element-added")]
    [InlineData("stream-strides-absent")]
    [InlineData("stream-stride")]
    [InlineData("stream-rasterized")]
    [InlineData("sample-mask")]
    [InlineData("layout-absent")]
    [InlineData("layout-empty")]
    [InlineData("layout-element-added")]
    [InlineData("strip-cut")]
    [InlineData("topology")]
    [InlineData("formats-absent")]
    [InlineData("formats-empty")]
    [InlineData("format")]
    [InlineData("format-added")]
    [InlineData("depth-format")]
    [InlineData("node-mask")]
    [InlineData("flags")]
    public void EachDescriptionPartChangesTheKey(string change)
    {
        var content = new ShaderContentIdentities();
        var expected = ShaderPipelineKey.ForGraphics(Root, Baseline(), content);
        var changed = change == "root"
            ? ShaderPipelineKey.ForGraphics(Root + 1, Baseline(), content)
            : ShaderPipelineKey.ForGraphics(Root, Baseline(description => Change(description, change)), content);
        Assert.NotEqual(expected, changed);
    }

    /// <summary>
    ///     The key reads every property of both descriptions and of their reference-type parts; a new binding property
    ///     fails here until the key reads it.
    /// </summary>
    [Fact]
    public void KeysAccountForEveryDescriptionProperty()
    {
        string[] graphics =
        [
            "BlendState", "CachedPSO", "DepthStencilFormat", "DepthStencilState", "DomainShader", "Flags",
            "GeometryShader", "HullShader", "IndexBufferStripCutValue", "InputLayout", "NodeMask", "PixelShader",
            "PrimitiveTopologyType", "RasterizerState", "RenderTargetFormats", "RootSignature", "SampleDescription",
            "SampleMask", "StreamOutput", "VertexShader"
        ];
        string[] compute = ["CachedPSO", "ComputeShader", "Flags", "NodeMask", "RootSignature"];
        string[] streamOutput = ["Elements", "RasterizedStream", "Strides"];
        string[] inputLayout = ["Elements"];
        Assert.Equal(graphics, PropertyNames(typeof(GraphicsPipelineStateDescription)));
        Assert.Equal(compute, PropertyNames(typeof(ComputePipelineStateDescription)));
        Assert.Equal(streamOutput, PropertyNames(typeof(StreamOutputDescription)));
        Assert.Equal(inputLayout, PropertyNames(typeof(InputLayoutDescription)));
    }

    /// <summary>A compute key follows its root, shader bytes, node mask and flags, and never equals a graphics key.</summary>
    [Fact]
    public void ComputeKeysFollowRootShaderNodeMaskAndFlags()
    {
        var content = new ShaderContentIdentities();

        static ComputePipelineStateDescription Describe(Action<ComputePipelineStateDescription>? change = null)
        {
            var description = new ComputePipelineStateDescription { ComputeShader = Bytes(4, 64) };
            change?.Invoke(description);
            return description;
        }

        var expected = ShaderPipelineKey.ForCompute(Root, Describe(), content);
        Assert.Equal(expected, ShaderPipelineKey.ForCompute(Root, Describe(), content));
        Assert.NotEqual(expected, ShaderPipelineKey.ForCompute(Root + 1, Describe(), content));
        Assert.NotEqual(expected,
            ShaderPipelineKey.ForCompute(Root, Describe(description => description.ComputeShader = Bytes(5, 64)),
                content));
        Assert.NotEqual(expected,
            ShaderPipelineKey.ForCompute(Root, Describe(description => description.NodeMask = 1), content));
        Assert.NotEqual(expected, ShaderPipelineKey.ForCompute(Root,
            Describe(description => description.Flags = (PipelineStateFlags)1), content));
        Assert.NotEqual(expected, ShaderPipelineKey.ForGraphics(Root, Baseline(), content));
    }

    /// <summary>Content numbers compare every byte, keep their own copy and give empty input zero.</summary>
    [Fact]
    public void ContentIdentitiesCompareEveryByte()
    {
        var content = new ShaderContentIdentities();
        var original = Bytes(6, 2000);
        var middle = (byte[])original.Clone();
        middle[1000]++;
        var first = content.GetOrAdd(original);
        Assert.True(first > 0);
        Assert.Equal(first, content.GetOrAdd((byte[])original.Clone()));
        Assert.NotEqual(first, content.GetOrAdd(middle));
        var copy = (byte[])original.Clone();
        original[0]++;
        Assert.Equal(first, content.GetOrAdd(copy));
        Assert.NotEqual(first, content.GetOrAdd(original));
        Assert.Equal(0, content.GetOrAdd(ReadOnlyMemory<byte>.Empty));
        Assert.Equal(3, content.Count);
    }

    /// <summary>Changes each leaf field of a description part and requires a different key for every one.</summary>
    /// <typeparam name="T">The description part's structure type.</typeparam>
    /// <param name="baseline">The part's baseline value.</param>
    /// <param name="describe">Builds a complete baseline description holding the given part.</param>
    /// <param name="expectedLeaves">The number of leaf fields the binding declares today.</param>
    private static void AssertEveryLeafIsKeyed<T>(T baseline, Func<T, GraphicsPipelineStateDescription> describe,
        int expectedLeaves) where T : struct
    {
        var content = new ShaderContentIdentities();
        var expected = ShaderPipelineKey.ForGraphics(Root, describe(baseline), content);
        Assert.Equal(expected, ShaderPipelineKey.ForGraphics(Root, describe(baseline), content));
        var leaves = LeafPaths(typeof(T), string.Empty).ToArray();
        Assert.Equal(expectedLeaves, leaves.Length);
        var unkeyed = leaves.Where(path =>
        {
            var changed = (T)WithChangedLeaf(baseline, path.Split('.'), 0);
            return ShaderPipelineKey.ForGraphics(Root, describe(changed), content).Equals(expected);
        }).ToArray();
        Assert.Empty(unkeyed);
    }

    /// <summary>Lists the dotted paths of every public leaf field, entering nested structures.</summary>
    /// <param name="type">The structure type.</param>
    /// <param name="prefix">The path of the structure itself.</param>
    /// <returns>Leaf paths in declaration order.</returns>
    private static IEnumerable<string> LeafPaths(Type type, string prefix)
    {
        foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            var fieldType = field.FieldType;
            if (fieldType.IsPrimitive || fieldType.IsEnum || fieldType == typeof(string) ||
                fieldType == typeof(RawBool))
            {
                yield return prefix + field.Name;
            }
            else if (fieldType.IsValueType)
            {
                foreach (var nested in LeafPaths(fieldType, prefix + field.Name + "."))
                {
                    yield return nested;
                }
            }
            else
            {
                throw new InvalidOperationException("No leaf enumeration for field " + prefix + field.Name);
            }
        }
    }

    /// <summary>Changes one leaf inside a boxed structure.</summary>
    /// <param name="boxed">A boxed copy that is changed in place.</param>
    /// <param name="path">The leaf's path.</param>
    /// <param name="depth">The path element of this structure's field.</param>
    /// <returns>The same box.</returns>
    private static object WithChangedLeaf(object boxed, string[] path, int depth)
    {
        var field = boxed.GetType().GetField(path[depth], BindingFlags.Public | BindingFlags.Instance)!;
        var current = field.GetValue(boxed)!;
        field.SetValue(boxed, depth == path.Length - 1 ? Changed(current) : WithChangedLeaf(current, path, depth + 1));
        return boxed;
    }

    /// <summary>Gives a different value of the same type.</summary>
    /// <param name="value">A leaf value.</param>
    /// <returns>A different value.</returns>
    private static object Changed(object value)
    {
        return value switch
        {
            RawBool flag => (RawBool)!flag,
            byte number => (byte)(number + 1),
            int number => number + 1,
            uint number => number + 1,
            float number => number + 0.5f,
            string text => text + "X",
            Enum named => Enum.ToObject(named.GetType(), Convert.ToInt64(named, CultureInfo.InvariantCulture) + 1),
            _ => throw new InvalidOperationException("No change defined for " + value.GetType())
        };
    }

    /// <summary>Applies one named change to a baseline description.</summary>
    /// <param name="description">The description to change.</param>
    /// <param name="change">The part to change.</param>
    private static void Change(GraphicsPipelineStateDescription description, string change)
    {
        switch (change)
        {
            case "vertex":
                description.VertexShader = Bytes(3, 64);
                break;
            case "pixel":
                description.PixelShader = Bytes(3, 64);
                break;
            case "domain":
                description.DomainShader = Bytes(3, 64);
                break;
            case "hull":
                description.HullShader = Bytes(3, 64);
                break;
            case "geometry":
                description.GeometryShader = Bytes(3, 64);
                break;
            case "stages-swapped":
                (description.VertexShader, description.PixelShader) = (description.PixelShader, description.VertexShader);
                break;
            case "vertex-one-byte":
                var vertex = description.VertexShader.ToArray();
                vertex[32]++;
                description.VertexShader = vertex;
                break;
            case "stream-absent":
                description.StreamOutput = null!;
                break;
            case "stream-elements-absent":
                description.StreamOutput.Elements = null!;
                break;
            case "stream-element-added":
                description.StreamOutput.Elements = [BaselineStreamElement(), BaselineStreamElement()];
                break;
            case "stream-strides-absent":
                description.StreamOutput.Strides = null!;
                break;
            case "stream-stride":
                description.StreamOutput.Strides = [32];
                break;
            case "stream-rasterized":
                description.StreamOutput.RasterizedStream = 1;
                break;
            case "sample-mask":
                description.SampleMask = 1;
                break;
            case "layout-absent":
                description.InputLayout = null!;
                break;
            case "layout-empty":
                description.InputLayout = new InputLayoutDescription([]);
                break;
            case "layout-element-added":
                description.InputLayout = new InputLayoutDescription([BaselineInputElement(), BaselineInputElement()]);
                break;
            case "strip-cut":
                description.IndexBufferStripCutValue = (IndexBufferStripCutValue)1;
                break;
            case "topology":
                description.PrimitiveTopologyType = PrimitiveTopologyType.Line;
                break;
            case "formats-absent":
                description.RenderTargetFormats = null!;
                break;
            case "formats-empty":
                description.RenderTargetFormats = [];
                break;
            case "format":
                description.RenderTargetFormats = [Format.B8G8R8A8_UNorm];
                break;
            case "format-added":
                description.RenderTargetFormats = [Format.R8G8B8A8_UNorm, Format.R8G8B8A8_UNorm];
                break;
            case "depth-format":
                description.DepthStencilFormat = Format.D24_UNorm_S8_UInt;
                break;
            case "node-mask":
                description.NodeMask = 1;
                break;
            case "flags":
                description.Flags = (PipelineStateFlags)1;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change), change, "Unknown fixture change.");
        }
    }

    /// <summary>Builds a complete description with every part present, optionally changed afterwards.</summary>
    /// <param name="change">A change applied to the new description, or null.</param>
    /// <returns>A new description with new shader arrays.</returns>
    private static GraphicsPipelineStateDescription Baseline(Action<GraphicsPipelineStateDescription>? change = null)
    {
        var description = new GraphicsPipelineStateDescription
        {
            VertexShader = Bytes(1, 64),
            PixelShader = Bytes(2, 64),
            StreamOutput = new StreamOutputDescription([BaselineStreamElement()]) { Strides = [16] },
            BlendState = BaselineBlend(),
            SampleMask = uint.MaxValue,
            RasterizerState = BaselineRasterizer(),
            DepthStencilState = BaselineDepthStencil(),
            InputLayout = new InputLayoutDescription([BaselineInputElement()]),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = [Format.R8G8B8A8_UNorm],
            DepthStencilFormat = Format.D32_Float,
            SampleDescription = new SampleDescription(1, 0)
        };
        change?.Invoke(description);
        return description;
    }

    /// <summary>Builds alpha blending in all eight render-target slots.</summary>
    /// <returns>The blend part.</returns>
    private static BlendDescription BaselineBlend()
    {
        var blend = new BlendDescription { AlphaToCoverageEnable = false, IndependentBlendEnable = true };
        for (var index = 0; index < ShaderPipelineKey.RenderTargetSlots; index++)
        {
            blend.RenderTarget[index] = new RenderTargetBlendDescription
            {
                BlendEnable = true,
                LogicOpEnable = false,
                SourceBlend = Blend.SourceAlpha,
                DestinationBlend = Blend.InverseSourceAlpha,
                BlendOperation = BlendOperation.Add,
                SourceBlendAlpha = Blend.One,
                DestinationBlendAlpha = Blend.Zero,
                BlendOperationAlpha = BlendOperation.Add,
                LogicOp = LogicOp.Noop,
                RenderTargetWriteMask = ColorWriteEnable.All
            };
        }

        return blend;
    }

    /// <summary>Builds solid back-face-culled rasterization.</summary>
    /// <returns>The rasterizer part.</returns>
    private static RasterizerDescription BaselineRasterizer()
    {
        return new RasterizerDescription
        {
            FillMode = FillMode.Solid,
            CullMode = CullMode.Back,
            FrontCounterClockwise = false,
            DepthClipEnable = true
        };
    }

    /// <summary>Builds a less-equal depth test with keep-everything stencil faces.</summary>
    /// <returns>The depth-stencil part.</returns>
    private static DepthStencilDescription BaselineDepthStencil()
    {
        var face = new DepthStencilOperationDescription(StencilOperation.Keep, StencilOperation.Keep,
            StencilOperation.Keep, ComparisonFunction.Always);
        return new DepthStencilDescription
        {
            DepthEnable = true,
            DepthWriteMask = DepthWriteMask.All,
            DepthFunc = ComparisonFunction.LessEqual,
            StencilEnable = false,
            StencilReadMask = 0xFF,
            StencilWriteMask = 0xFF,
            FrontFace = face,
            BackFace = face
        };
    }

    /// <summary>Builds one per-vertex position element.</summary>
    /// <returns>The input element.</returns>
    private static InputElementDescription BaselineInputElement()
    {
        return new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0,
            InputClassification.PerVertexData, 0);
    }

    /// <summary>Builds one stream-output position element.</summary>
    /// <returns>The stream-output element.</returns>
    private static StreamOutputElement BaselineStreamElement()
    {
        return new StreamOutputElement
        {
            Stream = 0, SemanticName = "SV_Position", SemanticIndex = 0, StartComponent = 0, ComponentCount = 4,
            OutputSlot = 0
        };
    }

    /// <summary>Lists a type's public instance property names in ordinal order.</summary>
    /// <param name="type">The binding type.</param>
    /// <returns>Sorted names.</returns>
    private static string[] PropertyNames(Type type)
    {
        return type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(property => property.Name)
            .Order(StringComparer.Ordinal).ToArray();
    }

    /// <summary>Builds a new byte array whose contents depend on a seed.</summary>
    /// <param name="seed">Distinguishes arrays.</param>
    /// <param name="length">The array length.</param>
    /// <returns>A new array.</returns>
    private static byte[] Bytes(int seed, int length)
    {
        return Enumerable.Range(0, length).Select(index => (byte)(seed * 31 + index)).ToArray();
    }
}
