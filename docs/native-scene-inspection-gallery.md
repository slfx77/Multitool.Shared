# Native scene inspection development gallery

The opt-in `--scene-inspection-gallery <fresh-trace.jsonl>` route uses the existing
two-view camera gallery window, source ledgers, shared graphics owner and mounted
`WindowLifetime` drain. The ordinary `--scene-camera-gallery` route keeps its
original source and camera profile.

**The native profile has been executed; payload correspondence remains open.** Four
consecutive runs on an NVIDIA GeForce RTX 4080
each complete all 29 required outcomes with zero failure records, exactly 20 slot-A and
1 slot-B classified packets as the frozen profile requires, and a normal mounted close with
exit code 0. All ten geometric observations match `expectedSelectedNodes` in the frozen profile.
Evidence is under `TestOutput/pending-native-viewer/native-inspection-gallery-v1/native-run-v1/`.

The original receipt compared selected node IDs without running the independent scalar
oracle. On 2026-09-12, the unchanged frozen oracle passed **40 of 40 retained observations**
across `prof4`–`prof7`, including all ten geometric phases exactly once per trace. Actual
click, camera, allocation, pose, face and result fields were present; no schema changes or
invented fields were needed. All ten frozen references matched their recorded hashes after
explicit path relocation. The [offline review](../TestOutput/handoff-reconciliation-20260912/native/scalar-review-v1.md)
and [receipt](../TestOutput/handoff-reconciliation-20260912/native/scalar-review-v1.json)
bind the inputs, command and per-observation results. This is a check of retained native
output, not a new native run or an independent re-audit of the 29 lifecycle outcomes.

Exact historical source/payload correspondence remains unresolved. The original acceptance
receipt names `271ec6a`, but the successful runner uses geometry reporting committed at
`76388e7`; it records neither the intervening source diff nor executable/PDB hashes. At the
handoff checkpoint `4aa6685`, Direct3D12 and gallery `Rendering` source is unchanged from
`76388e7`, which preserves the implementation but does not reconstruct the historical
payload identity. The camera harness still needs current-source readiness evidence; its
693-file freeze describes `8a0f36d`. These limits remain separate from application parity
and adoption.

## Running it

`native-run-v1/run-inspection-profile.ps1` drives the gate. Real OS pointer input through
`SendInput` supplies every packet and UI Automation invokes each scenario command; a
`SwapChainPanel` exposes no automation element, so the panel's screen rectangle and
composition scale are read from the gallery's own `geometry` state and the frozen
`interiorClickWorld` point (-0.25, -0.25) is converted to exact pixels through them.

Three details are load-bearing and were each established by a failing run first:

- **The window-activation click must not land on the panel.** The first click after
  foreground activation is spent activating the window, so it mints no packet. Spending it
  on the always-visible Read button keeps `packetsA` at exactly 20; clicking the panel
  instead produced 21 and failed the frozen packet assertion.
- **`Commands` is a menu, not a script.** `FinishRevocation` must be interleaved after each
  of the three layout revocations, because each sets `_pendingRevocation` and re-entry
  asserts it is null.
- **Two outcomes need gestures rather than clicks.** `release-context-revoke` needs a held
  press with activity reversed underneath it, so cleanup revokes the release context and
  the eventual button-up mints nothing. `subscriber-context-revoke` needs an ordinary click
  between arming and finishing so the earlier subscriber revokes it.

`SceneInspectionGalleryFixture` borrows the two slots and their actual controls.
It neither creates click packets nor invokes an intersection implementation of
its own. Physical mouse releases produce the packets; explicit native buttons
call the public `NativeSceneView` inspection methods. Assertions in contained
production notifications are also recorded in the window's independent failure
ledger. Reference labels in JSON supplement direct in-process identity checks.

## Fixed source and numerical profile

Both initial views use the same exact immutable document and appearance object,
with distinct source inputs, tokens, controls and native ownership. Both first
requests have request identity 1 and sample revision 1. Two original mesh nodes,
1 and 3, instantiate the same primitive at Z=0 and Z=-0.5. Their names are equal;
dummy nodes 0 and 2 prevent occurrence indices from standing in for node indices.
The axis orthographic camera is at (0,0,2), looks toward -Z with +Y up, and uses
full height 2, near 0.25 and far 8.

The triangle's XY positions are (-0.375,-0.375), (0.125,-0.375) and
(-0.375,0.125). A fourth, unreferenced vertex at X=2 supplies the existing actual
position-overflow witness. Clip 0 translates node 1 by +0.25 X at time 1 and has
an explicit nine-second interval. Clip 1 applies `float.MaxValue` X scale at
time 1, so sampling must fail before publishing a new paired sample. The native
runner must use actual measured release coordinates away from triangle edges.

The independent artifact oracle is frozen in
`TestOutput/pending-native-viewer/native-inspection-gallery-oracle-v1`. It uses
analytic planes and half-planes, a predeclared 2^-18 XY allowance, exact Z and
plane distances, and a 2^-14 edge-admission margin. It does not import the
production provider or infer the expected selected node from native output.
Geometric selection can cycle to the deeper opaque triangle; this is not a
claim of renderer depth, alpha or material-visibility parity.

