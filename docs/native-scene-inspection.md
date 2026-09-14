# Native posed-triangle inspection

The optional `NativeSceneView` inspection bridge uses the existing portable
`SceneTriangleInspectionProvider` and `InspectionSelection`. It queries the
already complete, actually presented pose on the owning UI thread. It adds no
renderer, pose evaluator, sampling clock, GPU readback, source lease or worker.
This document describes the bounded source contract; composed source review,
build and actual native inspection acceptance remain pending.

## Explicit opt-in and public observations

The view surface is:

```csharp
void ConfigureInspection(SceneTriangleInspectionLimits limits, int historyCapacity);
NativeSceneInspectionSnapshot Inspection { get; }
bool TryInspect(NativeSceneCameraClickEventArgs click,
    InspectionTriangleFaces faces, InspectionMissBehavior missBehavior,
    CancellationToken cancellationToken = default);
bool BackInspection();
void ClearInspection();
```

Configuration is once per view, with explicit immutable provider limits and a
nonnegative history capacity. The application connects an actual
`NativeSceneCameraInput.ClickRequested` event to `TryInspect`; configuration
does not install an automatic input subscription or infer a face/miss policy.
Only the concrete sealed provider runs within the borrowed-pose operation.
Arbitrary provider callbacks are not accepted by this bridge.

Provider preparation is lazy on the first admissible query for the exact
prepared source. The caller's limits remain unchanged, including
`MaximumResults == 0`. Only the internal selection materialization bound uses
`Math.Max(1, limits.MaximumResults)` because Core selection requires a positive
bound. The provider still rejects any hit exceeding its own zero result budget;
an empty batch remains possible. No truncation or widened provider limit follows.

`Inspection` returns a `NativeSceneInspectionSnapshot` containing the stable
domain, selected target, original selected node index, optional current scalar
result and history count. The original node comes from the provider's exact
domain mapping; occurrence, mesh index and display name are not substitutes.
Before lazy preparation or after unbinding, no provider domain exists. A
snapshot owns no expiring pose memory, source lease, surface or mutable selection
controller. Its immutable domain may retain the source document. Saved records
are observations, not current admission or lifetime protection.

The existing queued `StateChanged` notification reports completed state changes.
Inspection getters and commands also refresh validity synchronously; a queued
notification is not the only invalidation mechanism. Back and Clear alter
selection/query evidence without sampling, changing camera or modifying playback.

## Owner and actual-frame admission

Public camera/source/revision values alone do not authorize an inspection.
Two real views can share a document and have the same numeric request and local
pose versions. The actual classified click packet also carries internal opaque
controller and current-input-context identities, its original input binding and
camera-command values, and a checked monotonic click ordinal minted by its
owning controller. The metadata owns no request, prepared source or GPU object.
No public arbitrary-snapshot-to-authorized-click factory is provided.

Release authority is captured before native capture cleanup and checked again
before each click subscriber. An ending-request identity also blocks reentrant
inspection getters from rebinding that source before request disposal marks it
retiring.

Foreign, superseded, revoked or consumed packets reject before provider
preparation or pose access. Input rebind/clear/disposal/replacement and lifecycle
changes revoke the prior click context even when final geometry is equal. The
newest issued click supersedes older unconsumed packets. A successful application,
including an accepted empty batch, consumes its packet; repeating it cannot
cycle again. A later actual stationary release has a new ordinal and can query
and cycle through fresh results.

The controller must be configured, on its owning UI thread and outside any
render/native operation. The current source must be adopted, uncanceled and not
retiring/disposed, with the live mounted, active, initialized, ready surface and
no pending native cleanup. Inspection does not require an animation clip or
playing state. It rejects source cancellation before a queued clear callback
has run, and rejects retiring prepared sources before accessing their samples.

The packet must match the actual current `Presented` observation: exact
request/document/scene, positive complete sample revision equal to the
acknowledged presented revision, actual retained presented-camera reference and
current presentation generation. Generation zero is valid for an initial real
presentation. Current viewport/session/surface identities and dimensions belong
to the synchronous operation; they are not added as owning packet references.

