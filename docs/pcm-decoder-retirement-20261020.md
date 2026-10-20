# PCM decoder retirement — 2026-10-20

The first Media Full build compiles with 207 warnings / zero errors in 21.21 seconds, but the scoped quality gate rejects the pre-existing S3267 constructor loop. Its failed receipt is retained under `TestOutput/pcm-decoder-retirement-20261020`; no test build or execution followed. The constructor now uses an equivalent ordered, short-circuit `Any` predicate. This successor remains unbuilt; native playback and consumer adoption have not run.

`PcmDecodedMediaDecoder` now delegates the PCM source followed by its supplied dependent owners to the existing Core `MediaInputOwner`. The first disposal permanently closes decoder admission. Concurrent or synchronously reentrant calls share the active retirement attempt; after failure or cancellation, a later explicit disposal retries the unfinished prerequisite and its remaining dependents. Successfully retired prerequisites are not replayed. Constructor validation still completes before ownership transfer, and dependent owners still wait for successful source drain.

The deliberate task-identity correction is limited to completed failed attempts: these no longer remain the decoder's permanent cached result. The permanent-source-failure regression retains the exact original exception, one actual underlying stream disposal, and zero dependent releases. In-flight identity is now checked deterministically while a controlled source drain is pending.

Three added regressions use independent disposal callbacks and ordered event witnesses:

- `RecoverableSourceRetirementRetriesWithoutReopeningAdmission` — an explicitly recoverable source retries, retains its dependent lease on failure, and never reopens analysis, video, audio, or seek admission.
- `DependentOwnerRetirementResumesAtFailedPrerequisite` — a later owner fails and resumes without repeating the source or an earlier successful owner.
- `SynchronousReentrantDisposalSharesInFlightRetirement` — a source callback reenters disposal synchronously while a gate holds retirement; the reentrant and external calls share that active attempt and retain the dependent lease until drain.

The class now contains 15 test methods / 28 expanded cases (three more than before), pending execution. Existing timing, metadata, seeking, source-drain, and permanent-failure cases remain.

This repair does not make every PCM source recoverable. `PcmStreamAudioSource` retains its own sticky disposal failure; its unchanged behavior remains covered. A source that implements retryable retirement can now expose that recovery through this adapter. Future DSP source ownership should reuse `MediaInputOwner` rather than add another retirement loop.

The provider chain also accepts a partial `IAsyncDisposable` file/cursor owner under the existing `PartialDecoderDataKey` when admission fails before a complete decoder exists. It retires this owner before the prepared input through `MediaInputOwner`. Existing partial-decoder handling remains on `OwnedMediaDecoder`; original malformed-input, I/O and cancellation failures still stop fallback. Two added theories cover six fault/order cases. The affected provider-chain class has 21 methods / 37 expanded cases; together the two classes have 36 methods / 65 cases, pending execution.
