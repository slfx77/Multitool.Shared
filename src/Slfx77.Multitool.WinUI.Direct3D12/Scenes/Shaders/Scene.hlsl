// Shared native scene shader. Tangent-space mapping is adapted from BethesdaMultitool's
// reference.frag.hlsl at 9f08c55d; see the renderer NOTICE.md for provenance.
// Game-specific lighting routes remain separate from this normalized Lambert profile.

cbuffer SceneConstants : register(b0)
{
    row_major float4x4 ViewProjection;
    float4 BaseColor;
    float4 LightDirectionAndIntensity;
    float4 AmbientColor;
    // X: alpha mode (0 opaque, 1 mask, 2 blend, 3 additive), Y: cutoff,
    // Z: unlit, W: direct normal contribution undefined for this instance.
    float4 Flags;
    // X/Y: normal enabled/XY scale. Z/W: occlusion enabled/strength.
    float4 Maps;
};

Texture2D<float4> BaseTexture : register(t0);
SamplerState BaseSampler : register(s0);
Texture2D<float4> NormalTexture : register(t1);
SamplerState NormalSampler : register(s1);
Texture2D<float4> OcclusionTexture : register(t2);
SamplerState OcclusionSampler : register(s2);

// Selection uses the scene's matrix/color constants, without material or texture sampling.
float4 VSSelection(float3 position : POSITION0) : SV_POSITION
{
    return mul(float4(position, 1.0f), ViewProjection);
}

// Drawn last with Bethesda's depth-independent line policy.
float4 PSSelection() : SV_TARGET
{
    return BaseColor;
}

struct VertexInput
{
    float3 Position : POSITION0;
    float3 Normal : NORMAL0;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
    float3 Tangent : TANGENT0;
    float3 Bitangent : BINORMAL0;
};

struct PixelInput
{
    float4 Position : SV_POSITION;
    float3 Normal : NORMAL0;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
    float3 Tangent : TANGENT0;
    float3 Bitangent : BINORMAL0;
};

// Multiplies already-world-space vertices by the supplied row-major view/projection.
PixelInput VSMain(VertexInput input)
{
    PixelInput output;
    output.Position = mul(float4(input.Position, 1.0f), ViewProjection);
    output.Normal = input.Normal;
    output.Color = input.Color;
    output.TexCoord = input.TexCoord;
    output.Tangent = input.Tangent;
    output.Bitangent = input.Bitangent;
    return output;
}

// Rejects undefined interpolants before division and avoids overflow in length squared.
float3 UnitNormalOrZero(float3 value)
{
    float3 result = float3(0.0f, 0.0f, 0.0f);
    if (all(isfinite(value)))
    {
        float scale = max(abs(value.x), max(abs(value.y), abs(value.z)));
        if (scale > 0.0f)
        {
            float3 scaled = value / scale;
            float lengthSquared = dot(scaled, scaled);
            if (lengthSquared > 0.0f && isfinite(lengthSquared))
            {
                float3 candidate = scaled * rsqrt(lengthSquared);
                if (all(isfinite(candidate))) result = candidate;
            }
        }
    }
    return result;
}

// Uses Bethesda's guarded T/B/N mapping: preserve the authored tangent, flip B and
// N on a back face, and retain the geometric normal when a basis is degenerate.
// Normalized scene maps carry their declared tangent convention; no game-specific
// green-channel inversion or specular-alpha interpretation is introduced here.
float3 ApplyNormalMap(PixelInput input, float3 normal, bool frontFace, float3 mapped)
{
    float3 result = normal;
    float tLengthSquared = dot(input.Tangent, input.Tangent);
    float bLengthSquared = dot(input.Bitangent, input.Bitangent);
    if (tLengthSquared > 1e-6f && bLengthSquared > 1e-6f &&
        isfinite(tLengthSquared) && isfinite(bLengthSquared))
    {
        float3 tangent = input.Tangent * rsqrt(tLengthSquared);
        float3 bitangent = input.Bitangent * rsqrt(bLengthSquared);
        if (!frontFace) bitangent = -bitangent;
        mapped.xy *= Maps.y;
        float3 candidate = UnitNormalOrZero(mul(mapped, float3x3(tangent, bitangent, normal)));
        if (any(candidate != 0.0f)) result = candidate;
    }
    return result;
}

// Base RGB is decoded from sRGB; normal/occlusion samples use linear UNORM views.
// Missing maps have bound fallback descriptors but do not activate their branches.
float4 PSMain(PixelInput input, bool frontFace : SV_IsFrontFace) : SV_TARGET
{
    float4 surface = BaseColor * input.Color * BaseTexture.Sample(BaseSampler, input.TexCoord);
    // Sample outside the varying alpha/basis branches so implicit texture derivatives
    // remain defined for neighboring pixels, including masked edge fragments.
    float3 mapped = float3(0.0f, 0.0f, 1.0f);
    float occlusion = 1.0f;
    // These draw-constant branches skip unused fetches without diverging within a quad.
    [branch] if (Maps.x != 0.0f) mapped = NormalTexture.Sample(NormalSampler, input.TexCoord).rgb * 2.0f - 1.0f;
    [branch] if (Maps.z != 0.0f) occlusion = OcclusionTexture.Sample(OcclusionSampler, input.TexCoord).r;
    if (Flags.x == 1.0f)
    {
        clip(surface.a - Flags.y);
        surface.a = 1.0f;
    }
    else if (Flags.x == 0.0f)
    {
        surface.a = 1.0f;
    }

    if (Flags.z != 0.0f) return surface;

    float direct = 0.0f;
    if (Flags.w == 0.0f)
    {
        float3 normal = UnitNormalOrZero(input.Normal);
        if (any(normal != 0.0f))
        {
            if (!frontFace) normal = -normal;
            if (Maps.x != 0.0f) normal = ApplyNormalMap(input, normal, frontFace, mapped);
            direct = LightDirectionAndIntensity.w * max(dot(normal, LightDirectionAndIntensity.xyz), 0.0f);
        }
    }
    // Occlusion attenuates ambient illumination, never the direct light or alpha.
    float ambientScale = Maps.z != 0.0f ? lerp(1.0f, occlusion, Maps.w) : 1.0f;
    surface.rgb *= AmbientColor.rgb * ambientScale + direct;
    return surface;
}
