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

`Slfx77.Multitool.Media.Images.PixelBuffers` converts straight RGBA or opaque RGB
into new premultiplied BGRA buffers. The WinUI `BitmapHelper` validates dimensions
before allocating a native bitmap. Transparent RGB values cannot leak into the
composited image. Source pixels remain unchanged and exports continue to use
application-owned source data.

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

The extracted implementations retain scoped MIT terms. Each implementation
directory contains a source-hash mapping in `NOTICE.md` and the original
applicable license text. The root 0BSD license does not replace those notices.

## Validation scope

The portable pixel suite exercises complete transparency, intermediate and
opaque alpha, channel order, adjacent pixels, input preservation, and incomplete
pixel rejection. Source inspection verifies removal of the application copies;
the shared dictionary and nine application XAML consumers parse successfully.
Compilation, actual native resource loading, gallery recycle/re-realize behavior,
and image/language/source retention still require the coordinated application
builds and native acceptance checks. Source-only inspection is not GUI acceptance.
