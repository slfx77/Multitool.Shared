// Shared native scene shader. Tangent-space mapping is adapted from BethesdaMultitool's
// reference.frag.hlsl at 9f08c55d; see the renderer NOTICE.md for provenance.
// Explicit glTF metallic-roughness uses GGX/Smith/Schlick alongside the retained Lambert profile.

#ifndef SCENE_SAMPLE_COUNT
#define SCENE_SAMPLE_COUNT 1
#endif
#if SCENE_SAMPLE_COUNT != 1 && SCENE_SAMPLE_COUNT != 4
#error Native scene shaders support only one or four visible samples.
#endif
#ifndef SCENE_TRANSMISSION_SAMPLES
#define SCENE_TRANSMISSION_SAMPLES 0
#endif
#ifndef SCENE_VIEW_DEPTH_OFFSET
#define SCENE_VIEW_DEPTH_OFFSET 0
#endif
#if SCENE_TRANSMISSION_SAMPLES && SCENE_SAMPLE_COUNT != 4
#error Sample-matched transmission requires four visible samples.
#endif

cbuffer SceneConstants : register(b0)
{
    row_major float4x4 ViewProjection;
    float4 BaseColor;
    float4 LightDirectionAndIntensity;
    // XYZ: ambient irradiance; W: linear specular color red, packed into the unused lane.
    float4 AmbientColor;
    // X: alpha mode (0 opaque, 1 mask, 2 blend, 3 additive, 6 subtractive; 4/5 internal blend fragments),
    // Y: cutoff (mask, or blend under DrawBits bit 17),
    // Z: unlit, W: normal policy (0 authored, 1 undefined, 2 flat current surface, 3 authored on both raster sides).
    // Inspection repurposes W as query-face policy (0 both, 1 front, 2 back), corrected for rigid winding by its caller.
    float4 Flags;
    // X: normal basis (0 disabled, 1 authored, 2 derivatives), Y: XY scale.
    // Z/W: occlusion enabled/strength.
    float4 Maps;
    // X: 0 Lambert, positive PBR IOR, -1 PBR special IOR zero; Y/Z/W: metalness/roughness/specular strength.
    float4 Pbr;
    // XYZ: eye position for perspective (W=1), or direction toward viewer for orthographic (W=0).
    float4 View;
    // XYZ: linear emission; W: map bits (1 MR, 2 specular, 4 emissive, 8 specular color,
    // 16 transmission, 32 clearcoat strength, 64 clearcoat roughness).
    float4 Emission;
    // Ordinary shading: linear specular green/blue. Inspection: X retains original instance+1 bits.
    float2 SpecularColorGB;
    float TransmissionFactor;
    // Bits 0-10: point magnification per texture role; bit 16: exact mask edge; bit 17: declared blend cutoff.
    uint DrawBits;
    // X/Y: coat strength/roughness, Z: independent normal XY scale, W: normal basis (0/1/2).
    float4 Clearcoat;
    // Perspective: scale, additive forward distance, A, B for A+B/d. Orthographic: Y is normalized offset.
    float4 ViewDepthOffset;
};

Texture2D<float4> BaseTexture : register(t0);
SamplerState BaseSampler : register(s0);
Texture2D<float4> NormalTexture : register(t1);
SamplerState NormalSampler : register(s1);
Texture2D<float4> OcclusionTexture : register(t2);
SamplerState OcclusionSampler : register(s2);
Texture2D<float4> MetallicRoughnessTexture : register(t3);
SamplerState MetallicRoughnessSampler : register(s3);
Texture2D<float4> SpecularTexture : register(t4);
SamplerState SpecularSampler : register(s4);
Texture2D<float4> EmissiveTexture : register(t5);
SamplerState EmissiveSampler : register(s5);
Texture2D<float4> SpecularColorTexture : register(t6);
SamplerState SpecularColorSampler : register(s6);
Texture2D<float4> TransmissionTexture : register(t7);
SamplerState TransmissionSampler : register(s7);
Texture2D<float4> ClearcoatTexture : register(t8);
SamplerState ClearcoatSampler : register(s8);
Texture2D<float4> ClearcoatRoughnessTexture : register(t9);
SamplerState ClearcoatRoughnessSampler : register(s9);
Texture2D<float4> ClearcoatNormalTexture : register(t10);
SamplerState ClearcoatNormalSampler : register(s10);
Texture2D<float4> OpaqueScene : register(t11);
SamplerState OpaqueSampler : register(s11);
#if SCENE_TRANSMISSION_SAMPLES
Texture2DMS<float4, 4> OpaqueSceneSamples : register(t12);
#endif

struct FullscreenPixel
{
    float4 Position : SV_POSITION;
    float2 TexCoord : TEXCOORD0;
};

// One oversized triangle covers the target without a vertex allocation or diagonal seam.
FullscreenPixel VSFullscreen(uint vertex : SV_VertexID)
{
    FullscreenPixel output;
    output.TexCoord = float2((vertex << 1) & 2, vertex & 2);
    output.Position = float4(output.TexCoord * float2(2.0f, -2.0f) + float2(-1.0f, 1.0f), 0.0f, 1.0f);
    return output;
}

