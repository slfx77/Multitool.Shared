// SPDX-License-Identifier: 0BSD
//
// The PS1 GPU route's program (ScenePs1GpuRoute): the console rasterizer's unlit packet arithmetic as
// NeversoftMultitool's PsxV3StaticShader states it, ported from owned code (see ScenePs1Gpu.NOTICE.md). Packet colours
// interpolate in screen space; texel addresses interpolate affinely or perspective-correct by a surface bit; a textured
// corner modulates the texel's 5-bit channels by the packet colour over 16; the result is quantized to 5 bits after the
// 4x4 dither matrix's value. A semi-transparent surface is drawn twice by the route, solid texels then STP texels (alpha
// 254) through the rate's blend state. Per-surface choices are root-constant bits (ScenePs1GpuConstants); the one
// definition, PS1_ORDERING, adds the pixel depth output: each pixel's depth is its face's ordering-table key, computed
// exactly as ScenePs1OrderingRule.Key computes it on the CPU, so a strictly-less depth test paints faces in the console's
// order. The vertex stage draws Shared's posed positions unchanged; VSPs1GpuCorner draws a primitive an application's
// corner source touches (INativeScenePs1CornerSource), taking each replaced channel from the corner stream
// (ScenePs1Corner) and a replaced position as the clip position itself. The inspection fill (O8) is a surface flag
// that is off unless the application asks for it.

cbuffer Ps1GpuConstants : register(b0)
{
    row_major float4x4 ViewProjection;
    uint InstanceWord;
    uint InspectionFaces;
    uint SurfaceFlags;
    float AlphaCutoff;
    // The placing node's world matrix as three rows of the transform: placed.x = dot of (corner, 1) with OrderWorldX.
    float4 OrderWorldX;
    float4 OrderWorldY;
    float4 OrderWorldZ;
    // The uncorrected eye and the rule's raw depth units per document unit.
    float4 OrderEye;
    // The uncorrected forward axis and the rule's far entries per doubling.
    float4 OrderForward;
    // The primitive's first record, the sky flag, the negative-depth rule (1 = last entry) and the background depth.
    uint4 OrderPlace;
    // The entry count, the entry shift, the far entries and the sky's entry in the console's last entry.
    uint4 OrderTable;
    // O8, the inspection fill's view: the corrected eye (w 1, perspective) or the direction toward it (w 0).
    float4 FillView;
    // The channels a corner source replaces on this primitive (PS1_CORNER_*); VSPs1GpuCorner reads it.
    uint CornerChannels;
};

Texture2D<float4> SourceTexture : register(t0);
SamplerState SourceSampler : register(s0);

#define PS1_TEXTURED 1u
#define PS1_MASK 2u
#define PS1_SOLID_TEXELS_ONLY 4u
#define PS1_MARKED_TEXELS_ONLY 8u
#define PS1_QUARTER_FRONT 16u
#define PS1_HALF_ALPHA 32u
#define PS1_PERSPECTIVE_TEXELS 64u
#define PS1_DITHER 128u
#define PS1_DISPLAY_TARGET 256u
#define PS1_INSPECTION_FILL 512u
#define PS1_FULL_COLOR 1024u

// The corner channels (ScenePs1CornerChannels).
#define PS1_CORNER_CLIP 1u
#define PS1_CORNER_COLOR 2u
#define PS1_CORNER_TEXCOORD 4u

#ifdef PS1_ORDERING
// One record per triangle: its face's four corners in its primitive's vertex space, each followed by one word: the bias,
// the rank and two unused words. The words are declared as integers, so no float load carries their bit patterns (a
// small rank is a denormal pattern and a negative bias a NaN pattern).
struct Ps1OrderFace
{
    float3 A;
    int Bias;
    float3 B;
    uint Rank;
    float3 C;
    uint UnusedC;
    float3 D;
    uint UnusedD;
};
StructuredBuffer<Ps1OrderFace> OrderFaces : register(t1);

float Ps1OrderReach(float3 corner)
{
    // Vector3.Transform, then the depth along the forward axis in raw units, floored as the GTE shifts it.
    float3 placed = float3(
        corner.x * OrderWorldX.x + corner.y * OrderWorldX.y + corner.z * OrderWorldX.z + OrderWorldX.w,
        corner.x * OrderWorldY.x + corner.y * OrderWorldY.y + corner.z * OrderWorldY.z + OrderWorldY.w,
        corner.x * OrderWorldZ.x + corner.y * OrderWorldZ.y + corner.z * OrderWorldZ.z + OrderWorldZ.w);
    float3 offset = placed - OrderEye.xyz;
    return floor((offset.x * OrderForward.x + offset.y * OrderForward.y + offset.z * OrderForward.z) * OrderEye.w);
}

