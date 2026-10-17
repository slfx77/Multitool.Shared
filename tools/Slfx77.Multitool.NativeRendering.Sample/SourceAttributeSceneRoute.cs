// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.NativeRendering.Sample;

/// <summary>Consumes an exact padded source color stream inside Shared's existing scene renderer.</summary>
/// <remarks>
/// This deliberately narrow example handles only its opaque, unlit first primitive. Its second primitive
/// remains a stock draw, exposing missing host state restoration. Shared owns posed geometry, source staging,
/// submission and retirement; this resource-free factory result owns only its subsequently initialized pipelines.
/// It does not displace positions or claim support for arbitrary application materials or source encodings.
/// </remarks>
public sealed class SourceAttributeSceneRoute : IDirect3D12NativeSceneDrawRoute
{
    private const int VariantCount = 8;
    private const string ShaderSourceText = """
        cbuffer RouteConstants : register(b0)
        {
            row_major float4x4 ViewProjection;
            uint InstanceWord;
            uint InspectionFaces;
        };
        struct VertexInput { float3 Position : POSITION0; float4 Color : SOURCECOLOR0; };
        struct PixelInput { float4 Position : SV_Position; float4 Color : COLOR0; };
        PixelInput VSMain(VertexInput input)
        {
            PixelInput output;
            output.Position = mul(float4(input.Position, 1), ViewProjection);
            output.Color = input.Color;
            return output;
        }
        float4 PSColor(PixelInput input) : SV_Target { return input.Color; }
        uint4 PSInspection(PixelInput input, uint triangleIndex : SV_PrimitiveID,
            bool frontFace : SV_IsFrontFace) : SV_Target
        {
            if ((InspectionFaces == 1 && !frontFace) || (InspectionFaces == 2 && frontFace)) discard;
            uint depth = asuint(input.Position.z);
            return uint4(InstanceWord, triangleIndex + 1u, depth, depth);
        }
        """;

    private static readonly InputElementDescription[] InputElements =
    [
        new("POSITION", 0, Format.R32G32B32_Float, 0, 0),
        new("SOURCECOLOR", 0, Format.R8G8B8A8_UNorm, 0, 1)
    ];

    private ShaderPipelineResources? _pipelines;
    private bool _initializationAttempted;
    private bool _initialized;
    private bool _stopping;
    private int? _threadId;
    private uint _sampleCount;

