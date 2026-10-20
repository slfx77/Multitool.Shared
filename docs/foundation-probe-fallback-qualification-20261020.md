# Probe and fallback qualification - October 20, 2026

The latest batch identifies the native launch failure. Functional test acceptance
remains open: both SDK builds compiled, but their focused analyzer gates rejected
findings before tests. The stopped build window was returned at04:25 CDT.

| Latest actual phase | Result | Remaining gate |
| --- | --- | --- |
| Shared classifier R2, source3cf15b42 | SDK324warnings/0errors,55.23s; preserved inputs match. The strict gate rejects RCS1194/S3871 on its private test fixture. |33cases/8methods and binding did not run. The narrow fixture metadata correction is source-only atd624a831. |
| NMT probe R7, retained Windows935/exact15d | Exact graph, Full23warnings/0errors28.86s and four-document/four-occurrence source/payload binding pass. | Native71536 exits0xC000027B before Audio9, without timeout/forced termination; absent, lease released, cleanupFailures0. |
| Native launch diagnosis | Redirected stderr identifies the unavailable `ms-appx:///NeversoftMultitool/App/Styles/TabStyles.xaml` URI at OnLaunched56. | Correct the probe resource lookup against NMT's actual root resource map, then qualify. No audio observation has passed. |
| NMT VAB/KAT R1, source5b0f04dd/exact15d | Portable runtime SDK318warnings/0errors,2m14.20s; preserved inputs match. The strict gate rejects S3928/CA2208 for the preserved `samples` exception parameter contract and S3358 for a nested conditional. | Portable test build,154cases/76methods and binding did not run. Source corrections are separate from this failed attempt. |

Subsequent source corrections are committed: Shared `d624a831` scopes the private
test fixture findings; NMT `fc443ba9` fixes the proven URI; `25fa6a75` scopes the
compatibility parameter diagnostics and simplifies the equivalent PCM multiplier.
Current NMT `64b76699` retains exact Shared15d. These successors remain unbuilt
and unexecuted; none of the failed receipts below is relabeled as a pass.

No test assertion, diagnostic gate or provider order was relaxed. Actual failures
and source identities remain in the [machine-readable results](validation/foundation-probe-fallback-qualification-20261020.json).
Its `latestWindow` contains exact hashed R2/R7/VAB-KAT receipts; earlier top-level
fields retain the original03:01 window. The initial wrong external VAB/KAT hash
was rejected before SDK/workload/receipt creation, then the actual seal was used.
No application Windows/dependency rebuild, consumer pin change, repeat88/112,
Corefixture10, new media sample or release validation occurred.

## Earlier03:01 window

The transitive-reference correction passes its actual graph/build/binding gates.
Native Audio acceptance and the33 focused fallback tests remain open. All owned
workloads ended and the five-minute window was returned at03:05 CDT.

| Actual phase | Result | Meaning |
| --- | --- | --- |
| NMT probe graph7cec8e51 | Exact app win-x64 and two RID-empty Shared producer path/count/hash gate passes. | Corrects the failed R4/R5 tool graph; it does not qualify Audio behavior. |
| Probe-only Full build |23warnings/0errors,31.97s, refs=false. | Retained Windows935 and exact Shared15d payloads remain unchanged. Existing tool/dependency findings remain recorded. |
| New probe source binding | Four authored documents/four occurrences; one new PE/PDB pair and17 payload files pass. | Passive inspection loads no assembly. The actual executed app remains935. |
| Native Audio attempt | Process74152 exits0xC000027B before result JSON; stdout/stderr empty. | No Audio observation or listening/lifecycle pass. Not timed out/forced; process absent, lease released, cleanupFailures empty. |
| Shared linked classifier build ee8cd55f | SDK328warnings/0errors in54.36s; preserved-input guard passes. Strict changed-file gate rejects six findings: one RCS1194 and five CA2201. | Compilation is established. The33 tests and source binding did not run. |

The native diagnostic successor subscribes before XAML initialization and prints
unhandled exception details to the existing stderr without setting Handled or
changing assertions. This successor is unbuilt/unexecuted; the failure's cause
is not yet established. The class-constructor and native-HRESULT test findings
have separate source-only corrections awaiting a new build; old receipts are not relabeled as a pass.

NMT's current VAB candidate dfcfeb40 and ongoing KAT work did not enter this batch.
Portable SFX88 remains attached to its original cfa4b084 proof. No application or
Shared dependency rebuild, pin change, Corefixture10, repeat112/88, native retry,
new capture, or broader release acceptance was performed.

[Machine-readable results and hashed evidence](validation/foundation-probe-fallback-qualification-20261020.json)
retain the exact freezes, source identities, build logs, binding and failure receipts.
