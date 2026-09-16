# Current implementation work

Updated September 15, 2026. AWE is the active application; Neversoft, Bethesda
and Oregon Trail retain their pinned checkpoints. Codex has resumed the existing
six-milestone plan, including TB1–TB6, after reviewing Claude's handoff. The
[completion plan](docs/completion-program-2026-09-12.md),
[serial execution plan](docs/serial-application-migration.md) and
[application checklists](docs/application-migration-workflows.md) are Git-tracked.
One coordinating session owns implementation; supporting agents have separate
file assignments.

**Latest completed increment: authored specular color.** Shared `60772b5` contains
production change `61eef9e` and a test-fixture correction. AWE `d1d489d` adopts the
exact pin; its Windows payload is `14a53cc`, followed only by a nullable-index
assertion correction in tests. The normalized material, GLB import/export and
native rendering preserve linear RGB factors (including values above one), sRGB
color maps and independent strength, UV and sampler bindings. Lambert and unlit
profiles reject incompatible active color. Bethesda's engine-specific specular
policies remain separate adapters; AWE's intentionally unlit OMT/ASE/Granny
materials are not reinterpreted as PBR.

Changed files are Core `SceneMaterial`/`SceneValidation`, Media `GlbMaterialReader`/
`SceneGltfBuilder`, native `Scenes` shader, texture bindings/coordinates and GPU
layouts, focused tests and Gallery probes. GPU vertices occupy 120 bytes;
50 root constants plus 14 descriptor tables fit the existing 64-DWORD limit.
`SpecularCoreTests01` passes 58 checks at `61eef9e`; `SpecularMediaTests02` passes
74 and `SpecularNativeTests01` passes 46 at `60772b5`. Final AWE
`SpecularAweBuild03`/`SpecularAweTests03` pass at `d1d489d`: 26 existing warnings,
zero errors and eight checks. The initial Media run passed 72 and failed two new
JSON fixture constructors; the correction selects the reflection-free JSON-node
overload. The initial AWE run passed five and failed three checks that assumed a
single material; those checks now follow the selected primitive's material while
retaining the importer's default material. Both corrections leave production unchanged.

`SpecularGalleryBuild01` passes with five existing warnings and zero errors.
`SpecularColorPixels01` passes fourteen analytic GPU cases, including color/strength,
sRGB, values above one, metallic/ambient behavior and independent UV/samplers.
Readback fences complete, cleanup reaches zero graphics leases and exit is zero.
`SpecularGuiBuild01` passes at `14a53cc` / `60772b5` with 13 existing warnings and
zero errors. Actual `SpecularColorModelsGui03` and screenshot inspection pass:
the native triangle has a visible blue-violet highlight; selection, request and
camera remain through Settings, and shutdown leaves zero graphics leases and no
owner cleanup failures. The first two screenshots lack contrast because the
fixture's normal is perpendicular to the light and ambient shading quantizes to
the background. The third uses only a node rotation toward the light; geometry,
materials, image bytes and original fixture remain unchanged. This is synthetic
material and lifecycle evidence, not broader private-corpus parity.

**Next implementation:** continue AWE's native material and texture adapters using
Bethesda as the rendering reference. Authored DDS/compressed mips, game rendering
extensions, remaining operation adoption and broader migration/release gates remain
open. Other applications retain their existing pins; all six milestones and TB1–TB6
remain in scope.

**Previous increment: shared Scenes and Gen4 summaries.** AWE `892527e` pins
Shared `2c040e6`. Both `.Details.cs` files, XAML and code-behind now use the shared
native view through `SceneDetailsPresentation` and `Gen4DetailsPresentation`.
Summaries borrow each map's existing domain and have no invented primitive target.
Shared `DocumentSection` adds immutable plain text lines under the aggregate row
budget. Missing-art names remain raw; the first-24 limit, omitted background probe,
partial-read notes, collision groups, bounds and marker caveats are retained.
The existing map inspector and Gen4's colored legend remain native controls.

`MapSummaryCoreBuild01` and 22 focused Core checks pass. AWE `8a49f5b` passes
`MapSummaryAweBuild01` (52 existing/transitive warnings, zero errors) and 16
summary/map checks. The followup `892527e` removes only the unused `TabChrome`
fact builder; resource identifiers are unchanged. `MapSummaryGuiBuild01` passes
on that final source with 13 existing warnings and zero errors. Actual
`ScenesSummaryGui02` and `Gen4SummaryGui01` pass: picking, zoom and control identity
survive detail/export navigation, inspector collapse and live language changes;
source refresh clears old summaries and picks. Both screenshots were inspected:
the separate pick inspector, missing-art line and four colored collision labels
are readable. Both applications exit with code zero and fixture hashes are unchanged.
The initial `ScenesSummaryGui01` helper click failed before viewport layout settled;
the corrected helper waits for stable bounds without product changes. Scope is a
new 9 KB synthetic generation-3 missing-art scene and the existing external Gen4
sbhappy level; generation-2 branches have portable coverage only.

**Previous increment: shared Textures details.** AWE `c8db7ce` adopts the
existing shared view at pin `44751df`; this increment changes no Shared implementation. Changed
files are new `TexturesTab.Details.cs`, `TexturesTab.Export.cs`,
`TexturesTab.xaml`/`.xaml.cs`, new
`Core/Presentation/Textures/TextureDetailsPresentation.cs`, the application catalog
and focused tests. The local fact controls are removed. Existing decoding now
holds a source lease, checks that its snapshot remains current before publication,
and supplies source cancellation to the shared details view.
`TextureDetailsAweBuild01` passes with 26 existing warnings and zero errors;
all eleven `TextureDetailsAweTests01` adapter checks pass without skips.
`TextureDetailsGuiBuild01` passes with 13 existing warnings and zero errors.
Actual `TextureDetailsGui01` passes on the same checkpoint: all seven loose
alpha-TGA fields, pseudo-localized labels with invariant raw title/filename,
retained selection/image viewport/zoom/filter identities, and 100% zoom/filtering
state through Details/Export, inspector collapse and language navigation. Refresh
shows the shared Nothing selected state without the old selected occurrence.
Visual inspection confirms readable details and alpha preview without clipping.
The application exits with code zero, its owned process is gone and the fixture
hash is unchanged. Parsed OMT and synthetic palette facts have portable coverage;
this run makes no OMT GUI claim. The subsequent Scenes/Gen4 adoption is recorded
above. Broader native material fidelity and operations remain open.

**Previous increment: shared Audio details.** AWE `6d4e5cb` / Shared `44751df`
adopts bounded named `DocumentSection` groups through `AudioDetailsPresentation`,
retaining facts, loops, cues, credits, notes, raw metadata and occurrence identity.
`AudioDetailsCoreBuild01` and 19 Core checks pass. At `6d4e5cb`, final portable
`AudioDetailsAweBuild02` passes with 26 existing warnings and zero errors; all 25
focused checks pass. The GUI payload remains `cb99206`: `6d4e5cb` changes only a
test expectation array. `AudioDetailsGuiBuild01` passes with 13 existing warnings
and zero errors. Actual `AudioDetailsGui02` verifies localized sections, unchanged
raw metadata, named/unnamed cues, retained selection/control identities and playback
through Details/Export and inspector collapse; Settings stops/resets playback.
The native layout was visually inspected. Its helper receipt remains failed on an
incorrect expectation of zero rows after refresh; manual review of saved UIA data
confirms only the empty-state title remains, with no old properties or sections.
The application exits with code zero; its process and prepared files/directories are gone.

## Active checkouts

| Location | Current checkpoint | Latest component files |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `60772b5`, branch `work/video-batch-v1`; committed and clean | Specular color contracts, import/export, native rendering and focused checks |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `d1d489d`, branch `migration/foundation-integration-v1`, Shared pin `60772b5`; portable checks pass; GUI payload `14a53cc` passes build and scoped visual acceptance | Shared pin and `NativeGlbSpecularColorTests` |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application workflow/component ledgers |

The preceding Scenes/Gen4 increment passes 22 Core and 16 AWE checks, builds and
scoped actual interaction/visual acceptance. The preceding Textures increment
passes eleven adapter checks, both builds and scoped actual interaction.
The prior Audio details checks and
its helper limitation remain recorded above.
The bounded Audio increment at `058e209` / `30720e6` passes focused Shared/AWE
checks, both builds and scoped actual UIA/file-lifetime acceptance. This run does
not establish waveform pixel appearance or complete AWE migration.
The preceding mip-filtering batch is AWE `b9a4401` / Shared `39ffb34`.
Focused checks, the Gallery and final AWE builds and actual GPU mip/UV checks pass
at the source checkpoints below. Actual mipped Models interaction and scoped
visual inspection pass on the final AWE payload.
The preceding material-coordinate batch at `895b227` / `9ede5ed` passes
focused checks, both builds, GPU expectations and scoped actual Models visual
interaction. Continue the remaining AWE native-viewer fidelity and operation
checklist; the overall six-milestone goal remains active.
The preceding OMT metadata batch at `6c41fc1` / `9376195` passes ten
focused checks, both builds, exact built-CLI output comparison and scoped Models
interaction. The
preceding dialogue batch is AWE `59d7bfa` / Shared `9376195`: focused tests, the
Windows build, CLI export/refusal and Scripts lifecycle/visual checks pass.
Waking the idle display restored normal captures on the unchanged application
build. The previous selector-caption batch is AWE
`0ad2ed3` / Shared `90fbeca`.
Locked Windows Release build `NativeChoiceGuiBuild02` passes with 39 existing
warnings and zero errors. Actual Levels interaction `NativeChoiceLevelsGui07`
and inspection of both closed-selector screenshots pass. The preceding
map-inspector batch is AWE `7cd6d83` / Shared `99ec7ec`.
Twenty-six map detail, scene-plan and camera-focus checks pass at `0372418`;
subsequent changes are an embedded-empty-state guard and private collection type
cleanup. Final Windows Release build `MapDetailsGuiBuild02` passes at
`7cd6d83` / `99ec7ec` with 39 existing warnings, zero errors and no new diagnostic
in the changed files. Actual Levels interaction `MapDetailsLevelsGui03` passes. The preceding Models details batch at `d2282be` / `339bfeb` passes
14 Shared and 27 AWE checks, the Windows Release build and actual localized
native detail/lifecycle interaction.
The previous portrait correction
at `c361318` / `c333181` passes 28 Shared and seven AWE checks, the Windows build,
and both actual gallery/cached-pixel checks.
The previous `fc21418` / `90c7028` passes actual Cindy playback/lifecycle interaction
and native Jimmy/Cindy full-model posed captures.
The previous texture export interaction passed at `52e15df` / `9a59461`, and
selected/batch GLB export passed at `653d2e1` / `a4c7099`, preserving source selection,
camera, mode/search and Settings playback retirement within their recorded scope.
The earlier `3958872` idle attempt remains a recorded failed experiment: 24 checks
passed and one failed because its registered idle sources have no meshes. That
incorrect automatic binding is removed. Explicit separate-file binding is now
implemented. Automatic idle and face binding now exists for the two verified
Jimmy/Cindy registrations; its corrected portrait crop passes for those two registrations. Broader
actor/equipment adapters and proprietary Granny textures remain implementation
gaps. Existing degree-two RT interpolation
is not verified against the proprietary runtime.
Main does not yet
contain all implementation branch changes; use the listed checkout for current
source. Core, Media, WinUI and DevTools are projects within the tracked Shared
repository. Main's preexisting `LICENSE.BMT.txt` deletion remains untouched.
Routine full backups, new clones, worktrees and payload copies remain suspended.

