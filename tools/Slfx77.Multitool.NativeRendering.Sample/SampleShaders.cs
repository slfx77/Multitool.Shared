// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.NativeRendering.Sample;

/// <summary>The sample's programs as the <c>native-rendering-sample</c> inventory, read from its pack beside the executable.</summary>
/// <remarks>
///     <para>
///         An application that draws with the sample's renderers lists this inventory for Shared's pack target (a
///         <c>ShaderPackInventory</c> item), which writes <c>native-rendering-sample.shaderpack</c> beside it; the pack tool
///         links this file, so the texts it compiles are the texts the pack is checked against. The renderers take their
///         bytecode through the preparation context's shader packs and never compile, as an external renderer should.
///     </para>
///     <para>
///         Every entry keeps the compiler's default flags (<see cref="ShaderCompileOptions.CompilerDefault" />), under
///         which the sample has always compiled.
///     </para>
/// </remarks>
internal static class SampleShaders
{
    /// <summary>The inventory's identifier and the name of its pack.</summary>
    internal const string InventoryIdentifier = "native-rendering-sample";

    /// <summary>The triangle renderer's vertex program.</summary>
    internal const string TriangleVertexName = "application-triangle.vs.hlsl";

    /// <summary>The triangle renderer's pixel program.</summary>
    internal const string TrianglePixelName = "application-triangle.ps.hlsl";

    /// <summary>The source-attribute route's program.</summary>
    internal const string RouteName = "source-attribute-route.hlsl";

    private const string TriangleVertexSource = """
        float4 main(uint id : SV_VertexID) : SV_Position
        {
            float2 positions[3] = { float2(-0.75, -0.75), float2(0, 0.75), float2(0.75, -0.75) };
            return float4(positions[id], 0.5, 1);
        }
        """;

    private const string TrianglePixelSource = """
        cbuffer ApplicationColor : register(b7, space2) { uint Color; };
        float4 main() : SV_Target { return Color == 0 ? float4(0, 1, 0, 1) : float4(1, 0, 0, 1); }
        """;

    private const string RouteSource = """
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

    private static readonly Lazy<ShaderInventory> Set = new(Create);

    /// <summary>Gets the <c>native-rendering-sample</c> inventory.</summary>
    internal static ShaderInventory Inventory => Set.Value;

    /// <summary>Serves one entry from the sample's pack.</summary>
    /// <param name="packs">The packs beside the executable.</param>
    /// <param name="sourceName">The program.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <returns>The pack's bytecode.</returns>
    /// <exception cref="ArgumentNullException">The packs are null.</exception>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks the entry.</exception>
    internal static ReadOnlyMemory<byte> Bytecode(ShaderPackFolder packs, string sourceName, string entryPoint,
        ShaderStage stage)
    {
        ArgumentNullException.ThrowIfNull(packs);
        return packs.GetBytecode(Inventory, Permutation(sourceName, entryPoint, stage));
    }

    /// <summary>Lists the five entries: the triangle's two and the route's three.</summary>
    /// <returns>The inventory.</returns>
    private static ShaderInventory Create()
    {
        return new ShaderInventory(InventoryIdentifier,
            new ShaderSourceTable([TriangleVertexName, TrianglePixelName, RouteName], Text),
            [
                Permutation(TriangleVertexName, "main", ShaderStage.Vertex),
                Permutation(TrianglePixelName, "main", ShaderStage.Pixel),
                Permutation(RouteName, "VSMain", ShaderStage.Vertex),
                Permutation(RouteName, "PSColor", ShaderStage.Pixel),
                Permutation(RouteName, "PSInspection", ShaderStage.Pixel)
            ]);
    }

    /// <summary>Returns a program's text.</summary>
    /// <param name="name">One of the three source names.</param>
    /// <returns>The text.</returns>
    private static string Text(string name)
    {
        return name switch
        {
            TriangleVertexName => TriangleVertexSource,
            TrianglePixelName => TrianglePixelSource,
            _ => RouteSource
        };
    }

    /// <summary>Describes one entry at shader model 5.1 under the compiler's default options.</summary>
    /// <param name="sourceName">The program.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <returns>The permutation.</returns>
    private static ShaderPermutation Permutation(string sourceName, string entryPoint, ShaderStage stage)
    {
        return new ShaderPermutation(sourceName, entryPoint, stage, ShaderModel.Model5_1,
            ShaderCompileOptions.CompilerDefault, $"sample {sourceName} {entryPoint}");
    }
}
