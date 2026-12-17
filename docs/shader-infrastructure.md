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
are read only during synchronous creation and never rewritten. Applications
retain responsibility for shader/vertex ABI compatibility, route identity and
native capability admission.

Two caches sit beside these owners. Both keep memory only and write nothing to
disk. `ShaderCompiler` keeps the bytecode of successful compilations for the
process: at most 64 MiB, least recently used evicted first, and at most eight
include variants per request key. A key holds the root's canonical name and the
SHA-256 of its UTF-8 text, the entry point, profile, macros in order and flags.
Before every hit the caller's provider loads again each include the kept
compilation read; a different canonical name or text compiles again. Every
answer is a new array, and failures are never kept.
`ShaderCompiler.CacheStatistics` reports compilations, hits and what is kept.

`ShaderPipelineLibrary` belongs to one device and its creating thread. It finds
a root signature again by its exact serialized bytes and node mask, and a
pipeline by its root, the exact bytes of every shader stage and every other
description field, so permutations and devices cannot be conflated. A
`ShaderPipelineResources` opts in by being created with the library and then
borrows what the library returns. A description with a cached pipeline blob, or
whose root signature the library did not create, is never kept. The library
never evicts: it grows with the distinct descriptions created on its device
until the device owner disposes it after GPU retirement, before the device.
Its `Statistics` report kept roots, pipelines, hits and key bytes from any
thread. The default scene pipelines, the screen background pass and the
palette-light route use the device's library, so a later scene adoption on the
same device reuses their roots and pipelines.

Initialization and every native allocation have release actions registered in
advance. Partial failure stays owned. Pre-cancellation allocates nothing;
cancellation after a driver call retains its completed allocation without
publishing the slot. Such a slot cannot be reused. All access is on the creating
thread. The owner borrows the device and does not submit, wait for fences, restore
bindings or infer retirement. The caller must drain recorded/submitted users or
establish device removal before `Dispose`; a failed release retains its handle
and root prerequisite for retry through the existing Core retirement collection.

Capacity is explicitly bounded to 0..65,536 handles; zero creates a root-only owner.
Managed initialization and
storage cost O(capacity); slot access is O(1). Native serialization/driver
compilation and release costs are external and are not cancellable mid-call.
Retirement ordering uses the maintained Core collection, including its sorting
and failed-release retention costs. This is production construction/ownership
reuse, not complete BYOS pass, resource-binding or world-residency integration.

`InitializeSharedRoot(rootOwner)` attaches an independent pipeline family to a
direct signature owner on the same thread and exact borrowed device object.
The child uses the same native root without releasing it independently. Children
cannot act as further root owners. Attachment is O(1) and validates everything
before transferring the dependency. `TryGetPipeline` retrieves a published slot
without duplicating ownership, allowing an adapter to reuse the first half of a
pair if creation of its second pipeline failed.

Parent disposal rejects outstanding children and retains the root for retry.
Already attached families remain usable; new attachments to a closing parent are
rejected. A child releases its dependency only after all its PSOs are released.
The last child neither disposes the parent nor establishes GPU retirement: each
caller must provide retirement proof and explicitly retry parent disposal.
Legacy raw-root borrowers still require their existing external disposal order
until they adopt dependent owners.

At **`20a96ce`**, the locked native build and **19 focused native cases pass**,
including five new shared-root cases. Two independent slot-zero compute families
produce fenced `[137, 148, 159, 170]` readback while an early parent disposal is
rejected. Tests also check independent child release, explicit parent retry,
cancellation, invalid/closing/borrowed parents, managed device-wrapper identity
and foreign-thread attachment. No artificial COM-release failure is injected.
Receipts: `SharedWorldRootBuild01`, `SharedWorldRootTests01`.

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

**BMT mesh cleanup verified:** runtime `89a14105`, records `000f5f61`, unchanged
Shared pin `d455164`. World and standalone materialization retain geometry and
every acquired texture reference through Shared cleanup before publication.
Failed mesh/texture transfers remain retryable; texture slots follow resource
release, and the Oblivion hair-layer reference leak is fixed. Locked portable and
Windows Release pass; 73 focused cases pass without skips, including actual WARP
range-reuse and descriptor-retirement cases. Sixteen source/test paths are in
canonical BMT with its staging preserved. Receipts `BmtMeshCleanup*` and BMT
`docs/shared-mesh-resource-retirement.md` record the source and payloads. This is
the cleanup prerequisite, not the residency-entry/batch/skinner/recording-pin
integration; that follows using the verified prepared-entry APIs. AWE and all
six milestones/TB1-TB6 retain their remaining acceptance work.