**Completed increment: bounded selected audio and loop previews.** The registered AWE
operation streams exact loose/container/recovered sound occurrences into Shared
prepared files and parses metadata from those same bytes. Audio keeps the original
file across loop toggles; native playback, loop rendering and independent waveform
cursors retain their required ownership. Shared's producer enforces exact length,
cancellation and cleanup; file leases keep retired selections alive until readers
finish. AWE's loop writer uses one 64 KiB buffer and sequential output instead of
allocating an expanded RIFF. The existing byte-returning loop API remains for
compatibility; this increment targets the actual Audio preparation/playback path.

At Shared `30720e6`, `AudioBoundedCoreBuild01` passes and `AudioBoundedCoreTests01`
passes all 40 focused checks. The first AWE run at `cf80ce6` had 56 passes, six
new-fixture failures and three explicit skips: the sequential-output fake denied
the virtual `MemoryStream.Length` used by its own base writer. AWE `b2c94ac`
changes only two test files, correcting that fixture and asynchronous cancellation.
`AudioBoundedAweBuild02` passes with 26 existing warnings, zero errors and no
changed-file diagnostic; `AudioBoundedAweTests02` passes 62 checks with three
existing explicit skips. The first Windows build had 13 existing warnings and
two new unnecessary-null-annotation diagnostics. Removing only those annotations
at `058e209` gives final `AudioBoundedGuiBuild02`: 13 existing warnings, zero errors
and no new diagnostics. `AudioPreviewGui03` passes on that final payload: the
12-second mono original plays/seeks, the 306-second loop seeks to 153 seconds,
and loop toggles preserve the original 96,158-byte file's hash, length and timestamp.
Turning loops off retires the 2,448,044-byte derived file. Settings stops/resets
playback while retaining row/control instances; refresh retires old inputs and
loads a distinct seven-second stereo replacement. Exit is zero, with all three
observed prepared files and directories removed. GUI01/02 required helper-only
corrections for a collapsed group and full filename selection; production was
unchanged. This is UIA/file-lifetime evidence, not waveform pixel acceptance.
Continue remaining AWE details/localization, fidelity and operations; broader
media, platform and release gates remain open.

**Previous batch: mipmapped filtering.** Shared preserves all four authored glTF
mip minification modes independently of magnification. `RgbaMipChain` includes
odd edge area, averages sRGB RGB in linear light and keeps data/alpha linear.
Color/data uses of one image share the CPU base and retain distinct lower chains;
preflight and generation are bounded and cancellable, with native CPU/GPU budgets
enforced before allocation. `Automatic`, `Nearest` and `Linear` retain mip 0,
preserving AWE's atlas behavior. Native upload uses BMT's documented reference
while retaining Shared's queue/lifetime; the generator is independently written.
Provenance is updated without a new license. Authored DDS/compressed mip adapters,
colored specular and game extensions remain outside this increment.

Sixteen Core checks pass at `48ae646`; 82 Media and 39 native checks pass at
`b8f94d1`. The first Media run passed 73 of 82; nine new cases had an invalid PNG
CRC, corrected with encoder-produced fixtures. `MaterialMipPixels01` passes 18
GPU cases, including distinct fractional-LOD colors, and `MaterialMipUvRegression01`
passes all 19 previous UV cases. Both use the Gallery built at `b8f94d1`, with
seven warnings and zero errors; `39ffb34` changes only a private dictionary type
and a static row-copy helper to fix its two new warnings. Budget coverage rejects
339 bytes for a required 340 before GPU allocation. Final AWE
`MaterialMipGuiBuild01` passes at `b9a4401` / `39ffb34` with 39 existing warnings
and zero errors. `MaterialMipAweBuild01` passes with 26 existing warnings and zero
errors, and all five GLB preparation tests pass. `MaterialMipModelsGui01` passes
actual Models presentation, cached-thumbnail generation, List/Thumbnail/search
and camera retention, Settings stop/reset and return. The inspected window shows
the filtered surface and native controls from the existing Back view. Preferences
are restored, shutdown exits zero, graphics leases return to zero and owner
cleanup reports no failures. Authored source mip payloads, broader renderer
fidelity and release acceptance remain open.

**Previous batch: independent material texture coordinates.** Normalized scenes,
GLB import/export and native rendering preserve consecutive authored UV1 and
higher sets, with independent selections for all six material texture bindings.
Current files are `Core/Models/SceneTextureCoordinates.cs`, scene validation,
`Media/Models/Import/GlbGeometryReader.cs`, `GlbMaterialReader.cs`,
`SceneGltfBuilder.cs`, and Direct3D12 scene vertex/staging/pipeline/shader files,
plus focused tests and Gallery GPU fixtures. AWE now pins the committed batch.
Missing selected UVs are rejected, not synthesized; authored tangents are retained
without adding tangent generation. Native vertices increase from 72 to 112 bytes
in each pose bank, charged to the existing bounded budgets. BMT's reference has
one UV stream; this batch imports no BMT implementation or new license terms.

Twenty-five Core checks pass at `84b6694`; 63 Media and 39 native checks pass at
`9ede5ed`. The first Media run passed 56 of 63: seven new cases used an invalid
PNG CRC. Replacing that fixture with `PngExporter` output made all 63 pass.
`MaterialUvGalleryBuild01` passes with five existing warnings and zero errors.
Actual GPU `MaterialUvPixels01` passes all 19
capture expectations, including six left/selected/right comparisons and mixed
base-UV0/emissive-UV2 sampling; cleanup leaves zero leases and exits zero.
`MaterialUvGuiBuild01` passes at `895b227` / `9ede5ed` with 39 existing warnings,
zero errors and no changed-file diagnostic. `MaterialUvAweBuild01` passes with
26 existing warnings and zero errors; all five `NativeGlbPreparationTests` pass.
`MaterialUvModelsGui02` passes actual Models presentation, cached-thumbnail
creation, List/Thumbnail and visibility-only search retention, Settings
stop/reset and return. Mode/query preferences are restored, the process exits zero,
and graphics leases return to zero with no owner-cleanup failures. The inspected
window shows the mixed-UV surface and native controls. GUI01 passed interaction
but the default camera viewed the back of this one-sided triangle; GUI02 uses the
existing Back view to see its front, on the unchanged source and application.
This is scoped surface/consumer acceptance. Mip filtering remained open at that
checkpoint; the current batch above adds it. Broader game adapters, colored
specular, renderer fidelity and release gates remain open.

**Previous batch: OMT metadata streaming.** Models discovery and container
expansion now use the existing stream directory reader instead of reading the
whole archive. The `omt` CLI uses that same reader and an eight-byte version
header, retaining output ordering, duplicate entries, counts and error behavior.
The readers and game interpretation remain AWE adapters; Shared is unchanged.

At `6c41fc1` / `9376195`, `OmtMetadataAweTests01` passes all ten focused checks
without skips: five new CLI cases plus five existing stream/parser cases.
`OmtMetadataAweBuild01` passes with 26 existing warnings and zero errors;
`OmtMetadataGuiBuild01` passes with 13 existing warnings and zero errors. Neither
build reports a diagnostic in the changed files. The actual built `omt` CLI
matches the preceding `59d7bfa` executable's stdout and stderr byte for byte,
returning zero across all 100 retail Jimmy OMT files (`OmtMetadataCli01`):
2,155 shapes, 2,183 materials, 1,614 canvases and 875 waves. The single before/after
timing observation is not a benchmark. `OmtMetadataGui02` passes actual Models
interaction: `doors.omt` lists 15 shapes, expands and selects `door` / chunk 0,
preserving native viewport/camera/capture availability and inspector identity.
The inspected capture shows the textured blue door, four triangles and one
texture, with readable cards and controls. The process exits zero and the helper
restores preferences. GUI01 reached the same interaction gates but stopped on a
reserved PowerShell variable in the helper; only the helper was corrected.
This closes whole-archive buffering only for these metadata callers, not all
remaining model decoding or conversion paths. Broader renderer fidelity remains
open.

**Previous batch: bounded verified dialogue audio.** Discovery reuses a 64 KiB
hash buffer. GUI and CLI execute one registered operation through Shared's
existing staged writer, verifying original length/hash before publication.
Prepared previews own their files; exports survive result disposal. Scripts
uses independent waveform cursors over its snapshot and removes the 72-DIP
height restriction. Legacy `ReadAudio` remains available and materializes bytes,
but no production caller uses it.

Thirty-eight Shared checks pass at `97f6f4b`; 21 AWE checks pass at `41f9b3e` /
`9376195`, including the unchanged 99-table LCP resolution/hash checks and bounded
4 MiB voice-discovery allocation. Later changes only rename a test type and adapt
CLI asynchronous cleanup. Final `DialogueStreamGuiBuild01` passes at `59d7bfa` /
`9376195` with 13 existing warnings and zero errors. `DialogueStreamingGui01/02`
pass actual Scripts automation: exact voice match, reported mono waveform
readiness, paused half-seek, native clock advance, Settings stop/reset, retained
selection/preview identity and refresh retirement; both exit zero.
`DialogueStreamCli01` exports BM_Front row 1 with exit 0, clean JSON and the original
98,720 bytes/SHA-256. Repeating the command returns exit 1 with `exportedPath: null`
and an overwrite error, leaving the output bytes and timestamp unchanged.

`DialogueStreamingGui05` passes all scoped automation/lifecycle checks and exits
zero at the same `59d7bfa` / `9376195` payload. Inspected GUI04/05 captures show
Settings and Scripts rendering correctly, with the mono waveform, seek marker,
elapsed/total timestamp and rounded transport below it. The earlier black captures
were resolved by ordinary mouse input after 1,181 seconds of desktop inactivity
against a 300-second display timeout; no application rendering patch or system
setting change was needed. GUI04's remaining failure was an offscreen read-only
status lookup after native focus scrolled the details; the corrected helper still
requires visible owned controls for every input action. GUI05's
`visual-review.json` records the scoped closure. This does not retroactively
establish scene-renderer fidelity or complete broader dialogue/actor, TB4,
platform or release gates.

**Previous batch: shared native selector captions.** Shared
`ComboBoxCaption` and `LocalizationController.BindChoice` retain captions and
accessible names across language changes. Settings, scene/map and camera choices
use the helper; AWE's Levels story selector adopts the same binding. WinUI moves
selected content into its closed display, so the helper retains the original
label without reparenting it or changing selection.

At `0ad2ed3` / `90fbeca`, `NativeChoiceLevelsGui07` verifies localized choices,
retained selection identities, map property rows and scroll offset, camera/focus
continuity, stale-target clearing and shutdown. Both owned-window screenshots
were inspected: closed 2D/3D and Orbit captions visibly use pseudo-localization.
Exit is zero, graphics leases return to zero, and window owners report no failures.
The earlier GUI05 screenshot caught a real stale camera caption despite correct
accessible text; the correction closes that defect. Earlier helper failures were
accessibility-proxy/capture issues, not application failures. Original language is
restored. Continue the existing AWE Levels/domain/operation checklist; this does
not complete broader rendering, actor/TB4 or release acceptance.

**Previous batch: shared native map inspection details.** `MapInspectionPanel` now
mounts the existing virtualized `StructuredDetailsView` instead of building one
TextBlock per property. Its fixed 160-DIP card retains the selection title and
Back/Clear commands above independently expiring hit evidence and scrollable
properties. `MapPreviewControl` retains the only selection/history/source owner,
revokes inactive actions and disposes the borrowed details before source retirement.
The portable adapter keeps the exact occurrence/domain and copied raw values;
game providers and map geometry are unchanged. Same-target caption updates reuse
row containers and preserve native scroll/focus, with normal rebuilding on a
changed target, source or row topology. The actual language probe retained both
row identity and a 34-pixel scroll offset; its initial percentage-only assertion
was invalid because pseudo text changed content height. The corrected final run
passes scrolling, live localized properties, 2D/3D selection/focus/zoom continuity
and stale-target clearing after layer recomposition. Exit is zero; graphics leases
return to zero and window owners report no failures. Original language is restored.
The actual owned-window screenshot was inspected: the native plan map, highlight,
rounded inspector and scrollable localized properties are visible. This is an
untextured plan-map/inspector presentation check, not complete material/3D parity.
That screenshot also identified a closed 2D/3D caption that remained English;
the current selector batch addresses this defect. No broader map/rendering or
release gate is inferred.

