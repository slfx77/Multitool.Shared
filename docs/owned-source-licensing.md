# Owned source licensing

The accepted program calls for 0BSD across eligible code owned by the application
owner. Copying an implementation from another of the owner's tools does not make
its previous application license the permanent target. Retain source provenance,
audit imported portions, then apply the authorized 0BSD terms to the owned scope.
Unreviewed scopes retain their current terms until their ownership is resolved.
Imported licenses and distribution obligations remain separate from this policy.

## Completed scope: maintained build coordination - October 19, 2026

The owner's existing authorization applies root [0BSD](../LICENSE) to exactly
`tools/scripts/Multitool.Build.psm1`, `build.ps1` and `application-build.ps1`.
The bounded review covers their current bodies, path histories and the copied
notices. The coordinator/module and application wrapper were introduced by
`2d498be3aac356795a983f34088bfddfd93686f8`; the Shared wrapper first appeared at
`ea7e850e062c134ac4c02eaca486a14d4995dfad` and adopted the coordinator at
`2d498be3`. Subsequent reviewed history includes restore-graph preservation
(`800e8da4`), analyzer profiles (`b0462da6`) and commit-headroom admission
(`d57bdab3`). The [build-tool notice](../tools/scripts/NOTICE.md) preserves the
Bethesda mutex/memory and Neversoft/AWE/Oregon Trail invocation provenance.
No separately imported implementation was identified in these three scripts;
author names alone are not used to establish ownership elsewhere.

All three implementation files remain byte-identical:

| Script under `tools/scripts` | SHA-256 |
| --- | --- |
| `Multitool.Build.psm1` | `7413d5911477da739cce764b1a456d967f204f72a395275be83c628e5e08fb73` |
| `build.ps1` | `01ededefc813d673243302e937ac93e538bcef9e1fb97ad23ff5bffbc524fa5d` |
| `application-build.ps1` | `6e80c1e6386176ad6ab50f5368c2689ef926281a814783a8781f4e1b788b94ab` |

The superseded first-party `tools/scripts/LICENSE.ApplicationBuild.md` and
`LICENSE.NeversoftBuild.md` are removed from current source and remain in Git
history. The latter's generic Blender distribution footer describes no Blender
binary or exporter implementation copied into these build scripts. The separate
[Media.Blender notice](../src/Slfx77.Multitool.Media.Blender/NOTICE.md), actual
application exporter notices and genuine third-party distribution obligations
remain unchanged. No donor application, imported dependency or unreviewed tool
is relicensed by this bounded cleanup. Packaging, published-artifact coverage
and the remaining program-wide licensing work stay open; this source-only change
claims no build, test, publish or release result.

## Completed scope: remaining Shared application adaptations

The owner-authorized 0BSD disposition covers the remaining copied application
MIT scopes in Shared: shell/chrome/lifetime, panel and rounded-clip helpers,
native table behavior, native viewport ownership, poster-cache orchestration and
external-process ownership. The bounded source and path-history reviews identify
no separately imported implementation in these adaptations. The exact 28 current
source hashes, donor introductions, limitations, nine removed license copies and
retained dependency texts are in the
[consolidated audit](validation/shared-owned-license-reconciliation-20261017.json).
All 28 implementation files remain byte-identical; this changes licensing and
notice configuration, not runtime behavior.

The provenance tables remain in each directory. AWE's early shell/layout working
snapshots are not reconstructed as clean commits; their hashes remain historical
extraction claims. The reviewed initial layout bodies match the owned donor
introductions, and the exact table, rounded-clip, lifetime, poster and process
donor correspondences are recorded separately. The native viewport host derives
from Bethesda's owned mounting, sizing and retirement code, not its graphics
libraries or game shaders. Author names alone are not treated as proof of
ownership, and this review does not extend to the donor applications as a whole.

The nine copied first-party MIT texts are removed from current source and remain
in Git history. Their generic Blender/Bink distribution paragraphs describe no
binary or codec implementation copied into these scopes. WinUI and
Media.Processing now declare 0BSD for their own source; genuine dependency terms
remain separate. Media retains its existing combined declaration and all imported
notices. At this October 17 checkpoint, the THUG-derived PS2 addressing scope
remained excluded from the root grant. The October 23 authored replacements
recorded below supersede that current-source gap without relicensing the historical
imports. The patched SharpGLTF packaging restriction is unchanged.

WinUI already links the exact root 0BSD text; Media and Media.Processing now have
the same explicit output/publish/package notice configuration. Static XML and
inverse-delta checks preserve all other project content, references and generic
notice rules. Existing consumer pins, dependency versions, lock files and
historical distributions remain unchanged. Actual built/published artifact
coverage and deliberate consumer adoption are still acceptance work; no build,
test, package or release is claimed by this source-only reconciliation.

## Completed scope: native media session and prepared input

The owner's existing authorization covers `WinUI/Playback/NativeMediaSession.cs`
and `PreparedMediaInput.cs`. These two adaptations now use root 0BSD. The review
inspected their current source, Shared introduction `412dd77cd5fd50281a1ce3380c927d7565e7d117`,
subsequent path histories, and the directly introduced portable lifetime/file
helpers. The scope contains owned playback, cancellation, resource retention,
native API calls and preparation orchestration. No separately imported source
implementation or attribution was identified in those owners. Calls into Windows
and other Shared components do not relicense their implementations.

The original AWE working-snapshot hashes remain in
[Playback/NOTICE.md](../src/Slfx77.Multitool.WinUI/Playback/NOTICE.md). They cannot
be reproduced from a matching local donor commit: `PreparedArchiveWave.cs` is
absent from the reachable AWE path history, and the first tracked `ArchiveTab.cs`
already uses Shared. This limitation remains explicit; no clean-donor identity or
exhaustive authorship proof is claimed. The removed first-party MIT text names
`slfx77`; its exception for separately licensed game decoders does not place those
decoders in these two orchestration classes.

The obsolete copied `Playback/LICENSE.AWT.txt` is removed. Both C# files remain
byte-identical. WinUI now links the exact root text as `LICENSE.0BSD.txt` in its
output, publish and package notice configuration. Its own-source declaration is
now 0BSD under the separate remaining-adaptations review above; all genuine
dependency notices remain. Existing consumer pins
and historical distributions are unchanged. Actual artifact distribution remains
an acceptance gate; no build, publish or package is claimed by this source-only
change. Exact hashes and the bounded review are in the
[scoped audit](validation/native-media-owned-license-audit-20261017.json).

## Completed scope: native Direct3D12 implementation