**BMT native ownership verified:** runtime `aefaade4`, docs `2c5d2847`, exact
Shared pin `d455164`. Recorder/heap/deferred cleanup use Shared owners; old water
CPU allocator removed. Locked portable/Windows Release and 130 focused cases
pass, with no skips or changed-file diagnostics. Canonical source/staging are
preserved. Separately, prepared residency pins/synchronous publication pass Core
Release and 36 cases at `3b78a36`; no consumer pin bump yet. Actual mesh residency,
physical retirement, draw pins and broader GUI/world gates remain next. See BMT
component records and Shared `docs/resource-cache-publication.md`; all six
milestones/TB1-TB6 remain active.

**BMT fixed reference ownership adopted:** `bfd5c059`, unchanged Shared pin
`d455164`. Mandatory, optional and lazy native states use existing Shared families
and keyed caches; game recipes, aliases and shader admission remain BMT-owned.
Atomic optional publication, grass replacement and retained runtime disposal
are integrated. All 135 affected cases and locked portable/Windows Release
pass. Canonical ten-file component synchronized with staging preserved. See BMT
`docs/shared-fixed-reference-pipeline-adoption.md` and receipts
`BmtFixedPipeline*`. World descriptor/submission/residency, broader lifecycle and
remaining GUI/fidelity gates remain open.

**BMT dynamic reference ownership adopted:** runtime `5f7fb657`, corrected tests
`197ae5bb`, exact Shared pin `d455164`. Three shader routes use the reusable
Shared cache with separate depth-writing families, raw keys and existing game
recipes. Retained disposal and packet transfer preserve retry ownership. All
124 consumer and 36 Shared focused cases pass, including native raster output;
locked portable/Windows Release pass. Canonical component/pin synchronized with
staging preserved. See BMT `docs/shared-reference-pipeline-cache-adoption.md` and
receipts `BmtDynamicPipeline*` / `SharedDynamicPipeline*`. Fixed/optional reference
families, world descriptor/submission/residency and remaining GUI/fidelity gates
remain open.

**BMT water ownership adopted:** source `8d47e6d0`, unchanged Shared pin `20a96ce`.
Eighteen base and six optional modern states use independent dependent-root
families. Independent descriptions repair inherited FO76/Skyrim blend leakage;
game shaders and frame policy remain application-owned. All 120 affected cases,
six native raster captures and three compute readbacks pass; locked portable and
Windows Release pass. Canonical component synchronized with staging preserved.
See BMT `docs/shared-water-pipeline-adoption.md` and receipts `BmtWaterPipeline*`.
Dynamic reference/world descriptor/submission/residency adoption and remaining
GUI, fidelity, lifecycle and release gates stay open.

**BMT sky ownership adopted:** source `c716ac2a`, unchanged Shared pin `20a96ce`.
Three geometry and two billboard states use independent dependent-root families;
the actual portable application factory retains all game shaders/render policy.
All 35 focused cases and seven native captures pass; locked portable/Windows
Release pass. Canonical component files are synchronized with staging preserved.
See BMT `docs/shared-sky-pipeline-adoption.md` and receipts `BmtSkyPipeline*` for
analyzer memory limits and remaining lifetime/GUI evidence. Water, dynamic reference,
descriptor/submission/residency adoption and all six milestones remain open.

**BMT world-root/terrain ownership adopted:** runtime `d75222f8`, corrected test source
`d8cc0f4a`, Shared pin `20a96ce`. Production root and ten terrain pipeline slots
use the shared dependent owner without changing the game ABI or render policy.
All 19 Shared native and 15 BMT cases pass, including twelve production
raster/depth captures. Locked portable/Windows Release pass; canonical component
source and pin are synchronized with staging preserved. See BMT
`docs/shared-world-root-terrain-adoption.md`, receipts `SharedWorldRoot*` /
`BmtWorldRoot*`, and the shared-root lifetime contract. Other world families,
dynamic ownership, descriptor/submission/residency adoption and legacy cleanup
limits remain open.

**BMT sprite ownership adopted:** runtime `228c0d16`, diagnostic correction
`8b38b351`, unchanged Shared pin `9a32aa7`.
Production sprite pipelines/submissions use Shared; NIF async callers preserve one
native owner thread and CPU parallelism. All 61 focused cases and locked
portable/Windows Release builds pass. Canonical sources are synchronized with
staging preserved. See BMT `docs/shared-sprite-pipeline-adoption.md` and receipts
`BmtSpritePipeline*`. World ownership/cache adoption and constructor/outer-owner
failure-retry gaps remain open.

