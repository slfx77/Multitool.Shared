# Shared shader compilation and bytecode packs

The optional `Slfx77.Multitool.WinUI.Direct3D12.Shaders` project extracts BMT's
compiler/include ownership and BMTDXBC1 pack codec. It targets net10.0 without
WinUI, Core or application dependencies. Runtime HLSL compilation requires Windows;
pack serialization and fingerprinting do not invoke Windows or a graphics device.
Caller-provided HLSL is not a complete programmable renderer: pipeline layout,
resource bindings, render passes, streaming and game extensions remain outstanding.

`ShaderCompiler` accepts caller-owned source providers and explicit macros/flags.
Each compilation owns its include callback, streams and native blobs. Providers
return canonical names for nested include resolution and remain caller-owned.
Cancellation is observed around native compilation; it cannot interrupt FXC.
The current fixed scene renderer delegates compilation with its existing flags.

Root and include text use UTF-8. The compiler contract is revision 2 and includes
that encoding policy; existing ASCII donor shaders have not been shown to fail.
The pack format and original fingerprint domain remain byte-compatible. A pack
compiled under the former ANSI contract must be regenerated when a consumer
adopts the new contract.

## Evidence and remaining integration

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

The application owner retains BMT's checkout and pin. Shared `77e1f8a` is ready
for its deliberate adoption. Use an unconditional portable project reference with the same
framework/runtime property isolation as BMT's other net10.0 Shared references.

- Replace `GpuShaderCompiler12.CompileSource` native work with Shared compilation.
  Preserve successful compile counters, timing, logging and macro-bearing failure
  context. Keep game macro selection and existing cache/trace behavior.
- Replace `EmbeddedShaderInclude` with an `IShaderSourceProvider` adapter retaining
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
