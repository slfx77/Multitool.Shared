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

The [public-control native gate](native-scene-view-probe.md) passes three separate
owned processes using the same compiled candidate: presentation, ownership and
native property callbacks. Its normal Windows build has zero warnings/errors,
642 unchanged captured inputs, five verified assembly/PDB pairs and 37 matching
runtime notices. Eighteen target and 36 complete vertex readbacks pass 109,458
frozen pixel comparisons. Natural frame observations separately verify advancing
playback; controlled endpoint captures do not establish real-time performance.

The combined control and portable navigation build at `dbe10dce` also passes with
zero warnings/errors, 668 captured inputs and five verified assembly/PDB/runtime
pairs. All 263 existing production inputs from the actual native gate remain
byte-identical; the six added Core framing/navigation files have separate
Windows/Linux acceptance. Development routes, resources, documentation and
line-ending differences are explicitly recorded in
`scene-control-integration-v1/root-integration-v1.json`. This build does not
substitute for another native run or application adoption.

The gate covers a delayed source factory, queued stale cancellation, an old
source cleanup failure after a newer source presents, actual mount reentry,
initially hidden adoption, hide/reset/show without autoplay, resizing and remount.
It awaits the exact old background error observer before checking the new source.
Real native property callbacks preserve the injected exceptions, including an
empty aggregate, while Clear and shutdown await held source retirement. Each
process closes normally with zero remaining native device/lease owners. The
deliberately failed managed source remains explicitly retained and reported.

The separate [preparation gate](native-scene-view-preparation-probe.md) now checks
public factory failure, a corrupt PNG, held source retirement and a cleanup
failure retained through successful replacement. Its actual native run passes
35 scenario and nine harness checks, with five target and ten complete vertex
copies passing 28,785 pixel comparisons. The PNG fails shared CRC admission;
this does not establish a native WIC-operation failure. The process closes
normally after native retirement, while the deliberately failed managed source
remains retained and reported. Evidence is in `scene-view-preparation-v1/`.

The [borrowed animation session](native-scene-animation-transport.md) adds explicit
clip intervals, source-bound transport commands and same-clip seek behavior.
Its clock/interval and existing ownership suite passes 42 cases on Windows and
Linux. The [native animation gallery](native-scene-animation-gallery.md#validation)
adds actual visual controls and session integration: 14 control, seven physical
gesture and five pending-source shutdown checks pass. Its normal composed build has zero warnings
or errors, and the existing presentation regression passes 37 scenario/eight
harness checks with 75,328 frozen pixel comparisons. This rerun does not replace
the separate ownership/callback/preparation evidence above. The gesture gate
includes live held timestamps, outside-slider release and cancellation during
source replacement and pane departure.

These analytic scenes do not establish browser-lease adoption, arbitrary
skin/morph or material parity, camera gestures or an
application's viewer migration. Applications retain their working viewers until
those gates pass. Control evidence is under
`TestOutput/pending-native-viewer/scene-view-native-v1/`.
