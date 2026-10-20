# NMT prepared-playback retirement source checkpoint

NMT `785fd9c832103b7df19d64f5410dba1efc29e460` commits the four audio/input
adapters, their tests and exact Shared pin
`15d3458e67a4feb407f10175684ff40049069606` together. This is **committed
implementation and consumer source adoption**, not build, test or playback
acceptance. It continues milestones 2, 3 and 6; the six milestones and TB1–TB6
remain in scope.

Ordinary audio, VAG and XA now keep failed prepared storage ahead of their
borrowed input retirement. Source-error normalization preserves process and
storage owners through aggregate failures. Process retirement remains first;
input cursors, snapshots and the encompassing source remain held until their
prerequisites finish. The implementation reuses existing Shared ownership and
NMT adapters. It adds no decoder, playback clock or payload-buffering service.

The Shared compatibility checkpoint was created in the canonical repository,
from NMT's previous `0a2093e6` pin, using seventeen exact `a4f4a914` Git blobs.
No framework source was authored in the consumer submodule. The earlier AWE
sixteen-file list was insufficient for NMT: its new Original-export tests also
need `OriginalExportTestStream.cs`, blob
`1abfcc92d7bb07b965cc9cc4b1bb693f1d6e1549`. NMT's existing named staging and
its dependencies remain unchanged. Canonical Shared HEAD/index were preserved
while creating the compatibility ref; this document is a later metadata change.

Seven appended methods provide fourteen new literal cases. The four directly
affected classes now contain 41 methods / 63 cases, with all original test bodies
and assertions preserved. The future affected cohort additionally includes input
admission, observed reads and named archive-video staging: **112 cases / 66
methods are planned, none executed for this checkpoint**. Source review found
and closed the mixed aggregate process/storage ordering gap. Static review and
authored case counts do not establish runtime behavior.

The fixture observes real nonrecursive cleanup failure of returned Shared
storage, then attaches that exact owner to controlled source failures. These
are adapter marker-contract tests, not injection into Shared's creation path.
The independent canonical Core creation tests retain their original evidence.

The application checkpoint preserves README and 25 lock files, the four
inherited staged SampleGenerator deletions and unrelated work. It contains the
implementation being prepared for testing, rather than only a submodule bump.
See the [NMT component note](../../NeversoftMultitool/docs/prepared-playback-storage-retirement-20261019.md)
and [source receipt](validation/nmt-prepared-playback-retirement-source-20261019.json).

Next acceptance is one coordinated portable test-project build, the affected
cohort, Windows build and actual source/payload correspondence. Native playback,
replacement/cancellation/shutdown, real-codec behavior, allocation benchmarks,
analyzers and platform/publish readiness remain open. R2's earlier NMT Windows
result applies to `dfbf7628` / `0a2093e6`; it does not qualify this successor.