The October 9 "Renderer merge R0 response" in the canonical
[coordination file](../INTER-SESSION.md) explicitly preserves the existing
uncommitted deletion of `WinUI.Direct3D12/LICENSE.BMT.txt`. It records the intended
owner-authorized move of eligible Bethesda adaptations to 0BSD. A copied license
from another owned application is not itself a reason to restore the previous
terms. That response also leaves genuine imported obligations subject to a
per-file ownership audit before adoption.

The October 17 source review covers the current 129 C#/HLSL files in
`WinUI.Direct3D12`, including its recorded Bethesda device/queue/surface,
normal-map, sky, selection, capture and texture-upload adaptations and AWE's
visual-geometry collision policy. It found no concrete separately imported source
implementation in this scope; the independently implemented glTF equations and
derivative basis are distinguished from the owned donors. Twenty source files
already declare 0BSD. The exact source hashes, inspected donor and retained
third-party license hashes are in the
[scoped audit](validation/native-renderer-owned-license-audit-20261017.json).
This bounded provenance review does not claim an exhaustive authorship proof or
relicense unrelated application source.

The owned implementation now inherits root 0BSD package metadata. Its notice
retains donor provenance, replaces the superseded first-party MIT disposition,
and distributes the linked root text as `LICENSE.0BSD.txt`. The intentional
`LICENSE.BMT.txt` deletion is included in this scoped reconciliation. All three
Vortice/SharpGen dependency license copies and their output/publish/package
rules remain. No dependency implementation, version or license is changed.

Existing consumer pins and historical distribution evidence retain their
recorded terms. New consumer adoption and actual final publish/package notice
coverage remain separate gates. The shader-helper disposition below continues
to cover its separate project; broader ownership/distribution work remains open.

## Shader compilation and bytecode packs

The owned BMT compiler/include and DXBC-pack helpers at `abc0c6ac` are extracted
into `WinUI.Direct3D12.Shaders` under the owner's 0BSD authorization. The three
implementations use .NET and Vortice APIs; source/history review identifies no
imported helper implementation, and game HLSL is not copied. The exact donor
hashes and preserved behaviors are recorded in the
[shader notice](../src/Slfx77.Multitool.WinUI.Direct3D12.Shaders/NOTICE.md).
Vortice and SharpGen retain their MIT distribution notices. No other BMT scope
or the pending Direct3D12 license changes are included in this disposition.

## Completed scope: visual walk sweep

The owner-authorized 0BSD scope includes the continuous horizontal walk geometry
adapted from Bethesda at `c94ac2f1`. The reviewed `WalkHorizontalCollision` history
follows owned `slfx77` source back to `c0e581fd`; the current methods and
`THIRD_PARTY_LICENSES` identify no imported sweep implementation. Game readers,
Havok extraction and bounds fallbacks are not copied. Exact source hashes and
changes are in [Inspection/NOTICE.md](../src/Slfx77.Multitool.Core/Inspection/NOTICE.md).
This scoped adaptation does not change unresolved licenses elsewhere.

## Blender writer integration

The row-6 handoff supplies owned C# and Python source under the owner's approved
R10 relicensing decision. [Media.Blender/NOTICE.md](../src/Slfx77.Multitool.Media.Blender/NOTICE.md)
records NMT donor commit `83b7ec3d`, exact donor ranges and hashes, and the peer's
authorship/import review. Foundation preserves that evidence when integrating the
draft; it does not replace it with a claim that every application license is resolved.
The writer, package and importer use 0BSD. Blender's own license and any imported
dependencies remain separate; this project does not bundle Blender.

## Completed scope: packed component decoding

`Media/Images/PackedPixelDecoder.cs` extracts raw little-endian pixel traversal
and nearest-rounded component scaling from AWE's
`Core/Formats/Granny/Gr2TextureDecoder.cs` at
`39325db0ebf808d6312af52fdf3ab4fa1d09cf10`. The preserved source hash is in
[Images/NOTICE.md](../src/Slfx77.Multitool.Media/Images/NOTICE.md).
The introduction at `efd16d1cddf6a971c76f23084d00f25f3eeee65c`, current source,
subsequent history and AWE's third-party notices were inspected. These methods
contain owned pixel/field arithmetic and bounded cancellation, with no separately
imported implementation identified. The same existing owner authorization applies
0BSD to this extracted scope and its new bounded `DecodedImage` entry point.
Granny container/layout interpretation, aggregate mip policy, Bink, Oodle,
animation curves and DDS mask decoding remain outside this extraction. Application
root terms and dependency obligations are unchanged.

## Completed scope: S3TC pixel decoding

The existing owner authorization covers the extracted block decoder in
`Media/Images/S3tcDecoder.cs`. The reviewed donor is AWE
`src/AweMultitool/Core/Formats/Granny/Gr2TextureDecoder.cs` at
`b561e26aa442df2bd5c988fd7be9e90280d82c35`; its exact preserved source hash is in
the image directory's [NOTICE.md](../src/Slfx77.Multitool.Media/Images/NOTICE.md).

The implementation originated in `efd16d1cddf6a971c76f23084d00f25f3eeee65c`
and gained bounded cancellation and authored mip handling in
`6b878b1c81a4dd72c8ae5217ad25b94657679094`, both authored by `slfx77`.
The introduction/current source and AWE's `THIRD-PARTY-NOTICES.md` were reviewed.
The extracted scope contains fixed-block traversal, RGB565 expansion, integer
color interpolation and BC2/BC3 alpha unpacking. No imported implementation,
source attribution or dependency call was identified within these methods.
AWE's separately identified Bink, Oodle0/Oodle1 and animation-curve adaptations
are excluded. Source authorship alone was not used to extend this finding to
those files or the rest of the application.

The shared adaptation and its new format contract use the root 0BSD license.
Granny-specific mapping, mip orchestration and PNG/model construction remain
application-owned adapters under their existing terms. Raw-pixel loops were
subsequently extracted under the separate packed-component scope above.
No application-wide relicense, dependency-license change or publication is made.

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

The copied Core inspection MIT license was removed on the reviewed Shared main
tree. That checkpoint's Core package metadata declared `0BSD` and continued to
copy the provenance notice to build, publish and package output. At the identified
main checkpoint, Core had no declared package or project dependencies, and this
was its sole scoped MIT notice. Other branches contained additional Core
adaptations: the media candidate at
`a00bf9d4a156ca1aed9d607ece57634a1ba1cd47` retains
`Presentation/LICENSE.NMT.md` and `Operations/LICENSE.AWT.txt`, together with its
own package declaration and copy entries. The inspection-only main update did
not change those separate scopes or consumer pins.

