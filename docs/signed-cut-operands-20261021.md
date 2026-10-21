# Signed-cut operand diagnostics — 2026-10-21

This addition explains the operands behind a winning `SignedCut` or `NativeSignedPrefixCut` in the existing optional native-position attribution. It adds diagnostic evidence, not a tighter bound or a new conversion policy. [Source-bound callable review](complexity/signed-cut-operands-20261021.json).

Each selected axis retains four value-only rows: the descendant point coefficient, actual destination-world interval, authoritative reference interval and admitted symmetric component error. It also retains the ancestor's signed dot and the separate signed descendant prefix before combination. At most three axes retain winners; no history or proof owner is retained. A different winning proof kind clears these operands. The terminal snapshot exposes them as the additive internal `cutOperands` field; existing public CLI result fields remain unchanged.

Arithmetic order, clipping, zero-term handling, finite admission, strict winner comparisons and tie behavior are unchanged. Source and destination execution losses remain independent and fully charged. Copied interval boxes establish no covariance or permission to cancel uncertainty. Tolerances, work limits and conversion acceptance decisions are unchanged.

With diagnostics requested, strict winner changes add fixed copies of four rows; there are at most three winning lanes per visited ancestor, with the existing 256-ancestor ceiling. Diagnostic-free calls skip the new descriptive scratch/writes. No normal-path heap allocation site is added, although the existing fixed attribution values grow. Optional terminal serialization adds eighteen short arrays and one fixed dictionary per available axis, holding 32 numeric values. These bounded copies and serialization costs sit outside the unchanged charged proof work. This static review provides no measured performance, elapsed-time or memory-use claim.

| Full Release/net10.0 build | Warnings / errors | Diagnostic coverage |
| --- | --- | --- |
| Core | 187 / 0 | Console capture was partial; affected Core diagnostic clearance remains unverified. |
| Media | 206 / 0 | Complete log clears changed files. |
| Core.Tests R3 | 324 / 0 | Complete log clears the corrected test source; unchanged runtime and Media.Tests remain protected. |
| Media.Tests R2 | 291 / 0 | Complete log clears changed files, including all seven repaired CA1861 findings. |

The Media.Tests R2 repair only reuses named constant expected arrays; assertions and values are unchanged. Runtime and Core.Tests products were preserved for that test-only repair. Root verified source/PDB correspondence and protected/copied dependency hashes before the first execution. Inherited diagnostic debt remains open. Initial build priorities were unrecorded; the initial Media.Tests run was corrected from Normal to BelowNormal. R2 and focused tests use guarded BelowNormal priority.

The [first Core execution](../TestOutput/signed-cut-operands-20261021/actual-r1/core/cases.xml) completed **12 cases: 11 passed, 1 failed, 0 skipped**, with normal exit 2, no timeout, drained output and a released lease. Media correctly did not run. The new test incorrectly required signed operands for every axis: the existing leaf Z winner is `DestinationPath`, evaluated before unqualified local rounding disables later path candidates, and correctly has no signed-cut operands.

The corrected test asserts exact kinds `SignedCut`, `SignedCut`, `DestinationPath`, requires absent operands for Z, and retains all four operand-row checks for X/Y. Original numeric bounds, cut depths, work count and diagnostic-off equality remain unchanged; production code is untouched. Its Core.Tests R3 Full build passes324warnings/0errors and the corrected **14cases/11methods all pass**, with zero failures/skips, normal child exits, drained logs and released leases. [Current scoped qualification](validation/signed-cut-operands-20261021.json). The parent invocation initially misreported failure by reading stale LASTEXITCODE after the successful script; root used actual XML/terminal receipts and did not rerun tests. No reader query, complete conversion, fidelity acceptance or release qualification is established. Original candidate manifests, plans, reviews and failure receipts remain unchanged history.
