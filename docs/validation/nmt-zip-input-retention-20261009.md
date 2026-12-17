# Neversoft retained ZIP input

Runtime: `16c729695a2a1439d6bce6b8fd46d1fbe7cd57ef` in the canonical
Neversoft checkout. Recorded and working Shared pin remains
`09f6610ca10afb936c926e3ad578a0fbe92de201`. This closes the ZIP caller's
catalog-to-extraction ownership gap within M3; the complete program remains open.

The independent Archive pane and CLI now list and extract one original stream.
Shared input ownership supplies child leases acquired before work is queued.
The application adapter serializes cursor access and callbacks, retires replaced
or unpublished candidates after work drains, and retains failed cleanup handles
for retry. The previous valid GUI input remains selected when replacement fails.
Public QZip wrappers, naming, progress, cancellation boundaries, output folders
and exit behavior remain. Other archive formats keep their existing path behavior.
Retaining a stream is not a general immutable-byte snapshot guarantee.

Acceptance against this source:

- Release/Full portable first build: **935 warnings, 0 errors**, including four
  test-only async findings subsequently fixed. Final incremental Full build:
  **622 warnings, 0 errors**, with unchanged production source.
- Release/Full x64 Windows final build: **344 warnings, 0 errors**. The first
  build's eleven missing-brace findings were fixed. No final component diagnostics.
- **44 focused tests pass**; one explicit broad corpus sweep remains unrun.
  Tests cover original-stream ownership, cancellation, overlapping jobs,
  callback drainage, failed-retirement retry, real verbose CLI naming, and the
  two original PC/GameCube THAW fixtures.
- **Nine actual GUI checks pass**: both original listings, explicit TestOutput
  destinations, six byte-exact outputs, replacement and source preservation.
  Independent bounded STORE-header hashes verify exports. The previous source
  permits an exclusive read after replacement; both permit it after shutdown.
  Normal application exit **0**, empty stderr; both captures reviewed.

Actual [PC archive](../../../NeversoftMultitool/TestOutput/zip-input-retention-20261009/archive-pc-extracted.png)
and [GameCube archive](../../../NeversoftMultitool/TestOutput/zip-input-retention-20261009/archive-gc-extracted.png)
screenshots show the retained native pane. Five harness attempts remain recorded:
separate PickerHost discovery, filename Edit identity, dropdown-child ambiguity,
folder Edit identity and a ProgressBar without a readable UIA value. The final
batch resumed the completed PC extraction, verified its terminal status and
bytes, then executed GameCube replacement/extraction; no application repair was
required by those harness corrections.

The [machine receipt](nmt-zip-input-retention-20261009.json) identifies ten
committed source paths, supporting inherited test sources, four built payloads,
two unchanged fixtures, commands, earlier gates and actual GUI evidence.
The six disposable exports total **98,724 bytes** and are retired after recording
their hashes. No source, corpus or payload copy was made. Owned GUI/build/test
jobs are terminal and the named checkout compiler server is shut down.

Other archive formats, loaded cancellation/picker shutdown races, broader GUI,
fidelity, platform, quality, licensing and release acceptance remain open.
Four original staged deletions and unrelated source/README/license changes are
preserved. No Shared runtime/pin, peer source/pin, WSL, backup or publication change.
