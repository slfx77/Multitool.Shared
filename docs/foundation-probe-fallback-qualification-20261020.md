# Probe and fallback qualification - October 20, 2026

Shared codec-fallback classification and NMT selected VAB/KAT retain their
qualified portable results. The latest R10 native probe identifies an incorrect
exact-one callback assumption in its fixture. Prepared-SND runtime compilation
passes; one test-only analyzer finding stops the60-case batch before execution.
All owned processes and leases were terminal at RETURNED06:47 CDT.

| Component | Actual evidence | Remaining work |
| --- | --- | --- |
| Shared codec-fallback classification | R3 Full322 warnings/0errors,55.01s; zero changed-source findings,33/33cases across8methods and3-document source/payload binding. Source0a6ab053/implementationd624a831. | Consumer adoption and actual native fallback. |
| NMT selected VAB/KAT PCM | R3 test-only Full632/0,102.70s;154/154cases across76methods, zero failures/skips and13-document/17-occurrence binding. Accepted R2runtime315/0 retained without rebuilding. | Mutable-source/direct-output limits, native playback/listening and release acceptance. |
| NMT native audio | R10 graph, probe-only Full23/0,30.86s and4-document binding pass against retained R9appcaacf744. Native12092:2pass/1fail/6unreached, normal exit1, absent/leaseReleased/cleanupFailures0. | Corrected every-callback fixtureac241325 is unbuilt/unexecuted. Audio9 acceptance and two existing reflection warnings remain open. |
| NMT prepared-SND PCM | R1 at a4f3884c/exact15d: runtimeFull315/0,137.32s, zero owned findings. Test project compiles633/0,101.48s, but strict quality rejects one S6966 async-read finding. |60cases/30methods and source binding did not run. Test-only correction `da98af76` is committed, unbuilt; next build/execution/binding reusing this runtime. The16new cases and allocation assertion are unexecuted. |

R10 reports three callbacks; the final callback entered synchronously, returned
the same task and recorded no exception. Its original fields overwrite earlier
callbacks, so this does not establish every-callback correctness. The observed
failed conjunct is the exact-one callback count. A fixture correction now keeps
constant-storage AND accumulators and the first task/exception, requiring all
callbacks to enter before outer return and join the exact outer task. Production
reset code, nine observation names, arming, scenarios, deadlines and cleanup are
unchanged. This is a test correction, not a demonstrated production lifecycle fix.

R9's Windows app remains the actual localization build:293/0,208.46s, zero
changed-driver findings and2-document binding. R10 builds only the diagnostic
probe at1c01c7af (checkpointa4f3884c); it does not rebuild or qualify the newer SND
runtime as a Windows application. R9/R10 failures, earlier launch/localization
failures and rejected portable builds remain historical evidence.

[Machine-readable results and hashed references](validation/foundation-probe-fallback-qualification-20261020.json)
keep each attempt under its actual source. Current R10 is
`nativeDiagnosticSuccessor`; SND R1 is `sndPreparedPcmAttempt`. Prior successful
Core33 and VAB/KAT154 are not repeated. No pin/dependency changes, new media,
whole-application completion or release acceptance follow from these checks.