## Explicit command and observation contract

Buttons have IDs `SceneCameraGallery.Inspection.<command>`. The existing always
visible `SceneCameraGallery.Read`, `SceneCameraGallery.State` and
`SceneCameraGallery.Close` peers remain the observation and normal-close route.
The top-level state protocol is `native-inspection-gallery-v1`; its `inspection`
object records completed outcomes, actual early/late packet counts, pending
source/lifecycle work, the held-release latch and public selection snapshots.
Raw pointer observations still come from the existing slot observer.

| Commands | Required actual boundary |
| --- | --- |
| OwnerConsume, Cycle, CancelRetry, BackClear | Foreign-view rejection before provider creation; own consumption; a later physical click cycles; a precanceled caller can retry the exact original packet; Back/Clear preserve the source domain. |
| BudgetRetry | B's zero-result budget throws the exact provider exception; the same unconsumed packet succeeds with an empty Back-face query and is then consumed. |
| PairStart, PairPresented, PairInspect, RestPresented, RestInspect | An unconsumed A/local-1 packet is rejected before and after actual B/local-1 presentation; later rest uses the original pair at local version 2 and fresh geometric evidence. |
| SampleFailure, AfterFailure | Actual position overflow preserves the drawable pair/frame and prior result; a new real click still queries that pair. |
| RevokeBind, RevokeClear, RevokeInput, RevokeAppearance | Fresh unconsumed packets expire after actual binding, input-owner or camera changes while target/history remain source-bound. |
| RevokeSize, RevokeMount, RevokeVisibility, FinishRevocation | Actual changed layout/activity is observed before restoring the panel; a saved unconsumed packet stays invalid. |
| ArmRelease, FinishRelease | Actual release cleanup invokes a native capture-loss callback; activity reentry revokes the original release context and suppresses its packet. |
| ArmSubscriber, FinishSubscriber | An earlier actual click subscriber revokes the context; the later observer must not receive that packet. |
| PublishClear, FinishClear | An actual queued view notification clears the published selection and exposes the consistent cleared state. |
| CancelSource, RecoverSource, InspectRecovery | Source-token cancellation rejects an original packet before queued retirement; a later actual source can inspect again. |
| OpenHeld, BeginHeld, ReleaseHeld, InspectHeldRecovery | Actual old-source release entry holds replacement incomplete, clears the old domain, then drains and adopts a new source. |
| BeginSettled, FinishSettled | Repeated stable public getters add no notifications or frames beyond notifications already queued at the actual dispatcher barrier. |

The frozen profile contains 29 named outcomes, 22 stationary physical release
gestures and 21 actual packets (20 A, 1 B). The release-cleanup case emits no
packet; the earlier-subscriber case omits A's late delivery, giving 19 A and 1 B
late observations. Normal mounted close records the last outcome only after
both slots and their sources retire and the shared graphics owner releases.

Ten `inspection-hit` rows use the independent wire schema: `phase`, `slot`,
`poseProfile`, the actual query's explicit `faces` policy, actual `click` position/camera/allocation, and the copied scalar
`result` or null. The expected nodes are 1, 3, 1, null, 3, 1, 3, 1, 1, 1 for
owner, cycle, canceled retry, zero-budget retry, translated pair, rest, sampling
failure recovery, source recovery, initial held source and held-source recovery.
Back restores node 3 with no `CurrentResult`; it is selection/history evidence,
not an additional geometric row.

## Ownership and evidence limits

Replacing an input detaches the slot's observers and both fixture subscribers
from the exact old input, disposes it through the real controller, installs a
new actual input and reattaches all observers. Equal local binding numbers do
not substitute for the new opaque input context. The fixture retains original
packets for retries and revocation checks without mutating their fields.

The primary paired-revision rejection uses an unconsumed A/local-1 packet, so
consumption cannot explain its rejection after B/local-1 publication. The later
translated packet is already consumed before rest; its continued rejection is
a regression check and does not independently isolate sample authority. Some
later lifecycle checks start with evidence already invalidated by sampling;
they establish fresh-packet revocation and preserved target/history, not a new
proof that a nonnull result was cleared at each individual boundary.

The release callback requires the exact contained cleanup-in-flight diagnostic
`Camera input cleanup is still executing a native callback.` while the actual
input is cleaning and releasing capture. Its outer release must finish, the
controller's retained-input set must clear, and an explicit Bind must succeed
before recovery. Other exceptions are fixture failures. This qualified case
does not redefine the strict production cleanup contract.

Held-source release is normal completion, not a deliberately failing release.
The gate opens before ordinary shutdown even after a scenario failure, allowing
the existing owner drain to finish while the failure ledger remains failed.
It also opens on local pre-transfer factory failure, so that synchronous local
cleanup cannot block waiting for a diagnostic intended for adopted sources.
Failed source release and diagnostic close, projected current-request teardown
faults, deterministic cancellation inside a query, post-pose/pre-normal
cancellation, and a separate alpha-mask fixture remain outside this first gate.
The recorded native and retained-trace checks cover only this analytic profile;
they do not establish application adoption or full viewer readiness.
