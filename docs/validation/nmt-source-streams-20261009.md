# Neversoft bounded TRG/PKR source streams — October 9, 2026

**Current NMT TRG/PKR streaming checkpoint (October 9):** Runtime **f1097a6b**
reuses pinned Shared bounded snapshots for forward-only TRG encoded input and
compressed disk-backed PKR decoded input. Exact clean recorded/working Shared
**56ebdd27** is unchanged. Seekable TRG input still parses directly; cancellation
flows through existing metadata/detail/export callers without changing parser or
export membership. File-backed PKR OpenRead retains exact eager decoded-size
admission, encoded/decoded limits, original occurrence, opaque trailing padding,
read-only MemoryStream seek behavior and borrowed archive/source ownership.
Full portable **314/0**, Windows **338/0**;
**73 focused passes, 0 failures, 0 skipped**, with
**0 explicitly not run**. Fourteen source/test files and 29 locks stayed fixed;
committed-source and actual consumer/test/Windows payload hashes are recorded.
There are no final scoped findings; inherited diagnostic debt remains.
The initial focused run remains **72 passes/1 failure
of 73 cases**. The preserved MemoryStream comparison caught the
snapshot wrapper returning IOException for seek integer overflow, where the
original returns ArgumentOutOfRangeException with parameter `offset`.
Production cursor handling was repaired; the original test assertions are unchanged.
The selected successor gates qualify the repaired bytes, rather than the earlier
passing portable build or failed test run.

These snapshots bound staging memory; TRG parsed structures/QB byte parsing,
other compressed or memory-backed archive fallbacks, BON1 decoded surfaces/encoder
workspace and eager DDX texture-companion dictionaries remain. DDX extraction
already uses retained bounded ranges and staged publication.
Windows read-only sharing prevents a normal writable truncation fixture. The
source repair preserves entry-qualified container EOF; combined malformed codec
and external truncation may still change failure ordering. No GUI, original-game
fidelity, clean recursive, Linux/macOS publish or release acceptance is claimed.
Full M1-M6/TB1-TB6 and deferred application acceptance remain active.

| Component | Implemented integration | Scoped acceptance |
| --- | --- | --- |
| TRG input | Existing parser receives direct seekable input or Shared fixed-buffer encoded snapshot; GUI metadata/details and exports pass cancellation | Actual selected portable parser/export tests and Full consumer builds; loaded GUI replacement remains open |
| File-backed compressed PKR OpenRead | Existing zlib semantics feed a strict-size disk snapshot; returned cursor owns only its temporary file | Bounded reads, eager length faults, padding, duplicate occurrences, borrowed owners, cancellation and MemoryStream seek checks |
| Ownership | Existing source/lease owners remain; snapshots retire on failure or returned-cursor disposal | Source-hashed review and selected runtime tests; Windows external-mutation fixture remains unavailable |

The coordinator used normal Full Release admission with --no-restore and bounded
build concurrency. Exact counts come from selected terminal receipts; earlier
attempts remain in the machine receipt rather than being relabeled as passes.
Working memory is fixed-size staging/codec buffers. Snapshot disk size follows
the encoded TRG or declared decoded PKR extent, and parser structures are still
application-owned allocations. TRG adds a public cancellation-token ParseTrg
overload while retaining the original one-argument overload. No new codec, CRC
policy, output schema, Shared runtime, pin, GUI framework or payload copy was added.
Independent repacking/recovery behavior and the existing byte APIs remain.

Inherited dirty files and four staged deletions are preserved. This is scoped
dirty-consumer evidence, not whole-application migration or release qualification.
Owned terminal logs and the published claim draft are verified before their
bounded retirement; hashes and compact receipts remain. No corpora are copied.

[Machine receipt](nmt-source-streams-20261009.json).
