# Neversoft DDX retained extraction — October 9, 2026

Runtime `c0793ecf` keeps GUI/CLI listing and extraction on the original selected input. Existing Shared leases, bounded ranges and staged output replace per-entry payload buffering. The DDX grammar, arbitrary bytes, zero entries, duplicate overwrite order, path preflight, callbacks and entry-boundary cancellation remain compatible. `ReadAllEntries` remains a separate buffered API.

Full Release portable and Windows builds pass (931 and 344 existing warnings, no changed-file diagnostics). All 69 focused cases pass, including 17 new cases for bounded copying, partial failures, retained ownership and CLI compatibility. The original regression tests remain unchanged.

Nine actual GUI checks pass. Two independent synthetic archives produce four exact outputs totaling 56 bytes. Both listings reach 100%; replacement releases the old input and normal shutdown (exit 0, empty stderr) releases the final input. [Actual reviewed screen](../../../NeversoftMultitool/TestOutput/ddx-retention-20261009/archive-ddx-extracted.png).

The [machine receipt](nmt-ddx-retention-20261009.json) binds eight committed sources, four actual payloads, fixtures and terminal evidence. Validation used the preserved dirty consumer; clean recursive/release qualification and original-corpus rendering remain open. Exports and original build logs were removed individually after hash verification; logs remain losslessly compressed and the exact owned compiler is stopped. No Shared runtime or pin changed.

Next: dynamic tool localization. All remaining M1–M6/TB1–TB6 obligations remain active.
