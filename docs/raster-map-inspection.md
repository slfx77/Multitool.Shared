# Raster map inspection

Shared **1b7a4a9** implements portable source-alpha picking for native 2D maps.
It extends the existing `IInspectionProvider<MapInspectionContext>`, occurrence
domains and hit results. It does not add a navigation, source or selection owner.
This advances milestone 4; consumer integration and acceptance remain open.

`MapRasterCoverage` copies two bits per source pixel from normalized RGBA8:
alpha zero is transparent, 1–254 is translucent, and 255 is opaque. It retains
no color buffer and is immutable after construction. Repeated art placements
can share one mask without sharing their occurrence identities. Construction
checks its packed-byte budget before allocation or pixel access and cancellation
at most every 4,096 pixels. Lookup is constant-time.

`MapRasterInspectionPlacement` retains an original target, visibility layer,
complete axis-aligned footprint and optional coverage. `MapRasterInspection`
copies the drawing order and admits only one exact source/occurrence domain.
It uses the existing map raster-count limit, at most 64 results and an aggregate
16 MiB coverage ceiling. A caller can choose a smaller budget. Repeated references
to one immutable mask count once; independent equal masks count separately.
An absent mask is an explicit conservative bounds fallback.

Queries scan front-to-back within a half-open composition rectangle. Transparent
pixels do not hit. Translucent pixels remain selectable until an exact opaque
pixel ends the scan. Hidden layers and fully clipped art do not occlude. Clipping
preserves the original image coordinates rather than stretching the remaining
mask. Multiple fragments of one target return once; later exact evidence upgrades
an earlier bounds result without changing target order.

Tolerance applies only as a qualified edge fallback. It does not search through
transparent holes. Padded hits sample the nearest clipped source edge but remain
`Bounds` and cannot hide objects behind them. Exact source-pixel hits use the
additive `InspectionHitKind.RasterPixel`; existing enum values are unchanged.
Both shared inspection displays have corresponding localized captions.

This policy describes source-pixel alpha in an unrotated raster composition.
It does not claim native filtered/subpixel coverage, final color quantization,
rotated placement support or shader-dependent transparency. Adapters must supply
the resulting raster evidence for alpha-changing effects, or use a disclosed
bounds fallback. Descriptions, record navigation and retained source leases stay
with the existing application adapter. Shared selection still rejects stale
domains and owns repeated-click cycling/history.

Coverage creation is O(pixels) time and two bits per pixel in auxiliary storage.
Provider admission is expected O(placements) time with copied placement references
and unique-mask accounting; queries are expected O(placements) time, constant-time
pixel lookup, and at most 64 results/identity entries. Mask storage is retained,
not recopied per query. These bounds exclude caller decoding and UI rendering.

## Integration and evidence

The concrete AWE gap is `Core/Presentation/Maps/SceneMapPresentation.cs`: it
currently tests rectangles even where art is transparent or fully occluded.
`SceneCompositor` has the authoritative decoded pixels and painter order, but
`ScenePlacement` does not retain coverage. The next consumer slice should:

1. Capture/deduplicate masks from the actual composition inputs, within the
   shared aggregate budget, without retaining another RGBA copy or changing
   legacy CLI/export JSON.
2. Delegate picking to `MapRasterInspection` using the existing stable body
   ordinals and domain, preserving descriptions and source retirement.
3. Validate actual room artwork, depth ordering, recomposition, hidden layers,
   clipping, duplicate placements and keyboard/selection behavior.

AWE remains **8c55afd**, pinned to **dacc231**. No consumer instantiates this new
provider yet. Its pin remains held for the separate SA1 precision repair; this
implementation does not silently adopt that unfinished animation path.

Twenty-nine new portable cases cover all alpha values, packed/row boundaries,
immutable ownership, pre-allocation admission, cancellation, holes, occlusion,
partial alpha, clipping, tolerance, visibility, duplicate fragments, domains and
budgets. The existing rasterized-triangle provenance test checks the additive
value without renumbering earlier values.

At **1f0cab1**, `RasterInspectionCoreBuild02` passes Release compilation with
66 warnings and zero errors. `RasterInspectionCoreTests01` passes **96/96** with
no skips: the 29 new cases and affected existing inspection/map/provenance cases.
The 22 new warnings were `xUnit1051` test-cancellation diagnostics; **1612abe**
forwards the test token without changing expectations or runtime code. Its
`RasterInspectionCoreBuild03` rebuild timed out at the 4 GiB admission gate before
compilation, so final diagnostic cleanup remains unverified. Build01's earlier
admission timeout remains historical. All receipts are terminal under canonical
`TestOutput/archive-waveform-20260914/`; no memory override was used.

Consumer integration and native interaction remain open. Passing portable
inspection tests does not establish the application's compositor wiring or
rendered selection behavior. See WORKING-STATE for the current admission block
and the unchanged AWE/SA1 pin boundary.
