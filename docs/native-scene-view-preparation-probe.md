# Public native scene preparation failures

This opt-in development mode extends the accepted `5fe2fb6` scene-control probe.
Its reviewed normal build passes with zero errors and authored warnings, plus
17 existing warnings in imported SharpGLTF source. All 645 captured inputs, five
assembly/PDB pairs and 37 runtime notices are verified. The earlier three-mode
evidence remains unchanged and separate.

The actual preparation-mode process passed on its first run: 35 structural and
nine harness checks, five target readbacks, ten complete vertex readbacks and
28,785 unchanged frozen pixel comparisons. It closed normally with exit zero,
its exact HWND gone and no remaining native device/lease owners. The deliberately
failed managed source remains retained by the disposed controller request with
both original causes. Source and runtime bytes stayed unchanged during execution;
only this documentation status was updated afterward.

Launch the development gallery with
`--native-scene-view-probe <fresh-trace.jsonl> preparation`. The existing window,
shared graphics owner, actual `NativeSceneView`, capture resources and mounted
`WindowLifetime` cleanup are reused. Production source and application pins are
unchanged.

The new mode calls the real public `ReplaceAsync` for these failure paths:

1. A factory creates a fresh locally owned input, awaits disposal of that still
   untransferred handle, then throws one pre-created exception. The actual public
   task must preserve that exception. This proves factory-local cleanup; the
   controller never receives that input.
2. A transferred input references a one-pixel PNG from an instantiated material.
   Its encoded signature/header and budgets are valid, but one independently
   encoded IHDR CRC byte is corrupted. Actual `ScenePngAdmission.CheckChunks`
   must reject it with the expected `InvalidDataException`. This is PNG admission
   failure before Windows decoding, not a WIC codec failure. The public operation
   must drain its source and fail without publishing a prepared scene, viewport,
   native session, graphics lease or presented revision.
3. The same malformed-image path holds its real source-disposal callback. While
   that callback is held, the public replacement task must remain incomplete and
   unadopted; disposing the transferred original input handle cannot bypass the
   internal cleanup. Source disposal then throws an exact pre-created exception.
   Read-only inspection of the actual controller request roots must find the
   exact typed failure, input and source owner, original PNG cause and cleanup
   cause. The fixture's own retained references are insufficient evidence.

Ordinary failures are followed by a new healthy source on the same public view.
A request with failed cleanup deliberately retains a faulted retirement task, so
that case first performs an explicitly expected-failing `ClearAsync`. Clear
removes the current selection while retaining/reporting the failed request;
only then is a healthy source opened. The same retained graph is checked after
that source presents and after final mounted shutdown. Successful source cleanup
and retained failed managed owners are distinguished from zero native owners.

Five captures use the existing independent `small-a` pixel and full Float32
attribute expectations: the untouched main scene, each of three healthy recovery
sources, then the unchanged main scene. No new pixel arithmetic or tolerance is
introduced. Same-source main request/revision/bank/bytes must survive, while
successively replaced secondary sources have increasing controller-local request
identities and may use new GPU addresses or restart local sample versions.

The actual public tasks provide failure completion. Exception-contained
`StateChanged` callbacks are not used for decisive assertions. Private fields
are inspected only to identify production ownership roots; no field is changed,
no state machine is invoked, and no mock preparation/renderer is substituted.
The existing `presentation`, `ownership`, `callbacks`, capture implementation and
accepted checker stay separately preserved.

Artifacts are under
`TestOutput/pending-native-viewer/scene-view-preparation-v1/`. This addition does
not establish browser-source lease adoption, WIC-native operation failure,
application rendering fidelity, camera gestures or native animation controls.