The later media candidate `3d6d4ce6f3b8b13128b68ae477336c0fc7a68bf2` explicitly
adopts the inspection disposition and separately completes the table/sorting and
original-export reviews. Its own `docs/owned-source-licensing.md` records those
donor histories, scopes and preserved implementation hashes. NMT adopts that
exact candidate in `9ff91cd470ef68191be979be54599f6bb67d8caa`. Those separate
ownership reviews and 0BSD dispositions are retained below as the media work is
merged into main; all three scoped provenance notices remain distributed. They
are not application-wide relicenses. Other branches and consumer pins require
explicit adoption. See [WORKING-STATE.md](../WORKING-STATE.md) for current checkout
and pin state. Later imported Core code, including the
[quadratic matrix sampler](../src/Slfx77.Multitool.Core/Models/NOTICE.md), retains
its own terms and is not covered by these owned-source dispositions.

No application decoder, renderer, game data or third-party dependency terms
change. Other Shared projects keep their own declarations and distribution
obligations.

Historical inspection acceptance records still describe the MIT license and
`0BSD AND MIT` package expression present in their tested checkpoints. Their
source hashes and notice-byte comparisons are preserved. This change received
static project-XML and source-preservation checks only; no SDK invocation, new
package, application-wide relicense or publication is claimed.

## Completed scope: portable table projection and sorting

The owner authorization and a separate review cover seven NMT adaptations in
`Core/Presentation`: `SortedTableView.cs`, `SortGroup.cs`, `KeyedSortGroup.cs`,
`DisplayValueComparer.cs`, `TablePropertyValue.cs`, `NaturalStringComparer.cs`
and `IGroupedListEntry.cs`. All seven source files remain byte-identical to the
media candidate at `a00bf9d4a156ca1aed9d607ece57634a1ba1cd47`.

The review used the exact NMT donor `b342410992723f10ca98211ba2d4188ae729adfb`
and sixteen historical snapshots across its three source paths:

- `App/Helpers/FileTableBehavior.cs` originated with `slfx77` in
  `8dcfedf494018c2787935c89318a1205b388d694`. Its five extracted types implement
  collection projection, ordering, property lookup and display-value parsing.
- `Core/NaturalStringComparer.cs` originated with `slfx77` in
  `b33bdcc83b70e8987e267c621254249e6b38db71`; ASCII-digit and prefix-order fixes
  followed in `e6a11bc39c75b39cc6adcf246dc0469ad3bedc48`. Shared's constructor,
  comparison and digit-classification bodies match the recorded donor after LF
  normalization. The implementation uses managed character and span comparisons.
- `App/Tabs/Models/IListEntry.cs` originated with `slfx77` in
  `2a25d8689bebcc8cf26b34f33d697285f6205e33`. The extraction preserves its
  single-property grouping contract.

No separate imported implementation or third-party attribution was identified
in those sources, introduction patches or histories. The exact donor paths and
hashes remain in [Presentation/NOTICE.md](../src/Slfx77.Multitool.Core/Presentation/NOTICE.md).
Existing CRLF working-snapshot hashes in extraction records remain unchanged.
The reviewed owned code uses 0BSD; its copied NMT license is removed and its
provenance notice remains in build, publish and package items. The donor's
Blender distribution paragraph does not describe source in these seven files.
Blender, `WinUI/Tables`, application sources and dependency terms remain outside
this review. Historical MIT artifact records retain their original disposition.

## Completed scope: portable original-asset export

The same authorization and a separate source review cover
`Core/Operations/OriginalAssetExportOperation.cs` and `OriginalAssetExportPath.cs`.
They adapt AWT's `Core/Browsing/CabinetExportService.cs` and the containment check
in `Core/Formats/Archives/ArchiveExtractionPath.cs` at exact donor
`c08963cf985219653bd3ef3f82bbd8160db5b4d3`.

`CabinetExportService` was introduced by `slfx77` in
`2cf7118eb64c173697bf0d9f890ef83b2b1a50e0`. The path helper originated under
JimmyPCTool in `5f25952a4535ce7d761c2b0247eac5c0c7c10ecb`, was renamed in
`224f5484caf72372dd60c83a2b360de437f0296a`, and received portable-path handling
in `2d8978ab123f05cc275e00abe61706e2b5636a0b`. The source and introduction
patches contain owned stream copying, hashing and filesystem checks. The donor's
third-party notices identify other media implementations, with no separate
override or imported implementation in these two helpers. This extraction does
not contain their decoders, archive parsers, game assets or sanitizer.

The exact donor source hashes and historical license hashes remain in
[Operations/NOTICE.md](../src/Slfx77.Multitool.Core/Operations/NOTICE.md).
The two source headers now identify 0BSD and retained provenance. Every byte after
those two header lines remains unchanged after LF normalization; its SHA-256 is
`d891714c4196d11ed6d9e3eb47524763a9870e679da1727721e3ce8782420997`
for the operation and
`79bb334748745cf0c3c90e26e327f9a557ee735d1aa04b753cfe34b06b71e0a4`
for the path helper. Callable hashes remain unchanged; file hashes in the scoped
review are refreshed for the license comments. The copied AWT license is removed,
and the provenance notice remains distributed. No behavior test is required for
this header-only change; existing runtime and consumer acceptance gaps remain.

## Completed scope: catalog-load coordination

`Core/Browsing/BrowserSourceLoad.cs` and its two Core test fixtures are owned AWE
source introduced in `8504da04378b6b35b05ec0b0cd29b9697caf2bd7`. The source,
introduction patch and donor third-party notices were reviewed. They contain task
coordination and Shared session/lease calls without separately imported code.
The owner's accepted 0BSD instruction applies to these three moved files. Exact
donor paths and immutable hashes are retained in
[Browsing/NOTICE.md](../src/Slfx77.Multitool.Core/Browsing/NOTICE.md), distributed
through the existing Core notice mechanism. This scope adds no copied application
license and does not change decoder/dependency terms or the AWE root license.

## Completed scope: glTF position-grouped normal smoothing

The same owner authorization and a scoped source review cover
`Media/Models/GltfNormalSmoother.cs`, adapted from AWE's
`src/AweMultitool/Core/Formats/Mesh/Conversion/GltfNormalSmoother.cs` at donor
`c3a8aa57b5154185a81a51cc3f146f3ed296d9f2`. The source path was clean in the
preserved checkout. Its introduction under JimmyPCTool in
`5f25952a4535ce7d761c2b0247eac5c0c7c10ecb`, application rename in
`224f5484caf72372dd60c83a2b360de437f0296a` and comment formatting in
`2cf7118eb64c173697bf0d9f890ef83b2b1a50e0` were inspected alongside the current
source and donor third-party notices. The helper contains owned position
quantization, dictionary grouping and normal averaging, with calls to SharpGLTF;
no separately imported implementation or attribution was identified in scope.

