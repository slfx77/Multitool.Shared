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

Implementation is in progress; no compilation or runtime acceptance is claimed
yet. An external sample assembly without `InternalsVisibleTo` exercises a custom
shader ABI through this public API, while a gallery probe observes actual pixels,
abort behavior, sibling reuse and retirement. Existing scene GPU probes must pass
after the production adoption.

This makes the stock serialized D3D12 owner usable by an application renderer.
BMT already uses the public viewport with its own graphics provider. Its multiple
frame slots, world streaming, HDR targets and specialized pass policies are not
silently replaced by this adapter. Those donor extractions and actual consumer
adoption remain subsequent parts of the existing program.