After this admission, the bridge borrows the exact active sample workspace,
global revision, pose and normals together. Both outputs must be complete and
`normals.PoseVersion` must equal `pose.Version`. The normals output's own
`Version` is captured independently and need not equal `pose.Version`. The global
revision must match the actual
acknowledged frame. Pair A/local version 1 and pair B/local version 1 are distinct
samples. The bridge does not recompute positions/normals or substitute an
unpresented sample. A failed sample can leave the preceding complete pair/frame
usable only if that actual frame still satisfies every current guard.

## Synchronous query and publication

The ray is made by the packet's actual `PresentedCamera.CreateRay` using its
normalized panel position. The query uses the exact provider domain, active
pose/local version and explicit face policy. Request and caller cancellation
remain decisive; linking their tokens does not install an arbitrary bridge
callback. The operation does not await, pump messages, invoke application code
or notify while reading borrowed positions.

Before selecting a result, it repeats owner/input authority, source cancellation,
exact request/prepared/sample/pair/native-owner identities, local/global versions
and frame/camera/generation checks. Only the provider's privately owned complete
result array reaches `BeginQuery` and `TryApply`. The packet is marked consumed
before notification is queued. Borrowed query references leave the operation
before observer delivery; no trailing old mutation follows a subscriber.

Provider/budget/cancellation failures before `BeginQuery` leave the prior target,
history and evidence intact. `BeginQuery` itself clears current geometric
evidence by Core's existing contract. Cancellation during the final `TryApply`
can therefore clear evidence while retaining the prior selection/history and
leaving the click unconsumed. The bridge does not restore stale evidence or
claim a stronger transaction than Core supplies.

Serialized UI ownership, operation admission and the absence of callbacks/awaits
protect this borrow. A strong reference or a version check by itself does not.
The bounded synchronous scan can delay the next frame; count/cancellation bounds
are not a wall-clock latency guarantee. Moving the query to a worker would
require a separate immutable sample/lifetime protocol and is outside this scope.

## Stable selection and geometric limits

One provider domain maps one target to each selected original node placement.
It remains stable across camera, animation, surface, visibility and language
changes for the same exact request/document/scene. Those changes invalidate
pending queries/current geometric evidence while preserving selected target and
history. Source/request or scene replacement clears the domain and history
before cancellation, native cleanup or source-factory callbacks can reenter.
Inspection acquires no cleanup owner and cannot bypass registered source drains.

The provider returns the nearest admitted ordered triangle per placement and
keeps deeper placements as repeat-click candidates. Results are explicitly
geometric `PosedTriangle` evidence. Face policy uses actual world-triangle
winding; it does not implement the renderer's reflected-rigid winding policy or
material `DoubleSided`. Material/vertex/texture alpha, alpha-mask holes, blend,
depth occlusion and application visibility filtering are not evaluated.
Transparent and obscured triangles may remain selectable. No Havok collision,
bounds or marker fallback is combined with these results, and no frontmost-pixel
selection parity is claimed.

Required later native evidence includes foreign-view and old-input rejection,
saved-packet consumption/revocation, alternating sample pairs with repeated
local versions, actual nearest-placement/cycling/history results, source
cancellation and delayed/failed old-source retirement, subscriber reentry and
ordinary mounted cleanup. It must use actual click/frame admission and preserve
the geometric visibility qualifications. Deterministic mid-query cancellation
has not been demonstrated by the portable provider tests or this source design.

The existing Core implementation and source provenance remain in
`docs/scene-triangle-inspection.md` and `Core/Inspection/NOTICE.md`. The owned
inspection adaptations now use 0BSD under the scoped
[ownership review](owned-source-licensing.md). This bridge imports no additional
intersection algorithm; its historical evidence retains the terms of its recorded
checkpoint.
Local design/source evidence is retained under
`TestOutput/pending-native-viewer/native-inspection-bridge-plan-v1/` in the parent
workspace. No native/application adoption acceptance follows from this document.
