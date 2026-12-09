# PS1 GPU programs and ordering

Scope: the Core files whose names begin `ScenePs1Gpu` (`ScenePs1GpuProgram.cs`, `ScenePs1GpuBlendRate.cs`,
`ScenePs1GpuTexelClass.cs`, `ScenePs1GpuValidation.cs`) or `ScenePs1Ordering` (`ScenePs1Ordering.cs`,
`ScenePs1OrderingRule.cs`, `ScenePs1OrderingCornerDepth.cs`, `ScenePs1OrderingNegativeDepth.cs`), the `Ps1Gpu` member
of `SceneMaterialSource` and the `Ps1Ordering` member of `ScenePrimitive`; and in WinUI.Direct3D12 `Scenes/` the
files whose names begin `ScenePs1Gpu` (the route, its factory, plan, pipelines, constants, draw step and ordering
records) with `Scenes/Shaders/ScenePs1Gpu.hlsl`, embedded in that library and served from the neutral shader pack. They let a material declare how the
PlayStation GPU drew its packets: packet colour in screen space, affine texel addresses, texel classes carried in alpha
(0, 253, 254), the four ABR blend equations, 5-bit quantizing with the 4x4 dither matrix and a display-encoded target;
and they let a primitive carry the ordering-table inputs of its triangles (corners, bias, submission rank) under its
build's key rule (farthest corner, entry shift, table size, negative-depth rule, the sky's depth), with the viewer's
far entries behind the table; and the route draws them as the console did.

Ported from owned NeversoftMultitool code under 0BSD: `App/Rendering/PsxV3StaticShader.cs`,
`App/Rendering/PsxV6StaticSceneRoute.cs`, `App/Rendering/PsxOrderingDraw.cs`,
`Core/Formats/Mesh/Conversion/PsxPacketBlend.cs` (the alpha codes and the blend groups),
`Core/Formats/Mesh/Conversion/PsxSceneOrdering.cs` and `Core/Formats/Mesh/Psx/PsxOrderingTable.cs` (the key, the far
entries and the table rule). The arithmetic those files state is the console's documented rasterizer and ordering-table
behaviour as NMT reproduces it from its reading of the games' executables; no game program, table or texture is part of
this scope. Ownership of the console's design is not claimed. This notice adds no license term and changes none.