**Previous batch: shared native model details and character labels.** AWE replaces
its manual Models fact/note controls with the existing `StructuredDetailsView`.
A portable adapter snapshots actual prepared facts, captured animation options and
source diagnostics into `StructuredDocument`; animation/collision controls remain
in the shared native workflow slot. Verified Granny actor rows use the shared
native-identifier fallback, with filenames and class/registration evidence retained
in metadata. No human character names or speaker/model associations are invented.
Shared thumbnail name expressions follow the current catalog without replacing
artwork or source identity. Model and container row types now have matching files.
The complete preparation/export paths and exact source ownership remain in place.
Actual `ModelDetailsCindyGui04`, repeated at the final checkpoint as
`ModelDetailsFinalGui01`, verifies source filename and selected animation,
the invariant `3CIN` title, live pseudo-localized field captions and the same
native details-list instance before/after the language change. Mode/search and
Settings navigation retain selection and camera; leaving the pane stops/resets
animation. Original language, view mode and query are restored. Exit is zero,
graphics leases return to zero and window owners report no failures. The first
three GUI attempts exposed helper targeting/API errors, corrected before the
passing run; no application failure was inferred from those attempts. This batch
does not complete broader actor/equipment work or full TB4 acceptance. The next
AWE work remains the existing native Levels/map/focus and remaining domain/operation
checklist; this inspector increment does not reopen the all-application survey.

**Previous batch: registered idle portraits.** Shared `c333181` measures indexed
posed regions in the camera orientation, retaining eight immutable corners and
complete world depth. AWE `c361318` uses verified Jimmy/Cindy idle registrations,
authored eye/lip anchors and the existing native producer and bounded persistent
cache. Long hair remains rendered but does not force a distant full-body crop;
framing uses the face/head and shoulders. The v6 recipe regenerates prior images.

The initial `5983de3` / `2f5cc34` attempt passed 23 Shared and 42 application
checks, Windows compilation and both actual gallery lifecycle checks. Its cached
pixels still showed undersized actors. Measurements identified world-box inflation
(280.81 versus 207.62 projected units for Jimmy, 312.58 versus 267.35 for Cindy)
and authored hair extents dominating the crop. No selected weight was below 0.01;
hair-specific source name/parent/scale checks found no binding defect. The correction
keeps every source vertex and skin influence. Regression checks require actual
selected pixels to reach the padded edge, preserve source pose data and retain
full hair/body depth. Temporary diagnostic code has been removed.

The corrected portable runs pass with 41 existing Shared-build warnings and 52
existing AWE-build warnings, zero errors and no new portrait diagnostics. The Windows
Release build passes with 13 existing warnings and zero errors. Actual Models runs
`GrannyPortraitCropCindyGui01` and `GrannyPortraitCropJimmyGui01` generate new v6
96x96 cached images without an explicit animation option. Both images were inspected:
faces and upper bodies are readable, with long hair cropped at the tile edge.
Mode/search and Settings navigation preserve source selection and camera; shutdown
returns exit zero, releases all graphics leases and reports no window-owner failures.
Original view modes and queries are restored. This closes the two-fixture crop
correction, not all actor appearance/label or TB4 requirements. Small receipts remain under
`TestOutput/archive-waveform-20260914/GrannyPortrait*`; no broader actor, proprietary
runtime interpolation or release gate is claimed complete.

**Previous batch: explicit Granny 1 animation and shared normal preparation.**
AWE `c06fe88` lets Models, the Granny CLI and native capture select a same-generation
external `.grn` clip. Authored bone names and parent relationships join independently
validated file-local identities. Model geometry, skin influences, inverse binds,
hierarchy and provenance remain; mapped tracks retain absolute source controls,
and unmatched target bones retain their model rest transforms. Duplicate names,
invalid/cyclic references and incompatible matched parent relationships fail
explicitly. The existing shared evaluator and native presenter execute playback.
No automatic idle discovery or new application playback clock is introduced.

The first focused run at `d331e5f` passed 119 of 121 checks; both failures were
Cindy native-admission checks caused by one zero source normal. Shared `90c7028`
reconstructs missing directions from area-weighted incident triangles without
welding render vertices or changing valid normals. Invalid/unresolved geometry and
cancellation leave the caller's vertices unchanged; Core validation remains strict.
AWE `cb478e2` adopts it on the owned normalized snapshot. All 21 new Shared geometry
tests and 36 affected application binding, corpus and adapter checks pass, with no
skips. Both actor pairs preserve source controls and pass repeatable shared seeking
and broad skin-deformation checks. The first Windows build passed with one new
metadata warning; GUI-only `fc21418` removes it. The final Windows Release build
passes with 13 existing warnings, zero errors and no new diagnostics in this batch.
`GrannyExternalCindyGui01` runs the actual Models view with the explicit idle clip:
List/Thumbnail/search retain selection and camera, playback advances, Settings
stops/resets it, and returning retains the model. Exit is zero, graphics leases
are zero, window-owner cleanup has no failures, and original mode/query are restored.
`GrannyExternalNativeCapture01` uses the actual native capture CLI for Jimmy and
Cindy at 1.6708335 seconds. Both 640×400 images were inspected and show textured,
posed actors. They establish native pose rendering at that time, not proprietary
interpolation parity or the required head-and-shoulders portrait framing. Browser
thumbnails still use the full-model rest fallback. Small receipts use the existing
`GrannyExternal*` and `GrannyNormals*` directories under
`TestOutput/archive-waveform-20260914`.

**Previous batch: shared model texture export jobs.** Shared `9a59461` publishes
prepared PNG bytes through its existing staged stream writer without re-encoding.
AWE `4c2af49` routes Models and Granny CLI texture exports through one registered
operation. The GUI uses the same progress/cancellation owner as GLB exports,
retains successful outputs and reports individual texture failures. Prepared
bytes and source-relative names are captured before the picker. CLI GR2 source
ordinals, compact GR1/GUI ordinals, skipped counts and per-source failure scope
remain unchanged. Five focused Shared PNG checks and 26 AWE operation/CLI checks
pass at `9a59461` / `4c2af49`. Test-only allocation cleanup `52e15df` removes the
new analyzer warning and passes its four affected tests. The final Windows Release
build has 13 existing warnings, zero errors and no new export diagnostics.
`ModelTexturesGui01` uses the actual Models folder picker and writes
`trashcan_model/1-barreloNuts.png` (256×256, 75,905 bytes) from the existing GR2
fixture. Selection/camera, mode/search and Settings stop/reset pass. Exit is zero,
graphics leases are zero and window-owner cleanup has no failures; the original
mode/query are restored. This validates texture publication and native interaction,
not a new rendered-pixel or actor-fidelity pass. Small receipts remain in the
existing `TestOutput/archive-waveform-20260914/ModelTextures*` directories.

**Previous batch: shared model export jobs and a Granny 1 identity correction.**
GUI selected/batch GLB exports and existing ASE/Granny/mesh CLI commands now invoke
one registered operation and Shared's atomic GLB publisher. The GUI
uses the existing shared job presenter for progress, cancellation and retirement;
captured input, Viewer/Interchange behavior and individual batch failures remain.
Private resolver caches belong to each serialized batch rather than the preview
or each separate item. Prepared inputs and source leases survive accepted exports.
The Granny 1 `0C02` table now links bones to track object IDs and authored metadata;
self-contained playback uses those references. Absent tables retain the existing
compatibility assignment; malformed present tables fail explicitly. The real
Jimmy/Cindy registrations identify separate clips, not self-contained portraits.

Thirteen Shared exporter tests pass at `a4c7099`. Sixty focused AWE checks pass at
`720cb96`, including real Granny corpus/deformation, malformed identity tables,
partial export failures and cancellation. Warning cleanup `4e0014e` passes its
19 affected tests. The 19 existing mesh/Granny CLI regressions also pass against
that unchanged portable payload. The final GUI-only cancellation clarification
`653d2e1` builds with 13 existing warnings, zero errors and no new export warnings.
`ModelExportsGui04` exercises both real folder pickers and writes two byte-exact
2,168-byte GLBs. Selection/camera, search/modes and Settings stop/reset pass; exit
is zero, graphics leases are zero and window-owner cleanup has no failures.
Original mode/query are restored. Earlier helper runs recorded initial-layout
timing and native-picker automation failures; no application assertion was
relaxed. This is operation/lifecycle evidence, not new window-pixel or actor
fidelity acceptance. Small receipts remain under the existing
`TestOutput/archive-waveform-20260914/ModelExports*` directories.

**Next implementation:** continue AWE's remaining domain and portrait adapters,
using explicit Granny binding where the actor's idle and appearance are verified.
Broader idle selection, equipment bindings, TB4, missing codecs/material
fidelity and the wider application gates
remain open; Neversoft, Bethesda and Oregon Trail have not advanced their pins.

**Previous batch: explicit source warnings in native previews and cached thumbnails.**
Shared `bd40618` adds immutable localized scene diagnostics and a retained native
InfoBar, bound and cleared by the existing presenter/source lifetime. Common
thumbnail results retain bounded diagnostic expressions with the image; the
existing cache accounts for their storage, and recycled tiles release them.
Language changes update tooltip/accessibility metadata without replacing artwork.
Existing image-only producers keep their decoder API and pixel-byte charge.
AWE `aaeec55` reports each unresolved Granny texture once by reflected address,
preserves warnings through normalized scene and level assembly, and supplies them
after native thumbnail preparation even when the disk image already exists.
Usable geometry and animation remain admitted; unavailable texture decoding is
explicitly unfinished, and no interface portrait is substituted for a material.

The 15 shared and 19 application tests pass at those exact commits. The corpus
Biologist assertion is still explicitly skipped by the portable test profile.
Shared `818743e` corrects an existing synchronous ValueTask wait in the touched
loader; AWE `639a893` pins it. The final Windows Release build passes at this
pair with 40 warnings, zero errors and no diagnostics in the new warning code;
its broader dependency rebuild is not comparable to the preceding 15-warning
incremental build. No portable implementation changed after the focused tests.
`SceneDiagnosticsGrannyGui01` opens the existing external Biologist model and
confirms the native warning identifies Encoding 3, subformat 4. The already
existing 96×96 disk entry remains usable and its accessible thumbnail metadata
includes the same warning. Mode/search preserve selection and camera; Settings
stops/resets playback, returning retains the scene, and shutdown exits zero with
no window-owner cleanup failures. Original mode/query are restored. This is
native interaction/accessibility evidence, not a new window-pixel capture or
texture-fidelity pass. Small receipts remain under the existing
`TestOutput/archive-waveform-20260914/SceneDiagnostics*` directories. The previous
cache and geometry receipts remain historical evidence at their recorded commits.

**Previous batch: exact companion reads and corrected ASE registration extraction.**
Shared `db6daf7` fingerprints an ordered, framed transcript of exact decoder input
bytes with bounded hashing and no retained payload copies. Its 25 focused checks
pass, including same-size/same-timestamp edits, encoding, cancellation and limits.
AWE `ecbcecb` uses this implementation throughout thumbnail model preparation,
ASE donor/texture and Granny model/animation/texture reads. Every preparation
re-resolves companions using private contexts before cache lookup. Exceeding the
identity bound falls back to bounded session caching. Existing whole-file parsers
remain; this is content identity and cancellation around reads, not a claim of
fully streaming decoding. AWE `46d6625` additionally restores the inspector's
installed texture lookup for independently opened models; `6984afa` clarifies
that selection without changing behavior.

