# Neversoft native archive model previews

NMT runtime `a7e8043ab97c02f99bc1bde5309b65762f5ebac5` retains its exact
Shared pin `7229247640ab3084da9874f08333255969938b30`. This completes the bounded
archive-admission component, not the full application migration or renderer parity.

Supported static DDM models now use the existing Shared native viewer from loose,
root-archive and nested-archive inputs. The existing material, deformation and level
capability gates retain compatibility rendering for unsupported content. Parsing,
texture companions and export behavior are unchanged.

The scan owner captures each original archive table and its ancestor entry ordinals.
Duplicate parent and leaf names remain distinct after filtering, table reordering or
different opening order. Root references retain their existing representation.
Nested references are presentation identities; the root stream API remains root-only.
Preview preparation requires the exact row owner and bound source snapshot, retaining
the existing lease through presentation. Source navigation uses the retained row and
current inspection domain, never a parsed display string.

## Validation

- Full Windows build: **348 warnings, 0 errors**. Full portable/test build:
  **933 warnings, 0 errors**. No diagnostics in the six changed files; existing
  diagnostics, including dependency warnings, remain outstanding.
- **66 focused portable tests passed, 0 skipped**, including nine new occurrence
  cases plus existing ownership, root identity, DDM admission and export-lifetime cases.
- Actual GUI: Maps-first discovery, two nested models, textured native previews,
  rasterized-triangle inspection with separate ancestor identities, panel collapse,
  exact second-row source reveal, refresh clearing old inspection, replacement-source
  native preview/picking, and normal exit **0** with empty stderr passed.
- The reused archive fixture can be opened exclusively after shutdown. Its hash is
  unchanged. No new corpus copy, backup, payload copy, WSL startup or publication.

Actual images: [first occurrence](../../TestOutput/nmt-native-archive-20261008/first-native-inspection.png),
[second occurrence](../../TestOutput/nmt-native-archive-20261008/second-native-inspection.png),
[source reveal](../../TestOutput/nmt-native-archive-20261008/source-reveal.png),
[after refresh](../../TestOutput/nmt-native-archive-20261008/after-refresh.png).
The previous [compatibility preview](../../TestOutput/nmt-mesh-archive-lifetime-20261008/nested-model-preview.png)
is historical visual context, not a pixel-parity oracle.

[Manifest](../../TestOutput/nmt-native-archive-20261008/manifest.json) records all six
source and three built-payload hashes. Adjacent build logs, focused-test output,
GUI checks, inspection text and process receipts retain the exact evidence.

## Remaining acceptance

Root-only archives have portable identity coverage but were not separately opened
in this GUI batch. Full archive-family coverage, pending-decode replacement,
forced cleanup retry, all material/animation fidelity, platform publishes and
repository-wide quality remain open. GUI export confirmation remains the separate
PickerHost limitation recorded in the preceding component. The existing 334 KB
fixture remains under that earlier cleanup-review rejection; no deletion was retried.
The first capture was occluded and corrected by target activation; a final capture
raced normal shutdown, after which the window disappeared and the process exited 0.
