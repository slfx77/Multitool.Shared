# Shared shader compilation and bytecode packs

The optional `Slfx77.Multitool.WinUI.Direct3D12.Shaders` project extracts BMT's
compiler/include ownership and BMTDXBC1 pack codec. It targets net10.0 without
WinUI or application dependencies. The pipeline owner reuses Core's retirement
collection; Core has no graphics dependency. Runtime HLSL compilation requires Windows;
pack serialization and fingerprinting do not invoke Windows or a graphics device.
Caller-provided HLSL is not a complete programmable renderer: command bindings,
render passes, streaming and game extensions remain outstanding. The explicit
pipeline-construction boundary is described below.

`ShaderCompiler` accepts caller-owned source providers and explicit macros/flags.
Each compilation owns its include callback, streams and native blobs. Providers
return canonical names for nested include resolution and remain caller-owned.
Cancellation is observed around native compilation; it cannot interrupt FXC.
The current fixed scene renderer delegates compilation with its existing flags.

## Caller-defined native pipelines

`ShaderPipelineResources` owns a caller-supplied root signature and a fixed
capacity of graphics/compute pipeline slots. It takes the complete pinned
Vortice descriptions: register spaces, descriptor ranges and flags, static
samplers, shader stages, vertex input layout, topology, blend/raster/depth state,
target formats and sample configuration. It imposes no scene constants or
vertex format. Depth-only graphics may omit the pixel shader and color targets;
compute uses its own description. This shape follows BMT's actual reference,
terrain, shadow and water requirements at `8108af41`.

The existing default `ScenePipelineResources` now supplies its same descriptions
to this owner for all 64 ordinary variants, selection, downsampling and eight
lazy inspection variants. Its material policies remain in the scene adapter.
No shader source, input layout, sample behavior or pass ordering changes here.

Callers retain the owner before `Initialize`, supply its exact `RootSignature`
object in each pipeline description, and choose unique bounded slots. Returned
root/PSO handles are borrowed; never dispose aliases independently. Descriptions
and bytecode are borrowed only during synchronous creation, not cached or
rewritten. Applications retain responsibility for shader/vertex ABI compatibility,
route identity and native capability admission. There is no mutable-description
cache that could conflate shader permutations or devices.

Initialization and every native allocation have release actions registered in
advance. Partial failure stays owned. Pre-cancellation allocates nothing;
cancellation after a driver call retains its completed allocation without
publishing the slot. Such a slot cannot be reused. All access is on the creating
thread. The owner borrows the device and does not submit, wait for fences, restore
bindings or infer retirement. The caller must drain recorded/submitted users or
establish device removal before `Dispose`; a failed release retains its handle
and root prerequisite for retry through the existing Core retirement collection.

Capacity is explicitly bounded to 1..65,536 handles. Managed initialization and
storage cost O(capacity); slot access is O(1). Native serialization/driver
compilation and release costs are external and are not cancellable mid-call.
Retirement ordering uses the maintained Core collection, including its sorting
and failed-release retention costs. This is production construction/ownership
reuse, not complete BYOS pass, resource-binding or world-residency integration.

At **`67ca4fe`**, locked native Release and **55 focused cases pass, no skips**.
Fourteen new cases cover custom b7/space2 graphics, depth-only/no-pixel-stage
creation, real u3/space5 compute dispatch with fenced `[37, 48, 59, 70]` readback,
invalid roots/slots, early cancellation, thread access and disposal. Driver
failure leaves an unpublished slot reusable when no native handle was created.
The first 50/55 run exposed a fixture error: Vortice's `BlendDescription.Opaque`
enables One/Zero blending, which is invalid for R32_UInt. The correction explicitly
disables blending; target format, shaders, custom root and assertions remain.
Production code did not change for that repair. Native builds retain 26 existing
warnings with no changed-file diagnostics.

The Windows gallery build at `c033f70` passes with five existing warnings. Its
actual default renderer passes **76 GPU/lifecycle checks and 17 captures** through
the shared pipeline owner, with zero retained leases and normal process exit
(PID37024 absent). `67ca4fe` changes only the above test fixture. Receipts are
`ProgrammablePipelineNativeBuild01/02`, `NativeTests01/02`, `GalleryBuild01` and
`Gpu01` under `TestOutput/archive-waveform-20260914`; four payload hashes identify
the GUI/runtime checked. Restores and all checks used the unchanged four GiB
admission default. Solution/gallery locks retain the existing D3D12 3.8.2 and
explicit DXGI 3.8.3 versions rather than allowing a transitive 3.8.2 DXGI copy.

BMT can adopt **`67ca4fe`** deliberately. Its adapter supplies its existing root
description and exact graphics/compute descriptors, assigns bounded unique slots,
and retains per-route shader/cache identities and native creation diagnostics.
Do not dispose borrowed PSO aliases separately; retain the complete owner through
the existing BMT fence/device-removal proof. No BMT source or pin changed here.
Pass dependency ordering, heap/root restoration, resource transitions, world
streaming and BMT rendered parity remain required; this synthetic/default-renderer
evidence does not establish them. Native release-exception injection and late
cancellation during an uninterruptible driver call remain unforced cases.

