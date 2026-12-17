# Application shaders on the shared Direct3D12 owner

`Direct3D12RenderContext` connects an application `INativeViewportRenderer` to the
existing `Direct3D12Graphics.ForPanel` provider. It adds no window, source owner,
swap chain, rendering clock or independent queue. `NativeViewport` continues to
own scheduling, resize and renderer/surface/graphics retirement.

An adapter acquires the context from the graphics lease supplied to its existing
`Initialize` method. `Prepare` drains prior submitted work and invokes a
synchronous preparation callback with the borrowed native device. Register
application resource owners before allocating into them, including the shared
`ShaderPipelineResources`. Caller root signatures, register spaces, shaders,
pipeline descriptions and pass declarations remain caller policy.

`Render` validates the supplied surface and invokes a synchronous frame callback
with the current command list, color resource, RTV, dimensions, format and exact
`NativeViewportFrame`. Shared transitions its color target to RenderTarget before
the callback and restores its resting state afterward. The callback must leave
that target in RenderTarget state and establish all bindings it consumes. The
ordinary swap-chain RTV is BGRA8 UNorm; the existing scene renderer independently
owns its sRGB and multisample targets. No implicit depth buffer, tone mapping,
material ABI or HDR intermediate is imposed on an application renderer.

The callbacks receive `readonly ref struct` contexts through `in` parameters.
They cannot be stored on an object, captured in an asynchronous callback or held
across an await. Every accessor also verifies the immutable invocation identity,
creating thread and active scope. Device-wide exclusion rejects nested callbacks,
frame submission, resize, capture and retirement through any sibling lease while
a callback runs. The context expires before submission or recovery begins.

Native Vortice wrappers remain borrowed handles, not a sandbox. Do not dispose the
device, command list or current color resource; do not close/reset/submit the
borrowed command list or create a competing queue for these targets. Current
target resources and descriptors expire when the callback ends. A prepared
resource owner may retain the borrowed device only within the enclosing lease's
lifetime; its native preparation must remain inside the preparation callback.
Application-created buffers, heaps, roots and pipelines remain application-owned
and must survive until the host proves retirement.

`RetireAfterFrame` can instead transfer resources used exclusively by this recording
to the existing device's [submission retirement owner](submission-resource-retirement.md).
Successful presentation is insufficient; real completion or definite abandonment
permits release. Transfers are bounded, and failed cleanup remains retryable.

`Enlist` registers a bounded, reference-identity publication participant for this
recording. Its [submission outcome](submission-publication.md) arrives after the
scoped callback expires, before Present on success. It never substitutes for
completion-based resource ownership; native reentry during notification is rejected.

Pre-cancellation and incompatible targets reject before entering a recording.
After a callback or submission failure the context faults permanently. Shared
expires the callback before using the existing fence/device-removal authority to
discard or drain work. Uncertain retirement retains ownership and preserves both
the original failure and the retirement failure. It never replays partial uploads
or treats a failed queue call as proof that resources are safe to release.

The production `SceneRenderer` initializes and records live/offscreen draws through
this same implementation. Its material passes, transmission snapshots, selection,
readback and source/sample identities remain unchanged. Integer inspection keeps
its specialized recording path and is protected by the same device-wide guards.

## Acceptance and boundary

Shared `013e96e` passes the locked Windows Release build with 31 existing warnings
and no changed-file diagnostics. Runtime is `5525228`; subsequent commits correct
the external sample's Windows resource tooling and commit its exact project lock.
The sample directly references the centrally pinned Windows SDK BuildTools package;
the transitive Windows App SDK targets otherwise searched for an installed UAP SDK.
The first two failed builds remain recorded. No dependency versions changed.

The separate sample assembly has no `InternalsVisibleTo` access. Its application
shader uses an `SV_VertexID` triangle and `b7, space2` constant, independent of the
scene material ABI. The actual GPU probe passes **53 checks and four captures**,
including literal pixels, repeated frames, resize, pre-cancellation, cancellation
after drawing, original exception propagation, foreign-device rejection and
device-wide callback exclusion. A deliberately aborted red draw leaves the prior
green capture byte-identical; no presentation or submission fence is published.
A sibling renderer continues successfully. Final graphics lease count is zero.

The affected production scene suites also pass through this adapter: transmission
has **128 checks/26 captures**, and multisample/inspection has **76 checks/17
captures**. Assertions and pixel tolerances are unchanged. All three processes
(22832, 42452, 47988) exit zero and are absent after cleanup. Receipts
`PublicRecordingGalleryBuild03`, `PublicRecordingGpu01`,
`PublicRecordingTransmissionGpu01` and `PublicRecordingMultisampleGpu01` under
`TestOutput/archive-waveform-20260914` retain the exact source and five payload
hashes. Every check uses the unchanged four GiB admission default.

The external probe drives `INativeViewportRenderer` on mounted native panels; it
does not qualify session-managed deferred disposal, physical input, cross-thread
callbacks or device removal. The scoped types prevent ordinary context storage;
the native handles are still borrowed by contract. No application pin or game
renderer was changed, and no complete application BYOS acceptance is claimed.

This makes the stock serialized D3D12 owner usable by an application renderer.
BMT already uses the public viewport with its own graphics provider. Its multiple
frame slots, world streaming, HDR targets and specialized pass policies are not
silently replaced by this adapter. Those donor extractions and actual consumer
adoption remain subsequent parts of the existing program. Submission-scoped resource
retirement from BMT `GpuCommandRecorder12` is integrated at `c960c25`, first used to
release Shared's one-shot texture upload staging after verified completion. It
distinguishes definite aborts from uncertain submission, retains failed releases
for retry, and preserves each backend's queue/fence and frame-slot policy. Resource
cache publication and world-streaming adoption remain subsequent donor work.

The external sample now uses a b7/space2 constant-buffer descriptor table at
`6959576`, replacing its original root constant while retaining the same literal
pixel oracle. Its one-slot heap demonstrates owned descriptor reuse after actual
completion; the recording suite now passes 82 checks/four captures. Production
scene texture and sampler tables use the same allocator. See
[owned descriptor residency](descriptor-residency.md) for current source, results
and the remaining world-cache boundary; the counts above retain the original
recording-adapter checkpoint.
