# Native camera resize crash

The two-view camera gallery's `RevokeSize` scenario terminated the process with no
managed exception, no capture-loss row, no resize completion and no GPU retirement.
This records the diagnosis, the applied change, and a native A/B that reproduces the crash
and shows the change resolving it.

## Correcting the original trace reading

`Revoke("size-revoke")` sets `_pendingRevocation` and calls `_a.ToggleSize()`, then
returns immediately; unlike the other `Revoke` branches it does not fall through to
the following assertions. `ToggleSize` only assigns `Host.Width`, which invalidates
measure without running layout. The button handler therefore writes `command-entered`,
invokes the action, writes `command-returned` and then reads state — **all before any
layout pass**. The earlier observation that trace 251 "still shows the old allocation
and held capture" is the expected reading at that point, not an anomaly.

The crash is in the deferred arrange pass that runs after the handler returns. Its
synchronous order is:

| Step | Call |
| --- | --- |
| 1 | `NativeViewport.OnPanelSizeChanged` |
| 2 | `Invalidate` → `Refresh` → `EnsureSurface` |
| 3 | `SurfaceRetiring` fan-out |
| 4 | camera input `OnSuspended` → `InvalidateForLifecycle` → `CancelGesture` |
| 5 | `DrainCleanup` → `ReleaseCapture` → `panel.ReleasePointerCapture` |
| 6 | `EnsureSurface` → `EstablishRetirement` → blocking `WaitForSingleObject(raw, 5000)` |
| 7 | `Direct3D12Surface.Resize` → `ResizeBuffers` → `AcquireBuffers` |

## Evidence

Static reachability over a **restored** `multitool-dev inventory` of this worktree
confirms step 5. `OnSizeChanged`, `OnScaleChanged`, `OnSuspended` and
`OnViewStateChanged` each reach `Microsoft.UI.Xaml.UIElement.ReleasePointerCapture`
through `InvalidateForLifecycle` → `DrainCleanup` → `ReleaseCapture`.

The restore matters. Against an unrestored workspace the same inventory leaves 5,414
call edges unresolved, `ReleasePointerCapture` resolves to no edge at all, and the
query returns a vacuous pass. Restored, unresolved edges fall to 1,857 and all four
forbidden sinks resolve.

Two observations rank this above the alternatives:

- The path is armed only when a capture is actually held: `ReleaseCapture` returns
  early unless `_releaseRequested`, which `CancelGesture` sets only when
  `_capturePointer` exists or capture is being acquired. That is why `RevokeSize`
  dies while `RevokeMount` and `RevokeVisibility` do not.
- `ReleasePointerCapture` synchronously dispatches `PointerCaptureLost`, which the
  gallery slot observes and writes through an `AutoFlush` trace. A released capture
  must therefore leave a flushed `capture-lost` row. None exists, so the process died
  inside `ReleasePointerCapture`, before the routed event reached the observer.

A WinUI fail-fast (`RoFailFastWithErrorContext`) bypasses both
`Application.UnhandledException` and `AppDomain.UnhandledException`, which explains
why the gallery's terminal-exception handlers recorded nothing.

### Alternatives not excluded

The blocking non-pumping `WaitForSingleObject` at step 6 runs on the WinUI ASTA
thread inside the layout callback and remains a real violation independent of this
crash. It cannot explain the missing `capture-lost` row, because step 5 precedes it.
A native access violation during `ResizeBuffers` is possible only in its corruption
variant: a clean HRESULT failure is caught and reported, and would have been traced.
Stack overflow is unlikely — every reentrancy cycle is guarded and it would print to
`stderr.log`.

Note also that the cleanup path runs twice per resize: once through `SurfaceRetiring`
and once through the camera input's own `panel.SizeChanged` subscription.

## Applied change

`DrainCleanup` returns through `QueueDeferredRelease` when `_platformCallbackDepth`
is non-zero and this owner still holds a native capture. Only the native release
moves to a later dispatcher turn.

- State revocation stays synchronous, so admission is revoked immediately.
- `HasPendingCleanup` stays true across the deferral, so `Admit`, `RequireVacant` and
  `CanNavigate` keep rejecting input and the controller keeps retaining this owner.
- The deferred release is deliberately **not** bound to a generation: this owner's
  capture must be released even after its binding changes. Binding it would leak.
- Dispatcher refusal is recorded the way `_cancellationDispatchFailure` already is,
  never dropped.
