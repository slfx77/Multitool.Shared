# Scoped source provenance

`ThumbnailGallery.xaml` and its container-recycling behavior in
`ThumbnailGallery.xaml.cs` are adapted from AWT's accepted
`src/AweMultitool/App/Tabs/TexturesTab.xaml` and `.xaml.cs`.
The donor source hashes are `fa7138feb43600bf29e857a9300d66957459592d118f584747c35ccd5e442d94` and `8f85bfb6ac8d23102a074c6e3fc731ef1b4a040a8ab95272d86baeda88c75a20`.
These two owned adaptations use the repository root
[0BSD license](../../../LICENSE), as authorized by the application owner.
The [ownership record](../../../docs/owned-source-licensing.md) and
[scoped source review](../../../docs/ownership/winui-gallery-styles-v1.json)
identify the inspected snapshots and donor history. The hashes above preserve
development provenance; they do not impose an additional attribution or license
requirement on these files.

This scope covers the gallery extraction, not every file in this directory.
Game-format decoding, source catalogs and export policy remain application adapters.

`BrowserFilterToolbar.xaml` and `.xaml.cs` are newly authored compositions of
native WinUI controls, the existing shared `BrowserViewSelector`, and the shared
localization and presentation-lifetime services. They do not copy an application
decoder or filtering implementation and use the repository's existing 0BSD
terms. The adjacent AWT MIT notice remains applicable to the gallery extraction
described above; this addition does not relicense those donor files.

`ThumbnailCacheControl.cs` is a newly authored native action over the existing
shared `ApplicationThumbnailCache`. It replaces the application-side scheduling
and presentation previously in AWE's `TexturesTab.xaml.cs` at `a6c8611`, retaining
the workflow's preview/selection behavior and moving its common captions into
Shared. The control and optional toolbar action composition use the repository's
0BSD terms; no imported cache, decoder or gallery implementation is relicensed.

`BrowserTypeFilterControl.cs` is a newly authored native presentation of the
shared portable type-filter selection. It uses the repository's 0BSD terms.
Consumer adapters retain format classification and visibility predicates; the
control does not copy or relicense an application decoder or selection engine.
