# Shared image presentation

`Slfx77.Multitool.WinUI.Images.ImagePreviewControl` contains the AWT image
implementation used by AWT and NMT: transparency checkerboard, filtered or
integer-pixel fitting, actual device pixels, drag panning, loading state, and
display-scale updates. The applications no longer contain separate image
control or bitmap helper implementations. NMT explicitly enables filtering to
preserve its established default; AWT retains unfiltered fitting by default.

The control receives a window's `LocalizationController` through its visual
ancestors, or through `SetLocalization` when the host cannot supply an ancestor.
Language changes update the existing labels, tooltips, and placeholder without
replacing the image surface. Caller placeholder keys resolve in the application
catalog. Shared labels resolve from the common `Image.*` vocabulary.
The zoom selector binds the labels of persistent option objects, including the
selected caption; localization does not toggle its selected index.

`ContinuousZoomEnabled` is an optional capability, disabled by default. Enabling
it selects 100% and permits the same native `ScrollViewer` to zoom from 25% to
1600% with Ctrl+wheel or touch gestures. `SetZoomFactor(float)` accepts that
inclusive finite range; the control reports the retained factor through
`ZoomFactor`. A persistent custom-percentage item reflects native zoom changes
beside the existing fit and 100% commands. Fit retains its established filtered
or integer behavior; selecting 100% resets optical zoom. Disabling the optional
capability restores the original two choices. Numeric percentages remain
invariant during localization, and the source bitmap is never enlarged into a
second buffer for continuous zoom. The implementation uses the native
[zoom and ChangeView APIs](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/scroll-controls).

`Slfx77.Multitool.Media.Images.PixelBuffers` converts straight RGBA or opaque RGB
into new premultiplied BGRA buffers. The WinUI `BitmapHelper` validates dimensions
before allocating a native bitmap. Transparent RGB values cannot leak into the
composited image. Source pixels remain unchanged and exports continue to use
application-owned source data.
The transparency background measures the allocated surface, including before
its first bitmap exists, and caps its generated bitmap at 1,024 pixels per side.

`ThumbnailLoader<TReference>`, `ThumbnailSession<TReference>`, and
`ThumbnailItem<TReference>` implement AWT's gallery presentation independently of
its canvas formats. The application supplies exact references, display metadata,
and a decoder that returns a fitted, owned RGBA buffer. The shared implementation
owns a newest-first worker with 512 pending entries, a 32 MiB/1,024-entry decoded
cache, UI dispatch, and generation checks. Recycling a tile releases its native
bitmap. The next realization can reuse the decoded cache. Both source-generation
and realization checks precede native bitmap publication.

The source owner must call `ClearSession` before disposing decoder resources.
This drains active decoding synchronously. A decoder must observe cancellation
and must never wait for the presentation dispatcher while that dispatcher is
draining it. This interface does not replace application archive ownership or
decode validation. AWT's canvas decoder and thumbnail fitting remain adapters;
they are not duplicated in Shared.

`Layout.PanelWidthClamp` and `Layout.PanelCollapseController` implement the
common existing panel resize and collapse behavior. Both applications consume
`Styles/AwtTheme.xaml` for card brushes, border, and radius. NMT's local card styles
only supply application padding through `BasedOn` aliases. Other domain-specific
styles remain application-owned.

`PanelWidthClamp(grid, left, preview)` also supports a fixed left pane and a
flexible preview. It restores the preview's star sizing after a splitter assigns
an absolute width, and shrinks only the left column when necessary. Parent-assigned
layout slots, margins, padding and borders constrain the available width; an
inflated child `ActualWidth` cannot make off-window controls appear to fit.
Callers must choose minima that fit their smallest supported content area. This
path assumes an untransformed, horizontally stretched layout; the existing
three-pane calculation is unchanged.

The isolated responsive gallery verifies a 360-pixel initial left pane,
pointer and keyboard resizing, shrink/grow after dragging, retained source,
zoom and search state, and complete right-card allocation at 800 and 850 pixels.
Its real pseudo-localized fit/filter/dimension header measures 415.14 pixels
including card insets, within the proposed 420-pixel preview minimum. Ten native
checks passed on the final fixture with normal process exit at 1.0 DPI; the
normal build had no warnings or errors and both assembly/PDB source checks
passed. Scaled or rotated ancestors and additional display DPIs were not tested.
OTV's separate `otrs2` consumer gate below validates adoption of this overload.