Five application invalidation tests pass at `46d6625` / `db6daf7`, covering
primary/donor edits, newly available and replaced texture art, direct-source root
resolution and cancellation. The initial two failures were malformed synthetic
ASE line boundaries; `b1f918f` fixes the fixtures without weakening assertions.
The 36 unaffected decoder/CLI compatibility cases passed at `ecbcecb`; four corpus
sweeps remained explicitly skipped. Final Windows Release build at `6984afa` /
`db6daf7` passes with 14 warnings, zero errors and no new source-read diagnostics.
Actual Biologist GR2 interaction passes mode/search/selection/camera retention,
cached 96-pixel image display and Settings stop/reset. Original mode/query are
restored, exit is zero and window-owner cleanup has no failures. The identified
cache pixels were inspected. They preserve the inspector's white geometry: this
fixture's 256×256 proprietary Granny Encoding 3 texture is already unsupported,
as documented by `GrannyTextureLibraryTests`; its similarly named 96×105 interface
portrait is correctly excluded from material lookup. This is cache/geometry
evidence, not texture or idle-portrait acceptance. Receipts remain in the existing
`TestOutput/archive-waveform-20260914/SourceReads*` directories.

AWE `2a71aab` corrects a reversed argument association in the ASE registration
extractor. Three synthetic tests pass, and six Benny registrations match the
original executable, including `bennystop.ase` / `HISTOP` at `0x410638`. No generated
tables were replaced. The previous base-model choice and sequel class mappings
are heuristic; neither proves a game idle state. Benny's combined morph mesh has
no anatomical head node. Verified idle semantics and face-region bindings remain
real adapter work, rather than another shared framing API.

**Previous batch: shared native model thumbnails and AWE Models browsing.**
Shared `5cf5469` adds a reusable native thumbnail producer and portable orthographic
isometric portrait framing with explicit face/region inputs and complete actor
clipping. It reuses the existing capture owner and 512 MiB application cache;
callers without complete content identity can use bounded session caching.
Shared `5e770f7` clarifies the unbound model-pose fallback text.

AWE `07ad268` adopts the existing shared List/Thumbnail gallery and search in
Models, retaining the original selected model independently of visibility.
Game-specific preparation moves from the pane to `ModelPreviewBuilder`; thumbnail
decoding uses independent resolver contexts and drains source/native ownership.
Only self-contained GLB thumbnails currently persist, using a same-read source
hash. Other formats retain bounded session caching until companion manifests
exist. Images use the authored base/rest pose and full-model framing; verified
idle, face anchors, resolved equipment and actor labels remain TB4 work.
AWE `2db1718` fixes the two newly introduced cancellation diagnostics.

The 11 framing tests pass at Shared `5cf5469`; five AWE preparation tests pass at
`2db1718` / `5e770f7`, including unchanged raw GLB export bytes. The final Windows
Release build passes at that same commit/pin with 14 warnings, no errors and no
new thumbnail diagnostics. This incremental build's warning count does not replace
the wider dependency-build baseline. `ModelThumbnailsGui02` passes actual Models
List/Thumbnail switching, visible 96-pixel artwork, complete accessible metadata,
search hiding/restoration, exact preview request/camera retention and Settings
stop/reset. Original resolved view mode/query are restored, exit is zero and
window-owner cleanup reports no failures. The uniquely identified 96×96 cache
entry was decoded and visually inspected: a centered, fully framed isometric cube.
This is thumbnail pixel evidence, not window visual acceptance or an actor fixture.
The first helper run failed on an incorrect UI Automation API call, corrected
without an application change. Small receipts remain under
`TestOutput/archive-waveform-20260914/Portrait*` and `ModelThumbnails*`; no new
backup or payload copies were created.

**Previous batch: shared native level plan maps and 2D/3D focus.**
Shared `898808e` builds an untextured native plan map from the current posed scene,
retaining the original inspection domain and placement occurrences. Map picks
distinguish projected triangle hits from degenerate bounds fallbacks; they do not
claim texture-alpha or 3D occlusion fidelity. The optional map uses the shared
native presentation and existing selection/history ownership. Entering it stops
animation; camera exchange retains the eye/pivot offset, basis, lens, clipping
planes and signed height above the explicit map plane, without guessing terrain.
Stale domains, incompatible frames and unrepresentable moves leave state intact.

AWE `b613b05` adopts that implementation for native OMT/GAM Levels only, with an
explicit normalized scene X/Z plane and source-pair world identity. It pins Shared
`318c759`, which corrects the common skeleton root in a test fixture. All 27 focused
Core map/focus tests pass at that revision; these are portable geometry, identity,
camera and admission checks, not GUI acceptance. Shared `74f0627` subsequently
fixes the native map-control namespace; AWE `76a3146` pins that correction.

The corrected consumer Windows Release build, `MapFocusBuildGui02`, passes at
`76a3146` / `74f0627` with 41 warnings, no errors and no diagnostics in the changed
source. Both AWE coordinate tests pass at that same commit/pin. Actual Levels
interaction in `LevelsMapFocusGui02` and `04` passes switching, zoom retention,
keyboard pan, 3D camera height/basis/lens retention and map retirement on layer
recomposition. Run `04` also selects GROUND, confirms a repeated map-marker hit,
retains exact occurrence 106 through 2D/3D/2D and clears it on the new source
generation. The process exits with code zero, no remaining graphics leases and
no window cleanup failures. The earlier GLB window capture limitation remains
open; retained CLI/GPU pixels do not resolve it. Receipts remain under
`TestOutput/archive-waveform-20260914/MapFocus*` and `LevelsMapFocusGui*`.
The two earlier helper failures were automation-peer targeting and an invalid
expectation that geometric hit details survive inspector-driven resizing; both
were corrected without another application change. Actual pixels, broader
occlusion/history cases and other world adapters remain acceptance work.
Other consumers retain their pins. No new backups, payload copies or documents
were created for this batch.

**Previous batch: shared GLB import, native material rendering and AWE adoption.**
Shared imports complete scenes directly, retaining authored morph defaults,
animation, skins and default-scene identity. Native rendering adds an explicit
metallic-roughness material profile, packed lighting maps and emission while
retaining the existing Lambert path. AWE uses that shared scene for Models and
capture, preserving original GLB bytes for export and explicit unsupported-format
fallback. The shared checks pass 65 media, 82 Core and 57 native policy tests at
`7efdf3e`; 47 AWE compatibility checks pass at `039b61f` / `47d2a92`. The native
GPU pass at `47d2a92` preserves 52 frozen/addendum captures and passes 36 material
captures, including 13 new PBR cases. All 88 readbacks have completed-fence evidence;
native resources and the process close normally. AWE native CLI capture passes at
`e75ec6e` / `47d2a92`, including visual inspection of the framed PBR cube. The GLB
development route is implemented at `7c5610e`, with 43 passing parser checks.

Actual GUI interaction exposed a missing imported animation duration, which
disabled transport; this was not a layout or overflow problem. Shared `37553a0`
derives absent durations from channel endpoints and preserves explicit authored
intervals, including holds, shorter intervals and zero. All 23 focused importer/
admission tests pass. AWE `9797319` pins that fix and adds a two-second duration
assertion at its production preparation seam. Its three focused adapter tests
pass, and its Windows Release build passes with 15 warnings and no errors. The
additional reported warning is CA2012 in the unchanged `ThumbnailLoader` sync
bridge; it remains actionable quality work, not a new duration-fix diagnostic.

Actual AWE at `9797319` / `37553a0` passes initial default-scene selection, loop,
play, pause, seek to 0.75 seconds, and Settings navigation with stop/reset and
exact source/camera retention. The process exits normally. Window visual acceptance
is still open: WGC returns black XAML content in both Models and Settings, including
with normal visible launch and foregrounding. A two-second capture spanning pane
navigation returns only its initial native frame; twenty saved samples have one
timestamp and one pixel hash. This does not establish a renderer defect or correct
visible output. The older native CLI/GPU pixel evidence remains valid for its
recorded source; it does not replace this missing window evidence. Do not repeat
identical captures. Desktop/display state was requested from the owner to resolve
the environment question before another visual check.

Receipts are under `TestOutput/archive-waveform-20260914/Glb*`,
`NativePbrPixels02`, `NativeGlbCapture01` and `NativeGlbGui01`–`07`; GUI `04` onward
passes the automated interaction assertions, not visual acceptance. No source or
payload backups were made. AWE remains active; all other consumers retain their pins.

**Previous batch: shared native structured details and AWE Scripts adoption.**
Shared `782f833` and AWE `5c6b6cd` are committed; AWE pins that exact Shared
revision. Files are Shared `Core/Documents`, `WinUI/Documents`, common strings
and focused document tests; AWE `Core/Presentation/Scripts`, `ScriptsTab`, domain
strings and adapter tests. The shared native ListView virtualizes properties,
references and selectable text. AWE retains parsing, reference resolution,
JumpTo/Back and its existing native dialogue player in the common content slot.
The former local detail controls are removed. Exact catalog/occurrence identities
guard navigation; replacing the source clears old details. Live localization
updates existing rows without replacing their document or workflow content.

Ten shared contract tests and three AWE adapter tests pass. They cover copied
values, raw text versus localized labels, bounded documents, duplicate identities,
stale domains, door/self/ambiguous/missing/keyword/code-spawned references, incoming
links and exact table/line fields. Core was tested at Shared `253ebdb`; AWE at
`1ed3b7e` / `253ebdb`. The final changes fix a WinUI font namespace and reuse test
expectation arrays without changing assertions. Final Windows Release build at
`5c6b6cd` / `782f833` passes with 41 warnings and no errors; no new production
diagnostics appear in this batch.

Actual AWE at that final commit/pin passes outgoing-link navigation, Back,
properties, script/dialogue text and line fields, Settings navigation and a
pseudo-language roundtrip retaining control identities and selection. The native
dialogue slot correctly presents an unsupported binding for the synthetic row;
this is not a verified-audio playback test. Both retained screenshots were
inspected and the application exits normally. An initial helper assumed a nested
Scripts navigation item; Data directly hosts this sole destination. The corrected
helper passes without an application change. Receipts are under
`TestOutput/archive-waveform-20260914/Structured*` and `NativeStructured01/02`.
Only 315 bytes of synthetic source fixtures were added; no backups or payload
copies were created. Both implementation checkouts and the adopted submodule are
clean.

AWE remains the active application. Record/property trees, hex views, character
presentation and other consumer adoption remain open, along with large-document
GUI stress, broader keyboard/DPI/source-replacement and actual dialogue playback
checks for this control. Broader native GLB/PBR fidelity, 2D-to-3D focus and remaining rendering/
portrait work stay on the existing checklist; this batch does not finish AWE's
migration or release gates. The next implementation follows that retained native
workflow checklist. Other applications retain their pins.

**Previous batch: shared native 2D maps and AWE Scenes/Gen4 adoption.**
Implementation is in the existing `media-process-v1` Shared checkout and AWE's
`migration/foundation-integration-v1` checkout listed below. Shared `7edec01` and
AWE `dc37e2b` are committed; AWE pins that Shared revision. Current files are
`Core/Maps`, `WinUI/Maps`, the shared dependency/lock files and map tests; AWE changes
are `Core/Presentation/Maps`, Scenes/Gen4 panes and their adapter tests. This adds
native raster/vector presentation, Bethesda-style navigation, source-bound
inspection/history, explicit coordinates and retained view state. Existing AWE
compositors/exporters remain the game-specific adapters. Scene picking reports
bounds, without claiming alpha/occlusion fidelity. Gen4 reads original cell values
even beneath displayed object markers. AWE remains the only migrating application.

