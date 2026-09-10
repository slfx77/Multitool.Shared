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

These checks validate the shared component, not an application's adoption. They
do not establish private-corpus decoder parity, complete export-selection
semantics or acceptance of every supported DPI and input device.

Local evidence is under ignored `TestOutput/pending-stock-controls/`:
`thumbnail-gallery-native-v1-1/receipt.json`,
`thumbnail-gallery-shared-pdb-v1.json`, `thumbnail-gallery-native-pdb-v1.json`,
`thumbnail-gallery-native-v1-build.log`, and `awt-gallery-donor.json`.
AWT's MIT terms and donor source hashes remain in `Browsing/NOTICE.md`,
`Browsing/LICENSE.AWT.txt`, and `Images/NOTICE.md`.
