// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>The component probe's programs as the <c>control-gallery</c> inventory, packed beside the gallery at build time.</summary>
/// <remarks>
///     <para>
///         The probe route takes its bytecode from the gallery's pack through the preparation context's shader packs and
///         never compiles. The pack tool links this file, so the texts it compiles are the texts the pack is checked
///         against when the gallery reads it.
///     </para>
///     <para>
///         The plain program and the program with the declared-mip-view entry appended are two sources, as they were two
///         texts when the route compiled them. Every entry keeps the compiler's default flags
///         (<see cref="ShaderCompileOptions.CompilerDefault" />), under which the probe has always compiled.
///     </para>
/// </remarks>
internal static class ComponentProbeShaders
{
    /// <summary>The inventory's identifier and the name of its pack, <c>control-gallery.shaderpack</c>.</summary>
    internal const string InventoryIdentifier = "control-gallery";

    /// <summary>The plain program.</summary>
    internal const string SourceName = "component-probe.hlsl";

    /// <summary>The program with the declared-mip-view entry appended.</summary>
    internal const string MipViewsSourceName = "component-probe-mip-views.hlsl";

    private const string Shader = """
        cbuffer Probe : register(b0) { row_major float4x4 ViewProjection; uint InstanceWord; uint Faces; uint Mode; uint Pad; };
        Texture2D<float4> Original : register(t0);
        SamplerState Declared : register(s0);
        struct Vertex { float3 Position : POSITION0; float2 Uv : TEXCOORD0; };
        struct Pixel { float4 Position : SV_Position; float2 Uv : TEXCOORD0; };
        Pixel VSMain(Vertex v) { Pixel p; p.Position = mul(float4(v.Position,1), ViewProjection); p.Uv = v.Uv; return p; }
        float LinearByte(uint b) { float s = b / 255.0; return s <= 0.04045 ? s / 12.92 : pow((s + 0.055) / 1.055, 2.4); }
        float4 PSColor(Pixel p) : SV_Target
        {
            uint width, height; Original.GetDimensions(width, height);
            // Evaluate Sample and derivatives in uniform control flow; Mode is one draw's root constant.
            float4 sampled = Original.Sample(Declared, p.Uv);
            float rho = max(length(ddx(p.Uv) * float2(width,height)), length(ddy(p.Uv) * float2(width,height)));
            uint cell = uint(p.Position.x) / 2 + (uint(p.Position.y) / 4) * 16;
            if (Mode == 1) { float b = LinearByte(cell & 255); return float4(b,b,b,1); }
            if (Mode == 2)
            {
                uint word = cell / 4; uint4 bits = asuint(Original.Load(int3(min(word / 4, width - 1),0,0)));
                uint b = (bits[word & 3] >> ((cell & 3) * 8)) & 255;
                float encoded = LinearByte(b); return float4(encoded,encoded,encoded,1);
            }
            if (Mode == 3)
            {
                if (rho < 4) return float4(1,0,1,1);
                if (p.Position.y < 4) return float4(0,1,0,1);
                return float4(sampled.rgb,1);
            }
            return float4(Original.Load(int3(0,0,0)).rgb,1);
        }
        uint4 PSInspection(Pixel p, uint primitiveIndex : SV_PrimitiveID, bool front : SV_IsFrontFace) : SV_Target
        {
            if ((Faces == 1 && !front) || (Faces == 2 && front)) discard;
            uint depth = asuint(p.Position.z); return uint4(InstanceWord, primitiveIndex + 1, depth, depth);
        }
        """;

    private const string DeclaredMipViewsShader = """

        Texture2D<float4> LinearData : register(t2);
        SamplerState LinearDataSampler : register(s2);
        float4 PSDeclaredMipViews(Pixel p) : SV_Target
        {
            if (Pad != 0) return float4(LinearData.SampleLevel(LinearDataSampler, p.Uv, 1).rgb, 1);
            return float4(Original.SampleLevel(Declared, p.Uv, 1).rgb, 1);
        }
        """;

    private static readonly Lazy<ShaderInventory> Set = new(Create);

    /// <summary>Gets the <c>control-gallery</c> inventory.</summary>
    internal static ShaderInventory Inventory => Set.Value;

    /// <summary>Serves one entry from the gallery's pack.</summary>
    /// <param name="packs">The packs beside the executable.</param>
    /// <param name="declaredMipViews">Whether the route draws the declared-mip-view output.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <returns>The pack's bytecode.</returns>
    /// <exception cref="ArgumentNullException">The packs are null.</exception>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks the entry.</exception>
    internal static ReadOnlyMemory<byte> Bytecode(ShaderPackFolder packs, bool declaredMipViews, string entryPoint,
        ShaderStage stage)
    {
        ArgumentNullException.ThrowIfNull(packs);
        return packs.GetBytecode(Inventory,
            Permutation(declaredMipViews ? MipViewsSourceName : SourceName, entryPoint, stage));
    }

    /// <summary>Lists the six entries: vertex, color and inspection of each program.</summary>
    /// <returns>The inventory.</returns>
    private static ShaderInventory Create()
    {
        return new ShaderInventory(InventoryIdentifier, new ShaderSourceTable([SourceName, MipViewsSourceName], Text),
        [
            Permutation(SourceName, "VSMain", ShaderStage.Vertex),
            Permutation(SourceName, "PSColor", ShaderStage.Pixel),
            Permutation(SourceName, "PSInspection", ShaderStage.Pixel),
            Permutation(MipViewsSourceName, "VSMain", ShaderStage.Vertex),
            Permutation(MipViewsSourceName, "PSDeclaredMipViews", ShaderStage.Pixel),
            Permutation(MipViewsSourceName, "PSInspection", ShaderStage.Pixel)
        ]);
    }

    /// <summary>Returns a program's text.</summary>
    /// <param name="name">One of the two source names.</param>
    /// <returns>The text.</returns>
    private static string Text(string name)
    {
        return name == MipViewsSourceName ? Shader + DeclaredMipViewsShader : Shader;
    }

    /// <summary>Describes one entry at shader model 5.1 under the compiler's default options.</summary>
    /// <param name="sourceName">The program.</param>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="stage">The stage.</param>
    /// <returns>The permutation.</returns>
    private static ShaderPermutation Permutation(string sourceName, string entryPoint, ShaderStage stage)
    {
        return new ShaderPermutation(sourceName, entryPoint, stage, ShaderModel.Model5_1,
            ShaderCompileOptions.CompilerDefault, "component probe " + entryPoint);
    }
}