The scoped checks pass 21 portable map contract/navigation tests, six AWE adapter
tests and 11 pixel-conversion tests. The final AWE Windows Release build passes
with 41 warnings; new map diagnostics are resolved. Actual AWE `dc37e2b` / Shared
`7edec01` opens the synthetic two-layer room and an existing Nighty Nightmare level.
Both panes pass click inspection, wheel zoom, drag suppression, camera/selection
retention through Settings navigation, fit restoration and normal exit. Gen4 also
retains camera and cell selection through object-marker recomposition. The four
retained before/after captures were inspected. Both implementation checkouts and
the adopted submodule are clean.

Initial compilation exposed missing test imports and two WinUI type errors, now
corrected. Actual rendering then exposed unsupported straight-alpha bitmap upload.
The renderer now uses Shared's existing premultiplied BGRA conversion with bounded
cancellation, without another application conversion loop. One subsequent GUI
helper stopped after another window took foreground focus; a fresh bounded run
passed. Small receipts/captures are under `TestOutput/archive-waveform-20260914/`
`Maps*`, `MapScenesGui*` and `MapGen4Gui01`. Core tests were built at `acee5a3`, AWE
adapter tests at `626f2fc` / `369f528`, and pixel tests at final Shared `7edec01`;
later changes to their consumers do not constitute reruns of those earlier tests.

This completes the two raster-map consumer integrations for this batch. Richer
shared layer/vector fixtures, full keyboard/localization/DPI and source-replacement
GUI checks, exact scene alpha/occlusion picking, 2D-to-3D consumer focus and actor
portraits remain open. The next implementation follows AWE's retained native
workflow checklist; other applications remain pinned. Win2D 1.4.0 is pinned;
its binary EULA link no longer resolves to the terms, so distribution evidence is
explicitly incomplete in `WinUI/Maps/NOTICE.md`. No backups or corpus/payload copies
were created; the generated scene fixture occupies about 7 KB.

**Previous batch: reproducible native capture commands.**
Shared `827bd1f` and AWE `45fde23` are committed; AWE pins that exact Shared revision.
The native Save image dropdown adds **Copy capture command**, also bound to P when
the viewport has keyboard focus. Shared owns the source-independent camera basis,
projection, physical dimensions, lighting, wireframe, selected clip and separate
presentation clock, strict version-one JSON, native snapshot and controls. AWE
supplies its source/options recipe and executes `capture --view-state` through
the existing native renderer. Conflicting presentation options and web fallback
are rejected; ordinary capture defaults and source-selection options remain.
Copied text survives application shutdown. Inspector highlights remain specific
to live image saving and are excluded from reproducible commands.

The scoped check passes 26 Core state tests, 27 native request/pixel tests and 35
AWE parser/admission tests. Actual AWE at `45ef812` / Shared `78a978a` saves and copies
a paused, orthographic Front view of the animated ASE fixture at 0.75 seconds in
wireframe. Source/camera/sample state is retained, clipboard text survives closure,
and AWE exits normally. Comparing replay exposed a real alpha interpretation
difference: native presentation ignores alpha, while ordinary offscreen capture
unpremultiplies it. View-state replay now uses the existing opaque conversion;
ordinary transparent captures retain their behavior. CLI `1c871e0` / Shared
`e402cd5` reproduces all 553×439 RGBA pixels of that retained GUI frame exactly.
Final checkpoints add argument-guard, documentation and analyzer cleanup. Their
Windows Release build passes with 39 warnings; new capture diagnostics are resolved.
Final CLI `45fde23` / Shared `827bd1f` again reproduces the retained GUI frame with
zero differing pixels. Both implementation checkouts and the adopted submodule are
clean. Portable/Core/native build results and their exact source revisions remain
in the bounded `ViewState*` run receipts.

The first GUI helper returned before copied text was available. The second
completed copying and CLI capture but selected several installed Python paths;
comparison was then run independently on the existing images. These helper failures
remain distinct from application results. Small output is under
`TestOutput/archive-waveform-20260914/ViewState*`; no payload copies or backups
were created. This check exercises the copy menu; full keyboard/locale, richer
source-option fixtures, maps, portraits and release acceptance remain open.

Implementation is in the existing Shared checkout
`C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` (`work/video-batch-v1`):
`Core/Presentation/SceneCaptureState*`, native scene controls/presenter and capture
requests. AWE's checkout is
`C:/dev/Multitool-validation/20260912-integration/AweMultitool`
(`migration/foundation-integration-v1`): `CaptureCommand`, `NativeCapture`,
`NativeModelPresenter`, Models/Levels bindings and `NativeCaptureCommand`.
Next implementation remains AWE's remaining native workflows, maps and portraits
through the retained application checklist. Other consumers remain pinned.

**Previous batch: live native image capture and shared PNG processing.**

Shared `8464d6c` and AWE `9719531` are committed; AWE pins that exact Shared revision.
`NativeSceneView.CaptureFrame` reads the last successfully presented swap-chain
buffer through its existing device and fence. It retains camera, pose, wireframe,
selection and playback without another renderer or source acquisition. Admission
rejects hidden, inactive, stale or overlapping requests; readbacks remain owned
until native retirement, with a 256 MiB combined readback/pixel budget.

The shared preview header exposes **Save image** through the existing window
services and stock Windows save picker. Cancellation, navigation and source
replacement revoke pending saves; shutdown drains their work. Save confirmation
uses tooltip/accessibility text without resizing the viewport. Language changes
retain the session. Shared `PngExporter` replaces AWE's common image-writing
implementation; its existing seven APIs delegate, and native CLI capture uses
the same exporter. Successful encoding commits a temporary file to its destination;
cancellation/failure preserves an existing output. ImageSharp's existing Apache
terms accompany the built output, while the owned helper uses 0BSD.

Checks: nine pixel-conversion, four PNG and 18 AWE capture-command/dependency tests
pass. The cancellation test was corrected to exercise synchronous PNG header
writes. Portable and Windows Release builds pass; the final GUI build has 39
warnings, none in changed files. Actual AWE saves filled, wireframe and playing
553×439 images from the small animated ASE fixture. All three were inspected.
The final GUI run verifies unchanged paused source/camera/time, no file after
picker cancellation, continued playback, navigation stop/reset and normal exit.
The first helper run could not dismiss an inactive modal and terminated its own
process; another run closed normally without completing the picker check. The
final helper targets the exact owned popup and activates it before button input.
Small logs/images are under `TestOutput/archive-waveform-20260914/LiveCapture*`.
No corpus/payload copies or backup generations were created.

Current implementation files are in `.worktrees/media-process-v1`: native
`Direct3D12Surface.cs`, `Direct3D12Device.cs`, `Scenes/NativeSceneController.cs`,
`NativeSceneView.cs`, `NativeSceneRenderControls.cs`, `NativeScenePresenter.cs`,
the window workflow picker services, and `Media/Images/Png/PngExporter.cs`.
AWE adapters are `Core/BinaryIO/ImageWriter.cs` and `App/NativeCapture.cs` in
`C:/dev/Multitool-validation/20260912-integration/AweMultitool`.

Copied-camera commands are implemented in the batch above. Remaining native workflows,
maps/portraits and the retained application checklist continue. Richer corpus fidelity,
GPU failure injection and full release acceptance remain open. ImageSharp 3.1.12
still buffers compressed IDAT internally; removing duplicate wrapper buffers does
not establish fully bounded encoder memory.

**Previous batch: simultaneous native capture clips and AWE framing compatibility.**

Shared `9934e1f` and AWE `b9d811a` are committed; AWE pins that exact Shared revision.
The existing Core pose evaluator blends independently timed, weighted layers per
property, including quaternion rotation, full matrices and morphs. Skin influences,
copied layer identities and atomic publication remain intact. Scratch and layer
capacity are budgeted; static/empty workspace budgets remain unchanged. Media
publishes mixed positions and normals together, and native capture owns copied
layer requests. AWE supplies every clip with its own loop time. Conflicting
matrix/TRS ownership is rejected before execution, preserving fallback admission.

`CaptureSceneBounds` caches source-specific local boxes and loader morph envelopes,
retaining ASE unused vertices, legacy material grouping, posed skin bounds, sky
exclusion and sprite/hidden-flipbook inclusion. Shared owns sampling; AWE retains
its capture clock/framing policy.

Checks: 58 pose, 49 paired-sample/normal, 26 native capture and 26 AWE capture tests
pass. Portable and Windows Release builds pass; the GUI build has 13 warnings,
none in changed files. A generated 4,840-byte GR2 supplies two looping clips on
the existing biologist model. Native/web CLI captures at one/three seconds,
animated ASE and a textured OMT door all exit zero (eight runs). All images were
inspected. Above the web HUD, subject bounds differ by at most one pixel and
silhouette overlap is 98.0–99.4%; the native character changes 4,349 pixels between
sampled times. Logs/images are under `TestOutput/archive-waveform-20260914/`
`CaptureLayers*`; no corpus/payload copies or backup generations were created.

Subsequent live-view capture work is recorded above; remaining native viewer workflows continue.
Legacy GLB morph welding/degenerate-triangle framing differences, mixed matrix/TRS
ownership, richer fidelity, maps and portraits remain open. These captures do not
establish whole-corpus parity or retire all browser callers.

**Previous batch: shared native wireframe and AWE adoption.**
Shared `fd2b5d3` and AWE `a57e112` are committed; AWE pins that Shared revision.
`NativeSceneRenderControls` adds a retained, localized wireframe toggle to the
existing camera header. Scene appearance and camera changes retain fill mode;
cached native pipeline variants preserve existing material/depth behavior and
show back-facing edges. BMT's `NavMeshRenderer12` supplies the rasterization
reference and AWE's existing viewer supplies the all-mesh edge behavior.
The active code is in Shared's `work/video-batch-v1` checkout at
`.worktrees/media-process-v1/src/Slfx77.Multitool.WinUI.Direct3D12/Scenes/` and
AWE's `migration/foundation-integration-v1` checkout at
`C:/dev/Multitool-validation/20260912-integration/AweMultitool`.

Checks: 64 focused native tests and all 11 GPU cases pass (five wireframe,
six existing additive-material cases; 22 frames). AWE Release builds pass;
the final GUI build has 12 warnings, none in changed files.
The first GUI helper timed out because paused diagnostic events were buffered;
the final trace proved successful wireframe presentation. AWE now flushes bounded
diagnostic batches without changing renderer scheduling; all three trace tests
pass, including observation before disposal. Actual AWE Level1 interaction passes
paused fill changes with source/sample/camera retention, named camera commands,
animated fill changes, navigation with stopped/reset playback and retained fill,
source-refresh retirement, and normal exit. The wireframe screenshot was inspected.
The helper's second attempt needed to wait for the native camera flyout; the third
run completes all checks. Small logs/images are under `TestOutput/archive-waveform-20260914/`
`Wireframe*` and `AweNativeWireframe*`; no payload or corpus copies were made.

**Previous batch: native capture ownership and compatibility repairs.**
Shared `7202556` and AWE `cf685ed` are committed, with AWE pinned to that exact
Shared revision. `NativeSceneCapture` now retains native readers and the prepared
source through uncertain retirement and failed disposal, reusing Shared's staged
`RetiredResourceDisposal`. Disposal retries retain the worker until cleanup and
thread shutdown finish; source disposal is not repeated after a failed callback.
Capture requests can measure application-specific bounds and frame from rest.
AWE reuses Shared sky classification to include sprites and hidden flipbook frames
in capture bounds; explicit cameras retain rest-pose clipping. Capture-specific
admission keeps simultaneous clips on the existing backend until native mixing is
implemented. Native execution/cleanup/output failures end the command without a
second renderer, and native retirement finishes before PNG output is opened.

