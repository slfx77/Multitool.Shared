# Neversoft Models/Levels browser — October 8, 2026

NMT runtime `df5f2eea8cfd873d241cbdc0f22e4e2f8159882f` retains exact Shared
`7229247640ab3084da9874f08333255969938b30`. No Shared runtime changes or pin adoption
are part of this component.

Models and Levels now use one application adapter over Shared `ThumbnailGallery`,
`BrowserFilterToolbar`, view preferences, bounded thumbnail workers and the existing
512 MiB application disk cache. Original model rows remain authoritative for preview,
checks and exports. Search changes visibility; hidden checks remain exportable.
List and Thumbnail modes retain preview focus independently of export selection.
Pane-specific columns, original sorting, native/compatibility previews, map controls
and independent export inputs remain.

Ordinary supported static DDM props receive cached native offscreen artwork. The
original parser and material preparation feed the existing native admission gate;
declined thumbnails do not generate an unused compatibility GLB. Keys include the
actual primary/DDX/LIT bytes read by preparation, missing-companion state, source and
archive occurrences, recipe and output dimensions. Loading retires before source
leases; failed retirement remains owned. Per-item capture failure reports a diagnostic
and retires the failed native producer before further captures.

## Evidence

- **71 focused portable tests pass**, with no failures or skips: nine new thumbnail
  identity cases, 24 native DDM adapter cases, five filter cases, two scan-slicing
  cases, 22 output-planning cases and nine source-occurrence cases.
- Final Full Windows build: **348 warnings / 0 errors**, 3m01s. Full portable/test
  build: **933 warnings / 0 errors**, 3m03s. No diagnostics name this component's
  final source; existing repository and dependency debt remains.
- Actual GUI displays native artwork for two identically named models in separate
  nested PRE archives. Both independently preview as textured native models.
  Unchecking the second keeps the first preview. Searching `second.pre` hides the
  checked first row while retaining its preview and reporting **1 hidden** export.
  List/Thumbnail switching, clearing search and collapsing/restoring the file panel
  preserve preview and checks. Source refresh drains the old preview, resets the
  source rows and successfully regenerates both thumbnails and the second preview.
- Maps displays its explicit empty-level state for this model-only fixture. This
  does **not** establish actual Levels row or level-rendering acceptance.
- Original List preference restored. Final GUI exits **0**, with empty stderr;
  exclusive access to the reused archive succeeds after shutdown, and its hash is
  unchanged. No new corpus/payload copy was created.

[Native thumbnails and selected preview](../../TestOutput/nmt-mesh-browser-20261008/native-thumbnails.png)
and [filtered hidden export](../../TestOutput/nmt-mesh-browser-20261008/filtered-hidden-check.png)
are actual application screenshots. The [manifest](../../TestOutput/nmt-mesh-browser-20261008/manifest.json)
records 13 committed source hashes, three payload hashes and the fixture identity.
Adjacent logs preserve the initial failed build, subsequent analyzer repairs and
the first GUI's capture-budget failure. The zero multisample budget was corrected
to 32 MiB before final GUI acceptance; cleanup now isolates failed capture workers.
Evidence totals about 1.1 MiB, without build payload copies or backup generations.

## Remaining boundaries

Actual level rows, live localization, broader keyboard/themes/DPI, large-corpus and
forced GUI cleanup failures remain open. The narrow list filename column remains
clipped; full source metadata is available through accessible help. Non-DDM, placed
level and character thumbnails remain explicit unsupported artwork, with existing
previews retained. Legacy primary/companion readers still allocate whole arrays
before thumbnail size checks; this is not a complete input-memory bound.

Shared's existing failed loader shutdown is fail-closed rather than retryable; its
retained ownership must not be represented as successful release. GUI export
confirmation, complete renderer/animation fidelity, repository-wide quality and
platform/release acceptance remain separate work. The next browser component is
Audio, preserving lazy bank children, native playback and original conversion scope.
