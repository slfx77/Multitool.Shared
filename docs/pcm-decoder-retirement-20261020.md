# PCM decoder retirement — 2026-10-20

Current portable qualification: source `3574c19d`, retained runtime `7fa35696`, all 65 cases / 36 methods pass with zero failures/skips. Actual source correspondence covers five executable documents / eight occurrences, including the retained Core owner. Media Full is 206 warnings / zero errors / 13.62 seconds; tests Full is 291 / zero / 33.16 seconds. Raw test quality remains false with 11 exact intentional exceptions and zero actionable findings. R4 uses the supported xUnit XML reporter and retained products, without rebuilding. Its test assembly time is 0.470 seconds; the runner displays 1.048 seconds. [Qualification result](validation/pcm-decoder-retirement-qualification-20261020.json). Consumer DSP integration and native playback remain open.

Historical source/build sequence follows.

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

R2 Media Full passes with 206 warnings / zero errors in 13.62 seconds and no affected runtime findings. The test build compiles with 300 warnings / zero errors in 31.26 seconds, but its raw quality gate rejects 20 findings; no tests ran. Nine constant-array findings are corrected with method-local named arrays, preserving all values and operations. The remaining nine ValueTask findings and two synchronous-cancellation findings have [exact source-bound test exceptions](validation/pcm-decoder-retirement-test-exceptions-20261020.json). A test-only successor will retain the actual R2 runtime; these exceptions do not clear repository-wide diagnostic debt.
