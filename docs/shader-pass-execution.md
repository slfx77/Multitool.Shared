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

Implementation is awaiting focused native tests and the actual default-renderer
GPU probe. No consumer pin or BMT production path has been changed. Public access
to the Shared native host, world residency/streaming, BMT pass adoption and broader
application/platform acceptance remain outstanding.
