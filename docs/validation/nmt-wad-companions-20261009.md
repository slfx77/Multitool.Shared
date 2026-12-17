# Neversoft retained WAD companions

Runtime: `4d307c79fe88d0eb057ae260e87f4c86a77eaccc` in the canonical NMT
checkout. Recorded and working Shared pin remains
`09f6610ca10afb936c926e3ad578a0fbe92de201`.

GUI and CLI now retain the original WAD and the exact selected HED set through
Shared input ownership and child leases. Discovery runs once; same-stem precedence,
the e/f/g/i/s selector order, sector interpretation, deduplicated language provenance,
skip rules, entry callbacks and output names remain. Shared bounded range streams
and staged publication replace entry-sized raw buffers. Failed copies preserve an
existing destination and earlier successful outputs. Ordered retirement resumes
the same failed input without repeating completed releases.

The non-GUI partial was extracted into `WadArchiveLanguageIndexes.cs`, retaining
public discovery methods. Ordinary public listing still requires only its HED;
localized listing keeps its original WAD-length validation. Archive inputs remain
independent of Explore. No Shared runtime, consumer pin or Bethesda file changed.

Validation of the actual consumer:

- Full Windows build: **344 warnings, zero errors**. Coherent Full portable build:
  **931 warnings, zero errors**; after test-only repairs, **622 warnings, zero errors**.
  Existing diagnostic debt remains; no finding appeared in the affected files.
  Both builds used the maintained coordinator, one node, default memory admission
  and `--no-restore`. These are not clean recursive restore or publish evidence.
- **136 focused tests pass**, including 20 new streaming/lifetime cases and six
  new CLI cases. Three skips comprise one explicit test and two case-only filename
  cases unsupported by this Windows directory. The explicit Proving Ground test
  was then run separately and passed: all five real indexes, **6,791 authored rows**,
  **4,706 union entries** and every name/range/provenance field independently matched.
  This gate lists metadata; it does not extract all 146,342,208 represented bytes.
- **Ten actual GUI checks pass**. The original THPS3 PS2 RIO WAD and its HED produce
  36 exact outputs. A small independently authored five-index set produces five
  deduplicated outputs. All **41 outputs / 1,187,539 bytes** match independent hashes.
  Selection retains every current WAD/HED; replacement releases the previous pair.
  Normal shutdown reports **exit 0**, empty stderr and exclusive-read availability
  for all **eight unchanged source files**.
- Post-build scoped WinUI review found no actionable introduced issue. Input
  preparation stays on the existing worker; failed/unpublished roots remain
  reachable; extraction captures its child before queueing; shutdown drains and
  retries existing owners.

[Actual Archive capture](../../../NeversoftMultitool/TestOutput/wad-companion-20261009/archive-wad-extracted.png)
shows the localized entries after successful extraction. It is UI evidence, not
model-rendering evidence. [Machine receipt](nmt-wad-companions-20261009.json)
records eleven committed source paths, four built payload hashes, supporting test
sources, original fixture hashes, commands, prior failures and cleanup. Supporting
tests match this commit; the wider inherited working tree is still not clean.

The first test run had three oracle failures: obsolete source text for the former
inline WAD dispatch, and two assumptions that System.CommandLine preserved the
caller's exact cancellation token rather than supplying its linked token. Actual
CLI behavior tests replace the obsolete dispatch assertions; canceled-token,
output, callback and retirement checks remain. Final rerun passes.

All 41 disposable exports were individually containment/hash checked and removed;
empty directories remain. Retained evidence is approximately **1.64 MiB**, including
the tiny synthetic inputs. Owned GUI/build/test jobs ended and the named compiler
server was confirmed absent. No WSL, backups, corpus/payload copies or publication.
Four inherited staged deletions and unrelated changes remain preserved.

Open: case-ambiguity checks on an applicable filesystem; loaded GUI interruption
and injected HED-open/disposal failures; PAK/PAB ownership; compressed PRE/BON1 and
other buffering; full fidelity/quality/licensing and platform/release gates. Next
is PAK/PAB companion handling through the existing Shared ownership and operations.
The full M1-M6/TB1-TB6 program remains active.