Checks: 25 Shared capture tests and 28 AWE capture tests pass; locked portable and
Windows Release builds pass. The GUI build has 13 warnings, none in changed files.
The built CLI captures doors.omt shape 2, animated jimmyscratch.grn at 0.15 seconds
and Level1 with icons at one second; all exit 0. The character and level images
were inspected. A destination occupied by a directory returns 1 without WebView
fallback. Small logs/images are under `TestOutput/archive-waveform-20260914/`
`CaptureRepair*`; no payload or corpus copies were made. The first policy build's
new diagnostics were addressed before the final tests and consumer build.

Continue AWE's native viewer gaps, using BMT's rendering implementations.
Full offscreen/live-view capture acceptance, maps, portraits and the
remaining original milestones stay open. These focused checks do not prove native
GPU failure injection, a D3D12 debug-layer pass or full renderer parity. Existing
browser callers remain until their supported workflows pass native parity.

The static architecture review is complete; maintain affected boundaries while
implementing. Bethesda remains the rendering reference and AWE the layout
reference. Shared may reuse code from any tool and serve future applications,
even when only one current consumer needs a component. Exact submodules remain
the default; optional package readiness follows AWE integration, with publication
separate. Routine checks and reporting are focused; no new review JSON, validation
documents, backup generations, clones, worktrees or payload copies are needed.

**Previous batch: native offscreen capture and the AWE `capture` CLI.**
Shared `af8e2c5` and AWE `5fa7300` are committed; AWE pins that exact Shared revision.
Sourcing: BMT's `GpuOffscreenSceneTarget12`/`NifHeadlessRenderer` offscreen flow; NMT has no
capture and OTV no 3D. Codex's uncommitted target/readback work was completed rather than
replaced. Shared adds public `NativeSceneCapture` and `NativeSceneCaptureRequest`: a dedicated
render thread with a reusable device renders a prepared scene into an owned target created as
B8G8R8A8_UNorm_SRgb (matching the scene RTV), proves fence completion, reads back and returns
straight-alpha RGBA. Requests carry size, an optional post-sampling camera policy, clip time with
authored-duration looping, budgets and background alpha (premultiplied clear, linear unpremultiply).
AWE `capture` renders admitted scenes natively. `--renderer auto` (default) falls back to the
web viewer with the admission or failure reason on stderr; `native`/`web` require one renderer.
`CaptureCameraPolicy` reproduces the web viewer's automatic framing, copied YXZ poses and clipping.
`HeadlessCapture`, `mesh-viewer.html` and their guard tests stay until the fallback retires.

Checks: 87 portable native tests, gallery and AWE portable builds, 44 focused AWE tests and the
Release GUI build (37 warnings, none in changed files) pass. `CaptureAweCli2` runs the built CLI
with both renderers on doors.omt shape 2, jimmyscratch.grn animated at 0.15 s, a copied pose and
Level1. All exit 0 and native captures match the web captures' composition, apart from the web
page's help overlay; requiring native for a .glb is rejected. `CaptureAweCli1` exposed a real
defect: sampling a clip before constructing the renderer broke the image/pose domain check; fixed
in `af8e2c5`. Not run: a D3D12 debug-layer pass (target and view formats now match by
construction), and the auto fallback, for which no current corpus input is inadmissible.
That checkpoint's next step was closing native admission gaps. The current batch
above first addresses ownership and compatibility findings from its source review.

**Previous batch: independent native animation and sprite timing.**
Shared `e20f47c` and AWE `12990f3` are committed; AWE pins that exact Shared
revision. The existing native clock now publishes clip-local position and
double-precision absolute presentation time together. Automatic clip loops keep
sprite phases continuous; pause/resume retains both, while explicit seek, stop
and source replacement reposition them. Pose/normal publication remains atomic
on cancellation or failure. Rendering, visibility and picking read the same
published presentation time; no application frame timer or extra buffer was added.

AWE native v9 preserves authored animation durations and each sprite group's
period, including mixed periods. A source with only flipbooks uses its longest
period for the seek bar; it does not claim a common cycle or reset shorter phases
on automatic wrapping. Existing CLI export routing is unchanged.
Focused tests pass: 27 clock/interval, 35 Core presentation, 15 paired Media sample
and 53 AWE admission cases. `PresentationAweGui1` builds this exact consumer in
Release with 13 warnings and zero errors. Actual `AweNativeIndependentTiming2`
passes Level1 timing and additive integration: its 33.333332-second clip presents
position 0.011702762 at absolute time 33.34503482353516, retains both clocks while
paused across a changed camera, resets both on explicit reverse seek, recomposes
at zero, stops/resets on navigation and retires the source on refresh. Both
compositions preserve the one source additive material; both source leases and
all graphics retire on normal close. The capture was inspected; its broad Front
view is not a close-up additive effect or full engine pixel-parity comparison.
The first attempt stopped on the helper's incorrect UI Automation method. The
second completed interaction but its checker incorrectly expected camera motion
to change a paused pose revision. Corrected checks use the same pose with the new
acknowledged camera. `timing-recheck-result.json` passes against that run's unchanged
trace without another app run; original failed receipts remain alongside it.

Current files: Core `ScenePoseEvaluator`, `ScenePoseWorkspace`, `ScenePoseState`,
`ScenePresentationWorkspace` and `SceneFlipbookFrame`; Media `SceneSampleEvaluator`;
native `ScenePlaybackClock`, `ScenePlaybackRenderer`, controller, snapshot and
presenter; AWE `ModelNeutralSceneAdapter` and `NativeModelPreviewAdmission`.
Logs are the `Presentation*` and `AweNativeIndependentTiming*` runs under
`TestOutput/archive-waveform-20260914`.
BMT remains the rendering/interaction reference. Other consumers stay pinned;
the remaining material, map, domain, media, quality and rollout work is unchanged.

**Previous batch: native additive materials.**
Shared `278e88b` and AWE `d253b09` are committed, with AWE pinned to that Shared
commit. BMT remains the rendering/camera/inspection reference and AWE the layout
reference. The shared renderer now draws additive effects after ordinary
transparency, with depth testing and no depth writes. Its explicit pipeline
follows BMT's approach while preserving AWE's actual SrcAlpha/One RGB and
One/One alpha addition; BMT's arbitrary NIF factors and maximum-alpha behavior
remain separate material requirements. Shared glTF export retains explicit
additive metadata with a documented BLEND fallback. AWE's existing CLI export
route and texture treatment are unchanged.

Focused checks pass: 7 Core alpha-mode cases, 45 native-policy cases, 66 shared
glTF cases and 49 AWE adapter/export cases (one explicit corpus case not run).
`NativeAdditivePixels1` passes six new production-renderer GPU cases across 12
frames on the RTX 4080, including source alpha, overlap without depth writes,
opaque occlusion and ordering after transparency; normal close retires resources.
`AdditiveAweGui1` builds this exact consumer in Release (13 warnings, zero errors).
The initial native and AWE test builds exposed a byte conversion and ambiguous
test image type; both are fixed in the recorded final commits.

Actual `AweNativeAdditive1` opens Jimmy's Level1 with editor icons enabled to
include its initially hidden hydrants. It finds one additive source material but
retains the existing viewer because the level's animation interval is not an
exact multiple of its flipbook period. It closes normally with graphics retired.
This is an explicit native-admission limitation, not a passed native level check.
The original viewer keeps one absolute time and loops each animation/effect
locally. The newer timing batch above removes this restriction while preserving
authored durations; the failed additive-only attempt remains historical evidence.

Current files: Core `SceneAlphaMode`; Media `SceneGltfBuilder`; native
`SceneDrawOrder`, `ScenePipelineResources` and shader constants; the gallery's
focused `SceneAdditiveProbeInputs`; AWE `ModelNeutralSceneAdapter`,
`NativeModelPreviewAdmission` and `NativeModelPresenter`. Timing follow-up starts
in `ScenePlaybackClock`, `ScenePlaybackRenderer` and `ScenePresentationWorkspace`.
Receipts are the `Additive*`, `NativeAdditivePixels1` and `AweNativeAdditive1`
directories under `TestOutput/archive-waveform-20260914`. No corpus/payload copies
or backup generations were made. Full renderer parity and all remaining original
milestones remain open.

**Completed batch: BMT selection display and shared inspection controls.**
Shared implementation `eb7701a` adds the orange twelve-edge overlay using BMT's
final depth-independent line policy. Bounds follow the current posed placement
and camera correction, exclude sky/inactive flipbook frames, and use actual world
bounds for singular transforms. The fixed GPU upload is included in the scene's
geometry budget. Picking can prioritize external objects over geometry enclosing
the camera while retaining exact triangle evidence and occurrence identities.
The shared panel owns presentation only: Back/Clear use the existing selection
controller, empty clicks retain selection, and language changes retain the view.
AWE `b60c04c` adopts that pin in both Models and Levels through its thin adapter.
The panel keeps a stable viewport size and puts hit details ahead of long source
paths, retaining complete text in accessible tooltips.

At the preceding runtime checkpoint `7e2937a` / `e7750d7`, all 81 focused Core
selection/picking tests and the Release GUI build pass. Actual `AweNativeSelection1`
cycles node 129 to 131, restores 129 through Back, retains it on empty click,
clears the visible outline and history, retains the Top camera across layer
recomposition, refreshes the source and exits with both leases/graphics retired.
Actual `AweAnimatedSelection1` picks Jimmy's node 58 and retains it during
0.075/0.225-second seeks, reverse seeking, playback and navigation reset; captured
outlines follow the deformed geometry. Both application runs exit normally.
Final AWE `b60c04c` / Shared `eb7701a` passes `SelectionAweGui2` (37 warnings,
zero errors), `AweNativeSelection2` and `AweAnimatedSelection2`. The latter also
checks that the paused hit's geometric evidence remains visible after the outline
redraw. Subsequent seeking expires that evidence while retaining the target and
updating its outline. Final captures were inspected. The 37 build warnings are
preexisting application/dependency findings; this batch introduces none in native
production code. Two test cancellation warnings were fixed after the 81-test run.

Active implementation files: Core `SceneSelectionGeometry`, `SceneSelectionBounds`,
`SceneSelectionBoundsAccumulator`, `SceneTriangleInspectionProvider` and request;
native `SceneSelectionOverlay`, `SceneRenderer`, pipeline/shader, playback/controller,
`NativeSceneInspectionControls`, presenter and preview; AWE `NativeModelPresenter`,
`ModelsTab` and `LevelsTab`. Implementation checkout locations are unchanged below.
Logs/captures are the `Selection*`, `AweNativeSelection*` and `AweAnimatedSelection*`
runs under `TestOutput/archive-waveform-20260914`. No corpus/payload backup was made.
Remaining work includes BMT material/visibility and terrain-occlusion rules,
source-navigation adapters and the other original milestones; this batch does not
establish complete BMT picking or renderer parity.

