# Shared native scene control

`NativeSceneView` is a stable WinUI content control in the optional Direct3D 12
project. Its controller uses the shared `NativeViewport`, `SceneRenderer`,
paired pose/normal sampler and PNG preparation. It contains no browser, HTML
viewer, alternate shader implementation or independent device per source.

The owning window supplies one `Direct3D12Graphics` through `Configure`. Each
source gets a new inner viewport because native configuration is one-shot;
the outer view remains in place across navigation and language changes.
Game readers, scene construction, units/axes, rendering extensions and source
navigation remain adapter responsibilities. The current renderer implements
the documented bounded material profile, not every existing application effect.

## Source and native ownership

`ReplaceAsync` accepts a source factory and explicit preparation, appearance and
GPU allocation options. The factory acquires any source lease inside its actual
invocation, normalizes its data and returns a fresh `NativeSceneInput`. A request
canceled before invocation acquires nothing. An input transfers to only one
prepared result; its original handle cannot release that result's source.

The controller registers a request before invoking source code. Its
`OwnedPreparation` adoption callback only assigns ownership; configuring and
mounting native controls happen afterward. A typed source-cleanup failure is
registered inside the factory wrapper before stale-factory suppression. Native
and source cleanup failures remain reachable and reported even after a newer
source opens. A delayed error from an old request cannot fault the new source.

Pass the source lifetime token to `ReplaceAsync`. It remains observed after
adoption. Cancellation callbacks marshal to the UI thread and recheck the exact
request, including after the callback-bearing content assignment. Source labels,
paths and duplicate document/clip names do not identify requests.

Retirement stops native use before detaching the viewport, drains pending
preparation and releases the prepared source only after GPU dependents retire.
A detachment/property callback error does not bypass the asynchronous drain.
Incomplete native release retains the source and its graphics prerequisite.
The window awaits view disposal before destroying its handle, then disposes its
shared graphics owner. Cached failed cleanup is reported; it does not imply an
automatic retry. Source owners requiring thread affinity marshal their own
release, and must not await teardown whose completion depends on that same
owner's factory or disposal callback returning.

## Camera, playback and state

`NativeSceneAppearance` supplies an explicit `CameraPose`, `CameraLens` and linear
lighting profile. The actual surface width/height determines the shared
`CameraFrame` used for rendering. A changed camera invalidates prior presentation
proof without replacing the source or geometry. Camera gestures, named views,
collision and inspection providers remain separate integrations.

`Seek` samples an exact clip index at absolute time. `Play` requires an explicit
positive interval end and optional loop policy; adapters use verified authored
timing or expose their chosen policy. The clock uses absolute Stopwatch ticks,
not the movement interval clamped by the viewport. A proposed time becomes current
only after both pose and normals succeed. CPU failure stops play intent and
retains the prior complete sample; native failure follows the existing viewport
failure and retirement path.

`Pause` retains the last complete sample. `Stop` resets the selected clip to zero,
or samples rest when no clip is selected. Applications publish retained-pane
navigation through `SetPresentationActive`. Departure also observes actual
unload/visibility and stops playback. The shared `PresentationActivity` optional
activation callback wakes a newly visible presentation without restarting it.
Resize updates the camera aspect without stopping playback. Language changes
need no view reconstruction.

`ReplaceAsync` returning true means preparation and host attachment succeeded.
`Snapshot` separately acknowledges only an actual Present matching the current
request, complete sample revision and native viewport generation. It copies
values and retains immutable document/camera references; it exposes no borrowed
mutable sample arrays. A snapshot does not acquire a source lease for inspection.
State events are queued outside native calls and contain subscriber exceptions.

## Validation boundary

The underlying native pipeline, buffers, PNG preparation, portable camera and
paired sampling have their existing scoped acceptance. The absolute clock passes
34 deterministic actual C# cases. The camera/playback adapter's normal Windows
build passed without warnings or errors. Those checks do not validate the new
public control's full integration.

The controller's combined normal Windows build also passed without warnings or
errors, with 631 unchanged captured inputs and five verified assembly/PDB pairs.
It still requires actual native checks:
source replacement during preparation, delayed failing old-source cleanup,
property callback reentry during mount/detachment, failed-detachment drain,
initially hidden preparation followed by visibility, hide/reset/show without
autoplay, exact seek/clock samples, resizing/remount and final mounted disposal.
The independent atomic-renderer GPU gate also remains separate. Applications
retain their working viewers until their own renderer/adapter fidelity passes.
