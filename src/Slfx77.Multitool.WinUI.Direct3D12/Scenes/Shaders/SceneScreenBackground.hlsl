// Shared screen background pass: one consumer RGBA8 image drawn first in every frame, over the whole target and
// behind all geometry. Each target pixel shows exactly one texel, chosen by the integer map of
// ScreenBackgroundSampling.SourceIndex; there is no sampler, no filtering and no derivative.

cbuffer ScreenBackground : register(b0)
{
    // X, Y: image width and height in texels (the texture may be larger). Z, W: target width and height in pixels.
    uint4 Size;
    uint2 Origin;
};

Texture2D<float4> Image : register(t0);

// The scene's oversized full-target triangle (Scene.hlsl VSFullscreen) without its texture coordinate.
float4 VSScreenBackground(uint vertex : SV_VertexID) : SV_POSITION
{
    float2 corner = float2((vertex << 1) & 2, vertex & 2);
    return float4(corner * float2(2.0f, -2.0f) + float2(-1.0f, 1.0f), 0.0f, 1.0f);
}

// Pixel centers sit at .5, so truncation gives the pixel. texel = ((2 pixel + 1) image) / (2 target) per axis, in
// 32-bit unsigned integers: at most 32,767 times 4,096, which stays below 2^27. Every sample of a multisampled pixel
// receives the same value. The sRGB view decodes the consumer's bytes and the sRGB target encodes them back.
float4 PSScreenBackground(float4 position : SV_POSITION) : SV_TARGET
{
    uint2 pixel = uint2(position.xy) - Origin;
    uint2 texel = ((pixel * 2u + 1u) * Size.xy) / (Size.zw * 2u);
    return float4(Image.Load(int3(int2(texel), 0)).rgb, 1.0f);
}
