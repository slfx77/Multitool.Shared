# Shader infrastructure provenance

`ShaderCompiler`, `ShaderIncludeResolver` and `ShaderBytecodePack` extract the
owned compiler/include and binary-pack machinery from BethesdaMultitool's
`Core/Formats/Nif/Rendering/Gpu/D3D12` directory at `abc0c6ac`:

| Donor file | SHA-256 of the inspected checkout bytes |
| --- | --- |
| `GpuShaderCompiler12.cs` | `a471b71f6aea84ddc97d0c115ca503f9ad9c8bef8065d9c45f05ba79d9dcf59c` |
| `EmbeddedShaderInclude.cs` | `cc74b5703cc944ec368c2e4240e09c38ae7fc787f2d9724320846ef3675e5e5d` |
| `GpuShaderBytecodePack12.cs` | `83a9fc1ff792ccdbcafaac4123dfba8ead0575c9f1edbeaea12f18cff250612a` |

These three helpers are owned application code; their reviewed implementations
and history identify no imported algorithm implementation. The owner's approved
relicensing instruction applies the root 0BSD license to this extracted scope.
No recovered game shader, shader decompiler, game asset or application renderer
is included. This does not relicense unresolved Bethesda scopes.

Shared replaces resource discovery and application logging with caller-supplied
source resolution. It retains one COM include callback per compilation,
unconditional permission for unbounded descriptors in the donor's default flags,
native blob cleanup, and the exact BMTDXBC1 format and fingerprint domain.
Application shader selection, permutations, compile caches, atomic publication
and invalid-pack/source fallback decisions remain adapter responsibilities for
this increment. Default scene compilation uses its previous explicit flags.

Root text uses explicit UTF-8 bytes and a byte count, preserving Shared's previous
scene compiler behavior and avoiding the donor's locale-sensitive ANSI string
overload. Compiler contract revision 2 includes `SourceEncoding=UTF8`, so an
adapter using the new contract must regenerate its shipped pack. The format-1
codec remains byte-compatible with existing packs when given their original
expected fingerprint; changing compilation policy does not change that format.

Vortice.D3DCompiler 3.8.3 and its Vortice/SharpGen dependencies remain separately
licensed under their accompanying MIT notices. Those package implementations
are dependencies, not relicensed source. Compilation uses Windows D3DCompiler;
pack handling does not invoke Windows or a graphics device.

## Programmable pipeline ownership

`ShaderPipelineResources` extracts the existing owned Shared scene root/PSO
ownership mechanics into a caller-defined layout and pipeline API. It reuses
Core's `RetiredResourceDisposal`; game shader policy and ABI are not imported.
The declaration surface was checked against these owned BMT donor files at
`8108af4121f06f3d5e786e37e5ebda46fa3b1c5b`:

| Donor file | SHA-256 of inspected checkout bytes |
| --- | --- |
| `GpuRootSignature12.cs` | `4302d1bd05503ace4b70c11ab4b7f782536ab02254e284119f48dd19bdb55c00` |
| `D3D12/ReferencePipelineFactory12.cs` | `b6c3f8deca48bf84c3252e9b47fcbd91bb21e99944a8cd2618e1b9b596695dd3` |

The new owned implementation is covered by root 0BSD. No recovered game HLSL,
third-party parser or unresolved BMT implementation is relicensed by this
extraction. Vortice.Direct3D12 3.8.2 and its transitive Vortice/SharpGen packages
retain the existing accompanying MIT notices. Pipeline execution requires
Windows and a supported D3D12 device; portable pack operations remain portable.

## Declared pass execution

The owned `ShaderPass*` implementation applies the resource and submission
discipline inspected in BMT `8108af41`; it does not copy game shader algorithms.
The scope uses the owner's approved root 0BSD terms and retains the same imported
Vortice/SharpGen MIT obligations. Inspected donor bytes:

| File under BMT `Core/Formats/Nif/Rendering` | SHA-256 |
| --- | --- |
| `D3D12/WaterRenderer12.cs` | `26bfb97aa953e79915f4be2447d49374a242bd6a17f551f7b58afb67d1ef40d8` |
| `Gpu/D3D12/GpuTonemapPass12.cs` | `88b902a75e2da3cf0979293f2bbdf34bb863b3293314f0197b8ba8a04676a686` |
| `Gpu/D3D12/GpuSwapChainSurface12.cs` | `25a9109d5fe2590ad0eab6e5d8b6afbcb37bbf5afdcad05846adbb9503431587` |
| `Gpu/D3D12/GpuCommandRecorder12.cs` | `55e34fb64972ab17c945642ebd2746848b4dc3b2fb478816e3faf71997337978` |

## Descriptor range ownership

`ShaderDescriptorHeap` and `ShaderDescriptorRange`, with Core's portable range
pool, implement the owned descriptor allocation and reuse responsibility observed
in BMT `8108af41`. They replace bare slot returns with exact range ownership and
use the existing completion-based retirement contract. Inspected donor bytes:

| File under BMT `Core/Formats/Nif/Rendering/Gpu/D3D12` | SHA-256 |
| --- | --- |
| `GpuDescriptorHeapAllocator12.cs` | `a33ffefdbe92e5cc24e6a7e93347d2dca331cdfb37c7c599fc5b0ae4482cb415` |
| `GpuPersistentDescriptorAllocator12.cs` | `d828b677234348b9aa881d4d3161f6c3baa47f02bf53ace48300b432622b74be` |

This new owned implementation uses root 0BSD. It imports no recovered game code
or third-party allocator. Existing Vortice/SharpGen dependencies retain their
accompanying MIT terms; no dependency version or broader BMT license changes.

## Committed buffer blocks

`NativeBufferBlocks` and `NativeBufferBlock` extract owned native buffer creation,
mapping and physical-accounting code from BMT runtime `a4fd3803`. The inspected
committed bytes under `Core/Formats/Nif/Rendering/Gpu/D3D12` are:

| Donor file | SHA-256 |
| --- | --- |
| `GpuGeometryArena12.cs` | `1029dd0ddd13b1c9f7c5d2b415e27a4c95f5aac249d14c506b652a8a73da65d5` |
| `GpuGeometryBlock12.cs` | `2b1c55135c118764d10b87a7ebbf152826e96f04d3e0c0b63ee24eca669ba7e6` |

This owned extraction uses root 0BSD under the owner's existing instruction.
It uses the existing Shared residency implementation, imports no game code or
third-party allocator, and preserves the Vortice/SharpGen MIT notices. World
eviction policy, source interpretation and GPU-retirement proof stay in adapters.

## Two-frame command recording

`NativeFrameRecorder`, its fence waiter and conditional lifetime helper extract
owned BMT command recording from `3f38003d`. The inspected committed bytes under
`Core/Formats/Nif/Rendering/Gpu/D3D12` are:

| Donor file | SHA-256 |
| --- | --- |
| `GpuCommandRecorder12.cs` | `e90958bd73c2f73c081e826c5b1d6d8a65ae86bf050f897072f203fd86db87d3` |
| `GpuConditionalSubmissionLifetime12.cs` | `08ac11b54ae887661457c52daa8e10691c615a43d2b25f69db03fdcd001b4db8` |

| `D3D12FenceWaiter.cs` | `3e8c8fee629487cd1a856211bb397a39e69afb921b50d25a5f04575187bec669` |

This extraction uses root 0BSD under the owner's existing instruction. It retains
two allocator/fence slots, exact submission classification and completion-based
resource retirement. Swap chains, frame clocks, world policy and game shaders
remain in their adapters. No third-party implementation is copied; the existing
Vortice/SharpGen dependency notices and versions remain unchanged.
