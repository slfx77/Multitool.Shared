# Native scene inspection development gallery

The opt-in `--scene-inspection-gallery <fresh-trace.jsonl>` route uses the existing
two-view camera gallery window, source ledgers, shared graphics owner and mounted
`WindowLifetime` drain. The ordinary `--scene-camera-gallery` route keeps its
original source and camera profile. This candidate has not been compiled or run
as an inspection gallery; source review and a separately authorized native gate
remain pending.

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
No native execution or application-adoption claim follows from this source.
