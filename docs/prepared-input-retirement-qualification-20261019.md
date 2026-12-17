# Prepared-input qualification: partial result

Shared's repair is functionally qualified. AWE's portable build passes, but the
combined consumer gate remains open. No Windows or GUI phase was run after its
test failure.

| Source | Actual result |
| --- | --- |
| Shared `a4f4a914` | Full Release build: 759 warnings, zero errors; 144/144 tests pass, zero skips. Three actual PE/PDB pairs, 17 executable documents and 24 source occurrences match. |
| AWE `98df9f88`, exact Shared `3f35ea72` | Full portable build: 557 warnings, zero errors. Tests: 51 pass, one fails, zero skips. |
| AWE successor `3fa18acc`, same pin | Only the failing test's final cleanup now checks file existence. Assertions and runtime are unchanged. This successor has not been built or tested. |
| NMT `dfbf7628`, exact Shared `0a2093e6` | The planned Windows-only phase was not started. Earlier portable/test results are unchanged. |

All original 51 AWE cases pass. The added storage-order case fails in its final
cleanup because `File.Delete` receives a path whose directory was already removed
by successful ordered retirement. The original failure, its committed source and
the 51/52 receipt remain available; they are not relabeled as a passing run.

The two test processes exited normally (Shared exit 0, AWE exit 2), are absent and
released their coordinator leases. No timeout or forced termination occurred.
The build window was returned to Bethesda before further source/report work.

The next batch needs the corrected AWE test-project build and tests, then Windows
compilation and source/payload correspondence. Passing Shared evidence can be
reused while its executable sources and payloads remain identical. NMT still
needs its separate Windows-only check. Actual GUI retirement, cancellation,
source replacement and shutdown acceptance remain open.

Analyzer debt is separate. The scoped receipt records findings rather than
waiving them: confirmed actionable new findings include `CA2215` in Shared's
output fixture and `CA1068` on AWE's injected CLI factory seam. Test-file findings
also need scoped remediation or justified exceptions. A passing build does not
complete that work.

The [machine-readable receipt](validation/prepared-input-retirement-20261019.json)
contains exact source commits, pins, counts, process identities and original
receipt hashes. The evidence remains under
`TestOutput/prepared-input-retirement-qualification-20261019`, with seal
`2d37239e3cf98b72c0d03880c6e8a9ce0305d53880e3304be73c277184ee3d15`.
No source was authored in consumer submodule copies; the compatibility pin uses
16 exact canonical Git blobs. Application locks, READMEs and NMT's four staged
deletions were preserved.
