# Probe and fallback qualification - October 20, 2026

The Shared fallback component passes all33 focused tests and its source/payload
checks. NMT selected VAB/KAT passes the corrected154-case portable cohort and
source binding. R9 now builds and binds the Windows localization repair; native
audio reaches its assertions and fails the reset-reentry check. The Windows window
returned05:30 CDT, before the05:31 extension ended. Every owned process and lease
was closed before RETURNED.

| Component | Latest verified result | Remaining work |
| --- | --- | --- |
| Shared codec-fallback classification | R3 Full build:322 warnings/0 errors,55.01s; zero changed-source findings.33/33 tests across8 methods pass, no failures/skips. Three source documents match the compiled/executed test PE/PDB; process and lease closed. | Consumer adoption and actual native fallback remain separate. Qualified source0a6ab053 contains linked implementationd624a831. |
| NMT native audio probe | R9 Windows app Full293/0/3m28.46s, zero changed-driver findings; app2 binding passes. Exact graph, probeFull23/0/27.31s and probe4 binding pass. Localization and actual source publication work. | Native assertions:2pass/1fail/6unreached. Assertion3 `audio-synchronous-native-reset-reentry-joins-published-marker` fails; no completed Audio9 acceptance. Probe quality retains two reflection diagnostics. |
| NMT selected VAB/KAT PCM | R3 test-only Full632/0/1m42.70s clears all30 affected findings.154/154cases across76methods pass, zero failures/skips,2.829s. Binding matches13documents/17occurrences to the actual execution payload. | Accepted R2runtime315/0/2m33.61s is retained without rebuilding. Mutable-source reread/direct-output limitations, native listening/playback and broader release acceptance remain open. |

The latest native process53276 exits1 without timeout or forced termination; it is
absent, its lease is released and cleanupFailures is empty. Earlier R6/R7 launch
crashes and R8's zero-observation localization failure remain preserved. R9 reaches
the original assertions and fails the combined reentry condition; its receipt does
not identify which individual predicate failed. Production and probe source are
being traced before any behavioral repair or retry.

The fixes are committed in NMT: `fd882258` forwards ordinary test
cancellation and adds braces; current `2d683fa3` retains eager existing localization
owners while deferring unowned declarations through Shared's existing API. Exact
Shared pin `15d3458e` is unchanged. The portable test correction is qualified by R3.
The later documentation-only checkpoint `caacf744` is the actual R9 Windows source;
app/probe source binding confirms the localization correction is present. This
supersedes retained Windows935 only for the recorded scoped native check.

R3 built only the changed test project and reused accepted R2runtime and its
original receipt. Functional execution, source identity, source-quality acceptance
and overall component qualification all pass independently. One new test PE/PDB
pair and the retained runtime/deployment identities match; no runtime build was
repeated. The original R2test662/0 quality rejection and unexecuted154 remain
historical failures, superseded by this actual successor rather than relabeled.

[Machine-readable results and hashed evidence](validation/foundation-probe-fallback-qualification-20261020.json)
retain the04:43 batch in `latestWindow`, the actual05:14 test-only successor in
`portableTestSuccessor`, the actual Windows/native result in `windowsNativeSuccessor`,
the04:17 attempt in `previousWindows`, and original03:01 records at the top level.
Earlier strict failures remain failures. R9 purposefully rebuilds only the Windows
application and probe. No portable runtime/dependency rebuild, consumer pin change, old88/112/Core144 repeat,
new media sample, broader platform check or release validation occurred.
