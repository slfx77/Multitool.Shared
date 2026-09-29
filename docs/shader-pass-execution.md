# Declared native passes

`ShaderPassPlan` and `ShaderPassBindings` extend the existing optional net10
`Slfx77.Multitool.WinUI.Direct3D12.Shaders` project. They record on the caller's
existing direct command list and do not introduce another device, queue, frame
clock, source owner or presentation loop.

The donor is BMT `8108af41`: water compute updates individual mip states;
opaque snapshots unbind targets before copies; tonemap changes heaps and roots;
the command recorder distinguishes discarded recordings from uncertain submissions.
Game shaders, water rules, HDR/tonemap policy and prior-frame shadow history remain
application adapters.

## Contract

1. Declare exact native subresources with their actual baseline states, then
   declare passes in execution order. Dependencies must name earlier passes.
   Compilation snapshots the declarations, rejects duplicates and incompatible
   read/write states, and never reorders caller history.
2. Bind distinct borrowed physical resources. Native IUnknown identity detects
   duplicate COM wrappers; device identity and actual mip/array/plane counts
   reject foreign or out-of-range bindings. Creation flags and dimensions reject
   invalid render/depth/UAV, shader-read, buffer-only and resolve uses. A 3D
   texture's depth is not an array. Fixed upload/readback heap states, format/view
   compatibility, shader ABI and native feature admission remain caller duties.
3. Record on the same thread. Each pass receives its entry transitions with OM
   targets unbound. The callback binds its full inputs and may use arbitrary
   caller-created graphics/compute pipelines. It does not issue its own
   transitions, submit, close, reset or dispose borrowed native objects.
4. Success restores each subresource's baseline state and calls a required host
   binding callback. D3D12 has no general previous-state query: the callback
   explicitly restores heaps before roots, root arguments, pipeline, IA, OM,
   viewport/scissor and applicable dynamic state before a subsequent consumer.
   State that every following draw supplies can be deferred to that draw.
5. A thrown callback or cancellation stops the sequence. The entire unsubmitted
   command list is invalid and must be discarded, including any earlier frame
   commands. The callback is not run as speculative rollback. CPU history must
   follow the enclosing owner's actual submission/abort result. Submission
   uncertainty still requires retained resources and fence/device-removal proof.

UAV users in an unchanged UAV state receive conservative whole-resource ordering;
ordinary transitions cover changed states. Final UAV baselines receive ordering
before returning to the caller. Mixed mip states are tracked separately.
Aliasing heaps, split barriers, automatic promotion/decay, cross-queue ownership
and ray-tracing states are outside this version's contract. Native resources,
descriptors and pipelines remain borrowed through the caller's GPU retirement.

## Default renderer adoption

`SceneOpaqueSnapshot` now compiles its copy and mip sequence once per admitted
allocation, using exact source/mip states. It reuses at most two native binding
sets for alternating swap-chain targets. Every mip binds the filter pipeline and
its previous-level view. `SceneRenderer.RestoreSceneBindings` restores heaps,
root, full snapshot view, topology, targets and viewport/scissor; each following
draw supplies its own PSO, constants, material descriptors and vertex/index views.
The existing failure path faults the renderer and retires/discards the recording.
Visible views and offscreen capture use this implementation.

Plans admit at most 65,536 subresource declarations and passes and 1,048,576
combined uses/dependencies. With R declarations, P passes and U uses/dependencies,
construction uses expected O(R + P + U) time and space (hash operations assumed
amortized O(1)). Binding uses O(R + P + U + B) time and O(B) storage for B physical
resources. Recording uses O(P + transitions + B) managed work and no per-pass
managed allocation; native COM queries, barriers, callbacks and GPU work are
external costs. These bounds are component documentation, not completion of the
program's source-hashed callable inventory.

## Acceptance

The sample-preserving repair in `d5cc13b` closes the measured transmission edge
failure below. [Current transmission evidence](native-surface-transmission.md)
records 128 passing checks/26 captures, plus the existing 76-check multisample
suite. The copy pass now declares both resolved and original-sample resources;
budget refusal occurs before submission and exact combined admission succeeds.
The following `67b03cb` results remain historical evidence of discovery.

At `67b03cb`, locked native Release and Windows gallery builds pass, retaining
26 and five existing warnings with no changed-file diagnostics. **44 focused
cases pass, no skips**: 30 new pass cases plus 14 existing pipeline cases. Actual
GPU compute yields `[126,130,134,138]`; two native mip copies retain their exact
bytes across repeated recording. Native alias/device/flag/lifetime rejection,
frozen declarations and abort behavior are exercised.

The existing multisample GPU probe passes **76 checks and 17 captures**, with
normal exit and zero retained leases. The broader transmission probe produces
24 captures and **111/113 checks**: one pixel comparison and its aggregate
assertion fail. At (128,112) in the 257-by-129 scene, clear IOR-one glass produces
RGB (165,0,207), compared with the separately rendered opaque background's
(188,0,188). Alpha agrees. Roughness, direct pixel patches, public capture and
all source/graphics retirement checks pass. The failure remains an open gate;
no assertion, tolerance or source scene was weakened.

Source comparison with `c2feab5` shows unchanged probe, shader and frame-target
code. The probe became explicitly four-sample in `14ad606`. At the failing edge,
three covered samples receive resolved purple while one original blue sample
remains: linear RGB (3/8,0,5/8) explains the measured bytes. This identifies the
earlier resolved-snapshot approximation; no separate earlier payload was rebuilt
or claimed as fresh baseline evidence. The next correction needs a bounded
multisample opaque copy and sample-matched sharp transmission, preserving resolved
mips for roughness. Dual-source blending against the current destination would
change the existing fixed-snapshot behavior for overlapping sheets, so it is not
a general substitute. Account for budgets, descriptor/root bindings, capture,
shader variants and retirement, then rerun the unchanged failing check.

Receipts under `TestOutput/archive-waveform-20260914` are `DeclaredPassNativeBuild01`,
`DeclaredPassNativeTests01`, `DeclaredPassGalleryBuild01`,
`DeclaredPassTransmissionGpu01` and `DeclaredPassMultisampleGpu01`. The two GPU
runs record four actual payload hashes, zero remaining leases and terminal
process exits (transmission PID40616 exits 1; multisample PID24756 exits 0).
All checks used the unchanged four GiB admission default. No consumer pin or BMT
production path changed. Public access to the Shared native host, world
residency/streaming, BMT pass adoption and broader application/platform acceptance
remain outstanding. More precisely, the public NativeViewport host and provider/
renderer contracts already exist and BMT adopts them with its own graphics
provider. The next missing seam is a guarded recording adapter to Shared's stock
Direct3D12 device/surface/fence owners; applications cannot currently use those
internal resources from an external renderer. Keep the existing host, scheduling
and source owner, and prove access without relying on ControlGallery friendship.
