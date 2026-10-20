# Probe and fallback qualification â€” October 20, 2026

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