uint Ps1OrderEntry(int depth, int bias)
{
    // ScenePs1OrderingRule.Entry; one return, so the strict compiler sees the result set on every path.
    int biased = depth + bias;
    int tableReach = (int)(OrderTable.x << OrderTable.y) - 1;
    uint entry = (uint)min(max(biased, 0), tableReach) >> OrderTable.y;
    if (biased < 0)
    {
        entry = OrderPlace.z != 0u ? OrderTable.x - 1u : 0u;
    }

    return entry;
}

float Ps1OrderDepth(uint primitiveId)
{
    Ps1OrderFace face = OrderFaces[OrderPlace.x + primitiveId];
    int bias = face.Bias;
    uint rank = face.Rank;
    uint entry;
    if (OrderPlace.y != 0u)
    {
        // A sky face sits at the background depth; in the console's last entry it takes the sky's own entry.
        entry = Ps1OrderEntry(asint(OrderPlace.w), bias);
        if (entry == OrderTable.x - 1u)
        {
            entry = OrderTable.w;
        }
    }
    else
    {
        float reach = max(max(Ps1OrderReach(face.A), Ps1OrderReach(face.B)),
            max(Ps1OrderReach(face.C), Ps1OrderReach(face.D)));
        // IR3: saturated to a signed halfword.
        int depth = reach <= -32768.0 ? -32768 : (reach >= 32767.0 ? 32767 : (int)reach);
        int tableReach = (int)(OrderTable.x << OrderTable.y) - 1;
        float biased = reach + (float)bias;
        if (OrderTable.z != 0u && depth + bias >= 0 && biased > (float)tableReach)
        {
            // Past the table's reach: one of the far entries behind the table, by the logarithm of the depth.
            float doublings = floor(log2(biased / (float)(tableReach + 1)) * OrderForward.w);
            entry = (uint)(int)((float)OrderTable.x + min((float)(OrderTable.z - 1u), doublings));
        }
        else
        {
            entry = Ps1OrderEntry(depth, bias);
        }
    }

    // The entry above 17 rank bits; the bit pattern keeps every depth normal and below one.
    return asfloat(0x00800000u + ((entry << 17) | rank));
}

#define PS1_ORDER_COLOR_ARGS , uint orderPrimitive : SV_PrimitiveID, out float orderDepth : SV_Depth
#define PS1_ORDER_COLOR_WRITE orderDepth = Ps1OrderDepth(orderPrimitive);
#define PS1_ORDER_INSPECTION_ARGS , out float orderDepth : SV_Depth
#define PS1_ORDER_INSPECTION_WRITE orderDepth = Ps1OrderDepth(primitiveId);
#define PS1_TESTED_DEPTH asuint(orderDepth)
#else
#define PS1_ORDER_COLOR_ARGS
#define PS1_ORDER_COLOR_WRITE
#define PS1_ORDER_INSPECTION_ARGS
#define PS1_ORDER_INSPECTION_WRITE
#define PS1_TESTED_DEPTH depth
#endif

struct VertexInput
{
    float3 Position : POSITION0;
    float2 TexCoord : TEXCOORD0;
    float4 PacketColor : COLOR1;
    float3 PrimitiveFlags : TEXCOORD1;
};

struct PixelInput
{
    float4 Position : SV_Position;
    // Both texel address interpolations; a surface bit selects one.
    float2 TexCoord : TEXCOORD0;
    noperspective float2 AffineTexCoord : TEXCOORD2;
    noperspective float4 PacketColor : COLOR1;
    nointerpolation float3 PrimitiveFlags : TEXCOORD1;
    // The near plane, kept when a sky pipeline turns depth clipping off to draw past the far plane.
    float ClipNear : SV_ClipDistance0;
    // O8: the surface's world position, which only the inspection fill reads.
    float3 SurfacePosition : TEXCOORD3;
};