// The SRV exposes only the preceding level. Decode sRGB before averaging, then encode at the RTV.
float4 PSDownsample(FullscreenPixel input) : SV_TARGET
{
    uint width, height;
    OpaqueScene.GetDimensions(width, height);
    float2 offset = 0.25f / float2(width, height);
    return 0.25f * (OpaqueScene.SampleLevel(OpaqueSampler, input.TexCoord + float2(-offset.x, -offset.y), 0) +
        OpaqueScene.SampleLevel(OpaqueSampler, input.TexCoord + float2(offset.x, -offset.y), 0) +
        OpaqueScene.SampleLevel(OpaqueSampler, input.TexCoord + float2(-offset.x, offset.y), 0) +
        OpaqueScene.SampleLevel(OpaqueSampler, input.TexCoord + float2(offset.x, offset.y), 0));
}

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
    float2 NormalTexCoord : TEXCOORD1;
    float2 OcclusionTexCoord : TEXCOORD2;
    float2 MetallicRoughnessTexCoord : TEXCOORD3;
    float2 SpecularTexCoord : TEXCOORD4;
    float2 EmissiveTexCoord : TEXCOORD5;
    float2 SpecularColorTexCoord : TEXCOORD6;
    float2 TransmissionTexCoord : TEXCOORD7;
    float2 ClearcoatTexCoord : TEXCOORD8;
    float2 ClearcoatRoughnessTexCoord : TEXCOORD9;
    float2 ClearcoatNormalTexCoord : TEXCOORD10;
};

struct PixelInput
{
    float4 Position : SV_POSITION;
    float3 Normal : NORMAL0;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
    float3 Tangent : TANGENT0;
    float3 Bitangent : BINORMAL0;
    float2 NormalTexCoord : TEXCOORD1;
    float2 OcclusionTexCoord : TEXCOORD2;
    float2 MetallicRoughnessTexCoord : TEXCOORD3;
    float2 SpecularTexCoord : TEXCOORD4;
    float2 EmissiveTexCoord : TEXCOORD5;
    float2 SpecularColorTexCoord : TEXCOORD6;
    float2 TransmissionTexCoord : TEXCOORD7;
    float2 ClearcoatTexCoord : TEXCOORD8;
    float2 ClearcoatRoughnessTexCoord : TEXCOORD9;
    float2 ClearcoatNormalTexCoord : TEXCOORD10;
    float3 WorldPosition : TEXCOORD11;
    // Nonnegative witness: zero only where every contributing vertex has exactly opaque alpha.
    float NonOpaqueVertex : TEXCOORD12;
};