**Completed batch: native animated pickup sprites.**
Bethesda remains the rendering, camera, animation and inspection reference; AWE
remains the visual/layout reference. Shared `07bd3d3` adds typed flipbook frames,
visibility sampled from the existing native scene clock, matching visible-frame
picking and explicit glTF presentation metadata. Native draw submission omits
inactive frames without changing source identities or creating another timer.
AWE `d987171` adopts that exact pin and native v7, retaining authored periods and
admitting complete groups on the existing animation transport. Distinct periods
and incompatible authored clip intervals explicitly retain fallback.
Focused checks pass: 63 Core scene/presentation tests, 60 shared glTF tests,
160 native-policy tests, and 175 selected AWE tests (18 explicit cases not run).
The Release GUI builds with 12 warnings and zero errors. `AweNativeFlipbook2`
opens the existing Negatron `level1_a` scenario with six pickup groups (48 source
frame nodes), seeks/reseeks, plays/pauses, stops/resets on navigation and closes
normally with its source lease and all graphics released. Its native interval is
0.81920004 seconds, the Float32 representation used by the existing scene clock.
The initial run exposed 994 NaN vertex normals authored in this OMT fixture.
The adapter now uses valid authored polygon normals for those invalid corners,
preserves repair indices in shared primitive metadata and explicitly rejects
unrecoverable normals. Original bytes, valid corner normals and winding are
unchanged. The retained game-specific GLB writer does not yet copy this new repair
metadata; shared export does. Full sprite pixel/engine parity remains outstanding;
this run verifies actual native integration, controls and source/graphics lifetime.
The earlier `level1` fixture contains no pickup atoms.
Current files are Core `SceneFlipbookFrame`, `SceneNodePresentation`,
`ScenePresentationWorkspace`, animation validation and triangle inspection; Native
`SceneRenderer`, `SceneDrawOrder` and inspection/collision adapters; Media
`SceneGltfBuilder`; AWE `ModelNeutralSceneAdapter`, `NativeModelPreviewAdmission`,
`OmSceneBuilder`, `ModelPrimitive` and `LevelAssembler`.
Next implementation: remaining BMT rendering/visibility policies and richer
materials, with the other applications still on their existing pins.

**Completed batch: native sky and billboard presentation.**
Shared `a1f1100` adds typed node presentation, bounded camera-dependent transforms,
matching triangle inspection, and sky/billboard exclusions from presentation bounds
and walk surfaces. The native renderer adds a separate sky pass using BMT's depth
and orthographic-background policy while preserving AWE's authored sky shape and
billboard conventions. Shared glTF export retains explicit presentation metadata.
AWE runtime `9545c53` adopts that pin and enables native sky/billboard admission. Unsupported
flipbooks, affected skins, and unsupported billboard transforms retain fallback.
Focused checks pass: 174 Core scene, 52 shared glTF and 159 native-policy tests;
AWE passes 108 selected model/parity tests with eight explicit cases not run.
The Release GUI builds with 12 warnings and zero errors. `AweNativeSkyBillboard2`
renders Jimmy's Level1 with default sky/entities through the native backend,
preserves the exact Top camera across collision recomposition, picks geometry,
refreshes the source and closes with both source leases and all graphics retired.
The capture confirms populated textured world/sky presentation; it does not establish
complete engine visual parity. `AweNativeSkyBillboard1` stopped its pointer action
because a physical mouse button was held; no application code changed for the retry.
At that checkpoint, AWE `d672f77` only removed a constant-array allocation in the new test;
its diff check passes, and it awaits the next ordinary build. The rendering code
and Shared pin are unchanged from the verified application.
Current files: Core `SceneNodePresentation`, `ScenePresentationWorkspace`,
`SceneBillboardFacing`, bounds/surface/inspection queries; Native `SceneRenderer`,
`SceneDrawOrder`, `SceneSkyProjection`, pipeline and inspection/collision adapters;
Media `SceneGltfBuilder`; AWE neutral-scene adapter and native admission.
Flipbook playback is covered by the newer batch above. Remaining billboard/
deformation policies and richer BMT material behavior are still pending.
Earlier static-level checks remain scoped to their recorded commits below.

**Completed batch: Levels native adoption and recomposition.**
Shared `7d254e0` adds explicit camera snapshots so source cancellation cannot erase
the camera that a layer change must preserve. AWE `6c06d16` connects Levels to the
same shared presenter and layout, defers GLB output until fallback, reads OMT catalog
metadata through streams, and retains preparation/source tasks through shutdown.
Sky remains enabled by default; `--levels` diagnostics and capture `--no-sky` are
explicit options. Unsupported sky/billboard effects retain the existing preview.
AWE `5e8dcff` also drains pending work and both viewers after independent panel
cleanup failures. Its Release GUI build passes with 36 warnings and zero errors;
the portable implementation at `6c06d16` passes 755 tests (191 corpus skips).
Actual `AweNativeLevels4` passes textured static-world presentation, exact Top-camera
retention across collision-layer recomposition, triangle picking, navigation,
source refresh and normal source/graphics retirement. `AweLevelsFallback3` loads
228 legacy meshes with default sky/entities and passes navigation/retirement.
`AweLevelsGranny1` confirms existing native Jimmy animation and retirement with
both persistent presenters configured. These runs use `5e8dcff` / `7d254e0`.
Current AWE `f81cfd1` fixes only display-label encoding and comments found during
capture; it has a clean diff check and is not yet rebuilt. Rendering code is unchanged.
Current files: AWE `LevelsTab`, `MainWindow`, `LevelPreviewBuilder`,
`ViewerParityOptions`, `CaptureCommand`; Shared `NativeScenePresenter`,
`NativeSceneCameraState` and the thin AWE `NativeModelPresenter` adapter.
Next implementation: BMT-derived sky/billboard and richer material mechanisms,
with game interpretation retained in adapters. Full default Levels native parity,
BMT visibility/inspection parity and the other consumers remain unfinished.

**Previous completed batch: shared native presenter and AWE OMT models.**
Shared `a1aa1cb` owns the reusable `NativeScenePresenter`, `NativeScenePreview`,
observed source-lease retirement and inspection localization. AWE `c0f80d3` adopts
that exact pin; its former presenter is a thin format adapter. Models uses the
shared layout and now admits OMT shapes with their existing texture, winding and
collision rules. The diagnostic route requires an explicit `--shape-id` for OMT.
BMT remains the rendering/interaction reference; AWE remains the visual reference.

The portable build and 733 tests pass (191 unavailable corpus cases skipped).
The Release GUI build passes with 14 warnings and zero errors. At `c0f80d3`,
the actual OMT door presents its texture, accepts a posed-triangle inspection,
retains its source across navigation and releases it on normal close. Animated
Jimmy passes playback, seek/reseek, navigation stop/reset and graphics retirement.
The first two OMT automation attempts did not deliver a stationary inspection
click; the third uses a focused atomic pointer sequence and passes. Application
code is unchanged between these runs. AWE's current `eb1ebd9` only reuses constant
test expectations to remove three newly emitted analyzer warnings; its portable
rebuild passes with those warnings gone.
Current files: Shared `Scenes/NativeScenePresenter`, `NativeScenePreview`,
`NativeSceneCameraInput`, Core `Browsing/ObservedBrowserLease`; AWE
`NativeModelPresenter`, `ModelsTab`, `OmSceneBuilder`, `ModelNeutralSceneAdapter`,
`NativeModelPreviewAdmission` and `ViewerParityOptions`.
Levels source/task lifetime and shared native presenter adoption are covered by
the newer batch above. Sky, billboard, flipbook and richer lighting remain explicit capabilities
to implement before replacing their existing previews.

**Previous completed batch: deformed native material bases.**
Shared `1337518` now retains authored morph normal/tangent deltas and complete
skin-deformed tangents/bitangents in its existing sample owner. Native uploads
consume those same published vectors; shared glTF export retains authored direction
deltas. BMT's guarded tangent-space shader remains the rendering reference.

Core passes 746 tests (six skips), Media 432 (one platform skip), and native policy
157. The actual RTX 4080 run passes 52 retained captures plus 18 material captures,
including single/five-joint skinning, normal/tangent morphs and exact rendered-pixel
restoration after seeking. Normal shutdown releases all graphics ownership.
The first run found an invalid five-joint test hierarchy; its common-root repair
changes only the fixture. Runtime code tested at `5cb2a45` is unchanged by the
subsequent documentation/fixture commits. AWE `d68fc84` adopts Shared `1337518`;
its Release portable/GUI builds pass (46/19 warnings, zero errors), and its
721 portable tests pass (191 corpus skips). Actual native Jimmy playback, paused
seek/reseek, navigation reset and normal closure pass at that exact pin.

Current files: Core `SceneMorphTarget`/validation, Media `SceneNormal*` and
`SceneGltfBuilder`, Direct3D12 `SceneGeometryBuffers`, `SceneRenderer` and material
admission. Missing direction channels retain the established position-only morph
policy. Metallic/specular lighting, missing texture decoders and game-specific
skin-normal/DQS behavior remain separate unfinished capabilities.

**Previous completed batch: native Granny models and animation in AWE.**
AWE `cd3e8f1` / Shared `7e436d3` adds one common ASE/Granny scene adapter,
complete Granny 1 skin influences, native matrix timing, scale/shear tracks and
explicit clip selection in the existing native Models presenter. Independent files
retain prepared data without borrowing an unrelated Explore source. Both Granny
builders use Shared's structural affine inversion for reconstructed inverse binds.

The Release GUI builds and actually plays both representative Granny generations.
The portable AWE suite passes 721 tests (191 unavailable corpus cases skipped).
Paused seeks, deterministic reseeking, play/pause, navigation stop/reset and normal
graphics retirement pass. Jimmy renders textured; the Granny 2 sample still has no
decodable texture. This is scoped native geometry/playback integration, not complete
Granny engine or material parity. Higher-degree varying Granny 1 scale curves remain
unsupported; the scale-degree interpretation is documented as inferred.
Current implementation files: AWE `ModelNeutralSceneAdapter`,
`NativeModelPreviewAdmission`, `NativeModelPresenter`, `ModelsTab`, Granny builders
and `ViewerParityOptions`; Shared `Models/SceneAnimationValidation`,
`SceneMatrixCurve` and `SceneAffineTransform`.

**Previous completed batch: shared camera controls and Bethesda motion behavior.**
Shared's existing camera input now supports orbit/fly/walk, jump, framing and
projection/named-view commands. Core owns Bethesda-derived portable motion and
bounded posed-surface queries. AWE Models uses the same native input/animation
owners and supplies its actual geometric ground/ceiling policy. Groundless space
is not replaced by a fake floor; authored wall collision remains adapter-owned.
The AWE model viewer also restores its established front-facing frame direction.

Release builds and portable tests pass. Actual AWE projection, exact Top,
isometric, Frame, keyboard Fly/Walk/jump and animation continuity now work.
The desktop check found and fixed a missing keyboard-focusable viewport peer.
Navigating away stops held movement; returning retains the camera without
restarting the held key. The same scene/source ownership retires normally.
Active files are Core `Presentation/Camera*`, `Inspection/SceneSurfaceQuery.cs`,
WinUI.Direct3D12 `Scenes/NativeSceneCamera*`, the native collision provider,
WinUI `Rendering/NativeViewport*`, and AWE's native Models presenter/XAML.

**Previous completed batch: AWE native ASE animation.**
AWE now sends representable unlit ASE morph scenes directly to Shared's native
viewer and retained animation controls. Clip selection, play/pause/stop, seeking,
looping and rest pose use the existing shared scene session. The adapter retains
absolute per-mesh timing, supplies an explicit playback interval and preserves
source order for coincident frame timestamps. Navigation stops and resets playback.

**Previous completed batch: Bethesda-derived native materials and AWE alpha rendering.**
Bethesda is the reference for rendering behavior, cameras, animation and inspection.
AWE remains the visual reference for the shared WinUI shell. Shared now uses BMT's
guarded tangent-space normal calculation, including authored handedness, bump scale,
back-face handling and degenerate-basis fallback. Normal and occlusion maps use
linear views; base color uses sRGB. A reused image is decoded/uploaded once.

The native vertex path retains authored rigid tangent/bitangent transforms from
the exact sampled pose. At that checkpoint, normal maps without authored tangents, skinned/morphed
normal maps, metallic/roughness and specular lighting had explicit admission limits.
The latest batch above closes the authored deformed-basis limit. Bethesda's engine-specific effects remain adapters and pending extraction.
This increment does not establish full Bethesda rendering parity.

