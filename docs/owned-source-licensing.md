# Owned source licensing

The accepted program calls for 0BSD across eligible code owned by the application
owner. Copying an implementation from another of the owner's tools does not make
its previous application license the permanent target. Retain source provenance,
audit imported portions, then apply the authorized 0BSD terms to the owned scope.
Unreviewed scopes retain their current terms until their ownership is resolved.
Imported licenses and distribution obligations remain separate from this policy.

## Completed scope: shared image buffer conversion

The owner reiterated ownership of the tools and the requested licensing change
on September 13, 2026. This review covers only
`src/Slfx77.Multitool.Media/Images/PixelBuffers.cs`.

- AWT's `BitmapHelper.cs` was introduced by `slfx77` in commit
  `5f25952a4535ce7d761c2b0247eac5c0c7c10ecb` and renamed with the application in
  `224f5484caf72372dd60c83a2b360de437f0296a`.
- NMT's helper was introduced by `slfx77` in
  `2a25d8689bebcc8cf26b34f33d697285f6205e33` and reformatted in
  `a5020df1ef90d98e430d829aa244d05f5e730185`.
- The reviewed donor helpers implement RGB/RGBA channel conversion,
  premultiplication and calls to native bitmap APIs. The shared file contains
  only the channel/premultiplication loops. No third-party decoder code or
  third-party source attribution was identified in this scope.
- AWT's imported-code notices separately identify Bink, Granny and ImageSharp;
  they do not identify this bitmap helper as imported source. NMT's copied
  application license included a Blender distribution paragraph, but this
  extraction contains neither Blender nor its export helper.

The owner authorization, inspected code and donor history support applying the
root 0BSD license to this helper. Author names alone are not an ownership audit
for every other file. The exact extraction snapshot hashes remain in
`src/Slfx77.Multitool.Media/Images/NOTICE.md`; they describe the original preserved
working snapshots, not necessarily a clean donor commit. Original application
working trees and Git history were not changed for this review.

The two copied application MIT license files in this directory have been removed.
Pixel conversion behavior is unchanged; its class remark now states the 0BSD
scope. Source comparison verifies that both method bodies are preserved. There
is no need to execute media tests for this license/comment-only change.

## Completed scope: native image and thumbnail presentation

The same owner authorization and a separate source review cover seven adaptations
in `src/Slfx77.Multitool.WinUI/Images/`: `BitmapHelper.cs`,
`ImagePreviewControl.xaml`, `ImagePreviewControl.xaml.cs`, `ThumbnailItem.cs`,
`ThumbnailTile.cs`, `ThumbnailLoader.cs`, and `ThumbnailSession.cs`. These files
now use the root 0BSD license. `ImageZoomOption.cs` is newly authored Shared code
and was already covered by that license.

The review inspected all six preserved donor snapshots identified in the
directory's [NOTICE.md](../src/Slfx77.Multitool.WinUI/Images/NOTICE.md), their
source-path histories, and the Shared implementations. AWT's image preview,
gallery item and loader originated with `slfx77` in
`5f25952a4535ce7d761c2b0247eac5c0c7c10ecb`; the loader also changed in
`052fdf9ba33e1731b7f7baa3f786723f6648e92d` to support loose media. The bitmap
helpers have the donor histories recorded in the preceding scope.

The preserved AWT snapshots include local formatting and localization changes.
Its loader snapshot additionally uses shared worker/cache APIs and cancellation,
dispatch and decode-failure handling. These are recorded as working snapshots,
not clean donor commits. The implementation contains owned image layout,
checkerboard/scaling loops, native bitmap API calls and thumbnail state and
scheduling. No separate third-party implementation or attribution was identified
within these files. Native SDK use and calls to shared helpers do not include
their implementation source in this scope. Game decoding remains in adapters.

Both copied application MIT license files have been removed from the WinUI image
directory. The original donor hashes remain as development provenance. Only two
class licensing remarks change in C#; implementation bodies remain unchanged.
This review also covers the earlier image implementations retained on the Shared
main branch; the later candidate adds owned lifecycle, failure and metadata
behavior without importing another source implementation.