// Preserve the packet renderer's multiply-add sequence under the neutral pack's strict compiler options.
// At narrow triangle edges, separate rounding can change point-sampled texel addresses under multisampling.
float4 Ps1PacketClipPosition(float3 position)
{
    float4 clip = position.y * ViewProjection[1];
    clip = mad(position.x, ViewProjection[0], clip);
    clip = mad(position.z, ViewProjection[2], clip);
    return clip + ViewProjection[3];
}

PixelInput VSPs1Gpu(VertexInput input)
{
    PixelInput output;
    output.Position = Ps1PacketClipPosition(input.Position);
    output.ClipNear = output.Position.z;
    output.SurfacePosition = input.Position;
    output.TexCoord = input.TexCoord;
    output.AffineTexCoord = input.TexCoord;
    output.PacketColor = input.PacketColor;
    output.PrimitiveFlags = input.PrimitiveFlags;
    return output;
}

// A primitive a corner source touches: the stored inputs, then one corner of the per-frame corner stream.
struct CornerVertexInput
{
    float3 Position : POSITION0;
    float2 TexCoord : TEXCOORD0;
    float4 PacketColor : COLOR1;
    float3 PrimitiveFlags : TEXCOORD1;
    float4 CornerClip : TEXCOORD5;
    float4 CornerColor : COLOR5;
    float2 CornerTexCoord : TEXCOORD6;
    float3 CornerSurface : TEXCOORD7;
};

PixelInput VSPs1GpuCorner(CornerVertexInput input)
{
    // A channel the source does not replace is computed exactly as VSPs1Gpu computes it. A replaced position is the
    // clip position the source wrote, so a corner it places with a GPU vertex stage's arithmetic lands where that
    // stage put it.
    PixelInput output;
    output.Position = Ps1PacketClipPosition(input.Position);
    output.SurfacePosition = input.Position;
    if ((CornerChannels & PS1_CORNER_CLIP) != 0u)
    {
        output.Position = input.CornerClip;
        output.SurfacePosition = input.CornerSurface;
    }

    output.ClipNear = output.Position.z;
    output.TexCoord = (CornerChannels & PS1_CORNER_TEXCOORD) != 0u ? input.CornerTexCoord : input.TexCoord;
    output.AffineTexCoord = output.TexCoord;
    output.PacketColor = (CornerChannels & PS1_CORNER_COLOR) != 0u ? input.CornerColor : input.PacketColor;
    output.PrimitiveFlags = input.PrimitiveFlags;
    return output;
}

float Ps1ToLinear(float value)
{
    return value <= 0.04045 ? value / 12.92 : pow((value + 0.055) / 1.055, 2.4);
}

// The GPU's 4x4 dither matrix by row (y) and column (x), as NeversoftMultitool's branch table states it; a table so the
// strict compiler sees every path return.
static const float4 Ps1DitherRows[4] =
{
    float4(-4.0, 0.0, -3.0, 1.0),
    float4(2.0, -2.0, 3.0, -1.0),
    float4(-3.0, 1.0, -4.0, 0.0),
    float4(3.0, -1.0, 2.0, -2.0)
};

float Ps1DitherValue(float2 position)
{
    // SV_Position is top-left based.
    uint x = (uint)floor(position.x) & 3u;
    uint y = (uint)floor(position.y) & 3u;
    return Ps1DitherRows[y][x];
}

float3 Ps1Quantize5(float3 display8, float dither)
{
    return clamp(floor((display8 + dither) / 8.0), 0.0, 31.0) / 31.0;
}

float4 Ps1SampleSurface(PixelInput input)
{
    float2 address = (SurfaceFlags & PS1_PERSPECTIVE_TEXELS) != 0u ? input.TexCoord : input.AffineTexCoord;
    float4 texel = (SurfaceFlags & PS1_TEXTURED) != 0u
        ? SourceTexture.Sample(SourceSampler, address) : float4(1.0, 1.0, 1.0, 1.0);
    if ((SurfaceFlags & PS1_MASK) != 0u)
    {
        clip(texel.a - AlphaCutoff);
    }

    // The decoder writes alpha 254 for a CLUT entry whose STP bit is set and 253 for an ordinary entry. An untextured
    // semi-transparent primitive blends everywhere.
    bool marked = (SurfaceFlags & PS1_TEXTURED) == 0u || abs(texel.a * 255.0 - 254.0) < 0.5;
    if ((SurfaceFlags & PS1_SOLID_TEXELS_ONLY) != 0u && marked)
    {
        discard;
    }

    if ((SurfaceFlags & PS1_MARKED_TEXELS_ONLY) != 0u && !marked)
    {
        discard;
    }

    return texel;
}

