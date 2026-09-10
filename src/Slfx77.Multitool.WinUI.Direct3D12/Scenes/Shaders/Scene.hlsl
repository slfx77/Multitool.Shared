// Original shared native scene shader. See the repository's zero-clause BSD LICENSE.
// This explicit Lambert viewer profile is not a browser-renderer parity claim.

cbuffer SceneConstants : register(b0)
{
    row_major float4x4 ViewProjection;
    float4 BaseColor;
    float4 LightDirectionAndIntensity;
    float4 AmbientColor;
    // X: alpha mode (0 opaque, 1 mask, 2 blend), Y: cutoff,
    // Z: unlit, W: direct normal contribution undefined for this instance.
    float4 Flags;
};

Texture2D<float4> BaseTexture : register(t0);
SamplerState BaseSampler : register(s0);

struct VertexInput
{
    float3 Position : POSITION0;
    float3 Normal : NORMAL0;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

struct PixelInput
{
    float4 Position : SV_POSITION;
    float3 Normal : NORMAL0;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

// Multiplies already-world-space vertices by the supplied row-major view/projection.
PixelInput VSMain(VertexInput input)
{
    PixelInput output;
    output.Position = mul(float4(input.Position, 1.0f), ViewProjection);
    output.Normal = input.Normal;
    output.Color = input.Color;
    output.TexCoord = input.TexCoord;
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

// Samples a bound sRGB SRV, whose RGB decode precedes multiplication in linear space.
// The renderer binds a white fallback texture for an untextured material.
float4 PSMain(PixelInput input, bool frontFace : SV_IsFrontFace) : SV_TARGET
{
    float4 surface = BaseColor * input.Color * BaseTexture.Sample(BaseSampler, input.TexCoord);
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
            // Back fragments exist only for a double-sided PSO; flip exactly once.
            if (!frontFace) normal = -normal;
            direct = LightDirectionAndIntensity.w * max(dot(normal, LightDirectionAndIntensity.xyz), 0.0f);
        }
    }
    surface.rgb *= AmbientColor.rgb + direct;
    return surface;
}
