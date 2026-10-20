# Probe and fallback qualification - October 20, 2026

The Shared fallback component now passes all 33 focused tests and its source/payload
checks. Native audio and selected VAB/KAT acceptance remain open. The latest build
window ran from04:43 to04:53 CDT, with an explicit extension to04:54; every owned
process and lease was closed before RETURNED.

| Component | Latest verified result | Remaining work |
| --- | --- | --- |
| Shared codec-fallback classification | R3 Full build:322 warnings/0 errors,55.01s; zero changed-source findings.33/33 tests across8 methods pass, no failures/skips. Three source documents match the compiled/executed test PE/PDB; process and lease closed. | Consumer adoption and actual native fallback remain separate. Qualified source0a6ab053 contains linked implementationd624a831. |
| NMT native audio probe | R8 exact graph, Full23/0/23.93s and four-document source/payload binding pass. Correcting the stylesheet URI admits the native window. | Audio tab construction then fails in `LiveText.Keys`. The receipt contains zero observations: all9 lifecycle assertions are unreached. A missing detached localization owner is strongly supported by source; no lifecycle reducer defect or success is established. |
| NMT selected VAB/KAT PCM | R2 runtime Full315/0/2m33.61s passes its changed-source gate. Test project compiles662/0/1m56.64s; retained inputs match. | Its strict test-quality gate rejects15xUnit1051 cancellation findings and15IDE0011 brace findings.154cases/76methods and binding did not run. Runtime code need not be rebuilt solely for those test-source corrections. |

The native process53212 exits1 without timeout or forced termination; it is absent,
its lease is released and cleanupFailures is empty. This differs from R6/R7's
0xC000027B launch crash. Its managed failure receipt identifies the later tab
construction failure, rather than an audio lifecycle assertion failure.

The source-only fixes are now committed in NMT: `fd882258` forwards ordinary test
cancellation and adds braces; current `2d683fa3` retains eager existing localization
owners while deferring unowned declarations through Shared's existing API. Exact
Shared pin `15d3458e` is unchanged. Neither correction has been built or executed.
A purposeful Windows application build and matching
probe are required before rerunning the native checks; retained Windows935 does
not contain the new localization repair.

The next portable batch builds only the changed test project and reuses the
accepted R2 runtime and its original receipt. Functional execution eligibility,
source identity, source-quality acceptance and overall qualification are separate;
a compiled test payload may run even if style findings keep quality acceptance open.

[Machine-readable results and hashed evidence](validation/foundation-probe-fallback-qualification-20261020.json)
retain this batch in `latestWindow`, the04:17 attempt in `previousWindows`, and the
original03:01 records at the top level. The earlier strict failures remain failures.
No application/dependency rebuild, consumer pin change, old88/112/Core144 repeat,
new media sample, broader platform check or release validation occurred.
