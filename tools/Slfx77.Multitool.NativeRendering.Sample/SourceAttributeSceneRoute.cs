// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.NativeRendering.Sample;

/// <summary>Consumes an exact padded source color stream inside Shared's existing scene renderer.</summary>
/// <remarks>
///     This deliberately narrow example handles its opaque source-color first primitive, optionally with a base
///     texture and Lambert lighting. An explicit source-normal factory consumes normals even for an unlit material.
///     Its second primitive
///     remains a stock draw, exposing missing host state restoration. Shared owns posed geometry, source staging,
///     submission and retirement; this resource-free factory result owns only its subsequently initialized pipelines.
///     It does not displace positions or claim support for arbitrary application materials or source encodings.
/// </remarks>
public sealed class SourceAttributeSceneRoute : IDirect3D12NativeSceneDrawRoute
{
    private const int VariantCount = 8;
    private const int ConstantDwordCount = 32;

    private const string ShaderSourceText = """
                                            cbuffer RouteConstants : register(b0)
                                            {
                                                row_major float4x4 ViewProjection;
                                                float4 LightDirectionAndIntensity;
                                                float4 AmbientColor;
                                                uint InstanceWord;
                                                uint InspectionFaces;
                                                uint HasBaseMap;
                                                uint Lit;
                                                uint4 Padding;
                                            };
                                            Texture2D<float4> BaseTexture : register(t0);
                                            SamplerState BaseSampler : register(s0);
                                            struct VertexInput
                                            {
                                                float3 Position : POSITION0;
                                                float3 Normal : NORMAL0;
                                                float2 TexCoord : TEXCOORD0;
                                                float4 Color : SOURCECOLOR0;
                                            };
                                            struct PixelInput
                                            {
                                                float4 Position : SV_Position;
                                                float3 Normal : NORMAL0;
                                                float2 TexCoord : TEXCOORD0;
                                                float4 Color : COLOR0;
                                            };
                                            PixelInput VSMain(VertexInput input)
                                            {
                                                PixelInput output;
                                                output.Position = mul(float4(input.Position, 1), ViewProjection);
                                                output.Normal = input.Normal;
                                                output.TexCoord = input.TexCoord;
                                                output.Color = input.Color;
                                                return output;
                                            }
                                            float4 PSColor(PixelInput input, bool frontFace : SV_IsFrontFace) : SV_Target
                                            {
                                                // This example deliberately selects exact source color instead of the portable blue factor.
                                                float3 color = input.Color.rgb;
                                                if (HasBaseMap != 0)
                                                    color *= BaseTexture.Sample(BaseSampler, input.TexCoord).rgb;
                                                if (Lit != 0)
                                                {
                                                    float lengthSquared = dot(input.Normal, input.Normal);
                                                    float3 normal = lengthSquared > 0 ? input.Normal * rsqrt(lengthSquared) : float3(0, 0, 0);
                                                    if (!frontFace) normal = -normal;
                                                    float direct = LightDirectionAndIntensity.w * max(dot(normal, LightDirectionAndIntensity.xyz), 0);
                                                    color *= AmbientColor.rgb + direct;
                                                }
                                                return float4(color, 1);
                                            }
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
        new("POSITION", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.PositionOffset, 0),
        new("NORMAL", 0, Format.R32G32B32_Float, NativeSceneVertexLayout.NormalOffset, 0),
        new("TEXCOORD", 0, Format.R32G32_Float, NativeSceneVertexLayout.BaseColorTexCoordOffset, 0),
        new("SOURCECOLOR", 0, Format.R8G8B8A8_UNorm, 0, 1)
    ];

    private readonly bool _baseColorLevelZero;
    private readonly bool _sourceNormals;
    private bool _initializationAttempted;
    private bool _initialized;
    private ShaderPipelineResources? _pipelines;
    private uint _sampleCount;
    private bool _stopping;
    private int? _threadId;

    /// <summary>Records immutable source ordinals without acquiring graphics resources or source ownership.</summary>
    /// <param name="document">The exact two-primitive document returned by either sample document factory.</param>
    /// <exception cref="ArgumentException">The declared source layout is outside this sample's narrow profile.</exception>
    public SourceAttributeSceneRoute(ModelDocument document) : this(document, false)
    {
    }

    /// <summary>Retains one explicit sample interpretation without changing the source document or acquiring resources.</summary>
    /// <param name="document">The borrowed immutable sample document.</param>
    /// <param name="baseColorLevelZero">Whether the sample borrows raw base-color components.</param>
    private SourceAttributeSceneRoute(ModelDocument document, bool baseColorLevelZero)
        : this(document, baseColorLevelZero, false)
    {
    }

    /// <summary>Retains explicit source color, texture-view and normal consumption without rewriting the document.</summary>
    /// <param name="document">The borrowed immutable sample document.</param>
    /// <param name="baseColorLevelZero">Whether the shader borrows raw base-color components.</param>
    /// <param name="sourceNormals">Whether the first primitive consumes normals independently of material Unlit.</param>
    private SourceAttributeSceneRoute(ModelDocument document, bool baseColorLevelZero, bool sourceNormals)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Meshes.Count != 1 || document.Meshes[0].Primitives.Count != 2)
        {
            throw new ArgumentException("This example requires its custom and stock primitive pair.", nameof(document));
        }

        var primitive = document.Meshes[0].Primitives[0];
        if (primitive.Attributes.Count != 1 || primitive.MaterialIndex is not { } materialIndex)
        {
            throw new ArgumentException("The custom primitive requires one declared color stream and material.",
                nameof(document));
        }

        var attribute = primitive.Attributes[0];
        if ((uint)materialIndex >= (uint)document.Materials.Count)
        {
            throw new ArgumentException("The custom material must belong to the document.", nameof(document));
        }

        if (attribute.Domain != SceneAttributeDomain.Vertex || attribute.ComponentType !=
                                                            SceneAttributeComponentType.UInt8
                                                            || attribute.Components != 4 || !attribute.Normalized ||
                                                            attribute.ByteStride != 8
                                                            || attribute.ColorSpace != SceneColorSpace.Linear
                                                            || attribute.Count != primitive.Vertices.Count ||
                                                            primitive.NormalMode != SceneNormalMode.Vertex
                                                            || primitive.Purpose != ScenePrimitivePurpose.Render ||
                                                            primitive.Faces is not null
                                                            || primitive.PointIndices is not null ||
                                                            primitive.NormalProvenance is not null
                                                            || primitive.PrimaryColorAttributeIndex is not (null or 0))
        {
            throw new ArgumentException(
                "This route requires padded linear UInt8 RGBA and ordinary vertex-normal geometry.", nameof(document));
        }

        ValidateMaterial(document, materialIndex);
        Document = document;
        _baseColorLevelZero = baseColorLevelZero;
        _sourceNormals = sourceNormals;
        Primitives = Array.AsReadOnly(new[]
        {
            new NativeScenePrimitiveDrawRoute(0, 0,
                new[] { new NativeSceneVertexAttributeBinding(0, 1) },
                sourceNormals ? NativeSceneNormalPolicy.Source : NativeSceneNormalPolicy.Material)
        });
    }

    /// <summary>Gets completed color-recording callbacks for bounded windowless seam checks.</summary>
    public int ColorDraws { get; private set; }

    /// <summary>Gets completed integer-inspection callbacks without counting presentation frames.</summary>
    public int InspectionDraws { get; private set; }

    /// <summary>Gets whether all owned native pipelines were released after Shared retired their users.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Gets the exact document whose immutable source ordinals were declared by this route.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the one custom primitive; the second source primitive retains Shared's stock path.</summary>
    public IReadOnlyList<NativeScenePrimitiveDrawRoute> Primitives { get; }

    /// <summary>Creates bounded root and PSO owners before their fallible initialization on the admitted graphics thread.</summary>
    /// <param name="context">Borrowed preparation access valid only for this callback.</param>
    /// <param name="sampleCount">Actual color-target sample count; integer inspection always uses one.</param>
    public void Initialize(in Direct3D12PreparationContext context, uint sampleCount)
    {
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("The example route initializes once.");
        }

        ArgumentOutOfRangeException.ThrowIfZero(sampleCount);
        _initializationAttempted = true;
        _threadId = Environment.CurrentManagedThreadId;
        _sampleCount = sampleCount;
        _pipelines = new ShaderPipelineResources(context.Device, VariantCount * 2);
        // Thirty-two scalar words keep HLSL's constant-buffer padding explicit; the two tables cost one word each.
        _pipelines.Initialize(new VersionedRootSignatureDescription(new RootSignatureDescription1(
            RootSignatureFlags.AllowInputAssemblerInputLayout,
            [
                new RootParameter1(new RootConstants(0, 0, ConstantDwordCount), ShaderVisibility.All),
                new RootParameter1(new RootDescriptorTable1(new DescriptorRange1(
                    DescriptorRangeType.ShaderResourceView,
                    _baseColorLevelZero ? 1u : NativeSceneMaterialLayout.TextureCount, 0)), ShaderVisibility.Pixel),
                new RootParameter1(new RootDescriptorTable1(new DescriptorRange1(
                    DescriptorRangeType.Sampler,
                    _baseColorLevelZero ? 1u : NativeSceneMaterialLayout.SamplerCount, 0)), ShaderVisibility.Pixel)
            ], [])));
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

    /// <summary>Records opaque source-color geometry with optional Shared base texture and posed-normal Lambert lighting.</summary>
    /// <param name="context">Scoped color draw; the opaque sample contributes nothing to a soft-only pass.</param>
    public void RecordColor(in NativeSceneDrawContext context)
    {
        VerifyReady();
        if (context.Pass == NativeSceneDrawPass.Inspection)
        {
            throw new ArgumentException("Use the integer inspection entry for this pass.", nameof(context));
        }

        if (context.Pass == NativeSceneDrawPass.SoftOnly)
        {
            return;
        }

        Record(in context, false);
        ColorDraws++;
    }

    /// <summary>Writes original instance/triangle identities and matching projected/tested depth without displacement.</summary>
    /// <param name="context">Scoped single-sample integer draw and compensated face-selection policy.</param>
    public void RecordInspection(in NativeSceneDrawContext context)
    {
        VerifyReady();
        if (context.Pass != NativeSceneDrawPass.Inspection)
        {
            throw new ArgumentException("The inspection entry requires an integer inspection pass.", nameof(context));
        }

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

    /// <summary>Creates the same example with component-preserving base-color sampling instead of sRGB decoding.</summary>
    /// <param name="document">The exact two-primitive document admitted by the ordinary sample constructor.</param>
    /// <returns>A resource-free route whose shader receives prepared level-zero components.</returns>
    /// <remarks>
    ///     The sample emits sampled values as linear output to make the SRV interpretation measurable. This is
    ///     not a game display-space shading implementation; real adapters must supply their own output conversion.
    /// </remarks>
    public static SourceAttributeSceneRoute CreateBaseColorComponentRoute(ModelDocument document)
    {
        return new SourceAttributeSceneRoute(document, true);
    }

    /// <summary>Consumes the first primitive's source normals without changing its retained unlit material.</summary>
    /// <param name="document">The exact two-primitive document admitted by the ordinary sample constructor.</param>
    /// <returns>A resource-free route requesting defined source normals for its Lambert lighting equation.</returns>
    /// <remarks>
    ///     The second primitive remains on Shared's stock material path. This selects normal consumption,
    ///     not a different source material or a game-specific lighting model.
    /// </remarks>
    public static SourceAttributeSceneRoute CreateSourceNormalRoute(ModelDocument document)
    {
        return new SourceAttributeSceneRoute(document, false, true);
    }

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
                    [
                        255, 0, 0, 255, 19, 23, 29, 31, 255, 0, 0, 255, 37, 41, 43, 47,
                        255, 0, 0, 255, 53, 59, 61, 67
                    ], true,
                    SceneColorSpace.Linear, byteStride: 8)
            ]
        };
        var stock = new ScenePrimitive("stock green", Triangle(0.9f), [0, 1, 2], 1);
        return new ModelDocument("native-route-example", "source and stock", [new SceneDefinition("main", [0])],
            [new SceneNode("pair", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("pair", [custom, stock])],
            [
                new SceneMaterial("fallback blue", new Vector4(0, 0, 1, 1)),
                new SceneMaterial("stock green", new Vector4(0, 1, 0, 1))
            ],
            sourceIdentity: "sample:source-attribute-route");
    }

    /// <summary>Creates a white source-color triangle using Shared's red image, sampler, posed UVs and Lambert lighting.</summary>
    /// <returns>A fresh lit custom primitive beside the unchanged unlit stock green triangle.</returns>
    /// <remarks>The custom portable color remains blue to prove that this route explicitly chooses its source stream.</remarks>
    public static ModelDocument CreateTexturedDocument()
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(-1.55f, -0.7f, 0), Vector3.UnitZ, Vector4.One, new Vector2(0, 1)),
            new(new Vector3(-0.25f, -0.7f, 0), Vector3.UnitZ, Vector4.One, new Vector2(1, 1)),
            new(new Vector3(-0.9f, 0.7f, 0), Vector3.UnitZ, Vector4.One, new Vector2(0.5f, 0))
        ];
        var custom = new ScenePrimitive("source RGBA", vertices, [0, 1, 2], 0)
        {
            Attributes =
            [
                new SceneAttributeStream("raw rgba", "sample:source-color", SceneAttributeDomain.Vertex,
                    SceneAttributeComponentType.UInt8, 4, 3,
                    [
                        255, 255, 255, 255, 19, 23, 29, 31, 255, 255, 255, 255, 37, 41, 43, 47,
                        255, 255, 255, 255, 53, 59, 61, 67
                    ], true,
                    SceneColorSpace.Linear, byteStride: 8)
            ]
        };
        var stock = new ScenePrimitive("stock green", Triangle(0.9f), [0, 1, 2], 1);
        return new ModelDocument("native-route-example", "source and stock", [new SceneDefinition("main", [0])],
            [new SceneNode("pair", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("pair", [custom, stock])],
            [
                new SceneMaterial("fallback blue", new Vector4(0, 0, 1, 1), new SceneTextureBinding(0, 0),
                    unlit: false),
                new SceneMaterial("stock green", new Vector4(0, 1, 0, 1))
            ],
            [
                new SceneImage("flat red", Convert.FromBase64String(
                    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg=="))
            ],
            [
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
                    SceneTextureFilter.Nearest, SceneTextureFilter.Nearest)
            ],
            sourceIdentity: "sample:source-attribute-route-textured");
    }

    /// <summary>Creates three CCW vertices in one screen region without colors or UVs from the auxiliary stream.</summary>
    /// <param name="center">Horizontal world-space center.</param>
    /// <returns>Ordinary immutable vertices whose source color remains in a separate eight-byte-stride stream.</returns>
    private static SceneVertex[] Triangle(float center)
    {
        return
        [
            new SceneVertex(new Vector3(center - 0.65f, -0.7f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(new Vector3(center + 0.65f, -0.7f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(new Vector3(center, 0.7f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
    }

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
        {
            throw new ArgumentException("The callback does not describe this route's exact primitive.",
                nameof(context));
        }

        if (context.ColorFormat != (inspection ? Format.R32G32B32A32_UInt : Format.B8G8R8A8_UNorm_SRgb)
            || context.DepthFormat != Format.D32_Float || context.SampleCount != (inspection ? 1 : _sampleCount))
        {
            throw new ArgumentException("The host target does not match the prepared example pipelines.",
                nameof(context));
        }

        var material = Document.Materials[context.Primitive.MaterialIndex!.Value];
        var lit = _sourceNormals || !material.Unlit;
        if (lit && context.NormalStatus != SceneNormalStatus.Defined)
        {
            throw new NotSupportedException(
                "The lit example requires defined posed vertex normals; derived or undefined normals are unsupported.");
        }

        var variant = (context.WindingClockwise ? 1 : 0) | (material.DoubleSided ? 2 : 0)
                                                         | (context.Wireframe ? 4 : 0);
        var commands = context.Commands;
        commands.SetPipelineState(_pipelines!.GetPipeline(variant + (inspection ? VariantCount : 0)));
        commands.SetGraphicsRootSignature(_pipelines.RootSignature);
        if (_baseColorLevelZero)
        {
            context.BindBaseColorLevelZeroAndSampler(1, 2);
        }
        else
        {
            context.BindMaterialTexturesAndSamplers(1, 2);
        }

        var matrix = context.ViewProjection;
        var light = context.LightDirection;
        var ambient = context.Ambient;
        ReadOnlySpan<float> values = stackalloc float[]
        {
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44,
            light.X, light.Y, light.Z, light.W, ambient.X, ambient.Y, ambient.Z, ambient.W
        };
        for (var index = 0; index < values.Length; index++)
        {
            commands.SetGraphicsRoot32BitConstant(0, BitConverter.SingleToUInt32Bits(values[index]),
                checked((uint)index));
        }

        commands.SetGraphicsRoot32BitConstant(0, checked((uint)context.InstanceIndex + 1), 24);
        commands.SetGraphicsRoot32BitConstant(0, (uint)context.InspectionFaces, 25);
        commands.SetGraphicsRoot32BitConstant(0, material.Texture is null ? 0u : 1u, 26);
        commands.SetGraphicsRoot32BitConstant(0, lit ? 1u : 0u, 27);
        for (uint index = 28; index < ConstantDwordCount; index++)
        {
            commands.SetGraphicsRoot32BitConstant(0, 0, index);
        }

        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        context.BindGeometry();
        commands.DrawIndexedInstanced(checked((uint)context.Primitive.Indices.Count), 1, 0, 0, 0);
    }

    /// <summary>Refuses material features that the sample shader does not implement rather than silently ignoring them.</summary>
    /// <param name="document">The retained scene containing the exact custom material and animation targets.</param>
    /// <param name="materialIndex">The first primitive's checked document material index.</param>
    /// <exception cref="ArgumentException">
    ///     A map, lighting model, authored state or material animation is outside the sample
    ///     profile.
    /// </exception>
    private static void ValidateMaterial(ModelDocument document, int materialIndex)
    {
        var material = document.Materials[materialIndex];
        // Intentional exact capability admission; tolerances would silently accept unsupported material effects.
#pragma warning disable S1244
        if (material.AlphaMode != SceneAlphaMode.Opaque || material.LightingModel != SceneLightingModel.Lambert
                                                        || material.Source is not null ||
                                                        material.RenderState is not null || material.HasLightingMaps
                                                        || !material.NormalScale.Equals(1f) ||
                                                        !material.MetallicFactor.Equals(0f) ||
                                                        !material.RoughnessFactor.Equals(1f)
                                                        || !material.IndexOfRefraction.Equals(1.5f) ||
                                                        !material.TransmissionFactor.Equals(0f)
                                                        || !material.ClearcoatFactor.Equals(0f) ||
                                                        !material.ClearcoatRoughnessFactor.Equals(0f)
                                                        || !material.ClearcoatNormalScale.Equals(1f) ||
                                                        !material.SpecularFactor.Equals(1f)
                                                        || material.SpecularColorFactor != Vector3.One ||
                                                        !material.OcclusionStrength.Equals(1f)
                                                        || material.EmissiveFactor != Vector3.Zero ||
                                                        !material.EmissiveStrength.Equals(1f))
        {
            throw new ArgumentException(
                "This example supports only opaque unlit or Lambert materials with an optional base-color map.",
                nameof(document));
        }
#pragma warning restore S1244
        if (document.Animations.SelectMany(static animation => animation.PropertyTracks)
            .Any(track => track.Target.Kind != ScenePropertyKind.NodeVisibility && track.Target.Index == materialIndex))
        {
            throw new ArgumentException("The example does not implement animated custom material properties.",
                nameof(document));
        }
    }

    /// <summary>Rejects uninitialized, stopped or foreign-thread callback access.</summary>
    private void VerifyReady()
    {
        VerifyThread();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_initialized)
        {
            throw new InvalidOperationException("The example pipelines are not initialized.");
        }
    }

    /// <summary>Preserves the graphics thread that initialized the owned pipeline resources.</summary>
    private void VerifyThread()
    {
        if (_threadId is { } thread && thread != Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException("The example pipelines belong to their initialization thread.");
        }
    }
}