AWT retires the previous preview job and decoded export cache before changing
the focused texture or clearing selection. A decode failure therefore cannot
export the previous bitmap under the newly selected source name. Its depth,
size, and transparency filters retain their controls and values inside a native
flyout beside the name filter.

The reviewed owned `Media/Images/PixelBuffers.cs` adaptation and the seven
native image/thumbnail adaptations listed in `WinUI/Images/NOTICE.md` use the
root 0BSD license. Their source-hash mappings remain as development provenance;
see the [ownership record](owned-source-licensing.md). The separately reviewed
`ThumbnailGallery.xaml`/`.xaml.cs` and `AwtTheme.xaml` adaptations also use 0BSD.
Other layout scopes retain their current terms pending their own reviews.
Third-party licenses retain their own terms.

## OTV image adapter

The accepted OTV image checkpoint replaces its separate image/scroll controls with one shared
`ImagePreviewControl`, opting into continuous zoom. Its resource decoders still
select the original PE/NE resource and language, resolve game palettes, preserve
complete frame strips, and apply their existing cursor/icon alpha rules. The
adapter keeps the existing PNG intermediary and awaits native decoding to
premultiplied BGRA before calling `BitmapHelper.CreateFromBgra`. Loose BMP files
use an explicitly owned stream as well. Native decoding applies the frame's
orientation and color profile through the documented
[BitmapDecoder pixel-data API](https://learn.microsoft.com/en-us/uwp/api/windows.graphics.imaging.bitmapdecoder.getpixeldataasync).
This is still whole-image decoding, with no bounded-memory claim.

A new selection clears the preceding pixels immediately. The source lease stays
alive through rendering and native decoding; the source snapshot, cancellation,
and current request must still match before publication. Display-language changes
refresh retained controls rather than decoding a different resource language.
Preview selection remains independent of checked exports. The page registers
work before invoking callbacks and drains preview/conversion owners before the
window retires its workspace. Its window uses the common `WindowLifetime`
coordinator to await those owners while the native tree is still mounted.

Palette resolution now reads the selected container or existing sibling fallback
before consulting a bounded cache keyed by validated palette bytes. Cached colors
are immutable. A retired reader can retain its own palette without replacing a
new file's colors at the same pathname. The existing sibling enumeration policy
is unchanged; this migration adds no palette picker or frame player.

## Validation scope

The image-zoom increment currently has a clean shared/gallery build and matching
PDB source checks. Nine native checks verify the default two modes, physical
100%, 25%/137.5%/1600%, actual mouse panning, language and Settings retention, and
the unchanged 100% menu. Four further checks on the same payload verify actual
Ctrl+wheel to 110%, complete strip replacement, clearing and opt-out. The first
wheel probe did not hold its injected modifier long enough; the corrected helper
verifies cursor and modifier readiness. Source-hashed receipts preserve both
runs, including the earlier failures. These are 13 distinct assertions across
two runs, not a claim of a single uninterrupted suite. Touch pinch and another
display scale remain untested in this increment. Seven synthetic OTV palette
identity tests pass on Windows net10.0, including actual rendered pixels,
same-path and sibling replacement, retired readers, language identity,
immutable colors and malformed replacement.

OTV's clean `otim2` consumer checkpoint uses shared commit `cd2742122ab5852e7027fb421f77d8cfff033caa`.
Its locked public-NuGet restore, normal Windows build and default single-file
publish pass without warnings. Exact app and shared PDB checks cover 78 and 45
file documents, with 10 and 17 separately recorded virtual generated documents.
All 184 Windows tests pass. The independently prepared Linux source snapshot
passes 177 tests; seven existing Windows special-folder bank tests are skipped.
Linux's explicit supplied-bank CLI gate separately succeeds, along with 421
conversions and a self-contained publish.

The published OTV payload passes 31 native checks across three focused runs:
same-path BMP and palette replacement, independent PE language rows, live display
language, malformed-image clearing, full-size scrolling, actual Ctrl+wheel,
superseded pending decoding, and compact close while decoding. The real cursor
matches all 380 opaque pixels while its 644 transparent pixels reveal the shared
checkerboard; the complete 416-by-43 strip matches all 17,888 source pixels. Those
private resource payloads are repacked into small synthetic PE envelopes, with
the unchanged sibling palette policy. The first cursor probe assumed the center
of a clipped viewport instead of the actual image peer; its failure is preserved.
A separate first gesture probe attempted to focus a nonfocusable ScrollViewer;
the corrected helper uses the retained zoom selector before pointer input.

The ignored `otv-image-acceptance.json` receipt records the exact sources,
compiled XAML, binaries, native observations and bundled image notices. Tests use
1.0 DPI and mouse/keyboard input. Whole-image decoding remains unchanged; no touch,
second-DPI, frame-animation, or bounded-decoding claim is made. That checkpoint's
inherited minimum-width columns clipped the rightmost dimension label at a
1100-pixel window with expanded navigation. Its original application integration is
recorded in `TestOutput/pending-stock-controls/otv-image-cd274-integration.json`:
the six accepted source files and `cd27421` pin are applied with original HEAD
and unrelated staged entries preserved.

The subsequent isolated `otrs2` checkpoint uses the accepted two-pane component
at `d49dbdb0ebef8502655ca7ae8faf077a97f7f31a`. OTV retains its normal 360-pixel
tree, permits it to shrink to 280 pixels, and reserves 420 pixels for the
star-sized preview. Fifteen native checks on the default published executable
verify the complete dimension label and right scroll edge at 800 and 850 pixels,
actual pointer and keyboard splitter changes, resizing after dragging, both
scroll ranges reaching their far edge, retained source/selection/zoom/export
checks, and separate pseudo-localized fit/filter/dimension captions at 800 pixels.
The process exits normally. Normal Windows build and public locked restore pass
with zero warnings/errors; app PDB 78+10 and Shared PDB 45+17 match their compiled
checkpoint. Exact bundled and runtime-extracted layout notices match the source.
The GUI-only delta preserves 87 authored portable/test PDB inputs and all 76
Core/Media source/resource/project files; existing portable results are reused
with explicit generated-input limits, without claiming a new portable run.
`otv-responsive-acceptance.json` binds the two page changes, source hashes,
published payload and native evidence. The shared merged gallery separately
passes nine navigation, remount identity and responsive allocation checks
(`responsive-merged-gallery-native-1/receipt.json`) after a normal zero-warning
build and exact gallery/shared PDB checks. OTV keeps its exact accepted `d49`
component pin. `otv-responsive-d49-integration.json` records the two accepted
page changes and pin applied to the original application, preserving unrelated
staged entries and its HEAD.

The nine portable pixel cases pass within the 44-case Media suite. They exercise
complete transparency, intermediate and opaque alpha, channel order, adjacent
pixels, input preservation, and incomplete pixel rejection. Shared WinUI builds
without warnings. The control gallery passed 20 native checks, including the
selected fit caption, unopened zoom options, and retained selection during
language changes. AWT's first successful adoption build also completed without
warnings and preserved its higher Windows compilation target.

AWT's final `awtg2` clean recursive build and publish passed with zero
warnings/errors. Its Textures pane now uses the actual shared `ThumbnailGallery`
template and recycling implementation, removing the application copies. Thirteen
native checks cover alpha/checkerboard presentation, retained checkbox filters,
three complete scrolling round trips, source refresh, image/language/navigation
retention, and malformed-image selection. Failed decoding clears the previous
pixels and cannot export them under another source name. Both application
processes exited normally; an independent source review and embedded MIT notice
checks passed. The accepted two-file increment and `124f8f7` pin are integrated
into AWT's original workspace. The earlier failure screenshots remain historical
evidence in `TestOutput/pending-image-extraction`; current acceptance and exact
payload/source records are `TestOutput/pending-stock-controls/awt-thumbnail-gallery-v2-acceptance.json`
and `awt-thumbnail-gallery-v2-integration.json`. Broader browser, checkbox-selection
and job orchestration extraction remains outstanding.
