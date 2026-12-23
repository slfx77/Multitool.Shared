# Package license evidence

## Native-image material recovery after restoration, November 11

The October source/relink assembly and replacement checks below are historical
checkpoints. After the Windows reinstall omitted the old `TestOutput` directory,
the required inputs were recovered at
`TestOutput/deadline-platform-20261024/magick-relink-inputs/`: 15 source ZIPs,
both dependency ZIPs, the Configure executable and the original package notice,
343,917,557 bytes before guides, the manifest and validation records. The source ZIPs match
their pinned commit roots/comments and total the recorded 104,150,418 bytes;
their individual SHA-256 values are current observations. Recorded release
asset, package, stock-native and notice hashes were verified. The 88 MB NuGet
package and stock binaries remain in the existing cache rather than being copied.

The current `inventory-provenance.json` identifies the recovered files and
unchanged inputs. The missing authored receiver instructions were reconstructed
from the pinned sources in `receiver-windows-x64.md`. Recovery itself executed
no downloaded tool, native build or replacement test. A subsequent isolated
Windows check passed Configure and the modified-lqr, MagickCore, MagickWand and
coders static builds, then stopped with MSB1009: the final command incorrectly
selected `src/Magick.Native.sln`, while the pinned solution is at the source
root. The corrected root-level wrapper build then passed, followed by a fresh
load/initializer probe and baseline/replacement/restored AWE PNG conversions.
The November 12 follow-up passed the reconstructed Linux commands and selected
AWE/OTV stock/replacement/restored checks; see the
[Linux application receipt](../TestOutput/linux-native-relink-20261112/applications-r2/result.json)
(SHA-256 `1791e11409bc5aeb3eb8829f359b3a7d6a771f908b9ee013cb7874300c565f9d`).
The [qualified-layout receipt](../TestOutput/linux-native-relink-20261112/post-success-proposal/execution/result.json)
(SHA-256 `3c37b817c06bd7527380f2304a4d1f8b3976bd6a5296fbeca27fe161cc103cd3`)
preserves all four Windows and two Linux bindings and passes the original,
moved and restored material layouts. These results qualify those selected
identities only; other/current-source platform selections, component-specific
terms and final release outputs remain separately qualified under the
[native-image relink guide](image-native-relink.md#local-readiness-and-later-distribution).
The recorded hashes and historical acceptance limits below remain unchanged. A current manifest is
not a reconstructed historical receipt: restoring the October 27/28 attachment
receipts, old build logs or diagnostic receiver binaries is not a readiness
prerequisite. Recovery alone claims no build result; the separate Windows check below does not establish completed delivery.

The November Windows validation is a separate, bounded result. Its diagnostic
Q16/non-HDRI/non-OpenMP receiver is 24,718,336 bytes, SHA-256
`cf16803e9b00a251259de319abac8ca531a585b185d37f2222705979a2f3c66c`.
A fresh Python loader reported its actual module path/hash and exact lqr
initializer marker. A disposable copy of the existing portable AWE application
converted the pinned ImageMagick `www/image/rose.png` with `canvas --frame 0`;
baseline, replacement and restored outputs were each 8,095 bytes, SHA-256
`88c98cb853924211aa045a503152e3e3bd9c27dafbff29671a9d20706b6484bc`.
The managed replacement child produced the same initializer marker. All four
runtime children exited normally; the copied stock DLL was restored exactly,
and the original application output and package cache were unchanged.

The current inventory binds the input, application, modified source and receiver
identities to `windows-validation-20261111/` scripts, logs and results. The
failed first wrapper command is retained separately. This proves the recorded
modified-object initialization and one image comparison, not lqr's algorithm,
other codecs or current Linux behavior. The diagnostic binary is not selected
for delivery. It adds no new whole-application or final-layout acceptance.

## Win2D source-package adoption candidate, October 24

Canonical Shared now selects the independently built x64 package
`Microsoft.Graphics.Win2D` `1.4.0-multitool.source.x64.20261024.2`. The approved
archive is retained unchanged in the repository feed with SHA-256
`141dadd080ab8f31eb9b27ee65e42531bc2ed3626209e047132644c797842f70`.
Its native/managed payloads derive from source commit
`25680382dd2136779e10ea6084f0c5ba437ae288`; the original MIT `LICENSE.txt` is
included byte-for-byte. The WinUI project propagates that license and package
provenance documents to build/publish output. The embedded documents retain
their historical preparation wording; see the current
[adoption notice](../third_party/Win2D/NOTICE.md) for their explicit disposition.

This changes the selected dependency, not the terms of Microsoft's earlier
signed `1.4.0` package. The historical records below remain valid for those
captured versions. No Windows App SDK, SDK BuildTools or other dependency is
relicensed by this change. Consumer adoption and scoped native activation/output-notice checks now have
recorded Windows checkpoints. Current application pins, exact outputs and their
acceptance limits are maintained in `WORKING-STATE.md`. Final integrated
publication and distribution review remain open; the source-license provenance
alone does not complete those gates.

## Recorded ImageSharp 3.1.12 grant and remaining uses

The recorded project decision selects **Apache-2.0** under the first
qualifying-use branch of ImageSharp 3.1.12's packaged license. Shared and the
four application roots declare 0BSD; Media also retains MIT for its applicable
imports. This decision uses those software licenses, without a revenue or
transitive-dependency eligibility claim. It does not require an upgrade or a
commercial key for this use.

The restored 3.1.12 `LICENSE` still has SHA-256
`fdb7f24db8a6838eba1477242d2457bf6db2f3682b7cb3a16824e9f2f07936c2`;
the publisher's [versioned license](https://github.com/SixLabors/ImageSharp/blob/v3.1.12/LICENSE)
states the same qualifying branch. The existing [PNG notice](../src/Slfx77.Multitool.Media/Images/Png/NOTICE.md)
already records the selected grant and Six Labors attribution, with the
[Apache terms](../src/Slfx77.Multitool.Media/Images/Png/LICENSE.ImageSharp.txt)
included by Media's scoped build/publish copy rule.

That decision and its exact license evidence remain recorded; this update makes
no new eligibility determination. Shared's November 11 replacement removes
ImageSharp from production Media and keeps explicit test-only references in
Media.Tests and Media.Blender.Tests for independent historical oracles. Three
ImageSharp-typed SDK entry points are removed, and Shared malformed-input errors
use `InvalidDataException`; the [dependency decision](dependency-imagesharp-20261011.md)
records the exact API migration.

Source-only reconciliation on November 12 confirms AWE `e86924ffd518` / Shared
`a673918ef814` and OTV `667bced30fd2` / Shared `c7235b4270ad` have no ImageSharp
references in production source or application projects, and no ImageSharp package
or dependency edge in any application lock-file target. Their test projects keep
explicit `PrivateAssets="all"` references for the independent image oracles.
This credits source and locked-graph removal, not fresh published-payload or
whole-application security acceptance.

NMT still retains direct runtime ImageSharp uses; BMT retains it through compiled-in
DDXConv code. Remaining runtime replacements, the retained test dependencies'
recorded advisories and final published-notice checks stay open. The retained PNG
notice and license preserve historical attribution and the test dependency's
evidence. Historical conditional-license captures below retain their original scope.

## Static image migration candidate, October 24

The committed Media static-image migration selects `Magick.NET-Q16-AnyCPU` `15.0.0`, which declares
`Magick.NET.Core >= 15.0.0`. The publisher's `15.0.0` source tag resolves
to commit `79bb8700d7fe3a564f62926ab299fc2520cb2269`; its
[versioned license](https://github.com/dlemstra/Magick.NET/blob/79bb8700d7fe3a564f62926ab299fc2520cb2269/License.txt)
uses Apache-2.0 and requires no commercial license key. The restored package
metadata confirms this exact source commit and resolves Core to15.0.0. Its
complete original `Notice.txt` is428,101bytes, SHA256
`a08ce0f18e36f83c971ab35a7504523fa25a797e99eec57e67c96ab4648b1409`, including
ImageMagick7.1.2-33 and bundled native-library notices. Media copies that file
unchanged to `notices/Magick.NET/Notice.txt` in build and publish outputs, outside
single-file bundles. The Full Media/Tests and ControlGallery build outputs retain
that exact notice, and the Gallery's x64 native DLL matches the restored package.
Final published-output delivery remained unqualified at that checkpoint. The
[native image source and relink guide](image-native-relink.md) identifies the
selected stock Windows/Linux files, required material layout and replacement
directions. Its source/relink material set was assembled locally in October and
had not then been attached to a final application delivery or public download.
Current delivery bindings and replacement limits are recorded in that guide and
`WORKING-STATE.md`; the October assembly alone does not prove them.
The companion at that checkpoint included the recipient guide and exact original
notice alongside its retained source archives, configuration, relink inputs and tool. No source
archive was duplicated or new package created for this assembly.

The new pixel adapter is authored 0BSD code and copies no decoder implementation.
That migration did not change supplier terms or yet remove ImageSharp. Its
October candidate left consumer adoption, remaining runtime qualification,
published native payloads and distribution obligations open; later scoped
checkpoints do not alter the supplier terms.

The exact native dependency record selects Magick.Native
`4dcdad28530c14c8d35687fdeb1ecc8d39b01e30`. Its
[Windows build recipe](https://github.com/dlemstra/Magick.Native/blob/4dcdad28530c14c8d35687fdeb1ecc8d39b01e30/build/windows/build.cmd)
uses a static ImageMagick build, and its
[Linux link inputs](https://github.com/dlemstra/Magick.Native/blob/4dcdad28530c14c8d35687fdeb1ecc8d39b01e30/src/Magick.Native/CMakeLists.txt)
include static third-party archives. The delivered notice includes LGPL-covered
components; the outer native DLL/shared library does not by itself make those
embedded components independently replaceable. Notice copying alone therefore
does not close distribution readiness.

Before distribution, the M6 owner must reconcile each selected Windows/Linux
runtime's actual linked components and patches, retain the corresponding source
and build/relink materials required by their applicable terms, and verify the
replacement path. The reviewed completion approach is a corresponding-source and
relink companion for the existing native payload, with the applicable notices and
permissions; a generic upstream URL is not treated as that deliverable. Cairo's
source obligations and platform runtime terms also remain in this finite
distribution check. The bounded Windows receiver rebuild and replacement check
have now passed as described below; no replacement package has been created.

The exact upstream chain is Magick.Native release `2026.1010.1943` at the
revision above, ImageMagick `211e5b975a0019a88dcef5f84c1193f46738d815`, and
ImageMagick Dependencies release `2026.10.09.2225` at
`f586cbad542b5d7f7927c7ebac376e497c869131`. Windows also uses Configure
`08ea96dd18267b90a56204a598ba2b30db20c6b7`. The versioned
[ImageMagick pin](https://github.com/dlemstra/Magick.Native/blob/4dcdad28530c14c8d35687fdeb1ecc8d39b01e30/src/ImageMagick/ImageMagick.commit),
[dependency downloader](https://github.com/ImageMagick/ImageMagick/blob/211e5b975a0019a88dcef5f84c1193f46738d815/.github/build/windows/download-dependencies.sh),
and [Configure downloader](https://github.com/ImageMagick/ImageMagick/blob/211e5b975a0019a88dcef5f84c1193f46738d815/.github/build/windows/download-configure.sh)
record that chain. The pinned dependency repository's
[source manifest](https://github.com/ImageMagick/Dependencies/blob/f586cbad542b5d7f7927c7ebac376e497c869131/clone-dependencies.sh)
identifies the separately fetched library sources.

For Q16 without HDRI or OpenMP, the existing
[dependency release](https://github.com/ImageMagick/Dependencies/releases/tag/2026.10.09.2225)
publishes these partial relink inputs:

| Input | Bytes | Publisher SHA-256 |
| --- | ---: | --- |
| `windows-x64-static-noOpenMP-linked-runtime.zip` | 188116654 | `7ac0886a6c8d8390dca53bb8b007056c817019ebdd8ce58b441d3ce91f36e8f2` |
| `linux-x64-static.zip` | 50380480 | `14f4c292dffab971336f6247d849ee974465b3b70ee46eeeaf0bc7d268234507` |

Both downloaded archives match those sizes and hashes. In-place inspection found
38 Windows and 67 Linux library archives, all with valid archive headers and
mapped to 39 pinned source-family entries. The Windows inventory agrees with its
contents. The identical embedded SBOMs have placeholder build fields and a broad
component list; they do not prove final native linkage. That archive inspection
extracted no binary/source tree; the later Windows receiver staged only its
required retained inputs. The native release does not publish a complete corresponding-source
or relink companion, and these dependency archives contain neither MagickCore,
MagickWand nor Magick.Native link inputs.

The covered-source priority is 11 families: croco, pango, rsvg, fribidi,
gdk-pixbuf, glib, raw, de265, heif, lqr, and cairo. The other 28 mapped entries
have permissive paths that allow their existing libraries to serve as relink
inputs with applicable notices and conditions. Acquiring all 39 source trees is
not a prerequisite merely because the manifest lists them. Delivering the two
complete dependency archives would, however, itself deliver their covered
static libraries; narrowing the covered-source set requires narrowing the
delivered inputs first.

The pinned liblzma
[COPYING](https://github.com/ImageMagick/lzma/blob/131e9a49425f51b8dd8710c57fbaa527baed3989/COPYING)
assigns the library to 0BSD. Its LGPL section covers optional command-line
`getopt_long` code, which the Windows library configuration excludes; the broad
packaged LGPL label is not the library's source-license disposition. FreeType's
packaged FTL option likewise provides a permissive path with binary attribution.
Original supplier notices remain unchanged.

The 11 pinned covered-source archives and four build-source archives (Native,
ImageMagick, Dependencies, Configure) are now retained locally: 15 ZIPs totaling
104,150,418 bytes. With the two dependency ZIPs and compact provenance, the retained
input set at acquisition occupies 343,600,424 bytes including the generator and
receiver instructions. Exact source commits, URLs, sizes and observed
SHA-256 values are recorded in the existing local inventory; these observed hashes
are not independent publisher checksums. All 11 Windows library configuration files
are present. At acquisition no full source tree was extracted and no package
was created. The later isolated Windows receiver staging used those retained
archives.

Acquisition does not establish complete corresponding source. The upstream checkout
scripts assume Git metadata and fetch remote inputs, so receiver instructions must
stage these retained archives before invoking the build stages. The installed x64
MSVC v145 compiler and Windows SDK are present. MFC, needed only for the optional
self-rebuild of the Configure tool, is absent. The exact upstream Configure
release `2026.09.21.1729` executable is retained as
a build tool: 841,904 bytes, publisher SHA-256
`7ac3cfa78a829ec2a4d3a6d534fe9f1bc680eb7414f6990d529d0e62a6e54af1`. Its hash and
size match. Configure subsequently ran with owner authorization on October 25
and exited successfully, generating the x64/v145 projects. Its own source rebuild
remains unverified, but reproducing that tool is not a mandatory recipient-delivery
gate. A usable generator, instructions and applicable tool terms remain necessary.

### Windows x64 receiver check, October 25

The isolated receiver rebuilt a deliberately modified lqr source object, then
MagickCore, MagickWand, coders and Magick.Native using the retained inputs. The
Release Q16, non-HDRI, non-OpenMP replacement DLL is 24,785,408 bytes, SHA-256
`e4630297e08a7666f3e6448e3965d87fc3d9f5addce3aee2c6db8559204b102e`.
The retained local receiver recipe records the executed build commands and
scoped runtime evidence; its final deliverable companion is still open.

A fresh managed child reported the actual loaded receiver path and hash. An
exact fresh marker from the test initializer in the modified lqr object
was produced by that child, the three passing existing PNG cases, and the AWE
`canvas --frame 0` replacement run. The original upstream 70x46 PNG produced
byte-identical baseline/replacement AWE outputs: 8,104 bytes, SHA-256
`4f2f4bcd633ce9caecbc02d3b5f9da646ca9a9634a0e7d22878a882676f7f679`.
All four runtime children exited normally; both copied output DLLs were restored
exactly and the package cache was unchanged. The retained local runtime receipt
records those results. Actual module-path enumeration is from the direct child;
the tests and AWE runs have exact initializer markers and guarded replacement
paths, not successful external module-path samples.

This passes the bounded Windows modified-object/relink/replacement gate. It
proves execution of the added initialization routine, not lqr's original
liquid-rescale algorithm or full native codec parity. The DLL remains a receiver
test artifact; no package selection or published application was replaced.

### Linux x64 receiver check and payload reconciliation, October 25

The subsequent bounded Linux receiver check also passed on the recorded Ubuntu
24.04 guest. It rebuilt the modified lqr object, ImageMagick and Magick.Native
from the retained inputs. The receiver library is 38,748,944 bytes, SHA-256
`6df5b2f7441b9a1f97fc7c4d0694b1273090a414fefbd592c2396e901a22e7da`.
Fresh process module paths/hashes and the exact initializer markers bind the
replacement to the direct probe, all three passing PNG cases and the AWE canvas
run. The baseline/replacement PNGs match the Windows comparison hash above.
All 14 build/runtime child groups retired normally, copied native libraries were
restored exactly, and the package original and protected inputs were unchanged.
The first missing-Autotools preflight and subsequent failed final-link attempt
remain recorded separately; neither is relabeled as a successful run.

Passive inspection distinguishes the selected stock payloads from these receiver
artifacts. The stock Linux library (SHA-256
`698904771e316fb34b2991c0055189088e773e143934f4385bd29eef1bb06d90`)
and its receiver both contain defined function symbols for all 11 covered
families listed above. The Windows receiver's retained PDB matches its DLL's
GUID and age and records all 38 dependency-library modules, including nonzero
code contributions from all 11 covered families. This is stronger evidence than
the broad archive SBOM, but it is not an object/source map for the stock Windows
DLL or proof of the exact source and patch set used in either stock payload.

The stock Linux payload requires versioned GLIBC symbols through `GLIBC_2.29`;
the receiver requires `GLIBC_2.38`, and their dynamic dependency sets differ.
The successful same-guest replacement therefore does not preserve or qualify
the original minimum Linux platform. Both marker builds remain test artifacts;
no package or distributed application was replaced.

The October material manifest selected the unchanged stock Windows/Linux payloads
listed in the [recipient guide](image-native-relink.md), excluding both diagnostic
receivers. It bound the exact package entries, source/configuration pins and
retained inputs. Eleven selected source files match receiver PDB checksums
(ten after line-ending conversion only), ten unchanged covered Windows archives
match the retained dependency ZIP, and the notices remain intact. The upstream
manifests identify the declared corresponding source/configuration inputs; the
observed matches independently support part of that mapping. No specific missing
source modification was identified. Complete upstream source/object history is
unproved, which is an evidence limit rather than a separate reconstruction gate.

The recipient instructions preserve generated GLib tools, Cairo's generated
configuration change and disabled fallback downloads. They allow a selected
covered-family rebuild and native relink using the other compatible inputs.
The retained LGPL/MPL terms require usable source/relink materials, notices and
access under their applicable delivery provisions; they do not add mandatory
all-codec rebuilds, Configure self-reproduction or byte-identical upstream output.
The two passed replacement checks do not establish full codec fidelity.

The October 25 bindings gave three retained Windows checkpoints local source pointers
beside their executables: NMT63131ead, BMT74f73b310 and OTV8e505074. The material
manifest binds their executable/notice identities and retained qualification
receipts to the existing21 inputs; no source archive was copied or repackaged.
BMT and OTV receipts identify the native payload individually. NMT's receipt
records aggregate native matches, so its per-file verification limit remains
explicit. Those bindings describe their recorded checkpoints, not subsequent
checkouts or a public release. Linux bindings were still pending at that checkpoint.

Later text-only attachments are accepted without replacing those receipts. The
[October 27 attachment receipt](../TestOutput/deadline-platform-20261024/recipient-notice-attachments-20261027-result.json)
binds all four retained Windows publications, verifies the existing 21 materials
and 67 relative links, and preserves the binaries and earlier bindings. The
[October 28 BMT attachment receipt](../TestOutput/deadline-platform-20261024/m2-bmt-platform-20261027-r5/bmt-native-source-attachments-c2-result.json)
additionally binds the accepted C1 Windows/host publications and C2 Linux guest
qualification at BMT `d9fe6727b` / Shared `7cd2f98c`, with 44 relative links checked.
These developer-layout bindings do not qualify current source or the final
movable delivery layout. Follow the [local-readiness procedure](image-native-relink.md#local-readiness-and-later-distribution)
for final payload/source identities, complete notices and component terms, one
shared material set and links usable outside the checkout. The documented
controlled-handoff procedure is required for local readiness; an actual external
recipient agreement belongs to the separately authorized distribution.

The remaining distribution work is to attach and inspect that material set with
the selected release and clear source-access instructions, and preserve applicable
component/tool/platform terms. Cairo's retained configuration selects MPL-1.1; its covered source and
modifications must remain accessible with the required notice. A missing stock
PDB is an evidence limitation rather than an independent license requirement.
Final delivery, whole-application licensing and release readiness remain open.

## Historical package captures

The October 20 local refresh records 104 exact package versions from 49 lock
files in the canonical Shared, AWE, Neversoft, Bethesda and Oregon Trail
checkouts. At that checkpoint, metadata was available for every version: 79
license expressions, 21 license-file declarations with recorded file hashes,
and four legacy-URL declarations. The October 21
[local-text classification](validation/dependency-license-local-classification-20261021.json)
retains all 25 review-queue package entries and identifies the 21 file declarations
across nine distinct texts; four legacy-URL declarations remained unresolved at
that checkpoint. This does not complete ownership or distribution review.

The [capture receipt](validation/dependency-license-declarations-20261020.json)
retains the original queue and local declaration review hashes and records four
unresolved local-only reviews. Those two original TestOutput artifacts are not
present in the restored checkout. The local-only inspection recorded no packaged
license text for those four legacy-URL declarations.
The October 22 [publisher-source follow-up](validation/dependency-license-source-followup-20261022.json)
revalidates those four exact nuspecs and records these additional findings:

- Pfim's `v0.11.2` tag resolves to commit `7b9be96bfdd1191b7916cd63ab0004d9958fa4eb`.
  Its project declares version `0.11.2` and the same license URL as the captured
  nuspec; its [immutable license text](https://raw.githubusercontent.com/nickbabcock/Pfim/7b9be96bfdd1191b7916cd63ab0004d9958fa4eb/LICENSE.txt)
  is MIT. This establishes release-source terms, without claiming a reproducible
  package build or completed notice inclusion in NMT's publish artifacts.
- Both captured Windows SDK BuildTools versions declare the same Microsoft URL.
  Its current redirect supplies an RTF with EULA ID
  `WIN10SDK.RTM.AUG_2018_en-US`. The exact document and redirect are recorded;
  historical URL contents, applicable REDIST/Utilities lists, payload eligibility
  and final distribution review remain open.
- Win2D's declared EULA URL redirects to unrelated web-development documentation.
  Its recorded build commit was not available through the public repository's
  exact-commit lookup. Its exact binary-package terms remain unresolved; current
  branch source terms are not substituted for them.

The [additional Win2D source check](validation/win2d-source-license-scope-20261022.json)
retains the publisher changelog and MIT source license by immutable Git blob
identity. The changelog identifies WinUI1.4.0 and the historical switch to MIT.
This establishes positive source-license evidence; the remaining question is
the exact binary package declaration and applicable terms. It does not replace
the package EULA declaration or establish binary/source equivalence.

The follow-up retains less than 280 KiB of source evidence. It changes no package
pins, implementation, notices or previous receipts, and clears no application
distribution gate.

The companion verifies all 25 nuspec hashes and 21 license-file hashes against
the capture, without network access or package changes. It classifies those
historical versions, rather than refreshing current locks. `LicenseRef` labels
below name exact custom texts in this report; they are not new package
declarations or claims of standard SPDX recognition. Exact package versions,
local paths, hashes and relevant text lines are recorded in the companion.

| Captured package group | Local-text identification | Conditions and remaining review |
| --- | --- | --- |
| MeltySynth 2.4.1; Whisper.net 1.9.0 | MIT | Retain copyright and permission notices. MeltySynth includes C# Synth, TinySoundFont/SFZero and MeltySynth attributions. Separate banks, models and native payloads are not cleared. |
| WebView2 SDK 1.0.3719.77 / 1.0.3967.48 | BSD-3-Clause | Preserve notices, conditions and disclaimer in source/binary materials; no endorsement without permission. Separate WebView2 Runtime terms are not established by this SDK text. |
| WindowsAppSDK family: ten package versions | `LicenseRef-Microsoft-Windows-App-SDK-EULA` | Custom Microsoft terms, including Windows application scope, qualifying distributable files, protective flowdown, notices and restrictions. Actual file eligibility and incorporated terms remain open. |
| Windows.AI.MachineLearning; WindowsAppSDK.ML | Two distinct Microsoft ML EULA `LicenseRef` texts | Similar application/distribution conditions, with execution-provider licenses expressly incorporated by URL. Those external terms were not fetched or cleared. |
| Windows.SDK.BuildTools.MSIX 1.7.251221100 | `LicenseRef-Microsoft-Windows-10-SDK-EULA-2018` | Captured Windows 10 SDK EULA. REDIST/Utilities locations are blank; applicable lists, feature conditions, redistribution eligibility and benchmark restrictions need review. |
| ImageSharp 3.1.12 | `LicenseRef-Six-Labors-Split-1.0` | Apache-2.0 applies only to listed qualifying uses; other uses require commercial terms. No eligibility branch is selected here, so no unconditional Apache classification is made. |
| SonarAnalyzer.CSharp: three versions | `LicenseRef-SONAR-Source-Available-1.0` | All three captured texts are identical. Grants restrict competitive and specified AI uses; Program distribution requires source availability, the agreement and preserved notices. Workflow applicability remains open; no MIT/LGPL classification is inferred. |
| Win2D, two SDK BuildTools versions, Pfim | Unresolved | The sealed prior local review found no exact packaged terms. Legacy URLs and metadata do not establish a license. |

Thus four package versions have standard SPDX classifications supported by local
text, 17 have identified custom or conditional terms, and four remain unresolved.
None of these results clears source ownership, relicensing, actual publish
contents, license compatibility or a whole application distribution.

The capture hashes actual working lock bytes, including uncommitted Shared
lock changes, and verifies they remain unchanged after the read. It does not
claim those bytes equal committed source, recursively inventory every consumer's
separately pinned Shared tree, or identify what a publish directory distributes.
The earlier 20-lock/104-version capture and its 24-item review queue remain
historical evidence for their original source.

Reproduce the report from the shared repository:

```powershell
python tools/validation/dependency-license-inventory.py --root C:/dev/Multitool/Multitool.Shared --root C:/dev/Multitool/AweMultitool --root C:/dev/Multitool/NeversoftMultitool --root C:/dev/Multitool/BethesdaMultitool --root C:/dev/Multitool/OTWINRe --output TestOutput/dependency-license-declarations-20261020/inventory.json
```

The report keeps test, analyzer, build-tool, and runtime uses visible. Lock-file
dependency kinds alone do not establish what an application publish directory
distributes. The final distribution audit must also inspect those artifacts.

`Slfx77.Multitool.Media.Blender` references only Core and Media.Processing. Its
importer and notice are copied to build/publish output. Blender is an externally
located tool, minimum version 5.0, and is not bundled. The source provenance and
owner-authorized 0BSD scope are recorded in
[the Blender notice](../src/Slfx77.Multitool.Media.Blender/NOTICE.md). Its test project
uses the existing centrally pinned xUnit and Roslyn packages, plus an explicit
test-only ImageSharp reference for historical image oracles. These test
dependencies do not add a Media/SharpGLTF/ImageSharp runtime path to the writer.
Application distribution checks remain required when a consumer adopts it.

Examples from the restored manifests:

| Package | Exact version | Recorded declaration |
| --- | --- | --- |
| SharpGLTF.Core / Toolkit | 1.0.6 | MIT; repository revision 5153478a209ca2e276d8092f7166ff9d7ae4974f |
| Microsoft.CodeAnalysis.CSharp | 5.0.0 | MIT; repository revision 6c4a46a31302167b425d5e0a31ea83c9a9aa1d09 |
| Microsoft.WindowsAppSDK | 2.4.0 | Package-provided license.txt; file hash recorded |
| Microsoft.Windows.SDK.BuildTools | 10.0.26100.4654 | Legacy Windows SDK license URL; additional review required |

The shared repository's 0BSD declaration applies to its original authored code
and owned adaptations explicitly recorded in [the ownership ledger](owned-source-licensing.md).
The reviewed `Media/Images/PixelBuffers.cs` adaptation is now under 0BSD;
its copied AWT/NMT MIT notices have been removed while source provenance remains.
The separately reviewed owned `Core/Inspection` adaptations on Shared main also
use 0BSD; that reviewed Core checkpoint declared that expression and retained their
provenance notice while removing only its copied Bethesda MIT license. Candidate
branches and consumer pins require explicit adoption of scoped licensing changes.
The merged media work also retains the separate ownership reviews for the seven
portable table/sorting adaptations and two original-export helpers. All three
scoped provenance notices remain distributed. The ownership ledger records the
exact scopes and preserved implementation hashes, including main's later 0BSD
gallery and style reviews. Historical MIT package evidence remains tied to its
original checkpoints; current package expressions must also account for imported
code such as the separately licensed [quadratic matrix sampler](../src/Slfx77.Multitool.Core/Models/NOTICE.md).
Dependency licenses and genuine imported-code notices retain their own terms.
Other extracted scopes and application roots still require their recorded
ownership/distribution reviews before changing their existing terms. An absence
of package dependencies alone does not establish source ownership.

## Exact Windows binary-package checks

The historically captured `Microsoft.Graphics.Win2D` 1.4.0 package declares the legacy
EULA URL. Its restored nuspec and `Win2d.githash.txt` match the hashes in the
[existing source check](validation/win2d-source-license-scope-20261022.json).
Neither the restored package nor its cached NuGet archive contains a standalone
license or notice file. The publisher's MIT source license remains positive evidence for
that source scope; it does not replace the unresolved exact binary declaration.

`Microsoft.WindowsAppSDK` 2.4.0 contains two separate distribution-relevant
texts. Its nuspec and license hashes still match the
[local classification](validation/dependency-license-local-classification-20261021.json):

| Exact package file | Bytes | SHA-256 |
| --- | --- | --- |
| `license.txt` | 12637 | `5b11e6347756e40fe0274bc08c97f89201b94f0d50181a09a00f1f4740840501` |
| `NOTICE.txt` | 340893 | `572b43d41dea717dae7dc5de69acb20a74df025e8f5a3c0aa6f7bca02615e23c` |

The agreement's section 3(a)(i) identifies files placed with the application by
the Windows App SDK NuGet package as distributable, for both framework-dependent
and self-contained deployments. Section 3(b) also imposes primary-functionality,
downstream protective-terms and indemnity conditions; section 4(c) prohibits
removing or modifying supplier notices. The separate `NOTICE.txt` contains
third-party texts with their own notice conditions. A root 0BSD declaration or
a successful publish does not establish those conditions have been satisfied.

The four applications' existing `LICENSES/nuget` trees contain byte-identical
copies of those two App SDK files and the runtime package
`Microsoft.Windows.AI.MachineLearning` 2.1.74's `license.txt` and
`ThirdPartyNotices.txt`, with existing output/publish copy items. The runtime
license has SHA-256
`66395f8cb219087fae2bd025010bd9076b736c14f03b48f20295471c0c376814`;
its notices have SHA-256
`fb0af774b4d7cffc5b9d046f2aaeade2f37df2f80abf8033c95dfffcc77a8866`.
The separate `Microsoft.WindowsAppSDK.ML` 2.1.74 package has identical
third-party notices but a distinct license text; the runtime license is not a
substitute for that package's terms.

The preserved notices identify Eigen under MPL 2.0 and include Microsoft's
source-request instructions: `https://3rdpartysource.microsoft.com` in the App
SDK notice (`http://3rdpartysource.microsoft.com` in the ML notice), or a US $5
check or money order sent with the requested product/component/version details
to Source Code Compliance Team, Microsoft Corporation, One Microsoft Way,
Redmond, WA 98052, USA. This records the upstream instructions already delivered
with the notice texts; it does not verify that the corresponding covered source
can be obtained for the actual shipped components. MPL 2.0 section 3.2 requires
source availability and recipient instructions for covered executable forms;
it does not require a duplicate source archive beside every application.

The remaining release check is to identify the actual Microsoft and incorporated
third-party files delivered in each final published candidate, match them to the
package payloads, verify delivery of their applicable notices and source-access
instructions, establish corresponding covered-source access where required, and
record the downstream terms disposition. The package-wide notice text does not
establish that every component named in it ships in an application; the existing
notice copies alone do not close final-output or source-access acceptance. The
SDK BuildTools 10.0.26100.4654 package still supplies only its
legacy license URL and no packaged license or REDIST list. Its build-only use
does not establish that any particular tool is redistributed. File eligibility
must be checked if such a tool enters a release. No package term, application
license, version, final-artifact finding or pending Sonar decision changes here.

### October 25 actual Windows payload identification

The BMT `04c6176b` shell-localization publication (executable SHA-256
`5c3199d4ed7b5d5d139a49466c77d4dddf390064ed27bfdc733fde38de4c5f40`)
was launched successfully. Its actual single-file extraction contains 320 files
that match the contents of the current Microsoft package cache byte-for-byte:
WindowsAppSDK Foundation 2.3.9, WinUI 2.3.6, AI/Search 2.4.4,
InteractiveExperiences 2.1.6, DWrite 2.1.0, Widgets 2.0.5,
Windows.AI.MachineLearning 2.1.74 and WebView2 1.0.3967.48. Some identical files
occur in more than one package; the recorded matches retain that ambiguity.
No file with the same package filename and size failed its byte comparison.
This is an actual output-to-package check, not a claim that the package's entire
notice inventory is incorporated. The named Microsoft notices were already
verified in the publication. The existing local GUI receipt records individual
matches under `microsoftPayloadOriginReview`:
`TestOutput/deadline-platform-20261024/bmt-shell-localization-gui-20261025.json`.

Microsoft's source-request address currently redirects to its
[third-party source portal](https://opensource.microsoft.com/3pc/). The portal's
existence alone does not establish access to corresponding source for a particular
shipped component. Matching those covered-component versions to available source,
recipient directions and applicable downstream terms remains open. This check did
not change packages, licenses or public-distribution authorization.

The actual WebView2 Core, managed projection and x64 loader match version
1.0.3967.48 in BMT and 1.0.3719.77 in AWE, NMT and OTV. This does not imply that
the Chromium runtime itself is bundled. The exact package `LICENSE.txt` (1487
bytes, SHA-256 `0af8f1b807512aae39c2ac1aa4d0cae65cabecb6fd554b8439a5162a0d6eca55`)
and `NOTICE.txt` (3894 bytes, SHA-256
`106423785c5b7eba0a8e61d1837f2132e9c828e20ad530f565d981c1df60dd90`) are identical
between those two versions. AWE already delivered both. The missing NMT and OTV
copies have now been added under each application's versioned `LICENSES/nuget`
tree, which its existing publish rules include. Their current published folders
also received the two texts as an explicit notice-only supplement; no compiled
binary or prior qualification receipt changed. BMT's corresponding source copies
are included in its current integration candidate. The supplemental receipt is
`TestOutput/deadline-platform-20261024/nmt-otv-webview2-notice-supplement-20261025.json`.

The remaining Microsoft covered-source question has been narrowed to an actual
Windows ML payload: `onnxruntime.dll`, file/product version
`1.24.20260504.1.7444c45`, SHA-256
`3cffeff2d7c25b247a814212baab70eb1f37d727335d4c813ed73785df80a794`.
Microsoft's [published version mapping](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/onnx-versions)
identifies Windows ML 2.1.74 as ONNX Runtime 1.24.6, commit
`800ac32bc82d562c611d641b1112a8aa9f90c4f9`. Its
[dependency declaration](https://github.com/microsoft/onnxruntime/blob/800ac32bc82d562c611d641b1112a8aa9f90c4f9/cmake/deps.txt)
pins Eigen `1d8b82b0740839c0de7f1242a3585e3390ff5f33`. Its
[Eigen integration](https://github.com/microsoft/onnxruntime/blob/800ac32bc82d562c611d641b1112a8aa9f90c4f9/cmake/external/eigen.cmake)
also identifies two published patches in `cmake/patches/eigen/` at that commit.
The declared 4075744-byte Eigen source archive was retrieved and verified against
the declared SHA-1 `05b19b49e6fbb91246be711d801160528c135e34`; its SHA-256 is
`6a60d76351f97132669daeeb721d6bf14b008101883ad2d687a3201c5c461eb0`, and it contains
`Eigen/Core` and `COPYING.MPL2`. The archive was inspected in memory rather than
duplicated in each checkout. This establishes access to the supplier-declared
source, not reproduction of the Microsoft binary. The DLL's version-resource
suffix differs from the published source mapping and is retained explicitly;
it is not silently substituted for Microsoft's release declaration.

The recipient source directions are now delivered in NMT and OTV at
`LICENSES/nuget/microsoft.windows.ai.machinelearning/2.1.74/SOURCE.md`, including
both patches and their application order, archive hashes, MPL source rights and
the original Microsoft source-request fallback. Their actual published DLLs match
the package bytes above. NMT checkpoint `2621fb30` and OTV `8d8bcb6` include the
directions; the corresponding publication folders received the same text-only
supplement. AWE checkpoint `d78498cc` and BMT `b7382f64` also include these
directions. Their selected AWE recovery R2 and BMT CLI R3 publications contain
byte-exact copies of `SOURCE.md`, `license.txt` and `ThirdPartyNotices.txt`.
Applicable downstream Microsoft terms remain unresolved. These are open release
obligations, not reasons to repeat already-passed application builds.

## External development tools

These tools are separate from the NuGet inventory and application distributions.

| Tool | Exact version / source revision | Recorded declaration and distribution status |
| --- | --- | --- |
| Khronos glTF Validator | `2.0.0-dev.3.10` / `bcd52cc4ba5f333b2999a58f67cc05ddf28b4fb1` | Apache-2.0 validator with separately licensed embedded runtime components. The pin records incomplete BoringSSL/zlib notices; payload redistribution remains on hold pending notice review. Optional local validation uses a verified per-user cache, outside checkouts and publish outputs. |

The [tool pin and provenance](../tools/vendor/gltf-validator/README.md) record
platform archive/member hashes and the outstanding notice review. Shared tracks
the pin, restoration/lookup tooling and report integration, not the executable.
The [integration notice](../src/Slfx77.Multitool.Media/Validation/NOTICE.md)
records 0BSD for original integration code; it does not relicense the validator.

## Build-time shader compiler (RC2), December 14

`Microsoft.Direct3D.DXC` 1.9.2609.5 compiles shader model 6 entries inside
Shared's shader pack tool (`tools/Slfx77.Multitool.ShaderPackTool`) and its
compile tests. Its native `dxcompiler.dll` and validator `dxil.dll` are copied
only beside that tool and the Direct3D12 test project. No application
references the package and no publish output contains its files; applications
receive compiled bytecode in their packs.

| Package license file | SHA-256 | Identification |
| --- | --- | --- |
| `LICENSE-LLVM.txt` (the nuspec's license file) | `729615317e28dd03907e46f0fc3b5e88f7853cee61d1a1471d2749335516b46f` | LLVM Release License |
| `LICENCE-MIT.txt` | `903df5512f7d02609fed0c780a9b704f5a3eeb6e4d84ebe42a29845c81899a3c` | MIT, Microsoft Corporation |
| `LICENSE-MS.txt` | `734f72f239fe7b07b4c7203f294c1a7ce27095687278bab7e56d630d7c672963` | Microsoft Software License Terms, DirectX Shader Compiler |

Use on the build machine needs no notice in a delivery. Shipping either library
with an application would need these terms reviewed first, the Microsoft terms
in particular.

## Shipped Direct3D 12 runtime, December 22

Every drawing application ships Microsoft's redistributable Direct3D 12 runtime
from `Microsoft.Direct3D.D3D12` 1.621.0, because shader model 6.6 needs a newer
runtime than Windows 10 has. The owner approved the package on December 22.
`build/Multitool.Direct3D12Runtime.targets` publishes `D3D12Core.dll` with the
package's `LICENSE.txt` in the folder `D3D12` beside the executable. A build
output also holds the debug layer `d3d12SDKLayers.dll` for developers, which no
publish carries. The package's own list names both files as distributable. The
binaries are unmodified.

| Package file | SHA-256 | Identification |
| --- | --- | --- |
| `LICENSE.txt` (the nuspec's license file) | `c30b054818f141f016901bbb6260069bed3bdb0ee30bbad52f389258ec1a50af` | Microsoft Software License Terms, Microsoft DirectX |
| `distributable files.txt` | `18be111795af241547e17596a010cb7606aa8670d9a26096425ba46a0f76ef9e` | The files the terms allow to be distributed |
| `LICENSE-CODE.txt` | `903df5512f7d02609fed0c780a9b704f5a3eeb6e4d84ebe42a29845c81899a3c` | MIT, for the package's headers, which are not used |

The terms ask that an application's own terms protect the distributable code at
least as much as they do. The Windows App SDK's terms ask the same, so an
application's distribution notice covers both.