The gallery in `WinUI/Browsing`, the theme in `WinUI/Styles`, other shared helpers,
application decoders and native dependencies remain outside this scope. Existing
MIT notices in historical acceptance artifacts describe those earlier payloads;
this change does not rewrite their recorded evidence.

## Completed scope: portable inspection selection and intersection

The same owner authorization and a separate source review cover
`src/Slfx77.Multitool.Core/Inspection/InspectionSelection.cs` and
`SceneTriangleIntersection.cs`. These two owned Bethesda adaptations now use the
root 0BSD license. The other eleven C# files in this directory are newly authored
Shared contracts and orchestration, already covered by that license. All thirteen
C# files remain byte-identical to the reviewed Shared checkpoint
`493c93e3c8a01737636c69224fc7044f261291a6`.

The donor source was inspected at Bethesda commit
`1e319988f11a1fc47d15d304a0e27ddafae219ab`, together with the introduction patches
and path histories:

- Fresh ordered-hit cycling originated with `slfx77` in
  `815c5175f96e008b8585a15e749c8a0af8432fd9`, in
  `src/FalloutXbox360Utils/App/Controls/WorldView3DControl.xaml.cs` before the
  product rename. The input code was split into its own file in
  `6f5d3ae20d452e8a601d26b1497ad2aa1c4b5843`.
- Prior-selection suppression, bounded history and back navigation were added by
  `slfx77` in `ad9f40b4eeeb3651727cec34aa40bb898180581c`, in
  `src/BethesdaMultitool/App/Controls/WorldView3DControl.Input.cs`.
- The scalar Möller–Trumbore intersection implementation was introduced by
  `slfx77` in `97b07e9ec6f3d6744862bf253f6fc3eb32a9e587`, in
  `src/FalloutXbox360Utils/Core/Formats/Nif/Rendering/Camera/RayTriangleIntersector.cs`.
  Its algorithm attribution remains in the source. The later donor path is
  `src/BethesdaMultitool/Core/Formats/Nif/Rendering/Terrain/RayTriangleIntersector.cs`.

The exact donor paths and preserved CRLF source hashes remain in the directory's
[NOTICE.md](../src/Slfx77.Multitool.Core/Inspection/NOTICE.md). Both hashes match
the inspected working files and the identified Git blobs after converting only
LF line endings to CRLF. The copied `LICENSE.BMT.txt` was byte-identical to that
donor's LF root license. The donor source, introduction patches and
`THIRD_PARTY_LICENSES` contained no separate imported implementation or source
attribution for these two adaptations. This finding and the owner authorization
support this scope; author names alone do not establish ownership elsewhere.

The copied Core inspection MIT license has been removed on the reviewed Shared
main tree. Its Core package metadata now declares `0BSD` and continues to copy
the provenance notice to build, publish and package output. At the identified
main checkpoint, Core has no declared package or project dependencies, and this
was its sole scoped MIT notice. Candidate branches can contain additional Core
adaptations: the media candidate at
`a00bf9d4a156ca1aed9d607ece57634a1ba1cd47` retains
`Presentation/LICENSE.NMT.md` and `Operations/LICENSE.AWT.txt`, together with its
own package declaration and copy entries. Those scopes, candidate branches and
consumer pins are unchanged by this main-tree update.

The later media candidate `3d6d4ce6f3b8b13128b68ae477336c0fc7a68bf2` explicitly
adopts the inspection disposition and separately completes the table/sorting and
original-export reviews. Its own `docs/owned-source-licensing.md` records those
donor histories, scopes and preserved implementation hashes. NMT adopts that
exact candidate in `9ff91cd470ef68191be979be54599f6bb67d8caa`. See the current
checkout paths in [WORKING-STATE.md](../WORKING-STATE.md). The extra source scopes
exist on that candidate branch; they are not application-wide relicenses.

No application decoder, renderer, game data or third-party dependency terms
change. Other Shared projects keep their own declarations and distribution
obligations.

