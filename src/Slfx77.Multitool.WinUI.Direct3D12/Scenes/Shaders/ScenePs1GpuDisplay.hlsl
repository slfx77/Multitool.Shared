// SPDX-License-Identifier: 0BSD
//
// The PS1 GPU route's display program (ScenePs1GpuSurfaceKind.Display): revision-6 (PC and Dreamcast) surfaces as
// NeversoftMultitool's PsxV6StaticShader draws them, ported line by line from owned code (see ScenePs1Gpu.NOTICE.md).
// The portable linear COLOR_0 is converted to display values per corner and interpolated perspective-correct; the pixel
// multiplies the texel by it in display values and returns the product linearized, so Shared's sRGB target encodes it
// once. No 128-neutral scale, no 5-bit quantizing, no dither and no screen-space interpolation. The texel comes through
// the material's own texture and sampler; a Mask surface clips below its cutoff. The root constants are the packet
// program's (ScenePs1GpuConstants); this program reads the draw block and the corner channel word and leaves the
// ordering and fill words unread. VSPs1GpuDisplayCorner draws a primitive an application's corner source touches
// (INativeScenePs1CornerSource): a replaced corner colour is the linear colour that replaces COLOR_0 before the
// conversion, and a replaced clip position or texel address means what it means on a packet surface.

cbuffer Ps1GpuDisplayConstants : register(b0)
{
    row_major float4x4 ViewProjection;
    uint InstanceWord;
    uint InspectionFaces;
    uint SurfaceFlags;
    float AlphaCutoff;
    // Words 20 to 51: the packet program's ordering block and inspection fill view, unread here.
    uint4 Ps1PacketWords[8];
    // The channels a corner source replaces on this primitive (PS1_CORNER_*); VSPs1GpuDisplayCorner reads it.
    uint CornerChannels;
};

Texture2D<float4> SourceTexture : register(t0);
SamplerState SourceSampler : register(s0);

#define PS1_TEXTURED 1u
#define PS1_MASK 2u

// The corner channels (ScenePs1CornerChannels).
#define PS1_CORNER_CLIP 1u
#define PS1_CORNER_COLOR 2u
#define PS1_CORNER_TEXCOORD 4u

struct VertexInput
{
    float3 Position : POSITION0;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

// A primitive a corner source touches: the stored inputs, then one corner of the per-frame corner stream.
struct CornerVertexInput
{
    float3 Position : POSITION0;
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
    float4 CornerClip : TEXCOORD5;
    float4 CornerColor : COLOR5;
    float2 CornerTexCoord : TEXCOORD6;
};

struct PixelInput
{
    float4 Position : SV_Position;
    // Display values, interpolated perspective-correct, as NeversoftMultitool interpolates them.
    float3 DisplayColor : COLOR0;
    float2 TexCoord : TEXCOORD0;
};

// NeversoftMultitool's ToDisplay. The base is held at zero before the select, for pow alone, as its colour pulse
// helpers hold it, so the strict compiler sees no negative base (X3571); the branch that uses pow is taken only above
// 0.0031308, where the hold changes nothing, so every value keeps NeversoftMultitool's result.
float Ps1ToDisplay(float value)
{
    float held = max(value, 0.0);
    return value <= 0.0031308 ? 12.92 * value : 1.055 * pow(held, 1.0 / 2.4) - 0.055;
}

// NeversoftMultitool's ToLinear; every caller passes a saturated value.
float Ps1ToLinear(float value)
{
    return value <= 0.04045 ? value / 12.92 : pow((value + 0.055) / 1.055, 2.4);
}

// The one point where the vertex stage takes its linear colour: COLOR_0, or the corner colour when the corner source
// replaces it. A GPU colour pulse stage (NeversoftMultitool's SamplePulse) would evaluate here, before the conversion
// to display values, without touching the pixel stage, the pipeline state or the corner streams.
float4 Ps1DisplayLinearColor(float4 stored, float4 corner, uint channels)
{
    return (channels & PS1_CORNER_COLOR) != 0u ? corner : stored;
}

// NeversoftMultitool's VSMain after the position: the corner's linear colour converted to display values, then the
// texel address.
PixelInput Ps1DisplayVertex(float4 position, float4 color, float2 texCoord)
{
    PixelInput output;
    output.Position = position;
    // The parser's portable colour was linearized per source corner; that is undone before interpolation.
    output.DisplayColor = float3(Ps1ToDisplay(color.r), Ps1ToDisplay(color.g), Ps1ToDisplay(color.b));
    output.TexCoord = texCoord;
    return output;
}

PixelInput VSPs1GpuDisplay(VertexInput input)
{
    float4 position = mul(float4(input.Position, 1.0), ViewProjection);
    return Ps1DisplayVertex(position, Ps1DisplayLinearColor(input.Color, input.Color, 0u), input.TexCoord);
}

PixelInput VSPs1GpuDisplayCorner(CornerVertexInput input)
{
    // A channel the source does not replace is computed exactly as VSPs1GpuDisplay computes it. A replaced position is
    // the clip position the source wrote.
    float4 position = mul(float4(input.Position, 1.0), ViewProjection);
    if ((CornerChannels & PS1_CORNER_CLIP) != 0u)
    {
        position = input.CornerClip;
    }

    float2 texCoord = (CornerChannels & PS1_CORNER_TEXCOORD) != 0u ? input.CornerTexCoord : input.TexCoord;
    return Ps1DisplayVertex(position, Ps1DisplayLinearColor(input.Color, input.CornerColor, CornerChannels), texCoord);
}

// NeversoftMultitool's SampleSurface: the material's texture through its own sampler (white when untextured), and a
// Mask surface's cutoff.
float4 Ps1DisplaySample(PixelInput input)
{
    float4 texel = (SurfaceFlags & PS1_TEXTURED) != 0u
        ? SourceTexture.Sample(SourceSampler, input.TexCoord) : float4(1.0, 1.0, 1.0, 1.0);
    if ((SurfaceFlags & PS1_MASK) != 0u)
    {
        clip(texel.a - AlphaCutoff);
    }

    return texel;
}

// NeversoftMultitool's PSColor: modulation in display values; Shared's sRGB target performs the final encoding.
float4 PSPs1GpuDisplay(PixelInput input) : SV_Target
{
    float4 texel = Ps1DisplaySample(input);
    float3 color = saturate(texel.rgb * saturate(input.DisplayColor));
    return float4(Ps1ToLinear(color.r), Ps1ToLinear(color.g), Ps1ToLinear(color.b), 1.0);
}

// NeversoftMultitool's PSInspection: the same texture, sampler and cutoff leave holes out of colour, depth and picking.
uint4 PSPs1GpuDisplayInspection(PixelInput input, uint primitiveId : SV_PrimitiveID, bool frontFace : SV_IsFrontFace)
    : SV_Target
{
    Ps1DisplaySample(input);
    if ((InspectionFaces == 1u && !frontFace) || (InspectionFaces == 2u && frontFace))
    {
        discard;
    }

    uint depth = asuint(input.Position.z);
    return uint4(InstanceWord, primitiveId + 1u, depth, depth);
}