// O8, the inspection fill (NeversoftMultitool's PSX_INSPECTION_FILL), off unless the application asks for it: the
// packet stream has no lighting normals, so a geometric normal makes the fill respond to the camera while the
// authored shading stays intact. The console does not draw it.
float Ps1InspectionFill(float3 position)
{
    float3 dx = ddx(position);
    float3 dy = ddy(position);
    // The original packet shader fuses the cross product's subtraction into its first multiply.
    float3 normal = mad(dx.yzx, dy.zxy, -(dx.zxy * dy.yzx));
    float3 towardEye = FillView.xyz - position * FillView.w;
    float lengthProduct = dot(normal, normal) * dot(towardEye, towardEye);
    float facing = saturate(abs(dot(normal, towardEye)) * rsqrt(max(lengthProduct, 1e-24)));
    return 0.40 * facing;
}

float4 PSPs1GpuColor(PixelInput input PS1_ORDER_COLOR_ARGS) : SV_Target
{
    PS1_ORDER_COLOR_WRITE
    // O8: taken before any texel is discarded, as NeversoftMultitool takes it; a select, so no gradient is in flow
    // control.
    float fill = (SurfaceFlags & PS1_INSPECTION_FILL) != 0u ? Ps1InspectionFill(input.SurfacePosition) : 0.0;
    float4 texel = Ps1SampleSurface(input);
    float3 packetFull = saturate(input.PacketColor.rgb) * 255.0;
    float3 packet8 = floor(packetFull + 0.0001);
    bool fullColor = (SurfaceFlags & PS1_FULL_COLOR) != 0u;
    float dither = !fullColor && (SurfaceFlags & PS1_DITHER) != 0u ? Ps1DitherValue(input.Position.xy) : 0.0;
    // 248 = 8 * 31. Keep the same white point before the hardware's five-bit cut.
    float3 display;
    if (input.PrimitiveFlags.x >= 0.5)
    {
        float3 texel5 = floor(saturate(texel.rgb) * 31.0 + 0.5);
        float3 modulated8 = floor(texel5 * packet8 / 16.0);
        display = fullColor ? saturate(texel5 * packetFull / 16.0 / 248.0) : Ps1Quantize5(modulated8, dither);
    }
    else
    {
        display = fullColor ? saturate(packetFull / 248.0)
            : Ps1Quantize5(packet8, input.PrimitiveFlags.y >= 0.5 ? dither : 0.0);
    }

    if ((SurfaceFlags & PS1_INSPECTION_FILL) != 0u)
    {
        // O8: fill in proportion to the texel or untextured packet colour; black stays black, highlights keep
        // their headroom, and coverage is untouched.
        float3 surfaceColor = input.PrimitiveFlags.x >= 0.5 ? texel.rgb : packet8 / 255.0;
        float headroom = 1.0 - max(display.r, max(display.g, display.b));
        // The sum stays in [0, 1] (the fill takes at most 0.4 of the headroom); saturate states it for pow.
        display = saturate(display + fill * headroom * surfaceColor);
    }

    // A display target stores and blends display values, as the PS1 frame buffer does; otherwise Shared's sRGB target
    // encodes once.
    float3 target = (SurfaceFlags & PS1_DISPLAY_TARGET) != 0u
        ? display
        : float3(Ps1ToLinear(display.r), Ps1ToLinear(display.g), Ps1ToLinear(display.b));
    // ABR 3 adds a quarter of the front colour. ABR 0 averages through source alpha.
    if ((SurfaceFlags & PS1_QUARTER_FRONT) != 0u)
    {
        target *= 0.25;
    }

    return float4(target, (SurfaceFlags & PS1_HALF_ALPHA) != 0u ? 0.5 : 1.0);
}

uint4 PSPs1GpuInspection(PixelInput input, uint primitiveId : SV_PrimitiveID, bool frontFace : SV_IsFrontFace
    PS1_ORDER_INSPECTION_ARGS) : SV_Target
{
    PS1_ORDER_INSPECTION_WRITE
    Ps1SampleSurface(input);
    if ((InspectionFaces == 1u && !frontFace) || (InspectionFaces == 2u && frontFace))
    {
        discard;
    }

    uint depth = asuint(input.Position.z);
    return uint4(InstanceWord, primitiveId + 1u, depth, PS1_TESTED_DEPTH);
}