Root and include text use UTF-8. The compiler contract is revision 2 and includes
that encoding policy; existing ASCII donor shaders have not been shown to fail.
The pack format and original fingerprint domain remain byte-compatible. A pack
compiled under the former ANSI contract must be regenerated when a consumer
adopts the new contract.

## Evidence and remaining integration

The next increment adds [declared pass execution](shader-pass-execution.md) and
adopts it in the production opaque snapshot path. Its validation and remaining
native-host/BMT integration boundary are recorded separately from the verified
pipeline-construction evidence above.

At `dcb7bad`, the locked portable Release build and 33 focused tests pass without
skips. Checks include real FXC compilation, nested canonical includes, macros,
unbounded descriptors, overlapping callbacks, error recovery, cancellation,
UTF-8 text, frozen format-1 bytes, corruption, truncation and short-read streams.
The first run passed 31 cases and exposed two fixture failures: deriving a
nonseekable stream from MemoryStream broke its capacity-growth implementation.
The replacement delegates to an owned stream; original assertions are retained.
Final build diagnostics: 26 existing warnings, no changed-file diagnostics.

`da1845e` commits solution locks; `8483ad1` commits the gallery's project-reference
lock. Receipts are in `TestOutput/archive-waveform-20260914/ShaderFoundation*`:
Restore03, NativeBuild02, NativeTests02 and GalleryRestore01 pass. GalleryBuild01
times out at the default 4 GiB admission gate before compilation. At `77e1f8a`,
GalleryBuild02 passes locked Windows Release with five existing gallery warnings
and zero errors. Gpu01 runs the actual default renderer through the extracted
compiler: 76 assertions and 17 GPU captures pass, including resize, color/alpha
resolve and complete resource retirement. Four built-payload hashes include the
new shader assembly; the probe exits zero with no retained graphics owners.
All checks retain the 4 GiB admission default. Linux execution, BMT adoption and
release acceptance remain pending. Synthetic DXBC pack fixtures and the default
renderer are not evidence that BMT's real shader inventory compiles. No application
pin has changed for this increment.

## BMT adoption boundary

**Compiler/include adoption, September 29:** BMT runtime `f38eb5cd`, built source
`f4ce8fac`, pins Shared `9a32aa7`. Its actual `GpuShaderCompiler12.CompileSource`
and compiler fingerprint delegate here; a flat embedded-source provider replaces
the local COM include implementation. Game policy, stable cached arrays, PCF
proof, counters and macro-bearing diagnostics remain with BMT. Both locked builds
pass and all 65 focused cases pass without skips, including the real shader
inventory. The Windows target rejects the old compiler fingerprint and writes
all 124 permutations through Shared. Its 114 warnings contain no changed-file
finding or analyzer crash. The portable build's 729 warnings include three
analyzer out-of-memory failures, so portable analysis remains incomplete.
Windows verification uses an explicit 8 GiB compiler heap cap while retaining
isolated compilation and four GiB admission. Actual payload and notice hashes are
in `BmtSharedCompilerGuiBuild01`; other receipts share the `BmtSharedCompiler`
prefix. BMT's `docs/shared-shader-compiler-adoption.md` records the canonical
checkout synchronization and remaining bounds. Pack serialization, richer
renderer adoption and world fidelity remain open.

The following contract also governs subsequent consumers. Use an unconditional
portable project reference with the same framework/runtime property isolation as
BMT's other net10.0 Shared references.

- Delegate `GpuShaderCompiler12.CompileSource` native work to Shared compilation.
  Preserve successful compile counters, timing, logging and macro-bearing failure
  context. Keep game macro selection and existing cache/trace behavior.
- Use an `IShaderSourceProvider` adapter retaining
  BMT's flat, case-insensitive manifest lookup and include filename interpretation.
- Keep BMT's pack filename, inventory discovery and atomic publication. Delegate
  binary validation/serialization and fingerprinting to `ShaderBytecodePack`;
  derive the compiler fingerprint from `ShaderCompiler.GetCompilerContract()`.
- Resolve bytecode ownership explicitly: Shared returns `ReadOnlyMemory<byte>`,
  while BMT's cache/trace currently use arrays. Copying on first cache admission
  preserves array identity but retains duplicate storage while the pack lives.
  Do not silently introduce that residency cost during adoption.
- Update the old literal-flag source assertion to account for Shared ownership;
  retain the prohibition on source-text flag heuristics and duplicate native calls.
  Run BMT's real permutation compilation with `RUN_SHADER_COMPILE_TESTS=1`, its
  existing pack/PCF/CLI checks, regeneration and sidecar distribution checks.

[Provenance and third-party notices](../src/Slfx77.Multitool.WinUI.Direct3D12.Shaders/NOTICE.md)
identify the exact donor files and the narrowly scoped 0BSD disposition.