The extracted helper uses the root 0BSD license under the accepted owned-source
instruction. Its exact source hash and donor MIT copyright provenance remain in
[Models/NOTICE.md](../src/Slfx77.Multitool.Media/Models/NOTICE.md), distributed by
Media's existing notice rule. Shared adds optional cancellation and refreshes
accessor bounds after interrupted in-place writes. No parser, renderer, decoder
or third-party source is included in this extraction. SharpGLTF's own MIT terms
and the Media package's existing license expression remain unchanged.

## Completed scope: native dialogue composite

The owner's accepted 0BSD authorization and a separate source review cover
`src/Slfx77.Multitool.WinUI/Playback/NativeDialoguePreview.cs`.
The control adapts the owned AWE dialogue layout and the application orchestration
that binds captions, composes an existing paused native preview, reports current
failures and retires its ownership. `NativeDialoguePreviewAutomationPeer.cs` is
newly authored Shared accessibility code under the root 0BSD license.

The review used AWE donor `137d7d05042d560d6ffdf5b76c0c302cf387acfd` and exactly
the three source paths in [Playback/NOTICE.md](../src/Slfx77.Multitool.WinUI/Playback/NOTICE.md#owned-native-dialogue-composite).
Their SHA-256 values were computed from `git cat-file blob` payload bytes at that
commit: all three contain LF line endings, and no checkout conversion or later
working edit contributes to these hashes. The Git blob object IDs are
`9974cbfaae1f4ce6006e1202daa28027e86d86d0` for `ScriptsTab.xaml`,
`7d28330d7e65e570dba2a8deeb7041376c9ae793` for `ScriptsTab.xaml.cs`, and
`cde6e8cfd619225ae4c085d320055e61cd153d35` for `ScriptsTab.Audio.cs`.

The inspected path histories, introduction patches and dialogue-layout line
history identify `slfx77` as author of the relevant owned application work:

- The Scripts pane and its code-behind were introduced in
  `a1cff0ff5b8b0abd0e25824c6906b6743c678665`.
- The dialogue audio partial, heading/status/path layout, native-session
  composition and retirement handling were introduced in
  `2cf7118eb64c173697bf0d9f890ef83b2b1a50e0`.
- The waveform presentation and verified preparation adaptation followed in
  `ebe541b22537f6321fa419a71975c9efa5195965`. Subsequent path history through the
  exact donor contains owned details, filtering, source-lifetime and waveform
  integration changes by the same author.

The donor root license identifies `Copyright (c) 2026 slfx77` under MIT. The
reviewed native layout and orchestration, their introduction patches, the Shared
composite and its automation peer contain no separately imported implementation
or third-party source attribution. The donor's `THIRD-PARTY-NOTICES.md` identifies
image and game-decoder scopes separately; their implementations are not extracted
here. This source correspondence and the owner authorization support the bounded
0BSD disposition; author names alone do not establish ownership elsewhere.

No new copied application license is added. Dialogue resolution, report caching,
table hashes, source snapshots, game-specific preparation and decoding remain
application responsibilities. The separate native media session/input review
above covers `NativeMediaSession.cs` and `PreparedMediaInput.cs`; the dialogue
composite calls those APIs without copying their implementations. Other playback code,
native SDK/dependency terms, package declarations, historical evidence and donor
application licenses remain unchanged by this scoped review.

## Remaining ownership and distribution work

The other donor-derived Shared scopes, application source roots, imported
renderers/decoders, maintained tools and distributed dependencies remain in the
program's licensing review. Their current notices must be reviewed individually;
this result is not blanket permission to remove third-party attribution.

November 23, 2026: that individual review was carried out for all five source
roots at Shared `1a90681b`, BMT `444d2a188` (DDXConv `ef1ca649`), NMT `7911c0bd`,
AWE `df1d218e` and OTV `c58a85f9`, from committed sources and project files. No
build or publish output was inspected. The record is
`TestOutput/ownership-audit-20261123/ownership-audit.md`, with one audit file per
root beside it. It counts 108 third-party scopes: 50 accounted for, 24 with an
incomplete notice, 10 of unclear origin and 24 that need the owner's decision.
For each open scope it names the smallest settling action and who can take it;
`owner-questions.md` in the same folder holds the questions only the owner can
answer. The review reports origin, license text, notice and publish facts. It is
not legal advice and clears no scope by itself. NMT's ten-file PS2 exclusion ended
the same day; see "NMT PS2 GS rewrite - November 23, 2026" below.

As of October 29, Media declares `0BSD AND MIT AND BSD-3-Clause`, retaining its
imported-source exceptions. Its patched SharpGLTF restriction blocks NuGet
packaging until explicit patched-dependency delivery is implemented; it does not
block the applications' existing project-reference consumption. WinUI and
Media.Processing declare 0BSD for owned source and retain genuine dependency
obligations. Generic notice rules remain. Final current published artifacts still
need exact payload, notice, matching-source and movable delivery-layout checks.
These scoped changes do not authorize public publication or package release.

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

Shell, `WindowChrome` and the remaining copied application adaptations were
outside this gallery review. Their later October 17 scoped 0BSD disposition is
recorded under [remaining Shared application adaptations](#completed-scope-remaining-shared-application-adaptations)
above; imported dependencies retain their separate notices and obligations.
Neither review advances consumer pins or rewrites historical MIT acceptance
evidence. No SDK, package, build, publish or release operation was needed for
this source-preserving metadata change.

Existing build directories still contain the license copies from their earlier
checkpoints. They were preserved as historical outputs. The current 0BSD Core
scopes and separately licensed imports still need clean publish/package notice
validation for the merged payload; source and project
XML checks do not supply that evidence.

## AWE thumbnail fitting extraction — September 25, 2026

The owned `CanvasThumbnailer` square-cell sizing and alpha-weighted box arithmetic
at AWE `d1deb8c` (SHA-256
`d54b2aa36278a7c2096d23a860a389b9918331752ce175de92af37592d0c7028`)
move to Media's `Images/ImageThumbnailFitter.cs`. The inspected source contains
simple RGBA integer replication/reduction and no decoder, vendor implementation
or separate attribution. Its AWE path history includes the owned rename in
`224f548` and source preservation in `787d466`; this is not a third-party import.
The owner has authorized permissive licensing of eligible owned helpers.
The extracted arithmetic and new Shared validation/cancellation use root 0BSD;
AWE keeps only a domain adapter. The existing Core nearest-neighbor implementation
is reused for enlargement. No donor application license is copied or imposed on
this helper, and unrelated imported dependencies keep their existing terms.

## NMT PSP GE address extraction - October 13, 2026

Media's `Images/PspGeTextureLayout.cs` moves the checked integer address
calculation from NMT `Core/Formats/Mesh/Psp/PspGeTextureDecoder.cs` at
`8f0d1e39863c3e2d4bc0684d0890101421b2278b`. The donor source SHA-256 is
`b558153834933448309ad3abeacee72699162b9eb091f9cd6fce966a2a27fbf7`.
Its history begins with the application's `6db409ee` PSP implementation and
`209b1b4a` formatting; the inspected helper has no imported source or separate
attribution. It contains only the fixed tile-address arithmetic. The owner's
existing authorization applies 0BSD to this owned extraction and its new tests.
NMT's committed root license is MIT; a pending root-license edit is not relied on
as evidence or committed by this extraction. Neither whole application terms
nor PS2 GS/THUG/PCSX2-derived implementations are covered by this scoped review.

## RenderWare structural extraction - October 13, 2026

The scoped [RenderWare notice](../src/Slfx77.Multitool.Media/RenderWare/NOTICE.md)
records exact NMT chunk/BinMesh and BMT version-word donor snapshots and history.
Inspected introduction/current methods contain owned header/count traversal and
numeric layout/version arithmetic; no separate SDK or third-party implementation
was identified in these methods. BMT's historical NMT attribution and its later
first-party license reconciliation remain recorded. The owner-authorized 0BSD
policy applies to this extraction and newly authored borrowed views/tests, not
whole donor repositories. NMT's pending root-license edit supplies no evidence.
PS2 GS/THUG/PCSX2-derived scope is explicitly excluded pending its own disposition.

### Legacy RenderWare WORLD reader extraction

The new Media `RenderWareWorld*`, `RenderWarePackedNormal` and
`RenderWareTriangle` types adapt the narrow owned NMT `RwBspFile.cs` header,
traversal and sector bodies at `29c59b66` (SHA-256
`531782f3c0ad9af06362f9a3168181bbd7368c716924cbb86211531889270143`).
Their scoped owner-authorized disposition is root 0BSD. Donor history and layout
limits are recorded in `Media/RenderWare/NOTICE.md`; no separately attributed
implementation was identified in those bodies. This excludes the game's
material/collision plugins and PS2 GS/THUG-derived implementations, and does not
rely on or modify NMT's pending root-license edit.

### RenderWare FRAME LIST extraction

`RenderWareFrame*` and its tests adapt the owned NMT/BMT 56-byte frame record
bodies identified in `Media/RenderWare/NOTICE.md`. The scoped owner-authorized
license is root 0BSD. Source hashes and donor commits distinguish this extraction
from either complete application and from imported or separately reviewed code.

### RenderWare GEOMETRY prefix and morph extraction

The scoped `RenderWareGeometryPrefix*` and `RenderWareGeometryMorph*` types and
tests adapt the owned NMT/BMT bodies identified with commit and source hashes in
[the RenderWare notice](../src/Slfx77.Multitool.Media/RenderWare/NOTICE.md).
The owner's authorization applies root 0BSD to this extraction. No separately
attributed imported implementation was found in these narrow bodies. This does
not resolve PS2 GS/THUG/PCSX2 provenance or relicense either application wholesale.

### PS2 upload mapping transfer - October 14, 2026

The owner authorized transferring the existing THUG-derived mapping kernels into
Shared. The transferred `Images/Ps2GsPageMappingBuilder.cs` and `Ps2GsVramMappingBuilder.cs`
were excluded from root 0BSD. The new facade and authored
tests use 0BSD. Exact committed donors and the local original's hash are in
[the scoped notice](../src/Slfx77.Multitool.Media/Images/Ps2GsUploadMapping.NOTICE.md).
No original license grant was found in the inspected local files; distribution
terms for those historical implementations remain unresolved. The pending NMT root-license edit is not
used as evidence. PCSX2-influenced address/Z code and BMT's independent BoS
implementation are outside this transfer.

October 23 replacement: the two mapping builders and `Ps2Gs16Addressing.cs` now
compose hardware addresses from Sony GS User's Manual v6.0 diagrams, replacing
the imported lookup-table/page/block routines. Their existing API packing,
truncation and failure contracts remain. Both scoped notices now distinguish
this implementation from its preserved historical donors. The completed scoped
source review found no imported lookup table or conversion kernel remaining;
retained arithmetic expresses documented hardware units and API packing/failure
behavior. Newly authored implementation and documentation use root 0BSD under
the owner's authorization. The notice records the review basis; this is not a
clean-room assertion or relicensing of historical imports. Consumer pins still
using those imports and the separate NMT PCSX2-influenced scope remain open.
(That NMT scope was replaced on November 23, 2026; see "NMT PS2 GS rewrite -
November 23, 2026" below.)

November 13 bounded history follow-up: NMT's generalized `Ps2GsVram` and
`Ps2GsVramTables` first appear in `3bb426f002ebfad03ed5d23363bf1f0494f1ab19`
(March 18), then move from `Formats/Psx` to `Formats/Texture/Ps2` in
`fa82a32e1db193dd47caa3545d78a07bfd983bc4`. The March parent already contains
THUG-attributed inline VRAM simulation in `Ps2TexSwizzle`; absence of the new
class and method names there does not establish independent origin.
`WritePixel` and `ReadPixelRgba` enter in
`2958222c970876e50a8a293e13202926a2bbe987` (May 12, described as
PCSX2-faithful), and the Z-address/raw-depth changes enter in
`85c7c77660fe3992738b4d5890536b533301b9be`.
`3b6c48989053301ce1fc143f9f49cd58c4be55af` (May 28) extracts existing methods
into the current `PixelFormats` and `WritePixel` partial files; it is not their
implementation's origin. This closes the targeted lineage search, not the
copying-extent or distribution-terms decision. Preserve the existing notices;
the eight hardware-map checks are not authorship evidence. No additional
relicensing is made by this follow-up.


#### NMT GIF interpreter comparison - November 13, 2026

Status on November 23, 2026: the six interpreter files compared in this section and
the `Ps2GsVram` files named in its dispositions are no longer in current NMT source.
NMT `0a71c71f` replaced them; see "NMT PS2 GS rewrite - November 23, 2026" below.
The authors of the replacement did not open the files this section describes. The
section is kept as the record of the earlier review and applies to NMT revisions up
to `84c4fd4d`.

A bounded source comparison covered the six current `GsGifInterpreter` files
(`.cs`, `.State.cs`, `.Vertex.cs`, `.TextureResolve.cs`, `.PixelPipeline.cs`, and
`.Present.cs`) under NMT's `src/NeversoftMultitool/Core/Formats/GsDump/`. The local
comparison sources are under NMT's `Sample/pcsx2/pcsx2/GS/`. The anchors below refer
to those two roots and the source snapshot reviewed on November 13; the local
PCSX2 source headers identify GPL-3.0+. This comparison does not replace the
earlier four-file VRAM/map assessment or reopen the completed lineage search.

- **Short expressions and explicit references:** `GsGifInterpreter.PixelPipeline.cs:683`
  matches the minification predicate in `GSRegs.h:854`; its alpha-failure
  condition at line 567 matches `GSRegs.h:785`. The attributed explanation at
  lines 341-347 quotes the `modulate16` expression from `GSVector4i.h:1014` and its
  high-multiply helper at lines 953-955; NMT's executable helper at lines 348-350
  instead uses scalar `MathF.Floor` and clamping. These are concrete references
  and short matches, not an independent-authorship finding.
- **Register/vertex operations:** `GsGifInterpreter.State.cs:101-107` and
  `GSState.cpp:1872-1888` use the equivalent TEX2 field mask, merge, and TEX0
  handler. `GsGifInterpreter.Vertex.cs:112-120` explicitly references the three
  duplicate-XY comparisons in `GSState.cpp:5970-5976`. Register-defined field
  selection and a simple duplicate-vertex test account for these compact
  similarities; they do not establish copying of a larger implementation.
- **Different implementation structure:** NMT's scalar blend at
  `GsGifInterpreter.PixelPipeline.cs:144-190` differs from the packed-channel,
  SIMD and format-specialized flow in `Renderers/SW/GSDrawScanline.cpp:1451-1565`.
  NMT's span parser at `GsGifInterpreter.cs:421-505` differs from the persistent
  GIF-path state and handler dispatch in `GSState.cpp:3335-3495`. Its dictionary
  texture cache at `GsGifInterpreter.TextureResolve.cs:15-39` and framebuffer
  invalidation at `GsGifInterpreter.PixelPipeline.cs:7-83` differ from the
  page-indexed entries and validity masks in
  `Renderers/SW/GSTextureCacheSW.cpp:17-86`. NMT's list/barycentric rasterization at
  `GsGifInterpreter.Vertex.cs:447-476` differs from the sorted scanline sections
  in `Renderers/SW/GSRasterizer.cpp:883-950`.

No nontrivial copied routine was established in these reviewed pairs. This is
not proof of original authorship, a clean-room assertion, or distribution
clearance. The creation history and applicable terms remain unresolved; retain
the references, license identification and historical notices. No code or
license was changed, and no build or map test was repeated for this assessment.

**Separate fidelity finding:** `GsGifInterpreter.Present.cs:29` decodes MMOD bit 5,
then line 139 selects per-pixel alpha when that bit is set.
`Renderers/OpenGL/GSDeviceOGL.cpp:1989-1999` selects constant alpha when MMOD is 1.
NMT also explicitly ignores AMOD at lines 42-44, whereas PCSX2 handles it at
lines 1985-1986. These presentation differences are not eligibility evidence;
no correction or fidelity acceptance is claimed here.

Subsequent functional work, November 14: NMT `1a89630c` corrects the MMOD
selector and preserves raw PSMCT32 alpha. The focused run passed 92 cases with
two missing-original-capture skips; the unchanged source passed Full portable
analysis, recorded at `c24d4df3`. AMOD, sixteen-bit alpha approximation and original
hardware fidelity remain open. These functional results do not establish source
authorship or change the PS2 files' licensing disposition.

November 14, 2026 bounded F: recovery retained three exact NMT agent memory notes, with
source paths, SHA-256 hashes and line anchors in
`TestOutput/nmt-ps2-provenance-20261114/manifest.json`. The May 10-12 notes name session
`7594b1f2-992e-4d7d-ac92-d67fa603abe6` and record interpreter changes using PCSX2
references: per-draw cache invalidation cites `GSRendererSW.cpp:667`, and the added
`WriteDepthToVram` cites `GSRegs.h:948-957`. The May 30 note names session
`2697718d-e9d7-41a7-90f7-123f04f950ed` and records Z-swizzle/read/write helpers with
explicit `WritePixel16Z` semantics. The owner recalled, "Possibly on F? I assume it did
come from PCSX2." That remains recollection. Original creation transcripts were not
found in the targeted locations; the notes document reference-guided changes but do not
establish the extent of copied implementation. Existing PCSX2 GPL-3.0+ identification,
references and historical notices remain; no permission, clearance or 0BSD eligibility
is inferred.

November 14 conservative disposition: NMT
`266d721aee32dc84c85846fc7eec3d9756fae94b` commits only `LICENSE.md` and
`THIRD-PARTY-NOTICES.md`, both from clean baselines. The root grant now explicitly
excludes the four `Ps2GsVram` files and six `GsGifInterpreter` files listed in the
component notice from default 0BSD coverage. That notice records potential PCSX2
derivation and the known upstream GPL-3.0-or-later identification without assigning
a new license to these files or to the application. No README, implementation or
build changed. The exact staged exception, base/post hashes and patch remain in
`TestOutput/nmt-ps2-provenance-20261114/potential-derived-exclusion/`.

The historical imported revision and copying extent remain unknown. Further
transcript hunting is not a prerequisite for this conservative exclusion. The
remaining gate is the applicable terms, including earlier THUG-attributed ancestry,
combined-work/dependency compatibility, and qualification of matching-source,
build-input and notice delivery for the selected binary. Existing owned-source
grants and unrelated notices remain unchanged; this is not an app-wide GPL grant,
an independent-authorship finding or distribution clearance.

November 14 bounded compatibility disposition (technical review only): the current
NMT `src/NeversoftMultitool/packages.lock.json` separates the portable `net10.0`
graph from the Windows graph. The portable graph has no Windows App SDK, Windows
ML, WebView2 or Win2D dependency. The inspected permissive, selected Apache-2.0 and
LGPL grant paths identify no additional portable GPLv3 compatibility conflict;
this does not establish the PS2 inputs' grant or qualify a distribution.

The remaining decisions at that date were as follows; each has its status of
November 23, 2026 appended:

- Settle the applicable grant or replacement for the retained, conservatively
  excluded `Ps2GsVram`/`GsGifInterpreter` implementation. The current adapter
  inventory below distinguishes this scope from the completed `Ps2TexSwizzle`
  transport/gate replacement. Settled by replacement on November 23, 2026: NMT
  `0a71c71f` replaced the ten files with a clean rewrite and removed the exclusion
  (see "NMT PS2 GS rewrite - November 23, 2026" below). The historical revision
  and copying extent of the replaced files stay unknown; they matter only for NMT
  revisions up to `84c4fd4d` and binaries built from them.
- Determine whether the actual linked Windows App SDK 2.4.0 and Windows ML 2.1.74
  components satisfy GPLv3's System Library criteria, or require additional
  permission. The packaged App SDK and separate ML agreements' sections 3(b),
  3(c)(ii) and 4(b) contain recipient-terms and modification restrictions. Their
  Microsoft origin, notice delivery and included open-source exceptions do not
  establish that determination for every component. This record assigns no
  app-wide GPL grant and claims no legal clearance. Still open on November 23,
  2026, with one changed fact: after the replacement, no tracked file under `src`
  in the four applications or in BMT's DDXConv submodule identifies itself as
  GPL-licensed. `GsRenderTargetCache.cs`, which states that it is modeled on PCSX2
  and was outside the ten-file scope, is the one compiled NMT file whose origin
  the November 23 review left unclear. The LGPL-2.1-or-later scopes (NMT's MDEC
  inverse transform, AWE's Bink decoder), the Magick.NET native constituents and
  the conditions of the Microsoft agreements are unchanged.
- Preserve the selected Linux source/notice/native-material qualification below.
  The Windows binding passed for its exact checkpoint; future selected binaries
  still require their own application/Shared source, build-input and material binding.
  Still open on November 23, 2026: the NMT selections of November 14 and 15
  (`0cbd7fd8`, `9bdf3624`) were built before the replacement and contain the
  earlier PS2 files, so a delivery from current source needs a new binding.

November 14 current Windows binding: NMT
`0cbd7fd85c3f2a90dc266f12af13613119068c3f` with Shared
`b13c6335a8e93c3846513ded02633550a5d32b2b` passed the locked Full Windows
publication and local source/notice/material checks. The existing
`NeversoftMultitool/TestOutput/current-windows-delivery-20261114/result.json`
records eight PDB/source checks, twelve matching source/bin/published notices,
77 external files and seven material bindings; `binding-result.json` binds
21 material inputs. The historical Windows checkpoint
`21ae41b377b59e900beec71c88aaf93e044dea60` remains retained. Unchanged qualified
native payloads were reused without another relink run. This closes the selected
current Windows binding only; current NMT Linux delivery, applicable distribution
terms and release acceptance remain open, with no app-wide GPL grant or legal clearance.

Reuse the current source-built MIT Win2D
`1.4.0-multitool.source.x64.20261024.2`, Pfim 0.11.2 MIT notice, and Windows ML
2.1.74 `SOURCE.md` with its pinned Eigen source/patches. Reuse the accepted native
material bindings and Windows/Linux replacement checks; no unchanged relink run
is required for this disposition. ImageSharp 3.1.12's recorded Apache-2.0 branch,
external-tool separation and other existing grants remain unchanged. Exact source,
package and delivery evidence is retained in [the dependency record](dependency-licenses.md)
and [native-image guide](image-native-relink.md); their scoped evidence does not
clear the combined Windows application or a future delivery.

#### NMT PS2 adapter checkpoint - November 15, 2026

NMT `6d556ad0` replaces the three local PS2 upload adapters' eligibility matrices
and byte/nibble transport expressions while retaining the existing Shared mapping
kernels, historical references and compatibility contracts. The exact source
bindings and limits are in NMT's
[scoped review](../../NeversoftMultitool/docs/complexity/ps2-swizzle-adapter-20261115.json).
Locked Full portable and Windows builds passed against Shared `b13c6335`, with
zero owned-file diagnostics. The focused run passed 83 cases, including five
pinned PS2 RGBA fixtures and two independent PSP RGB comparisons; one explicit
whole-corpus sweep was not run. These are decoder compatibility results, not
original-console or GUI rendering acceptance.

Current NMT `9bdf3624` changes only its Shared pin to
`61eaa71472c9aada1439bd31c7660610e08c5580`. That revision adds the read-only
`ByteArenaAllocator.PlanAllocation` query and tests; NMT has no call to it.
The pin-only commit itself did not rebuild or qualify a new binary. Its preceding
build/test evidence remains bound to `b13c6335`; the subsequent Linux qualification
below does not refresh the separate Windows publication/material binding above.

The current-source inventory separates the completed adapter replacement from
the remaining VRAM/interpreter scope. `Ps2TexSwizzle.GetOrBuildMapping` retains
dictionary/lock/publication glue; its eligibility forwarding and the two mapping
builders retain three dimension-range predicates and three calls to accepted
Shared mapping implementations. The production eligibility matrices and local
conversion transport were replaced. Former gate rows remain as compatibility
expectations in `Ps2TexSwizzleTests`. This inspection identifies no remaining
imported conversion/page/block kernel in these three application adapter files;
it does not assign independent authorship or a new grant to their retained glue.

At this November 15 checkpoint, eight hardware maps remained in `Ps2GsVramTables`: `Block32`, `ColumnOffset32`,
`Block16`, `Block16S`, `Block4`, `ColumnOffset4`, `Block8` and `ColumnOffset8`.
Their consumers are the address/read/write methods in `Ps2GsVram.PixelFormats`.
These were a separate implementation, covered at that date by the committed
ten-file `Ps2GsVram`/`GsGifInterpreter` exclusion. Its applicable grant or qualified
replacement was open then and was settled by replacement on November 23 (see
"NMT PS2 GS rewrite - November 23, 2026" below). Another adapter rewrite is not
supported by an identified surviving kernel in this inventory.

The replacement and inventory establish neither a clean-room process nor
distribution clearance. Historical imported revision and copying extent remain
unresolved. Existing grants, historical references, exclusions and notices stay
unchanged; passing compatibility tests does not resolve those questions.

The remaining delivery actions above also stand: determine actual Windows App
SDK 2.4.0/Windows ML 2.1.74 System Library eligibility or obtain the applicable
additional permission; bind the selected current application/Shared source,
build inputs, notices and native materials to any new delivery. The selected Linux
binding is now qualified below. Reuse the recorded native materials and replacement
checks where unchanged. No legal clearance or release acceptance is asserted.

#### NMT GS hardware tables – November 19, 2026

NMT replaced the literals for all eight maps in `Ps2GsVramTables.cs` with address-bit
generation based on the reviewed Shared page and 16-bit mappings and the CT16S
diagram in the GS User's Manual. An isolated build compiled the current source
and its VRAM callers against NMT's pinned Shared binaries. All 86 cases passed
(6 hardware-map, 25 VRAM, 2 odd-pixel and 53 texture-swizzle). At that date the
replacement awaited its provenance decision and inclusion in the normal NMT build
used for delivery, the ten-file exclusion was still in effect, and the nine other
VRAM and GIF interpreter files still required their own provenance or replacement
disposition. All three points were closed on November 23 (next section).

#### NMT PS2 GS rewrite - November 23, 2026

The owner decided on November 23, 2026 to replace, rather than settle the terms of,
the ten NMT files that had been excluded from the 0BSD grant since November 14.
NMT `0a71c71f0ec85571c5d1bcbf9347b97f0fc01f3c` commits the replacement together
with its notices:

- `Ps2GsVramTables.cs` had already been regenerated on November 19 (above).
- `Ps2GsVram.cs`, `Ps2GsVram.PixelFormats.cs` and `Ps2GsVram.WritePixel.cs` are
  replaced by `Ps2GsVram.cs`, `Ps2GsPixelAddress.cs` and `Ps2GsPixelPacking.cs`.
- The six `GsGifInterpreter` files are replaced by twenty files under
  `Core/Formats/GsDump/`, which NMT's notice lists by name.

How it was written, as NMT's notice records it: a reader described the observable
behaviour of the old files in prose, without code. Authors who never opened the old
files wrote the new ones from those descriptions, from Sony's GS User's Manual v6.0
and from the existing tests. One reviewer per part and an integrator read the
result, also without the old files. One exposure is recorded: one line of the old
interpreter, the one that formats the label of an unnamed register, was seen, and
the new code uses a different label. The commit names
`TestOutput/ps2-rewrite-20261123/RECORD.md` in NMT as the process record.

No exclusion remains. NMT's `LICENSE.md` covers the replacement files by the 0BSD
grant like the rest of the source. The notice of record is the section "PS2 GS
source replaced in November 2026" of NMT's `THIRD-PARTY-NOTICES.md`. The earlier
files remain in NMT's history up to `84c4fd4d`; the earlier notice applies to those
revisions and to any binary built from them. That includes the Windows and Linux
selections of November 14 and 15 (`0cbd7fd8`, `9bdf3624`), so a delivery from
current source needs its own source, notice and material binding.

Checks. The build of `0a71c71f` had 0 errors. On the Development build against
Shared `13a8342c`, the GS dump and PS2 texture tests ran 350 cases: 317 passed,
0 failed, 33 skipped (WORKING-STATE.md, results of November 23, which correct the
"295 passed" of the commit message). The ownership review of November 23 read the
headers of the current files: the twenty interpreter files and the four
graphics-memory files (`Ps2GsVram.cs`, `Ps2GsPixelAddress.cs`,
`Ps2GsPixelPacking.cs`, `Ps2GsVramTables.cs`) each begin with
`SPDX-License-Identifier: 0BSD`, and none of them mentions PCSX2.

Outside the ten-file scope and not rewritten:
`Core/Formats/GsDump/GsRenderTargetCache.cs` (532 lines, compiled into NMT) states
that it is modeled on PCSX2's render-target cache, and
`tools/reverse-engineering/ps2/vu1_disasm.py` and `vu_disasm.py` (743 lines, tools
only) state that their decode tables are ported from PCSX2
`DebugTools/DisVUmicro.h`. The November 23 review lists both as open and puts them
to the owner. The header of `Ps2GsVramTables.cs` still refers to "the excluded
interpreter". NMT still reads PCSX2's `.gs` dump format; reading that format
includes no PCSX2 code.

This section records how the code was made and what the notices say. It is not
legal advice and does not by itself qualify a distribution.

#### Current Linux source delivery - November 15, 2026

The selected NMT `9bdf3624` / Shared `61eaa714` Linux output passes the locked Full
Windows-hosted cross-publish, actual Ubuntu published CLI and original Pigeon mesh
export, and Khronos validation without errors or warnings. Separate actual Linux
Fast source builds and 63 focused cases pass. Linux-hosted Full analysis was not run;
the source/analysis requirement disposition below explains the covered scope.
Six assembly/PDB checks, 45 authored/package notice bindings, 46 published external
files and the existing native-material binding pass for this selection.

The existing matching archive and manifest were moved, without another copy, to
`_local-delivery-20261111/NeversoftMultitool-9bdf3624/source` beside the selected
`linux-x64` output. Its `APPLICATION-SOURCE.md` provides relative links, exact
identities and corrected rebuild instructions. The captured source remains unchanged;
NMT documentation commit `5c43a010` corrects the restore/RID guidance separately.

The required modified-MDEC workflow also passes: the actual application rebuilt in
Ubuntu after one diagnostic `Idct1D` expression change, and the existing authored
fixture changed 162 of 768 RGB bytes. Restoring the original source and binaries
restored the original pixel and assembly hashes. The app rebuild took 86.46 seconds;
the whole batch took 95.73 seconds. Published output was untouched. Ordinary logs
and the tiny reproducer remain in NMT's existing
`TestOutput/current-linux-delivery-20261115/modified-idct` directory. No duplicate
inventory, source tree or retained backup binary was created by this check.

This closes the selected local application-source/notice delivery and modified-IDCT
rebuild checks. It does not settle the imported-code grants, combined-work eligibility,
Windows component questions, outstanding diagnostic remediation or final application
acceptance.

The original [M6.6 and R2 requirements](program.md) separately require current
analyzer triage and actual platform execution. Neither requires repeating the same
analyzers on each compiler host. The [analyzer policy](analyzer-profiles.md) requires
Full for publication and CI while retaining source generation in Fast builds.
For this NMT selection, the Windows Full `linux-x64` publication and Ubuntu Fast
source/test builds use the same `9bdf3624` / `61eaa714` source selection and SDK
10.0.401. The retained run compared Full/Fast restored targets and libraries.
Source inclusion and GUI constants are selected by target framework; inspection
found no Linux-host-only compilation branch in the relevant project files.
The Full publication covers Linux RID, trimming and single-file analysis; Ubuntu
compilation, focused tests and published CLI execution cover the Linux host.

Consequently, another Linux-hosted Full run is not an independent missing gate for
this checkpoint. This credits the existing complementary checks, not a new run or
a clean diagnostic baseline. Required warning remediation, broader callable review,
GUI workflows and distribution terms remain open. Changed sources, generated inputs
or platform-specific compilation still require their affected checks.

### Packed sixteen-bit DDS serialization

The owner-authorized 0BSD scope includes the fixed DDS header/mask and raw ushort
serialization adapted from NMT's `Core/BinaryIO/DdsWriter.cs`. Its preserved donor
hash and introduction/current commits are recorded in
[Images/NOTICE.md](../src/Slfx77.Multitool.Media/Images/NOTICE.md). The introduction
and current helper were inspected: this narrow scope contains fixed DDS field
values, exact masks and .NET serialization/buffer calls, with no separately
attributed imported implementation identified. The shared header also replaces
the existing owned RGBA header body without copying its PNG decoder dependency.

`DdsHeaderWriter.cs`, `DdsExporter.cs`, `DdsPacked16Format.cs` and their newly
authored bounded-write tests use root 0BSD. This review excludes PowerVR parsing,
PNG/ImageSharp source, game texture interpretation and the complete application.
The pending NMT root-license edit is not used as ownership evidence or changed.