    /// <summary>Records immutable source ordinals without acquiring graphics resources or source ownership.</summary>
    /// <param name="document">The exact two-primitive document returned by <see cref="CreateDocument"/>.</param>
    /// <exception cref="ArgumentException">The declared source layout is outside this sample's narrow profile.</exception>
    public SourceAttributeSceneRoute(ModelDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Meshes.Count != 1 || document.Meshes[0].Primitives.Count != 2)
            throw new ArgumentException("This example requires its custom and stock primitive pair.", nameof(document));
        var primitive = document.Meshes[0].Primitives[0];
        if (primitive.Attributes.Count != 1 || primitive.MaterialIndex is not { } materialIndex)
            throw new ArgumentException("The custom primitive requires one declared color stream and material.", nameof(document));
        var attribute = primitive.Attributes[0];
        var material = document.Materials[materialIndex];
        if (attribute.Domain != SceneAttributeDomain.Vertex || attribute.ComponentType != SceneAttributeComponentType.UInt8
            || attribute.Components != 4 || !attribute.Normalized || attribute.ByteStride != 8
            || attribute.ColorSpace != SceneColorSpace.Linear
            || attribute.Count != primitive.Vertices.Count || material.AlphaMode != SceneAlphaMode.Opaque
            || !material.Unlit || material.Texture is not null)
            throw new ArgumentException("This route supports only padded linear UInt8 RGBA and opaque unlit geometry.", nameof(document));
        Document = document;
        Primitives = Array.AsReadOnly(new[]
        {
            new NativeScenePrimitiveDrawRoute(0, 0,
                new[] { new NativeSceneVertexAttributeBinding(0, 1) })
        });
    }

    /// <summary>Gets the exact document whose immutable source ordinals were declared by this route.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the one custom primitive; the second source primitive retains Shared's stock path.</summary>
    public IReadOnlyList<NativeScenePrimitiveDrawRoute> Primitives { get; }

    /// <summary>Gets completed color-recording callbacks for bounded windowless seam checks.</summary>
    public int ColorDraws { get; private set; }

    /// <summary>Gets completed integer-inspection callbacks without counting presentation frames.</summary>
    public int InspectionDraws { get; private set; }

    /// <summary>Gets whether all owned native pipelines were released after Shared retired their users.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Creates a red source-stream triangle beside a green stock triangle with otherwise ordinary geometry.</summary>
    /// <returns>A fresh immutable scene; custom stock vertex/material color is blue to expose accidental fallback.</returns>
    public static ModelDocument CreateDocument()
    {
        var custom = new ScenePrimitive("source RGBA", Triangle(-0.9f), [0, 1, 2], 0)
        {
            Attributes =
            [
                new SceneAttributeStream("raw rgba", "sample:source-color", SceneAttributeDomain.Vertex,
                    SceneAttributeComponentType.UInt8, 4, 3,
                    [255, 0, 0, 255, 19, 23, 29, 31, 255, 0, 0, 255, 37, 41, 43, 47,
                        255, 0, 0, 255, 53, 59, 61, 67], normalized: true,
                    colorSpace: SceneColorSpace.Linear, byteStride: 8)
            ]
        };
        var stock = new ScenePrimitive("stock green", Triangle(0.9f), [0, 1, 2], 1);
        return new ModelDocument("native-route-example", "source and stock", [new SceneDefinition("main", [0])],
            [new SceneNode("pair", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("pair", [custom, stock])],
            [new SceneMaterial("fallback blue", new Vector4(0, 0, 1, 1)),
                new SceneMaterial("stock green", new Vector4(0, 1, 0, 1))],
            sourceIdentity: "sample:source-attribute-route");
    }

    /// <summary>Creates bounded root and PSO owners before their fallible initialization on the admitted graphics thread.</summary>
    /// <param name="context">Borrowed preparation access valid only for this callback.</param>
    /// <param name="sampleCount">Actual color-target sample count; integer inspection always uses one.</param>
    public void Initialize(in Direct3D12PreparationContext context, uint sampleCount)
    {
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted) throw new InvalidOperationException("The example route initializes once.");
        ArgumentOutOfRangeException.ThrowIfZero(sampleCount);
        _initializationAttempted = true;
        _threadId = Environment.CurrentManagedThreadId;
        _sampleCount = sampleCount;
        _pipelines = new ShaderPipelineResources(context.Device, VariantCount * 2);
        // HLSL rounds this matrix plus two scalar words to a complete 80-byte constant buffer.
        _pipelines.Initialize(new VersionedRootSignatureDescription(new RootSignatureDescription1(
            RootSignatureFlags.AllowInputAssemblerInputLayout,
            [new RootParameter1(new RootConstants(0, 0, 20), ShaderVisibility.All)], [])));
        var vertex = ShaderCompiler.CompileSource(new ShaderSource("source-attribute-route.hlsl", ShaderSourceText),
            "VSMain", "vs_5_1");
        var color = ShaderCompiler.CompileSource(new ShaderSource("source-attribute-route.hlsl", ShaderSourceText),
            "PSColor", "ps_5_1");
        var inspection = ShaderCompiler.CompileSource(new ShaderSource("source-attribute-route.hlsl", ShaderSourceText),
            "PSInspection", "ps_5_1");
        for (var variant = 0; variant < VariantCount; variant++)
        {
            _pipelines.CreateGraphics(variant, Describe(variant, false, vertex, color));
            _pipelines.CreateGraphics(variant + VariantCount, Describe(variant, true, vertex, inspection));
        }
        _initialized = true;
    }

    /// <summary>Records opaque source-color geometry using the host's posed vertices and unchanged index order.</summary>
    /// <param name="context">Scoped color draw; the opaque sample contributes nothing to a soft-only pass.</param>
    public void RecordColor(in NativeSceneDrawContext context)
    {
        VerifyReady();
        if (context.Pass == NativeSceneDrawPass.Inspection)
            throw new ArgumentException("Use the integer inspection entry for this pass.", nameof(context));
        if (context.Pass == NativeSceneDrawPass.SoftOnly) return;
        Record(in context, false);
        ColorDraws++;
    }

    /// <summary>Writes original instance/triangle identities and matching projected/tested depth without displacement.</summary>
    /// <param name="context">Scoped single-sample integer draw and compensated face-selection policy.</param>
    public void RecordInspection(in NativeSceneDrawContext context)
    {
        VerifyReady();
        if (context.Pass != NativeSceneDrawPass.Inspection)
            throw new ArgumentException("The inspection entry requires an integer inspection pass.", nameof(context));
        Record(in context, true);
        InspectionDraws++;
    }

    /// <summary>Releases pipelines only after the enclosing Shared renderer has retired every submitted user.</summary>
    /// <remarks>Failed native releases retain the same pipeline owner for a later explicit disposal retry.</remarks>
    public void Dispose()
    {
        VerifyThread();
        _stopping = true;
        _pipelines?.Dispose();
        IsDisposed = true;
    }

    /// <summary>Creates three CCW vertices in one screen region without colors or UVs from the auxiliary stream.</summary>
    /// <param name="center">Horizontal world-space center.</param>
    /// <returns>Ordinary immutable vertices whose source color remains in a separate eight-byte-stride stream.</returns>
    private static SceneVertex[] Triangle(float center) =>
    [
        new(new Vector3(center - 0.65f, -0.7f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
        new(new Vector3(center + 0.65f, -0.7f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
        new(new Vector3(center, 0.7f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)
    ];

    /// <summary>Describes one winding, sidedness and wireframe variant using exact host target formats.</summary>
    /// <param name="variant">Bits zero through two select clockwise fronts, double sidedness and wireframe.</param>
    /// <param name="inspection">Whether the target is single-sample uint4 rather than sRGB color.</param>
    /// <param name="vertex">Compiled position-plus-source-color vertex entry.</param>
    /// <param name="pixel">Compiled entry matching the exact color or integer target.</param>
    /// <returns>A complete caller-defined PSO borrowing this route's owned root.</returns>
    private GraphicsPipelineStateDescription Describe(int variant, bool inspection, byte[] vertex, byte[] pixel)
    {
        var wireframe = (variant & 4) != 0;
        var samples = inspection ? 1 : _sampleCount;
        // Vortice's Opaque preset still enables One/Zero blending, which integer inspection targets forbid.
        var blend = BlendDescription.Opaque;
        var colorBlend = blend.RenderTarget[0];
        colorBlend.BlendEnable = false;
        blend.RenderTarget[0] = colorBlend;
        return new GraphicsPipelineStateDescription
        {
            RootSignature = _pipelines!.RootSignature, VertexShader = vertex, PixelShader = pixel,
            BlendState = blend,
            RasterizerState = new RasterizerDescription
            {
                FillMode = wireframe ? FillMode.Wireframe : FillMode.Solid,
                CullMode = wireframe || (variant & 2) != 0 ? CullMode.None : CullMode.Back,
                FrontCounterClockwise = (variant & 1) == 0, DepthClipEnable = true,
                MultisampleEnable = samples > 1, AntialiasedLineEnable = wireframe && samples == 1
            },
            DepthStencilState = new DepthStencilDescription
            {
                DepthEnable = true, DepthWriteMask = DepthWriteMask.All,
                DepthFunc = ComparisonFunction.LessEqual, StencilEnable = false
            },
            InputLayout = new InputLayoutDescription(InputElements),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = [inspection ? Format.R32G32B32A32_UInt : Format.B8G8R8A8_UNorm_SRgb],
            DepthStencilFormat = Format.D32_Float,
            SampleDescription = new SampleDescription(samples, 0), SampleMask = uint.MaxValue
        };
    }

    /// <summary>Binds the complete caller pipeline/root and exact staged slots without changing Shared's targets.</summary>
    /// <param name="context">The callback-scoped original primitive and posed source instance.</param>
    /// <param name="inspection">Whether to select the integer-target family.</param>
    private void Record(in NativeSceneDrawContext context, bool inspection)
    {
        if (!ReferenceEquals(context.Pose.Document, Document)
            || context.Instance.MeshIndex != 0 || context.Instance.PrimitiveIndex != 0)
            throw new ArgumentException("The callback does not describe this route's exact primitive.", nameof(context));
        if (context.ColorFormat != (inspection ? Format.R32G32B32A32_UInt : Format.B8G8R8A8_UNorm_SRgb)
            || context.DepthFormat != Format.D32_Float || context.SampleCount != (inspection ? 1 : _sampleCount))
            throw new ArgumentException("The host target does not match the prepared example pipelines.", nameof(context));
        var material = Document.Materials[context.Primitive.MaterialIndex!.Value];
        var variant = (context.WindingClockwise ? 1 : 0) | (material.DoubleSided ? 2 : 0)
            | (context.Wireframe ? 4 : 0);
        var commands = context.Commands;
        commands.SetPipelineState(_pipelines!.GetPipeline(variant + (inspection ? VariantCount : 0)));
        commands.SetGraphicsRootSignature(_pipelines.RootSignature);
        var matrix = context.ViewProjection;
        ReadOnlySpan<float> values = stackalloc float[]
        {
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
        };
        for (var index = 0; index < values.Length; index++)
            commands.SetGraphicsRoot32BitConstant(0, BitConverter.SingleToUInt32Bits(values[index]), checked((uint)index));
        commands.SetGraphicsRoot32BitConstant(0, checked((uint)context.InstanceIndex + 1), 16);
        commands.SetGraphicsRoot32BitConstant(0, (uint)context.InspectionFaces, 17);
        commands.SetGraphicsRoot32BitConstant(0, 0, 18);
        commands.SetGraphicsRoot32BitConstant(0, 0, 19);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        context.BindGeometry();
        commands.DrawIndexedInstanced(checked((uint)context.Primitive.Indices.Count), 1, 0, 0, 0);
    }

    /// <summary>Rejects uninitialized, stopped or foreign-thread callback access.</summary>
    private void VerifyReady()
    {
        VerifyThread();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_initialized) throw new InvalidOperationException("The example pipelines are not initialized.");
    }

    /// <summary>Preserves the graphics thread that initialized the owned pipeline resources.</summary>
    private void VerifyThread()
    {
        if (_threadId is { } thread && thread != Environment.CurrentManagedThreadId)
            throw new InvalidOperationException("The example pipelines belong to their initialization thread.");
    }
}
