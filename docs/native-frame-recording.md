# Native frame recording

Shared runtime `360bd475` and follow-up `9e8aff2c` extract the owned Bethesda
`GpuCommandRecorder12` implementation from BMT `3f38003d`. The component is adopted
by BMT and AWE; broader application, interaction and release gates remain open.

`3fb93288` distinguishes submitted-frame fences from retirement-only signals in
native diagnostics and fixture assertions, and corrects the new scoped analyzer
findings. It does not change the shared recorder's execution or retirement policy.

## Ownership and behavior

`NativeFrameRecorder` borrows one device, direct queue and exclusive fence. It
owns two command allocators, one command list and a non-pumping completion event.
Publish the empty owner before `Initialize`; retain it after failed initialization
or disposal. Successful submission signals immediately, reports its actual outcome,
then advances the slot. Reusing a slot waits for that slot's fence. Completion,
resource release, and full queue retirement are separate operations.

The existing Core submission ledger owns transferred resources and provisional
publication. An uncertain execute/signal retains resources and prevents further
recording. A failed release remains owned for retry before its native prerequisites
can be released. Read-only fence/slot diagnostics remain available during outcome
notification; ownership and recording mutation cannot reenter callbacks.

The default native wait remains five seconds. BMT explicitly passes the unlimited
wait policy its donor used. Neither timeout nor a device-removal fence sentinel is
ordinary completion proof. Adapters retain their existing device-removal policy.
Full retirement inserts a new queue signal: presentation can follow a frame's
signal, so observing only that earlier frame does not cover resize or shutdown.

## Stock scene integration

The actual Shared device uses the recorder, and external recording callbacks can
read their protected frame-slot index/count. The stock scene retains its existing
two transactional pose banks. `SceneBufferUse` records the last submitted read of
each bank; CPU writes wait only for that use. Canceled private staging never
publishes a partial pose. Selection outlines alternate between two small ranges
inside the existing aligned allocation, with the same last-use protection.

Unchanged depth, multisample color and opaque snapshot resources are reused by
ordered work on the same queue. Persistent color views cover the two usual target
identities; a third identity or changed dimensions proves retirement before view
replacement. Opaque shader-visible descriptors change only on retired replacement.
Readback, resize, failure recovery and shutdown retain explicit completion checks.
No second queue, playback clock, swap chain, feature flag or game shader was added.

The small external rendering sample intentionally retains one descriptor. Commit
`965026f1` makes its full preparation wait explicit before reuse, preserving the
sample's existing color-cache lifetime. It does not impose that wait on the stock
scene renderer or AWE. Applications with slot-owned resources can use the exposed
frame-slot index; prior users outside that slot still require independent proof.

BMT adapter checkpoints `a7e03df9` and `f317eae1` pin `9e8aff2c` in the existing
implementation checkout. They retain application diagnostics, synchronous disposal
without an open frame, capture ownership and device-removal behavior. An incomplete
recorder remains device-owned until retryable cleanup succeeds. The duplicate
conditional-lifetime helper is removed and its regressions move to Shared.

## Acceptance state

The completed component checks below do not close the application and release
gates. `NativeFrameRecorderBuild02` passes locked Full
Release compilation with 485 existing warnings and no errors. All nine focused
recorder cases pass without skips (`NativeFrameRecorderTests01`, three seconds).
No changed recorder/test diagnostics remain. `NativeFrameRecorderGallery01`
passes locked Full Windows compilation (926 warnings, no errors). Its invocation
was `9e8aff2c` with the already-written sample patch committed unchanged as
`965026f1`; the receipt retains both identities and that distinction.

`NativeFrameRecorderTransmissionGpu01` passes all 27 new overlap checks and seven
captures, with exact serial/overlapped pixels and no emergency gate release.
The enclosing suite subsequently fails its older zero-budget assertion: it used
all queue signals as a proxy for command submission. Full retirement now correctly
signals after presentation, even when preparation subsequently rejects a budget.
The repair retains the exact budget exception and zero-presented-frames checks,
and reads the recorder's actual submitted-frame fence. Initial failure and normal
resource retirement remain recorded; the repaired complete suite passes in
`NativeFrameRecorderTransmissionGpu02`.

The following terminal receipts are under
`TestOutput/archive-waveform-20260914`. The three GPU runs use the
`NativeFrameRecorderGallery02` payload built from Shared `3fb93288`; each records
unchanged before/after assembly hashes and source identity.

| Run | Verified result |
| --- | --- |
| `NativeFrameRecorderGallery02` | Locked Full Release Windows compilation passes: 922 warnings, zero errors. |
| `NativeFrameRecorderTransmissionGpu02` | Exit 0; 167 checks and 34 captures pass. Its separate overlap receipt passes 27 checks and seven captures, with identical serial/overlapped pixels and neither emergency gate opened. |
| `NativeFrameRecorderMultisampleGpu01` | Exit 0; 80 checks and 18 captures pass. |
| `NativeFrameRecorderRecordingGpu01` | Exit 0; 104 checks and six captures pass. |
| `BmtFrameRecorderPortable02` | BMT `f317eae1`, Shared pin `9e8aff2c`: portable Release build passes with 1,248 warnings and zero errors; checkout remains clean. |
| `BmtFrameRecorderTests01` | The same BMT source/pin passes all 36 selected adapter, WARP and source-contract tests; zero failures or skips, with GPU and shader tests explicitly enabled. Test duration is 5.877 seconds. |
| `BmtFrameRecorderWindows01` | The same BMT source/pin passes the x64 Windows Release build: 846 warnings, zero errors, 20 minutes 39.82 seconds compilation; checkout remains clean. |
| `NativeFrameRecorderAwePortable01` | AWE `e54e771`, Shared pin `3fb93288`: Full portable build passes with 561 warnings and zero errors; checkout remains clean. |
| `NativeFrameRecorderAweTests01` | The same AWE source/pin passes all 53 selected native preview, thumbnail, texture-transform and property/transmission-animation tests; zero failures or skips, 3.155 seconds. |
| `NativeFrameRecorderGrannyAweGui01` | AWE `b846d9fe`, same pin `3fb93288`: combined locked Full x64 Windows build passes with 210 warnings, zero errors, 5 minutes 20.40 seconds compilation. |
| `NativeFrameRecorderAweCapture01` | The actual rebuilt AWE executes five native CLI captures. All six comparisons pass; selected-loop and empty-selection pixels match independent static poses exactly. Every owned process exits zero. |