Historical inspection acceptance records still describe the MIT license and
`0BSD AND MIT` package expression present in their tested checkpoints. Their
source hashes and notice-byte comparisons are preserved. This change received
static project-XML and source-preservation checks only; no SDK invocation, new
package, application-wide relicense or publication is claimed.

## Remaining ownership and distribution work

The other donor-derived Shared scopes, application source roots, imported
renderers/decoders, maintained tools and distributed dependencies remain in the
program's licensing review. Their current notices must be reviewed individually;
this result is not blanket permission to remove third-party attribution.

Media and WinUI retain their current `0BSD AND MIT` package declarations and
generic notice-copy rules because other MIT scopes and the patched SharpGLTF
dependency remain. Final published artifacts still need their own distribution
checks. No public publication, package release or application-wide relicense is
claimed by these scoped changes.

## Completed scope: native thumbnail gallery and AWT card styles

The owner's existing authorization and this separate review cover exactly three
adaptations on Shared main checkpoint
`5cbf4825cf574dd7240e6ccdaff308be812fa3d4`:
`WinUI/Browsing/ThumbnailGallery.xaml`, its `.xaml.cs` code-behind, and
`WinUI/Styles/AwtTheme.xaml`, beneath `src/Slfx77.Multitool.WinUI/`.
They now use the root 0BSD license. The exact donor hashes remain in their
[gallery notice](../src/Slfx77.Multitool.WinUI/Browsing/NOTICE.md) and
[style notice](../src/Slfx77.Multitool.WinUI/Styles/NOTICE.md).

All three preserved donor snapshots were found and rehashed. The gallery inputs
are the retained `TestOutput/pending-stock-controls/awt-thumbnail-gallery-before/`
copies of `TexturesTab.xaml` and `TexturesTab.xaml.cs`, matching the extraction
receipt. The theme input is
`TestOutput/pending-image-extraction/baseline/awt/src/AweMultitool/App.xaml`.
These contain local formatting and workflow/localization changes; their hashes
describe the preserved working snapshots, not a clean donor commit.

AWT's `App.xaml` and both `TexturesTab` files originated with `slfx77` in
`5f25952a4535ce7d761c2b0247eac5c0c7c10ecb`, under `src/JimmyPCTool/`.
The application rename appears in
`224f5484caf72372dd60c83a2b360de437f0296a`; the texture files also changed for loose
media in `052fdf9ba33e1731b7f7baa3f786723f6648e92d`. The inspected donor head is
`24f5348d5bc8cc63652287e0a4c4a59d0fd65212`. Shared extracted the theme in
`3215a57e24ac6060e3d894d7cdba4757845e66f6`, refined native resource references in
`551650b95be3bc05eb17931359a312499cf30681`, and extracted the gallery in
`124f8f729e2ba622bb748073ced98117fcf57948`.

The inspected gallery source contains the native tile layout, item-container
spacing, binding/recycling phases and owned thumbnail lifecycle. The theme
contains card colors, borders and corner settings. Their exact donor snapshots,
introduction/path history and Shared bodies contain no separate third-party
implementation or attribution. AWT's imported-code notices identify decoder and
library scopes separately; none of those implementations is part of this
extraction. Owner authorization and this source correspondence support the
three-file disposition; author names alone do not establish ownership elsewhere.

The [source review](ownership/winui-gallery-styles-v1.json) records donor and
current-source hashes, source-history evidence and preservation checks. Both
copied AWT MIT licenses are removed. The gallery files remain byte-identical;
the theme changes only its licensing comment. XAML elements, attributes and
values, all C# bodies, `PlatformStyles.xaml`, package declarations and generic
notice-copy rules remain unchanged. Native WinUI and Community Toolkit resource
references do not transfer those dependencies' implementation source or terms
into this owned scope.

Shell, `WindowChrome`, remaining donor adaptations and imported dependencies
retain their own notices pending separate review. This does not relicense any
whole application or candidate checkout, advance submodule pins, or rewrite
historical MIT acceptance evidence. No SDK, package, build, publish or release
operation was needed for this source-preserving metadata change.
