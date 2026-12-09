# PS1 GPU programs

Scope: the Core files whose names begin `ScenePs1Gpu` (`ScenePs1GpuProgram.cs`, `ScenePs1GpuBlendRate.cs`,
`ScenePs1GpuTexelClass.cs`, `ScenePs1GpuValidation.cs`) and the `Ps1Gpu` member of `SceneMaterialSource`. They let a
material declare how the PlayStation GPU drew its packets: packet colour in screen space, affine texel addresses,
texel classes carried in alpha (0, 253, 254), the four ABR blend equations, 5-bit quantizing with the 4x4 dither
matrix and a display-encoded target.

Ported from owned NeversoftMultitool code under 0BSD: `App/Rendering/PsxV3StaticShader.cs` and
`Core/Formats/Mesh/Conversion/PsxPacketBlend.cs` (the alpha codes and the blend groups). The arithmetic those files
state is the console's documented rasterizer behaviour as NMT reproduces it; no game program, table or texture is part
of this scope. Ownership of the console's design is not claimed. This notice adds no license term and changes none.