All three GPU probes report no failure or warning events, zero process/trace
failures on closure, completed disposal and zero remaining graphics leases.
The transmission source lifetime counters balance at eight acquisitions and eight
releases. The overlap adapter is the NVIDIA GeForce RTX 4080. Its 27 checks and
seven captures are additional to the enclosing transmission receipt's counts.
`BmtFrameRecorderTests01/payload.json` adds post-run SHA256 hashes for the exact
test-directory application, test, Core and Shaders assemblies. Their last-write
times precede test start. The application's PE metadata reports informational
version `1.0.0+f317eae1b99270bce45d5b65894b0328d48ab6d1`; these are explicitly
post-run hashes rather than a claim of before/after payload comparison.
`BmtFrameRecorderWindows01/payload.json` separately records post-build hashes of
the actual x64 executable, application, Core and Shaders assemblies in the
`net10.0-windows10.0.19041.0/win-x64` output identified by the build log. Its
application PE informational version matches the same BMT commit. Payload
inspection did not execute the application and does not establish GUI startup or
publish acceptance.

The BMT portable and Windows logs report no diagnostics in the eight changed
source/test paths (including the removed conditional-lifetime helper; the Windows
build does not compile the test paths). No new BMT analyzer suppression was added.
The adapter retains its existing local RCS1075 exception so a diagnostic sink
cannot reverse established submission or retirement ownership. The Shared Gallery
build reports no diagnostics in the new recorder, waiter, conditional owner or
overlap probe types. Twenty warning sites remain in previously existing changed
integration/sample/probe files; their path/rule/message identities, ignoring line
offsets, are all present in the earlier Full `NativeBufferSceneGallery02` log
(Shared `a9603f97`). This is a scoped comparison, not a claim that the repository's
922 warnings are resolved. The four new Gallery01 findings were corrected or
narrowly justified before Gallery02.

The new analyzer exceptions retain native lifetime guarantees: `NativeFenceWaiter`
locally suppresses S3869 while its event handle is pinned for a non-pumping wait;
`NativeFrameRecorderTests` suppresses S3877 only for deliberately failing disposal
and failed gate teardown; `NativeProbeQueueGate` suppresses S3877 at the bounded
worker-join failure so cleanup cannot free a fence or wait handle still in use.

`NativeFrameRecorderBuild01` compiled the new runtime
but found two test-only calls treating the native void `Fence.Signal` as a result.
The follow-up corrects those calls and reported scoped analyzer findings.
`BmtFrameRecorderPortable01` was intentionally stopped before completion to
preserve BMT's wait policy; it is not a runtime failure result.

The focused WARP suite covers exact slot reuse, two pending submissions, byte
readback, per-fence release, abandonment, callback/thread rejection, retryable
cleanup, conditional capture ownership and invalidation of an earlier idle proof.
Both timeout policies share the slot test and its independent emergency gate.

The existing transmission probe includes an actual stock-renderer overlap case:
three animated poses and selection outlines are compared with serial pixel
controls, with two independently gated submissions, bank reuse, cancellation,
changed dimensions and final retirement. A watchdog opening a gate fails the
assertions. This proves queue behavior when it passes; it is not a retail-world
frame-rate benchmark or physical camera-interaction acceptance.

Canonical BMT synchronization waited until both independent review workers ended.
`BmtFrameRecorderCanonicalMirror01` then records eight component paths and exact
pin `9e8aff2c` mirrored for review. The GpuDevice12 hunk merge preserves independent
sample-count changes; the outer index/staged diff and three local Blender edits
are unchanged. No binary output was touched. The whole dirty main checkout is not
the tested isolated payload. Its receipt remains a historical record of the
mirror operation, when the isolated Windows build was still running; the later
completed build is recorded above. AWE adoption commit `e54e771` now pins Shared
`3fb93288`; portable compilation and the 53 selected tests have passed. BMT records
commit `3ea47b11` is mirrored separately, with its file hash in
`BmtFrameRecorderCanonicalMirror01/document.json`.

The combined AWE Windows source also includes Granny 1 quadratic scale/shear
adapter `4c7a4c1` and its test-only frozen-reference repair `b846d9fe`. All 35
focused Granny cases pass, including five explicit private inputs. The adapter
reuses the existing Shared matrix evaluator and changes no Shared runtime or pin.
Its own `docs/granny1-quadratic-scale-shear.md` distinguishes measured finite
runtime samples from broader interpolation, controller and portrait acceptance.
The synthetic GLB captures here validate the rebuilt application renderer; they
are not private Granny-model visual parity.

BMT actual GUI startup/captures for this increment, physical AWE GUI interaction,
full world workloads, private-corpus and release/platform evidence remain pending.
All listed component builds/tests/capture processes are terminal. The existing license
scope and donor hashes are in the Shaders `NOTICE.md`; imported dependency terms
are unchanged.