- `Bind`, `ClearBinding` and `Dispose` remain synchronous. The frozen
  `ArmRelease`/`FinishRelease` contract requires the capture-loss callback to run
  inside `_cleaning` and `_releasingCapture` with its exact contained diagnostic, and
  that behavior is unchanged.
- `OnPointerCanceled` is **not** wrapped. It handles `PointerCaptureLost`, where the
  existing `!_releasingCapture && !_acquiringCapture` guard already applies and the
  frozen contract depends on the synchronous path.

## Check and its limits

`tools/validation/check-layout-callback-reentrancy.py` reports routes from platform
layout callbacks to pointer-capture mutation, swap-chain reallocation and swap-chain
binding, reading an existing inventory artifact.

**It cannot prove this fix.** Static reachability cannot observe a runtime guard, and
the source analyzer folds anonymous functions into their authored enclosing callable,
so a dispatcher post is not a traversal boundary. The four routes remain visible after
the change, and the pre-fix inventory passes the same baseline. Its value is rejecting
*new* unguarded routes. `layout-callback-reentrancy-baseline.json` records why each
existing route is safe; a baseline entry is a reviewed suppression, not evidence.

`--require-sinks` rejects an unrestored inventory, where the check would pass vacuously.

## Prepared for the next native session

Each native run costs a desktop session, so the diagnostic ladder's first rungs are
already in the source. One session can now do the work of three.

| Switch | Effect |
| --- | --- |
| `MULTITOOL_GALLERY_VERBOSE_TRACE=1` | Records `fence-wait-begin`/`-end` with elapsed milliseconds and `resize-buffers`/`acquire-buffers` begin/end, and bypasses the `target <= 3 \|\| target % 30 == 0` completion sampling |
| `MULTITOOL_GALLERY_FAILFAST_OFF=1` | Sets `DebugSettings.FailFastOnErrors = false` |

Both are off by default, belong to no acceptance profile, and change no graphics
behavior. The gallery also carries the terminal-exception handlers, whose *silence*
discriminates a fail-fast from an ordinary unhandled managed exception.

Read the result this way:

- A `-begin` with no matching `-end` names the dying call directly.
- The fence wait's elapsed time separates the two leading hypotheses: a fail-fast during
  capture release is instantaneous, while the blocking non-pumping ASTA wait would show
  roughly five seconds.
- If `FAILFAST_OFF` converts the crash into a logged managed exception, the fail-fast
  reading is proven with a stack. If nothing changes, it is strongly disfavored.

## Headless coverage

The deferral decision is extracted into `NativeSceneCameraCleanup.Decide`, which is pure
and linkable, and `DrainCleanup` calls it — so the tested logic is the production logic.
Thirteen cases in `Slfx77.Multitool.WinUI.Tests` include two exhaustive sweeps over the
288-state space: no reachable state releases native capture inside a platform callback,
and outside a platform callback every decision is unchanged from the original synchronous
behavior. Disabling the deferral condition fails 4 of those cases, so they are not vacuous.

This covers the decision only. Ordering, retention, failure containment, dispatcher
refusal and the release itself are not covered.

## Native reproduction and A/B

Run on an NVIDIA GeForce RTX 4080 through `--scene-inspection-gallery`. The driver is
`TestOutput/pending-native-viewer/camera-resize-crash-v1/probe-resize-crash.ps1`.

Gestures are **real OS pointer input** through `SendInput`, not automation invokes: one
completed click produces an inspection packet, then a second press is held so the camera
input owns an actual native pointer capture, and `SceneCameraGallery.A.Size` is invoked
through UI Automation while that capture is held. The control build differs from the fixed
build by exactly one thing — `NativeSceneCameraCleanup.Decide` forced to `Release`.

| Build | Runs | Clean exits | Crashes | Hung and killed |
| --- | ---: | ---: | ---: | ---: |
| Fixed | 9 | **9** | 0 | 0 |
| Control (deferral disabled) | 4 | **0** | 2 | 2 |

The crash exit code is **-1073741189 = 0xC000027B, `STATUS_STOWED_EXCEPTION`** — the
WinRT/XAML fail-fast. That is H1 confirmed directly, not inferred.

The control's trace ends exactly as the original report described: the last two records are
`{"command":"A.Size","event":"command-returned"}` and the following state read, with **no
capture-loss row, no `resize-buffers-begin`, no retirement and no failure record**, and an
empty `stderr.log` despite the terminal-exception handlers being installed. The fail-fast
bypasses them, which is why their silence was evidence.