**BMT HDR pipeline ownership adopted — runtime `9be44d0f`, tested source
`73bf2b6f`, unchanged Shared pin `9a32aa7`.** The actual display pass used by live
surfaces and headless targets delegates its root and ten fixed pipelines to
Shared. Game shaders, declarations, render states, HDR/bloom calculations and
caller-owned transitions remain. Individual HDR cleanup retains failed releases
for retry before releasing the shared pipeline family.

All **153 focused cases pass**, no skips. The same native fixture before and
after adoption produces **192 byte-identical display frames** across eight
presets, odd/even dimensions and four-sample targets. Each run also compares 192
abandoned frames with a control sequence, wraps descriptor/history rings and
checks explicit history resets. Locked portable/Windows Release pass with
701/88 warnings. Portable analysis remains incomplete because an analyzer runs out of memory.
Receipts `BmtHdrPipeline*` identify actual old/new runtime and test payloads.
The baseline deliberately compiles only the new tests against the retained
`a02bde1f` runtime; it does not claim the new runtime was already tested.

The three changed files are synchronized into canonical BMT with its unrelated
staging preserved. AWE remains `7b42197` / `7825bd3`. No GUI launch or world-corpus
parity is claimed. Failed-constructor cleanup and outer legacy-owner retry gaps
remain; this increment does not prove fault-injected COM release recovery through
every caller. All checks are terminal; no file claim remains.

**Next at the HDR checkpoint:** finish sprite caller thread ownership, dynamic world pipeline caches,
descriptor/submission/cache adoption, then remaining AWE fidelity and lifecycle
work. All six milestones and TB1-TB6 remain active. No new checkout, backup,
dependency, pin change or publication was made.

**BMT shader-pack adoption completed — runtime `a02bde1f`, test correction and
Windows build `ed27673b`, unchanged Shared pin `9a32aa7`.** BMT's pack adapter now
delegates parsing, validation, fingerprinting and serialization to Shared. Cached
read-only bytecode flows through renderer helpers without a second payload copy.
Game shaders, macro/PCF policy, atomic publication and uncached CLI generation
remain. The existing Shared writer API was sufficient; no new API was retained.

All **184 focused cases pass**, no skips. Locked portable/Windows Release pass
with 701/88 warnings and no changed-file diagnostics. One portable ILLink
analyzer still runs out of memory; Windows has no analyzer crashes. Both retain
isolated compilation and four GiB admission with an explicit eight GiB compiler
heap cap. The only test repair updates the nullable-buffer source spelling; its
test-only rebuild reuses unchanged runtime source. Fresh Windows compilation of
all **124 permutations** produces the same 1,512,361-byte pack and SHA-256 as the
previous verified compiler-adoption payload. Receipts `BmtSharedPack*` identify
the actual source, pin and built assemblies, including the initial failed test
and deliberately stopped redundant application rebuild.

All 24 changed source/test files and the assertion correction are synchronized
to canonical BMT without changing its unrelated staging. Canonical main's older
ref is not a claim of full-checkout equivalence. AWE stays `7b42197` / `7825bd3`.
No GUI was launched; actual world fidelity and other consumer/quality/release
gates remain open. See BMT `docs/shared-shader-compiler-adoption.md` for the consumer record.

**Next:** adopt the remaining BMT programmable pipeline/resource owners, then
continue AWE fidelity, browser retirement and lifecycle work. All six milestones
and TB1-TB6 remain active. No new checkout, backup or publication was made.

BMT's flat source adapter, game macro/cache policy, exact inventory and atomic
publication remain application responsibilities. Shared owns native compilation,
include/blob lifetimes and the format-1 codec. Its `ReadOnlyMemory<byte>` lookup
now reaches BMT's cache and native pipeline descriptions without cloning payloads.
The array-returning compiler remains deliberate for pack generation; since the
process bytecode cache was added, a repeated identical request in one process
returns the kept bytes instead of compiling again.
Both applications' exact shader ABI, source override, error context and ownership
rules remain required for subsequent renderer adoption.

[Provenance and third-party notices](../src/Slfx77.Multitool.WinUI.Direct3D12.Shaders/NOTICE.md)
identify the exact donor files and narrowly scoped 0BSD disposition.