At that checkpoint, AWE Models admitted unlit ASE opaque, cutout and blended materials through the
existing native presenter, now including representable morph animation. Additive,
lit, skeletal and unsupported source behaviors retain their existing fallback.
Transparent ordering remains per primitive; intersecting transparency has that limit.

## Current integration results

- Flipbooks: Shared `07bd3d3`, AWE `d987171`. `FlipbookCore*`, `FlipbookMedia*`
  and `FlipbookNative*` pass under `TestOutput/archive-waveform-20260914`.
  Final `FlipbookAweBuild2`, `FlipbookAweTests2`, `FlipbookAweTimingTests1`,
  `FlipbookAweGui2` and `AweNativeFlipbook2` pass. The timing-specific class is
  separate from the model/OMT filter; its 15 cases are included in the 175 AWE
  passes above. The initial GUI run at `142f04c` failed on authored NaN normals;
  `d987171` fixes the measured source-normal case with parser regression tests.
  No prior geometry/native checks were rerun beyond affected scene/export policies.
  No new corpus copies, application payload copies or backup generations were made.

- Sky/billboards: Shared `a1f1100`, AWE runtime `9545c53`. The `SceneViews*`
  build/test logs and `AweNativeSkyBillboard2` capture/trace are under
  `TestOutput/archive-waveform-20260914`. Core filter `*Scene*` passes 174;
  Media filter `*SceneGltf*` passes 52; native policies pass 159. AWE filters
  `*Model*;*ViewerParity*` pass 108 with eight explicit cases skipped. GUI passes
  with 12 warnings and zero errors. The initial Core test build exposed two calls
  to an internal ray constructor; the test-only repair uses the public camera API.
  Presentation matrices are bounded at 64 MiB per workspace by default; source
  scale/geometry stays in the original pose, and corrections are rigid. Skinned
  presentation subtrees/joints, animated billboard ancestry, sheared/reflected or
  singular billboard bases and effect-only previews remain explicit unsupported
  cases; flipbooks are covered by the newer batch. Generic glTF retains namespaced metadata; existing AWE CLI
  export routing is unchanged. `d672f77` only changes the new test assertion.

- Levels: `NativeLevelsAweBuild1` / `NativeLevelsAweTests1` pass at `6c06d16` /
  `ee20343` (755 passes, 191 skips). Final runtime `5e8dcff` / `7d254e0` passes
  `NativeLevelsAweGui2`, `AweNativeLevels4`, `AweLevelsFallback3` and
  `AweLevelsGranny1`. Logs and captures remain under
  `TestOutput/archive-waveform-20260914`. Earlier native attempts stopped on
  automation timing, stale peer and incorrect refresh-ID issues; earlier fallback
  attempts expected a peerless legacy wrapper and missed foreground activation.
  No application logic changed between those attempts and the passing runs.
  The static-world capture was inspected separately from the opaque top collision
  mesh exposed by the collision layer. Fallback population/lifecycle is verified;
  that does not establish full engine rendering fidelity. Label-only `f81cfd1`
  awaits the next consumer build; no redundant renderer suite was run for it.

- Presenter/OMT: AWE runtime `c0f80d3`, Shared `a1aa1cb`; portable suite 733
  passes and 191 corpus skips. `NativePresenterAweBuild1`, `NativePresenterAweTests1`
  and `NativePresenterAweGui1` pass. Actual `AweSharedPresenterOmt3` and
  `AweSharedPresenterGranny1` pass with no remaining graphics ownership. Logs and
  captures are under `TestOutput/archive-waveform-20260914`. `eb1ebd9` changes only
  the new test's constant expectations and passes `NativePresenterAweBuild2`;
  it does not change the verified GUI code.
  Full material visibility, game extensions, full Levels parity and other consumers
  remain open. No shader or skinning changes were made in this batch.

- Deformed bases: Shared runtime `5cb2a45`, final fixture/docs `1337518`; AWE
  `d68fc84` / Shared `1337518`. Core/Media/native suites pass, actual
  `NativeBasisPixels2` passes all 70 captures and retirement, and
  `AweNativeBasisAdoption1` passes the actual application playback lifecycle.
  Build/test logs are the `NativeBasis*` directories under
  `TestOutput/archive-waveform-20260914`. The initial Media build corrected only
  test property names; the first GPU run corrected only a missing fixture skeleton
  ancestor. Neither failure was waived or used as passing evidence.

- AWE `cd3e8f1` / Shared `7e436d3`: Release portable build passes with 22
  warnings, GUI with 19 warnings, both zero errors. AWE passes 721 portable tests;
  191 corpus cases remain skipped. Shared's matrix timing tests passed at `ff76c58`
  (740 Core passes, six skips); affine inversion is covered by the AWE regressions.
- `AweNativeGranny1Fixed` and `AweNativeGranny2Fixed` exercise the actual GUI with
  external `jimmyscratch.grn` (own 0.3-second clip) and `biologist_model.GR2` plus
  explicit `biologist_idle1.GR2` (2 seconds). Both present exact native documents,
  seek/reseek, play/pause, stop/reset on navigation and exit normally with zero
  graphics leases. Captures show the textured Jimmy and untextured biologist;
  the missing Granny 2 texture decode is a remaining fidelity gap.
- Both existing CLI exports succeed: 814 and 2,452 triangles. Relative to the
  pre-fix exports, hierarchy, indices, vertex attributes, materials, image bytes
  and existing TRS animation data match. Affine inverse-bind changes remain within
  2e-6 relative/absolute component tolerance. Granny 1 now retains scale/shear
  animation in the existing `aweMatrixAnimations` extras; its supported degree
  interpretation has fixture coverage but no independent engine oracle.
- Logs/captures: `TestOutput/archive-waveform-20260914/NativeGrannyAweBuild3`,
  `NativeGrannyAweTests3`, `NativeGrannyAweGui2`, and the two `AweNativeGranny*Fixed`
  runs. Earlier failed real-model runs exposed the corrected scale/inverse-bind
  issues and remain historical. No new clone, full backup or corpus copy was made.

- Shared camera Core at `bae6a38`: 724 tests pass, six remain skipped. The narrow
  timer and argument-validation correction is committed in `59cb5c0`.
- AWE `b792cc0` / Shared `59cb5c0`: Release portable/GUI builds pass; 698 tests
  pass and 191 corpus cases remain skipped. The GUI emitted 44 warnings, zero
  errors, including recompiled dependency warnings and one camera static-member
  suggestion corrected with the accessibility fix.
- Final AWE `c0db6ba` / Shared `ecacae7` Release GUI build passes with 43 warnings
  and zero errors. Core/portable implementations are unchanged from the tests above;
  this follow-up changes viewport accessibility and makes a helper static.
- `NativeCameraAnimationRegression1` confirms the existing actual ASE animation
  seek/reseek/transport/navigation behavior with the new camera controls mounted.
  `AweNativeCamera6` passes actual projection, exact Top, isometric, framing,
  animation continuity, keyboard Fly, posed-floor seating, jump and landing.
  Ground eye height is -1.419008 in the fixture's units, matching its actual
  authored floor plus the adapter's scaled eye height. Navigating away with W
  held cancels movement; returning and refocusing retains the settled pose.
  Source generation/request remain 1, and closure releases source/graphics/window
  owners. This is bounded ASE consumer evidence, not all-game collision parity.
- Current build/test logs: `TestOutput/archive-waveform-20260914/`
  `NativeCameraCore*`, `NativeCameraAweGui2/3`, `NativeCameraAweBuild1` and
  `NativeCameraAweTests1`. Earlier GUI attempt 1 failed on an ambiguous timer
  type, corrected in `59cb5c0`. Desktop attempts 1–4 were activation-helper
  failures; they are not product acceptance results. Attempt 5 found the real
  viewport focusability issue fixed and exercised in attempt 6.

- AWE `8c5c9a2` / Shared `4fdf89c`: Release portable and GUI builds pass; 698 tests
  pass and 191 corpus cases remain skipped. The GUI reports 16 warnings, zero
  errors. The test fixture formatting follow-up removes its new analyzer warning.
- Actual AWE native animation passes paused seeks at 0.5 and 1.5 seconds, repeated
  seeking back to 0.5, play/pause/stop, looping and stop/reset on navigation. Two
  window captures show the distinct interpolated geometry. The same scene request
  remains adopted; normal closure releases its source, graphics and window owners.
  This is synthetic ASE consumer evidence, not full game/corpus animation parity.
- Current logs: `TestOutput/archive-waveform-20260914/AweNativeAnimationBuild2`,
  `AweNativeAnimationTests2`, `AweNativeAnimationGui1` and `AweNativeAnimation4`.
  Earlier interaction attempts exposed harness assumptions about buffered logs
  and control mount timing; the correction required no application changes.

- Shared's 157 native policy/layout tests pass at `097a31b`. The later shader-only
  correction is validated by the built `4fdf89c` renderer: all 52 retained pixel
  cases and six new normal/occlusion cases pass on the RTX 4080. These exercise
  authored tangents, zero bump scale, back-face bitangents, ambient-only occlusion,
  unoccluded direct lighting and shared image/color-data interpretation. Native
  resources and both surfaces retire normally.
- The first native run exposed an FXC control-flow diagnostic; the corrected
  initialized result compiles with warnings treated as errors and passes the GPU
  checks above. Runtime shader compilation is distinct from the C# build.
- AWE `f3cba6f` / Shared `4fdf89c`: Release portable and GUI builds pass; 693 tests
  pass and 191 corpus cases remain skipped. GUI warnings remain at the prior 17;
  this also verifies the previous Scripts analyzer follow-up.
- The actual AWE GUI opens a real parsed ASE fixture with an opaque background and
  two overlapping transparent objects in reversed source order. Its retained native
  scene presents; the captured window shows the blended overlap. Normal close
  releases the source, graphics leases and window owners with no reported failures.
- Logs and the single AWE capture: `TestOutput/archive-waveform-20260914/`
  `BmtNativeMaterials*` and `AweNativeAlpha1`. No PDB inventory, detailed review JSON,
  payload copy or additional recording was created. Historical runner failure
  `BmtNativeMaterialsAweBuild1` selected the wrong project directory; the corrected
  runner's application build is `BmtNativeMaterialsAweBuild2`.

Earlier completed batches retain their evidence: bounded WAVE/OMT metadata and
shared staged audio copying (`BoundedAudioScripts*`), shared Scripts/GAM processing,
Grids/Scenes/Canvas exports, [Textures exports](docs/owned-export-jobs-20260914.md),
[OMT cancellation](docs/awt-omt-cache-cancellation-20260914.md),
[Archive export](docs/awt-archive-batch-20260914.md), and
[Scripts filtering](docs/awt-scripts-filter-20260914.md).

## Next work and remaining program

Continue extracting Bethesda's reusable rendering and interaction mechanisms into
Shared for AWE Models/Maps, preserving specialized effects in adapters. Complete
richer lighting, remaining skeletal/format fidelity and inspection
behavior, world collision adapters and capture before retiring corresponding fallback viewers. Domain presentation,
remaining preview/recovery buffering and application acceptance remain unfinished.

Implement complete coding batches, then focused regressions and combined consumer
builds. Repeat checks for failures or material changes. Exhaustive analysis,
callable reviews and broader platform/native acceptance remain application gates.
The [completion plan](docs/completion-program-2026-09-12.md),
[component map](docs/architecture/shared-workflow-design.md),
[application workflows](docs/application-migration-workflows.md), and
[requirements ledger](docs/shared-foundation.md) retain all six milestones,
original requirements, TB1-TB6 and unfinished acceptance work. Application order
remains AWE, Neversoft, Bethesda, then Oregon Trail. Public pushes and releases
remain separate operations.