The fixed build's trace shows the opposite: `pointer` and `pointer-processed` records prove
the capture was genuinely taken, and a matched `resize-buffers-begin`/`-end` pair proves the
swap chain actually reallocated. The control never reaches reallocation, confirming the
crash is at capture release — step 5 — and not in the resize at step 7.

The crash is **intermittent** in the control: 2 of 4 runs died, and the other 2 survived the
resize but failed to shut down and had to be killed. That is consistent with a race between
the layout pass, capture release and the dispatcher, and with the original run's flakiness.
No control run exited cleanly; every fixed run did.

`fence-wait-begin` never appeared, so the blocking ASTA wait was not exercised by this
scenario and remains untested.

## Camera navigation regression check

The frozen camera harness pins commit `8a0f36d` with 693 source hashes and refuses this
build by design. Rather than re-freeze it to accept this change, the same gallery invariant
cases were driven against the current checkpoint.

Both slots, camera and playing cases. Each case establishes its declared play state with a
paused sibling, then performs left, right and middle drags plus wheel dolly as real OS
pointer input over the panel rectangle the gallery reports, and ends the case so its
invariants run.

| Run | Cases | Gestures | Invariant checks | Failures | Leases | Exit |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 4 | 16 | 1,138 | 0 | 2 | 0 |
| 2 | 4 | 16 | 1,125 | 0 | 2 | 0 |
| 3 | 4 | 16 | 1,128 | 0 | 2 | 0 |

Counts differ slightly because playing cases advance frames between reads. One earlier
failure was the driver's own: a playing case declares its play state and requires a paused
sibling, so beginning one without pressing Play first raises that exact diagnostic. That is
the gallery correctly rejecting an invalid case, not a regression.

Evidence: `TestOutput/pending-native-viewer/native-camera-gallery-native-v1/current-build-v1/`.

## Inspection profile follow-up

The A/B above covers the size-revoke crash shape only. The full inspection profile
subsequently ran four times with all 29 outcomes, zero failures, exact packet counts and
normal mounted closure, as recorded in the [inspection gallery](native-scene-inspection-gallery.md).
On 2026-09-12, the unchanged frozen scalar oracle also passed **40 of 40 retained geometric
observations** across those four traces, with no schema changes or synthesized fields.
The [offline review](../TestOutput/handoff-reconciliation-20260912/native/scalar-review-v1.md)
and [receipt](../TestOutput/handoff-reconciliation-20260912/native/scalar-review-v1.json)
bind that check; it is not a new desktop run or application readiness evidence.

These execution requirements were established while preparing the size probe and remain
part of the full profile:

- **Click geometry matters.** `fixture-profile-v1.json` fixes `interiorClickWorld` at
  world (-0.25, -0.25) on an `initialPanelDip` 384x256 panel with an axis orthographic
  camera of vertical extent 2. The triangle's hypotenuse is `x + y = -0.25`, so the
  panel center maps to world (0, 0), which is **outside** the triangle. The size probe
  clicks the center; it still produces a packet, but its geometric result is a miss.
  The full profile converts each phase's world point to panel-relative pixels through
  the actual composition scale.
- **`Commands` is a menu, not a script.** `Revoke("size-revoke")`, `"mount-revoke"` and
  `"visibility-revoke"` each set `_pendingRevocation` and re-entry asserts it is null, so
  `FinishRevocation` must be interleaved after each rather than run once at the end.
- Slot B supplies exactly one of the 21 packets, and the held-source and release-context
  cases depend on press/release timing rather than command order alone.
- `expectedPhysicalMouseReleases` is 22 against 21 classified packets: the release-cleanup
  case deliberately emits none.

## Remaining work

- Reconcile the inspection runs' exact historical source/payload correspondence. Their
  receipt names `271ec6a`, while required geometry reporting was committed at `76388e7`,
  without a recorded intervening source diff or executable/PDB hashes. The scalar check
  validates retained observations and does not close this identity gap.
- Re-freezing the pinned camera harness for this checkpoint, so its full readiness receipt
  and 693-file source manifest describe the current commit. The regression check above
  exercises the same invariant cases but is not that harness. Relocation verification
  recovered all 693 historical hashes at `8a0f36d`; it does not provide readiness for
  the current source.
- `--require-sinks` on the reentrancy check should run against a restored inventory in CI;
  today it is a manual step.
- The step 6 ASTA wait and the duplicate `panel.SizeChanged` subscription are both open
  independently of this change.
