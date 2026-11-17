# Shared thumbnail gallery

`ThumbnailGallery` owns AWT's actual virtualized tile presentation and container
recycling. Its native `GridView` remains available through `ItemsView` for source
binding, preview selection, keyboard navigation and scrolling. A source adapter
connects `ThumbnailRequested` to the existing typed `ThumbnailLoader<TReference>`.

`ThumbnailItem<TReference>` retains the exact typed source identity. Its inherited
`ThumbnailTile` base owns the common visual properties consumed by the shared
XAML template. Repeated display names do not identify a source item. Each tile
belongs to one gallery, and the application retires its loader before disposing
the gallery.

The control retains AWT's 96-DIP artwork cells, 112-by-136 tile layout, phased
loading, metadata captions and provenance badges. Device-pixel thumbnail sizing
is preserved. Native recycling, source replacement and observable collection
reset/removal release realized bitmap references. Publication still passes the
shared loader's source-generation and realization checks.

Adapters read `ThumbnailScale` when creating artwork workers and handle
`ThumbnailScaleChanged` to replace artwork after a monitor-scale change. The
gallery observes its current `XamlRoot` while mounted, ignores unchanged or invalid
scales and remembers the last valid scale while unmounted. Reading the scale before
`Loaded` does not consume the change notification.

The adapter drains its previous worker before admitting a replacement at the
latest scale. It retains the source, rows, selection, checks, scroll position and
live preview. Decoders shared with the preview stay owned until source retirement;
replacement thumbnail workers borrow that owner. Source replacement and shutdown
invalidate and join pending refreshes before releasing the source. The gallery
does not own or restart application decoders.

Preview focus remains separate from export selection. This extraction does not
complete the shared browser, checkbox filters, recursive export selection or job
orchestration. Those components and application-specific source adapters remain
in their migration workflows. The existing thumbnail worker's cancellation and
bounded cache are reused; no new decoder or export implementation is introduced.

## Validation

Normal shared and development-gallery builds passed with zero warnings and zero
errors. Assembly/PDB checks verified compiled source. Six native checks exercised
512 generated items, duplicate display names, selection, end scrolling, collection
reset, source replacement and retained navigation. Initially 105 tiles were
realized with 98 bitmaps; after scrolling, 100 tiles held 94 bitmaps. Deliberately
malformed entries display the failed-image marker. Reset left zero current or
retired realized bitmaps. The process closed normally with exit code zero, and
exact-window Windows Graphics Capture images were inspected.

The combined shared revision `124f8f7` passed eight checks on its own normal
build, including exclusive Image zoom/Thumbnails/Media visibility and retained
selection when switching back. PDB checks record compiled source against that
revision, including explicit CRLF/LF equivalence for retained files.

AWT's Textures pane now instantiates this control and removes its local template
and container handler. Its clean recursive `awtg2` build and publish passed with
zero warnings/errors. Thirteen application checks cover actual alpha images,
checkbox filters, source refresh, repeated scrolling, preview/language retention,
malformed-image clearing and refusal to export stale pixels. Both application
processes closed normally. Independent source review and published MIT notice
checks passed; the two source files and exact shared pin are integrated into the
original AWT workspace with unrelated work preserved.

These checks do not establish private-corpus decoder parity, complete
export-selection semantics or acceptance of every supported DPI and input device.
Application memory samples are observations, not a proof of native memory bounds.

Local evidence is under ignored `TestOutput/pending-stock-controls/`:
`thumbnail-gallery-native-v1-1/receipt.json`,
`thumbnail-gallery-shared-pdb-v1.json`, `thumbnail-gallery-native-pdb-v1.json`,
`thumbnail-gallery-native-v1-build.log`, and `awt-gallery-donor.json`.
Combined and consumer evidence is recorded in
`thumbnail-gallery-component-acceptance.json`,
`awt-thumbnail-gallery-v2-acceptance.json`, and
`awt-thumbnail-gallery-v2-integration.json`.
The reviewed owned gallery adaptations in `Browsing/NOTICE.md` and the native
image and thumbnail-state adaptations in `Images/NOTICE.md` use the root
0BSD license, with donor hashes retained as development provenance; see the
[ownership record](owned-source-licensing.md). Earlier published MIT notice
checks above remain evidence for their identified historical payloads.
