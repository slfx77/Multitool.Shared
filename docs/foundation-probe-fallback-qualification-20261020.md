# Probe and fallback qualification - October 20, 2026

Shared codec-fallback classification and NMT selected VAB/KAT retain their
qualified portable results. R11 now passes all nine controlled native audio
lifecycle observations; its two existing S3011 findings still fail source
quality. Prepared-SND R2 passes its focused portable build,60-case run and final
source binding while reusing the accepted R1 runtime. Root reported the batch
terminal/RETURNED07:30 CDT before Bethesda resumed attempt8 at07:31.

| Component | Actual evidence | Remaining work |
| --- | --- | --- |
| Shared codec-fallback classification | R3 Full322 warnings/0errors,55.01s; zero changed-source findings,33/33cases across8methods and3-document source/payload binding. Source0a6ab053/implementationd624a831. | Consumer adoption and actual native fallback. |
| NMT selected VAB/KAT PCM | R3 test-only Full632/0,102.70s;154/154cases across76methods, zero failures/skips and13-document/17-occurrence binding. Accepted R2runtime315/0 retained without rebuilding. | Mutable-source/direct-output limits, native playback/listening and release acceptance. |
| NMT native audio | R11 sealbf253a1a atda98af76: graph, probe-only Full23/0,26.08s and4-document/4-occurrence binding pass against retained R9appcaacf744. Native73800:9/9pass, normal exit0, absent/leaseReleased/cleanupFailures0. | Two S3011 findings remain; sourceQualityAccepted=false. Controlled lifecycle only; ordinary fresh-source admission during failed cleanup, conversion, listening and release remain unqualified. |
| NMT prepared-SND PCM | R2 seal0d7fc1e5 atda98af76: test-only Full632/0,114.37s, zero owned findings;60/60cases/30methods in2.653s. Final5-document/6-occurrence binding accepts functionality, identity, quality and overall component qualification. Accepted R1runtime315/0 ata4f3884c retained without rebuild. | Nine unavailable corpus cases/three methods are omitted. The warmed allocation assertion passes only its fixture scope; process memory, native playback/listening and release remain unqualified. |

Historical R10 reports three callbacks; the final callback entered synchronously, returned
the same task and recorded no exception. Its original fields overwrite earlier
callbacks, so this does not establish every-callback correctness. The observed
failed conjunct is the exact-one callback count. A fixture correction now keeps
constant-storage AND accumulators and the first task/exception, requiring all
callbacks to enter before outer return and join the exact outer task. R11 now
passes that witness and the remaining held-lease/failed-root/retry/temp-retention
observations. Production reset code, nine observation names, arming, scenarios,
deadlines and cleanup are unchanged. This fixture correction does not demonstrate
a production lifecycle fix or qualify ordinary failed-source replacement admission.

R9's Windows app remains the actual localization build:293/0,208.46s, zero
changed-driver findings and2-document binding. R11 rebuilds only the corrected
probe; it does not rebuild or qualify the newer SND/Xbox runtime as a Windows
application. R9/R10 each retain their actual2pass/1fail/6unreached result. Original
SND R1 retains its633/0 test build rejected for S6966, with its cases/binding
unrun; R2 does not rewrite those receipts. Its preliminary `case-result.json`
still has identity/overall=false pending binding; final
`source-correspondence.json` supplies the accepted result. Earlier launch,
localization and rejected portable attempts remain historical evidence.

Current NMT is `a0a88e4c`, the actual-evidence documentation checkpoint after
Xbox's five-path source checkpoint `0e783c27`. Xbox is **UNBUILT / UNEXECUTED**.
Both successful workloads were sealed/executed at `da98af76`; later source/docs
checkpoints are not relabeled as executed inputs. Shared HEAD before this
record update is `4433a01a`; NMT's Shared pin remains exact15d. Updated guarded
SND documentation makes that source-guard snapshot historical; no guard replay
or new workload is performed by this record update.

[Machine-readable results and hashed references](validation/foundation-probe-fallback-qualification-20261020.json)
keep each attempt under its actual source. Latest results are
`nativeEveryCallbackSuccessor` and `sndPreparedPcmSuccessor`; historical R10 is
`nativeDiagnosticSuccessor` and SND R1 is `sndPreparedPcmAttempt`. Prior successful
Core33 and VAB/KAT154 are not repeated. No pin/dependency changes, new media,
whole-application completion or release acceptance follow from these checks.
