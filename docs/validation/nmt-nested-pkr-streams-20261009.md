# Neversoft nested PKR streams — October 9, 2026

**Current NMT nested PKR streaming checkpoint (October 9):** Runtime **6f901ecb**
extends the existing bounded PKR snapshot to compressed nested/in-memory entries.
`BufferArchiveFileSystem.OpenRead` borrows the exact retained compressed slice,
then returns an independently owned decoded snapshot; no second stored-entry or
full decoded managed array is created on this route. Parent-container/index bytes,
weak-cache reloads, `ReadEntry` arrays, raw entries, companions and other codec
backends remain. Exact clean recorded/working Shared **56ebdd27** is unchanged.
Full portable **939/0**, Windows **338/0**;
**63 focused passes/0 failures/0 skipped**,
**0 explicitly not run**. Two source/test paths, six unchanged dependencies
and 29 locks stayed fixed; source/consumer/test/Windows payload correspondence is recorded.
No final scoped findings; inherited diagnostic debt remains.
No GUI, original-game archive fidelity, global memory/performance, clean recursive,
Linux/macOS publish or release acceptance is claimed. Other formats' buffered read
fallbacks, QB whole-payload parsing, BON1 decoded surfaces/encoder workspace and
eager DDX texture-companion dictionaries remain; DDX extraction is already bounded.
Full M1-M6/TB1-TB6 and deferred application acceptance remain active.

The five selected test classes cover the new nested-PKR adapter and unchanged
snapshot/archive contracts. Original byte-reader comparisons and explicit expected
bytes exercise duplicate-name occurrences, padding, decoded length admission,
seek behavior, owner survival, cancellation and unchanged byte/raw fallbacks.
New deterministic tests do not exercise weak-cache collection/reload after GC.
During-read cancellation remains covered by unchanged `PkrEntrySnapshotTests`.

For a cached parent, work is O(stored + decoded) time, fixed-size codec/copy/drain
scratch and O(decoded) temporary disk. Existing container/index memory and external
reload costs remain. The caller retains the archive/source lease; returned cursors
own their decoded temporary file. No new Shared runtime, public framework, codec,
pin, output schema, CRC policy or parent-container allocation policy was introduced.

The prior file-backed PKR Windows external-truncation fixture gap and combined
malformed-codec/truncated-container error-order edge remain historical limitations;
this nested-memory adapter does not close them. Full consumer gates use normal
coordinator admission, Full analyzers, Release and --no-restore. Inherited dirty
files, README and four staged deletions remain outside this two-path commit.
Owned terminal logs and the published claim draft are byte-verified before bounded
retirement. No corpus, backup or payload copies are made.

[Machine receipt](nmt-nested-pkr-streams-20261009.json).
