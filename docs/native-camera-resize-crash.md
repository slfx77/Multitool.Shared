# Native camera resize crash

The two-view camera gallery's `RevokeSize` scenario terminated the process with no
managed exception, no capture-loss row, no resize completion and no GPU retirement.
This records the diagnosis and the applied change. **No native gate has been run
against the change; this is not acceptance evidence.**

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

## Remaining work

- The native camera gate and the never-executed inspection gallery gate. Both need a
  desktop session with a GPU and physical mouse gestures; neither can be run headlessly,
  and until they pass this change is unvalidated in the actual failing scenario.
- The step 6 ASTA wait and the duplicate `panel.SizeChanged` subscription are both open
  independently of this change.
