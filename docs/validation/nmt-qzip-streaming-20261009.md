# Neversoft bounded QZip extraction

Runtime: `cbae671626529351681e29cd80a99a37d6b5714f` in the canonical
Neversoft checkout. Recorded and working Shared pin remains
`09f6610ca10afb936c926e3ad578a0fbe92de201`. This closes one M3 buffering slice;
the six milestones and TB1–TB6 remain open.

QZip now retains one file handle across its internal listing, extraction and
progress callbacks. STORE and DEFLATE payloads flow through Shared's borrowed
range stream and staged-output writer using one 64 KiB buffer. It preserves
local-header order, repeated-name overwrites, path preflight, declared-length
policies, complete encoded-range reads and cancellation between completed entries.
The public method and existing GUI/CLI operation dispatch remain compatible.

The intentional failure-publication repair preserves an existing destination
when reading, decoding or writing its replacement fails. Earlier successful
outputs remain available; empty parent directories can remain after failure.

Acceptance against this source:

- Coordinated Release/Full portable build: **931 warnings, 0 errors**.
- Coordinated Release/Full x64 Windows build: **344 warnings, 0 errors**.
- **32 focused tests pass**, including 13 new streaming cases and the existing
  operation/CLI checks and two original THAW fixture cases. The explicit
  all-QTex corpus sweep was not run.
- No diagnostics in the three changed files. Existing diagnostic debt remains.

The [machine receipt](nmt-qzip-streaming-20261009.json) records the three
committed source paths, supporting test-source hashes, four actual payloads,
two original fixture hashes and commands/results. Supporting inherited test
changes are identified separately rather than represented as committed source.
Evidence occupies about **0.99 MiB** under
`NeversoftMultitool/TestOutput/qzip-streaming-20261009`; no payload or corpus copy
was made. Synthetic test directories are retired by their test owners.

This does not close the caller's earlier catalog-to-extraction path reopening:
the GUI and CLI can still list an archive before the operation opens its retained
handle. The next slice will retain the ZIP input across that interval, using the
existing ownership contracts and keeping Archive independent from Explore.
Other archive readers, broader GUI/corpus/platform/quality/licensing and release
acceptance remain open. No new GUI acceptance is claimed for this processing change.

Four staged SampleGenerator deletions, inherited source/test/README/license
changes, Shared dirty files and peer work/pins remain preserved. No WSL,
routine backup, hosting, push, package or release operation was performed.