// Multiplies already-world-space vertices by the supplied row-major view/projection.
PixelInput VSMain(VertexInput input)
{
    PixelInput output;
    output.Position = mul(float4(input.Position, 1.0f), ViewProjection);
    output.Normal = input.Normal;
    output.Color = input.Color;
    output.NonOpaqueVertex = input.Color.a == 1.0f ? 0.0f : 1.0f;
    output.TexCoord = input.TexCoord;
    output.Tangent = input.Tangent;
    output.Bitangent = input.Bitangent;
    output.NormalTexCoord = input.NormalTexCoord;
    output.OcclusionTexCoord = input.OcclusionTexCoord;
    output.MetallicRoughnessTexCoord = input.MetallicRoughnessTexCoord;
    output.SpecularTexCoord = input.SpecularTexCoord;
    output.EmissiveTexCoord = input.EmissiveTexCoord;
    output.SpecularColorTexCoord = input.SpecularColorTexCoord;
    output.TransmissionTexCoord = input.TransmissionTexCoord;
    output.ClearcoatTexCoord = input.ClearcoatTexCoord;
    output.ClearcoatRoughnessTexCoord = input.ClearcoatRoughnessTexCoord;
    output.ClearcoatNormalTexCoord = input.ClearcoatNormalTexCoord;
    output.WorldPosition = input.Position;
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

// Derives a face-facing normal from the current posed surface without splitting shared
// vertices. D3D viewport Y increases downward, so the cross product uses dy then dx.
// Normalizing each derivative avoids scale overflow and retains unequal axis magnitudes;
// projected degenerate surfaces have no defined normal. Evaluate before alpha rejection.
float3 FlatSurfaceNormal(float3 position)
{
    float3 dx = ddx(position);
    float3 dy = ddy(position);
    return UnitNormalOrZero(cross(UnitNormalOrZero(dy), UnitNormalOrZero(dx)));
}

// Constructs a cotangent frame from the current posed surface and selected normal-map UVs.
// The common normalization retains relative UV scale. Orienting by the geometric
// screen normal makes the result independent of viewport Y direction and reflected
// placements. Singular UVs or undefined projected geometry leave a zero basis.
// Derivatives must be evaluated before alpha rejection or other varying branches.
void DerivativeNormalBasis(PixelInput input, float2 normalTexCoord, out float3 tangent, out float3 bitangent)
{
    float3 dx = ddx(input.WorldPosition);
    float3 dy = ddy(input.WorldPosition);
    float2 ux = ddx(normalTexCoord);
    float2 uy = ddy(normalTexCoord);
    float3 normal = UnitNormalOrZero(input.Normal);
    tangent = 0.0f;
    bitangent = 0.0f;
    float3 extent = max(abs(dx), abs(dy));
    float positionScale = max(extent.x, max(extent.y, extent.z));
    float2 uvExtent = max(abs(ux), abs(uy));
    float uvScale = max(uvExtent.x, uvExtent.y);
    if (all(isfinite(dx)) && all(isfinite(dy)) && all(isfinite(ux)) && all(isfinite(uy)) &&
        positionScale > 0.0f && uvScale > 0.0f && any(normal != 0.0f))
    {
        dx /= positionScale;
        dy /= positionScale;
        ux /= uvScale;
        uy /= uvScale;
        float orientation = dot(cross(dx, dy), normal);
        float uvDeterminant = ux.x * uy.y - ux.y * uy.x;
        if (orientation != 0.0f && uvDeterminant != 0.0f)
        {
            float3 perpendicularY = cross(dy, normal);
            float3 perpendicularX = cross(normal, dx);
            float3 t = (perpendicularY * ux.x + perpendicularX * uy.x) * sign(orientation);
            float3 b = (perpendicularY * ux.y + perpendicularX * uy.y) * sign(orientation);
            float3 basisExtent = max(abs(t), abs(b));
            float basisScale = max(basisExtent.x, max(basisExtent.y, basisExtent.z));
            if (basisScale > 0.0f)
            {
                t /= basisScale;
                b /= basisScale;
                float tSquared = dot(t, t);
                float bSquared = dot(b, b);
                if (tSquared > 0.0f && bSquared > 0.0f)
                {
                    float scale = rsqrt(max(tSquared, bSquared));
                    tangent = t * scale;
                    bitangent = b * scale;
                }
            }
        }
    }
}

// Uses Bethesda's guarded T/B/N mapping: preserve the authored tangent, flip B and
// N on a back face, and retain the geometric normal when a basis is degenerate.
// Normalized scene maps carry their declared tangent convention; no game-specific
// green-channel inversion or specular-alpha interpretation is introduced here.
// Derivative bases already have common normalization; do not erase their UV scale.
// They retain the UV gradient directions on both faces, matching AWE's derivative
// viewer convention: only the geometric normal reverses on a back face. A surface whose
// authored normal lights both raster sides (normal policy 3) passes frontFace as true.
float3 ApplyNormalMap(float3 tangent, float3 bitangent, float3 normal, bool frontFace, float3 mapped,
    float basisMode, float normalScale)
{
    float3 result = normal;
    float tLengthSquared = dot(tangent, tangent);
    float bLengthSquared = dot(bitangent, bitangent);
    float minimumLength = basisMode == 2.0f ? 0.0f : 1e-6f;
    if (tLengthSquared > minimumLength && bLengthSquared > minimumLength &&
        isfinite(tLengthSquared) && isfinite(bLengthSquared))
    {
        if (basisMode != 2.0f)
        {
            tangent *= rsqrt(tLengthSquared);
            bitangent *= rsqrt(bLengthSquared);
        }
        if (!frontFace && basisMode != 2.0f) bitangent = -bitangent;
        mapped.xy *= normalScale;
        float3 candidate = UnitNormalOrZero(mul(mapped, float3x3(tangent, bitangent, normal)));
        if (any(candidate != 0.0f)) result = candidate;
    }
    return result;
}

// Direct glTF BRDF: separable Smith visibility and GGX distribution. A finite
// alpha floor regularizes ideal mirrors for raster pixels; it does not change stored roughness.
float3 MetallicRoughnessLight(float3 color, float3 normal, float3 view,
    float metallic, float roughness, float specularStrength, float3 dielectricF0, float transmission)
{
    const float pi = 3.14159265358979323846f;
    float nDotL = saturate(dot(normal, LightDirectionAndIntensity.xyz));
    float nDotV = saturate(dot(normal, view));
    // One initialized result also satisfies FXC's conservative return-value analysis.
    float3 result = float3(0.0f, 0.0f, 0.0f);
    if (nDotL > 0.0f && nDotV > 0.0f)
    {
        float3 halfVector = UnitNormalOrZero(view + LightDirectionAndIntensity.xyz);
        float nDotH = saturate(dot(normal, halfVector));
        float vDotH = saturate(dot(view, halfVector));
        if (nDotH > 0.0f && vDotH > 0.0f)
        {
            float alpha = max(roughness * roughness, 0.0001f);
            float alphaSquared = alpha * alpha;
            // This form retains the small alpha-squared term at the specular peak.
            float distributionDenominator = (1.0f - nDotH * nDotH) + nDotH * nDotH * alphaSquared;
            float distribution = alphaSquared / (pi * distributionDenominator * distributionDenominator);
            float visibilityL = nDotL + sqrt(alphaSquared + (1.0f - alphaSquared) * nDotL * nDotL);
            float visibilityV = nDotV + sqrt(alphaSquared + (1.0f - alphaSquared) * nDotV * nDotV);
            float microfacet = distribution / (visibilityL * visibilityV);
            float grazing = pow(1.0f - vDotH, 5.0f);
            // Color changes the dielectric normal-incidence reflectance; strength also scales grazing reflectance.
            float3 dielectricFresnel = lerp(dielectricF0, specularStrength.xxx, grazing);
            float diffuseWeight = 1.0f - max(dielectricFresnel.r, max(dielectricFresnel.g, dielectricFresnel.b));
            float3 dielectric = (1.0f - transmission) * diffuseWeight * color / pi + dielectricFresnel * microfacet;
            float3 metal = (color + (1.0f - color) * grazing) * microfacet;
            result = lerp(dielectric, metal, metallic) * nDotL * LightDirectionAndIntensity.w;
        }
    }
    return result;
}

// KHR_materials_clearcoat's achromatic GGX/Smith coat lobe without Fresnel.
// The IOR-1.5 view-normal Schlick layer weight is applied once to this lobe and the complete base below.
float ClearcoatLight(float3 normal, float3 view, float roughness)
{
    float nDotL = saturate(dot(normal, LightDirectionAndIntensity.xyz));
    float nDotV = saturate(dot(normal, view));
    float result = 0.0f;
    if (nDotL > 0.0f && nDotV > 0.0f)
    {
        float3 halfVector = UnitNormalOrZero(view + LightDirectionAndIntensity.xyz);
        float nDotH = saturate(dot(normal, halfVector));
        if (nDotH > 0.0f)
        {
            float alpha = max(roughness * roughness, 0.0001f);
            float a2 = alpha * alpha;
            float denominator = (1.0f - nDotH * nDotH) + nDotH * nDotH * a2;
            float distribution = a2 / (3.14159265358979323846f * denominator * denominator);
            float visibilityL = nDotL + sqrt(a2 + (1.0f - a2) * nDotL * nDotL);
            float visibilityV = nDotV + sqrt(a2 + (1.0f - a2) * nDotV * nDotV);
            result = distribution / (visibilityL * visibilityV) * nDotL * LightDirectionAndIntensity.w;
        }
    }
    return result;
}

// Thin-surface GGX transmission of the explicit directional light. Only light arriving on the
// opposite side contributes; surface reflection above remains unchanged by transmission.
float3 DirectTransmissionLight(float3 color, float3 normal, float3 view, float roughness,
    float metallic, float transmission, float specularStrength, float3 dielectricF0)
{
    float nDotL = dot(normal, LightDirectionAndIntensity.xyz);
    float nDotV = dot(normal, view);
    float3 result = 0.0f;
    if (nDotL < 0.0f && nDotV > 0.0f && transmission > 0.0f && metallic < 1.0f)
    {
        float3 halfVector = UnitNormalOrZero(view - 2.0f * nDotL * normal + LightDirectionAndIntensity.xyz);
        float nDotH = saturate(dot(normal, halfVector));
        float hDotL = dot(halfVector, LightDirectionAndIntensity.xyz);
        float hDotV = dot(halfVector, view);
        if (nDotH > 0.0f && hDotL < 0.0f && hDotV > 0.0f)
        {
            float alpha = max(roughness * roughness, 0.0001f);
            float a2 = alpha * alpha;
            float denominator = 1.0f - nDotH * nDotH + nDotH * nDotH * a2;
            float distribution = a2 / (3.14159265358979323846f * denominator * denominator);
            float visibilityL = -nDotL + sqrt(a2 + (1.0f - a2) * nDotL * nDotL);
            float visibilityV = nDotV + sqrt(a2 + (1.0f - a2) * nDotV * nDotV);
            float3 fresnel = lerp(dielectricF0, specularStrength.xxx, pow(1.0f - saturate(hDotV), 5.0f));
            result = color * (1.0f - fresnel) * (distribution / (visibilityL * visibilityV)) *
                (-nDotL * LightDirectionAndIntensity.w * transmission * (1.0f - metallic));
        }
    }
    return result;
}

// Both visible and inspection passes use identical per-map UV staging, sampling and authored alpha factors.
// Evaluate this before varying rejection so neighboring quad lanes supply ordinary texture derivatives.
// Preserve an all-opaque vertex region despite perspective interpolation rounding unity.
// Keep the original alpha interpolant for every other region, including tiny positive alpha.
float4 InterpolatedVertexColor(PixelInput input)
{
    return float4(input.Color.rgb, input.NonOpaqueVertex == 0.0f ? 1.0f : input.Color.a);
}

// gather4 uses only the sampler addressing modes and the view's top mip, never its filtering.
// Component order is lower-left, lower-right, upper-right, upper-left. Gathering a quarter texel
// inside the selected nearest texel's footprint keeps fixed .w away from a hardware footprint tie.
// All four RGBA selectors are admitted against the actual typed SRV format before this path is enabled.
float4 SampleTextureRole(Texture2D<float4> image, SamplerState samplerState, float2 uv, uint role)
{
    // FXC conservatively warns about the early-return helper's result; use one initialized merge.
    // Each branch still performs only its selected sampling path, with no extra texture fetch.
    float4 result = 0.0f;
    // This branch is uniform for the complete draw and preserves the old sampling path when absent.
    [branch] if ((DrawBits & (1u << role)) == 0)
    {
        result = image.Sample(samplerState, uv);
    }
    else
    {
        uint width, height;
        image.GetDimensions(width, height);
        float2 size = float2(width, height);
        // Use the original, transformed UV derivatives before varying alpha rejection. An anisotropically
        // reduced/clamped mip LOD would misclassify a footprint that minifies along only one axis.
        float2 dx = ddx(uv);
        float2 dy = ddy(uv);
        float2 tx = dx * size;
        float2 ty = dy * size;
        [branch] if (max(dot(tx, tx), dot(ty, ty)) <= 1.0f)
        {
            float2 gatherUv = (floor(uv * size) + 0.75f) / size;
            float4 red = image.GatherRed(samplerState, gatherUv);
            float4 green = image.GatherGreen(samplerState, gatherUv);
            float4 blue = image.GatherBlue(samplerState, gatherUv);
            float4 alpha = image.GatherAlpha(samplerState, gatherUv);
            result = float4(red.w, green.w, blue.w, alpha.w);
        }
        else
        {
            result = image.SampleGrad(samplerState, uv, dx, dy);
        }
    }
    return result;
}

float4 SampleBaseSurface(PixelInput input)
{
    return BaseColor * InterpolatedVertexColor(input) * SampleTextureRole(BaseTexture, BaseSampler, input.TexCoord, 0u);
}

// Keep opaque alpha independent of stored values and preserve the exact inclusive mask cutoff.
// Inspection always uses this hard cutoff, independent of the visible target's multisample policy.
void ApplySurfaceAlpha(inout float4 surface)
{
    // A declared blend cutoff (DrawBits bit 17) discards blended fragments below Flags.y before blending, in every
    // blend mode including the split passes and display blends, and in inspection; equality blends. Undeclared draws
    // never test it, whatever Flags.y holds.
    if (Flags.x >= 2.0f && (DrawBits & 0x20000u) != 0u) clip(surface.a - Flags.y);
    // Internal draw modes partition ordinary BLEND fragments using their complete sampled alpha.
    // Keep exact comparisons: soft texels must never become depth-writing cutouts or lose their coverage.
    if (Flags.x == 4.0f)
    {
        if (surface.a != 1.0f) discard;
    }
    else if (Flags.x == 5.0f)
    {
        if (surface.a == 1.0f) discard;
    }
    else if (Flags.x == 1.0f)
    {
        clip(surface.a - Flags.y);
        surface.a = 1.0f;
    }
    else if (Flags.x == 0.0f)
    {
        surface.a = 1.0f;
    }
}

#if SCENE_SAMPLE_COUNT > 1
// The smoothstep interval starts at the authored cutoff and spans one alpha derivative width.
// Computing the normalized interval directly avoids rounding cutoff+width back to cutoff.
// Constant-alpha quads retain the inclusive hard test, with no division by a zero derivative.
float MaskCoverageFraction(float alpha, float derivativeWidth)
{
    float result = alpha >= Flags.y ? 1.0f : 0.0f;
    if (derivativeWidth > 0.0f && isfinite(derivativeWidth))
    {
        float position = saturate((alpha - Flags.y) / derivativeWidth);
        result = position * position * (3.0f - 2.0f * position);
    }
    return result;
}

// Quantize to the nearest quarter coverage and rotate the selected sample bits across a 2x2 pixel pattern.
// This deterministic mask is not a promise to reproduce hardware alpha-to-coverage on other backends.
// Covered samples store ordinary material alpha; the cutout fraction never multiplies capture alpha.
uint MaskSampleCoverage(float fraction, float2 position)
{
    uint count = (uint)floor(saturate(fraction) * 4.0f + 0.5f);
    uint mask = (1u << count) - 1u;
    uint2 pixel = (uint2)position;
    uint rotation = (pixel.x & 1u) | ((pixel.y & 1u) << 1u);
    return ((mask << rotation) | (mask >> (4u - rotation))) & 15u;
}
#endif

// An integer target preserves exact original instance/triangle identities and native raster depth.
// Blended/additive/subtractive fragments with no alpha contribute nothing to the visible scene and are not selectable.
// The caller clears depth between original nodes, retaining the nearest surviving triangle in each node.
// View-distance adjustment is independent of geometry clipping and original hit coordinates.
float RasterTestDepth(PixelInput input, uint sampleIndex = 0)
{
    float result = input.Position.z;
#if SCENE_VIEW_DEPTH_OFFSET
#if SCENE_SAMPLE_COUNT > 1
    // Sample-frequency invocation alone does not change ordinary interpolant locations.
    float3 samplePosition = EvaluateAttributeAtSample(input.WorldPosition, sampleIndex);
    float4 sampleClip = mul(float4(samplePosition, 1.0f), ViewProjection);
    float distance = sampleClip.w;
    float originalDepth = sampleClip.z / sampleClip.w;
#else
    float distance = mul(float4(input.WorldPosition, 1.0f), ViewProjection).w;
    float originalDepth = input.Position.z;
#endif
    if (View.w == 0.0f) result = saturate(originalDepth + ViewDepthOffset.y);
    else
    {
        float adjusted = ViewDepthOffset.x * distance + ViewDepthOffset.y;
        result = 0.0f;
        if (adjusted > 0.0f) result = saturate(ViewDepthOffset.z + ViewDepthOffset.w / adjusted);
    }
#endif
    return result;
}

struct InspectionOutput
{
    uint4 Identity : SV_TARGET;
#if SCENE_VIEW_DEPTH_OFFSET
    float Depth : SV_Depth;
#endif
};

InspectionOutput PSInspection(PixelInput input, uint triangleId : SV_PrimitiveID, bool frontFace : SV_IsFrontFace)
{
    float4 surface = SampleBaseSurface(input);
    ApplySurfaceAlpha(surface);
    if (Flags.x >= 2.0f && surface.a <= 0.0f) discard;
    if ((Flags.w == 1.0f && !frontFace) || (Flags.w == 2.0f && frontFace)) discard;
    InspectionOutput output;
    float depth = RasterTestDepth(input);
    output.Identity = uint4(asuint(SpecularColorGB.x), triangleId + 1u, asuint(input.Position.z), asuint(depth));
#if SCENE_VIEW_DEPTH_OFFSET
    output.Depth = depth;
#endif
    return output;
}

// Base, emissive and specular-color RGB decode from sRGB; strength and other data use linear UNORM views.
// Missing maps have bound fallback descriptors but do not activate their branches.
float4 ShadeSurface(PixelInput input, bool frontFace, out float coverage, out float maskCoverage
#if SCENE_TRANSMISSION_SAMPLES
    , uint sampleIndex
#endif
)
{
    // The flag is constant across the draw; derivatives precede all varying branches.
    [branch] if (Flags.w == 2.0f) input.Normal = FlatSurfaceNormal(input.WorldPosition);
    float4 surface = SampleBaseSurface(input);
#if SCENE_SAMPLE_COUNT > 1
    // Evaluate in every neighboring quad lane before any varying discard or lighting branch.
    float alphaWidth = fwidth(surface.a);
#endif
    // Sample outside the varying alpha/basis branches so implicit texture derivatives
    // remain defined for neighboring pixels, including masked edge fragments.
    float3 mapped = float3(0.0f, 0.0f, 1.0f);
    float occlusion = 1.0f;
    float transmission = TransmissionFactor;
    float metallic = Pbr.y;
    float roughness = Pbr.z;
    float specularStrength = Pbr.w;
    float3 specularColor = float3(AmbientColor.w, SpecularColorGB);
    float3 emission = Emission.rgb;
    uint extraMaps = (uint)Emission.w;
    float3 tangent = input.Tangent;
    float3 bitangent = input.Bitangent;
    float coat = Clearcoat.x;
    float coatRoughness = Clearcoat.y;
    float3 coatMapped = float3(0.0f, 0.0f, 1.0f);
    float3 coatTangent = input.Tangent;
    float3 coatBitangent = input.Bitangent;
    // These draw-constant branches skip unused fetches without diverging within a quad.
    [branch] if (Maps.x == 2.0f) DerivativeNormalBasis(input, input.NormalTexCoord, tangent, bitangent);
    [branch] if (Clearcoat.w == 2.0f)
        DerivativeNormalBasis(input, input.ClearcoatNormalTexCoord, coatTangent, coatBitangent);
    [branch] if (Clearcoat.w != 0.0f)
        coatMapped = SampleTextureRole(ClearcoatNormalTexture, ClearcoatNormalSampler, input.ClearcoatNormalTexCoord, 10u).rgb * 2.0f - 1.0f;
    [branch] if (Maps.x != 0.0f) mapped = SampleTextureRole(NormalTexture, NormalSampler, input.NormalTexCoord, 1u).rgb * 2.0f - 1.0f;
    [branch] if (Maps.z != 0.0f) occlusion = SampleTextureRole(OcclusionTexture, OcclusionSampler, input.OcclusionTexCoord, 2u).r;
    [branch] if ((extraMaps & 1) != 0)
    {
        float4 packed = SampleTextureRole(MetallicRoughnessTexture, MetallicRoughnessSampler, input.MetallicRoughnessTexCoord, 3u);
        roughness *= packed.g;
        metallic *= packed.b;
    }
    [branch] if ((extraMaps & 2) != 0) specularStrength *= SampleTextureRole(SpecularTexture, SpecularSampler, input.SpecularTexCoord, 4u).a;
    [branch] if ((extraMaps & 4) != 0) emission *= SampleTextureRole(EmissiveTexture, EmissiveSampler, input.EmissiveTexCoord, 5u).rgb;
    [branch] if ((extraMaps & 8) != 0) specularColor *= SampleTextureRole(SpecularColorTexture, SpecularColorSampler, input.SpecularColorTexCoord, 6u).rgb;
    [branch] if ((extraMaps & 16) != 0) transmission *= SampleTextureRole(TransmissionTexture, TransmissionSampler, input.TransmissionTexCoord, 7u).r;
    [branch] if ((extraMaps & 32) != 0) coat *= SampleTextureRole(ClearcoatTexture, ClearcoatSampler, input.ClearcoatTexCoord, 8u).r;
    [branch] if ((extraMaps & 64) != 0) coatRoughness *= SampleTextureRole(ClearcoatRoughnessTexture, ClearcoatRoughnessSampler, input.ClearcoatRoughnessTexCoord, 9u).g;
    maskCoverage = 1.0f;
#if SCENE_SAMPLE_COUNT > 1
    // A smoothed mask spreads its cutoff over one alpha-derivative width. An exact mask edge (DrawBits bit 16) takes
    // the inclusive clip below and keeps maskCoverage at one, so every raster-covered sample of a kept fragment stays.
    [branch] if (Flags.x == 1.0f && (DrawBits & 0x10000u) == 0u)
    {
        maskCoverage = MaskCoverageFraction(surface.a, alphaWidth);
        surface.a = 1.0f;
    }
    else ApplySurfaceAlpha(surface);
#else
    ApplySurfaceAlpha(surface);
#endif

    coverage = surface.a;
    surface.a = 1.0f;
    if (Flags.z == 0.0f)
    {

        float direct = 0.0f;
        float3 normal = 0.0f;
        float3 coatNormal = 0.0f;
        if (Flags.w != 1.0f)
        {
            normal = UnitNormalOrZero(input.Normal);
            if (any(normal != 0.0f))
            {
                // Surface derivatives already face the viewer, including reflected placements. Policy 3 keeps the
                // authored normal, and its bitangent below, on both raster sides.
                if (!frontFace && Flags.w == 0.0f) normal = -normal;
                bool authoredSide = frontFace || Flags.w == 3.0f;
                // An absent coat map retains the unperturbed surface normal, never the base map result.
                coatNormal = normal;
                if (Clearcoat.w != 0.0f)
                    coatNormal = ApplyNormalMap(coatTangent, coatBitangent, coatNormal, authoredSide,
                        coatMapped, Clearcoat.w, Clearcoat.z);
                if (Maps.x != 0.0f) normal = ApplyNormalMap(tangent, bitangent, normal, authoredSide, mapped, Maps.x, Maps.y);
                direct = LightDirectionAndIntensity.w * max(dot(normal, LightDirectionAndIntensity.xyz), 0.0f);
            }
        }
        // Occlusion attenuates ambient illumination, never the direct light or alpha.
        float ambientScale = Maps.z != 0.0f ? lerp(1.0f, occlusion, Maps.w) : 1.0f;
        if (Pbr.x != 0.0f)
        {
            float3 view = UnitNormalOrZero(View.xyz - View.w * input.WorldPosition);
            // Color factors may exceed one. Clamp physical F0 before applying the independent strength.
            // KHR_materials_ior uses zero as infinite IOR. Retain the exact original
            // 0.04 constant for the default 1.5 material and the existing color/strength order.
            float ior = max(Pbr.x, 1.0f); // Keep even the unused sentinel calculation finite.
            // Large-IOR division may use a subnormal reciprocal that the GPU flushes
            // to zero. This equivalent form tends to one instead; near unity retain
            // the small numerator so its precision is not lost to subtraction.
            float iorRatio = ior <= 2.0f ? (ior - 1.0f) / (ior + 1.0f) : 1.0f - 2.0f / (ior + 1.0f);
            float reflectance = Pbr.x < 0.0f ? 1.0f : Pbr.x == 1.5f ? 0.04f : iorRatio * iorRatio;
            float3 dielectricF0 = saturate(reflectance * specularColor) * specularStrength;
            float3 directPbr = MetallicRoughnessLight(surface.rgb, normal, view, metallic, roughness, specularStrength, dielectricF0, transmission);
            // The explicit ambient control supplies diffuse irradiance. No environment/specular IBL is synthesized.
            float diffuseEnergy = (1.0f - metallic) * (1.0f - max(dielectricF0.r, max(dielectricF0.g, dielectricF0.b)));
            float3 transmitted = 0.0f;
            [branch] if (transmission > 0.0f && metallic < 1.0f)
            {
                uint width, height, levels;
                OpaqueScene.GetDimensions(0, width, height, levels);
                // A thin sheet has no macroscopic ray displacement. Screen-space roughness uses a bounded
                // mip approximation of the transmission lobe; no volume or arbitrary refraction is invented.
                float iorRoughness = Pbr.x < 0.0f ? 1.0f : saturate(2.0f * (ior - 1.0f));
                float lod = roughness * iorRoughness * (levels - 1);
                float4 behind;
#if SCENE_TRANSMISSION_SAMPLES
                // Sharp transmission reads the matching opaque sample, preserving correlation between
                // background edges and the sheet's raster/depth coverage. The snapshot is fixed before
                // transmissive draws; it never reads a preceding sheet from the current render target.
                float2 opaqueUv = (floor(input.Position.xy) + 0.5f) / float2(width, height);
                [branch] if (lod < 1.0f)
                {
                    behind = OpaqueSceneSamples.Load(int2(input.Position.xy), sampleIndex);
                    // Interpolate continuously from sample-matched level zero into the resolved roughness
                    // chain. Rough levels use pixel-center coordinates so sample positions do not shift blur.
                    [branch] if (lod > 0.0f)
                        behind = lerp(behind, OpaqueScene.SampleLevel(OpaqueSampler, opaqueUv, 1.0f), lod);
                }
                else behind = OpaqueScene.SampleLevel(OpaqueSampler, opaqueUv, lod);
#else
                behind = OpaqueScene.SampleLevel(OpaqueSampler,
                    input.Position.xy / float2(width, height), lod);
#endif
                float grazing = pow(1.0f - saturate(dot(normal, view)), 5.0f);
                float3 fresnel = lerp(dielectricF0, specularStrength.xxx, grazing);
                float3 throughput = (1.0f - fresnel) * ((1.0f - metallic) * transmission);
                transmitted = behind.rgb * surface.rgb * throughput;
                // Retain transparent capture backing. Coverage of the physical sheet is supplied separately
                // to blending, so fractional authored alpha does not apply backing alpha a second time.
                surface.a = 1.0f - (1.0f - behind.a) * min(throughput.r, min(throughput.g, throughput.b));
            }
            transmitted += DirectTransmissionLight(surface.rgb, normal, view, roughness, metallic,
                transmission, specularStrength, dielectricF0);
            surface.rgb = directPbr + surface.rgb * AmbientColor.rgb * (ambientScale * diffuseEnergy * (1.0f - transmission)) + transmitted + emission;
            [branch] if (coat > 0.0f && any(coatNormal != 0.0f))
            {
                float coatFresnel = 0.04f + 0.96f * pow(1.0f - saturate(abs(dot(view, coatNormal))), 5.0f);
                float coatWeight = coat * coatFresnel;
                surface.rgb = surface.rgb * (1.0f - coatWeight) +
                    ClearcoatLight(coatNormal, view, coatRoughness) * coatWeight;
                // Clearcoat reduces transmitted backing energy, without changing authored alpha coverage.
                surface.a = 1.0f - (1.0f - surface.a) * (1.0f - coatWeight);
            }
        }
        else surface.rgb = surface.rgb * (AmbientColor.rgb * ambientScale + direct) + emission;
    }
    return surface;
}

// Dual-source blending keeps authored alpha-as-coverage distinct from the composited backing alpha.
// Non-transmissive surfaces return alpha one, reproducing ordinary straight-alpha blending exactly.
struct SurfaceOutput
{
    float4 Color : SV_TARGET0;
    float4 Coverage : SV_TARGET1;
#if SCENE_VIEW_DEPTH_OFFSET
    float Depth : SV_Depth;
#endif
#if SCENE_SAMPLE_COUNT > 1
    uint SampleCoverage : SV_Coverage;
#endif
};

// This variant changes framebuffer RGB arithmetic only. Coverage, alpha and inspection use the same surface.
#ifndef SCENE_DISPLAY_BLEND
#define SCENE_DISPLAY_BLEND 0
#endif

float3 EncodeDisplayBlend(float3 value)
{
    float3 bounded = saturate(value);
    return bounded <= 0.0031308f ? bounded * 12.92f : 1.055f * pow(bounded, 1.0f / 2.4f) - 0.055f;
}

SurfaceOutput PSMain(PixelInput input, bool frontFace : SV_IsFrontFace
#if SCENE_SAMPLE_COUNT > 1
    , uint rasterCoverage : SV_Coverage
#endif
#if SCENE_TRANSMISSION_SAMPLES || (SCENE_VIEW_DEPTH_OFFSET && SCENE_SAMPLE_COUNT > 1)
    , uint sampleIndex : SV_SampleIndex
#endif
)
{
    SurfaceOutput output;
    float coverage;
    float maskCoverage;
    output.Color = ShadeSurface(input, frontFace, coverage, maskCoverage
#if SCENE_TRANSMISSION_SAMPLES
        , sampleIndex
#endif
    );
#if SCENE_DISPLAY_BLEND
    output.Color.rgb = EncodeDisplayBlend(output.Color.rgb);
#endif
    output.Coverage = coverage.xxxx;
#if SCENE_VIEW_DEPTH_OFFSET
    output.Depth = RasterTestDepth(input
#if SCENE_SAMPLE_COUNT > 1
        , sampleIndex
#endif
    );
#endif
#if SCENE_SAMPLE_COUNT > 1
    // Preserve triangle-edge raster coverage and the existing Blend/Add/transmission alpha calculation.
    output.SampleCoverage = rasterCoverage & MaskSampleCoverage(maskCoverage, input.Position.xy);
#if SCENE_VIEW_DEPTH_OFFSET
    // Keep sample frequency explicit after optimization; each invocation writes only its own sample's depth.
    output.SampleCoverage &= 1u << sampleIndex;
#endif
#endif
    return output;
}
