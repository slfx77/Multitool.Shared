# Current implementation work

Updated October 13, 2026. Complete M1-M6, original requirement identifiers and
TB1-TB6. Implementation, consumer integration and acceptance remain separate.
Neversoft's common handoff is committed. Foundation is completing Oregon Trail's
common workflows while Bethesda retains coordinated ownership of its application.
Advanced Shared fidelity and deferred acceptance proceed independently. These
checkpoints do not declare the application passes or release readiness complete.

## Current source and next action

**Last completed implementation:** Oregon Trail MIDI bank retention is committed
in primary `OTWINRe` as `0d4d670`, retaining exact clean Shared
`15601f485f127168fd977e191800b4b88430a880`. Conversion prepares one private parsed
bank before the first item and uses an independent synthesizer per MIDI. Bank
replacement/deletion cannot change later items; ordinary bank failures remain
per-MIDI results while other formats and completed outputs survive.

Playback reuses the same preparation adapter. Shared snapshots release original
files before parsing and retire before returning parsed data; SF2 no longer needs
an extra whole encoded-bank array. DLS keeps its existing memory parser/converter.
Preview bounds, waveform content identity fields, options, defaults and output
quantization remain. Conversion gains no new input-size restriction. Capture is
at execution start after the output picker, not while that picker is open.

All 34 affected cases pass, including ten new portable SF2/DLS cases and the
available Windows gm.dls playback/replay case, without skips. Release/Full
portable and Windows builds pass with 6/21 existing warnings, zero errors and no
introduced findings. Scoped review passes; native acceptance remains open.
[Receipt](docs/validation/otv-midi-bank-20261013.json).

**Next action:** consolidate OTV's common-workflow handoff against the current
routes, retaining explicit remaining implementation and native acceptance gaps.
Coordinate a bounded native batch with Bethesda, which owns desktop/cycle13 and
the shutdown observation. Shared fidelity, global quality, licensing and
platform/release work remain active; this does not complete OTV or the program.

The preceding Data catalog checkpoint `b1df10f` adopts Shared search/table and
metadata presentation while retaining original preview focus and exact JSON.
Its 25 affected cases and Full builds passed; native interaction/layout remain
unverified. [Receipt](docs/validation/otv-catalog-presentation-20261013.json).

The preceding thumbnail checkpoint `10ec7c9` uses the same prepared resource
bytes, palette colors and decoder parameters for cache identity and rendering;
cache hits avoid rendering/PNG work. Its 41 affected cases and Full builds passed.
Five synthetic cold/warm requests measured 539.693/131.178 ms; this is cache
behavior at that source, not prior-version or total-memory evidence.
[Receipt](docs/validation/otv-prepared-thumbnails-20261013.json).

The prior window-service checkpoint `44ff2f5` removes MainWindow.Instance and the
duplicate picker helper through directly injected Shared services, original
BrowserSession and closing predicate. Its Windows21/0 and scoped review passed;
native picker/closing/language/multi-window isolation acceptance remains open.
[Receipt](docs/validation/otv-window-context-20261013.json).

The preceding converter increment `64061c8` removes embedded WAVE payload copies
and forwards tokens through conversion/preview helpers. Its 76 affected plus four
real-NE checks and portable/Windows builds pass. Synchronous image/icon/native
copy boundaries and decoder arrays remain explicit limits.
[Receipt](docs/validation/otv-converter-cancellation-20261013.json).

The prior resource-stream checkpoint `11b4e08` / `15601f48` retains independent
resource cursors, ordered retirement and original-byte Data inspection/extraction.
Its Shared26/OTV58/two real-NE checks remain historical evidence for that source.
[Prior receipt](docs/validation/otv-resource-streams-20261013.json).

The preceding compact resource-capture checkpoint remains `ff0d4a3` / `bb4f49dd`:
metadata and captured resource union replace whole-module arrays; <=1 MiB uses
memory, larger captures use delete-on-close storage and a 64 KiB copying buffer.
[Historical receipt](docs/validation/otv-resource-capture-20261013.json).

**Bethesda picker integration landed:** peer commit `9314db76` includes the two
reserved Archive Browser/window sources, retaining exact `206d7629`. The peer
reports its Full Development build and 31,779 default tests passed, with no
warnings on touched lines. Foundation inspected the committed path set and pin;
these are peer build/test results, not a new Foundation run. Native open/cancel/
output/late-close checks remain unverified. The file reservation is released;
Bethesda still owns cycle13, the comparable three-job close observation and desktop.

Oregon Trail primary `OTWINRe` is at `0d4d670`, retaining exact clean Shared
`15601f485f127168fd977e191800b4b88430a880`. Its latest common-control adoption covers:

- Data now exposes **Extract original...**, explicit overwrite and cancellation
  through the same registered `otv.extract` used by CLI. Shared export presentation
  and job ownership retain the captured entry/source independently of preview and
  conversion checks. Original bytes, language IDs, paths and CLI behavior stay.
  All 20 affected cases pass (six new); Full portable/Windows pass 6/21 warnings,
  zero errors and no introduced findings. Native interaction remains pending.
  [Receipt](docs/validation/otv-extraction-20261013.json).

- Conversion now invokes the registered `otv.convert` in GUI and CLI. Shared
  `OwnedSequentialJob` owns GUI cancellation and source retirement; original
  whole-batch grouping, text outputs, paths, failures and CLI contracts remain.
  Checks/options are captured before the picker and stale progress is rejected.
  All 14 cases pass (seven new); Full portable/Windows builds pass 6/21 warnings,
  zero errors and no introduced findings. Native interaction remains pending.
  [Receipt](docs/validation/otv-operations-20261013.json).

- Data now uses Shared `AssetContentView`/`AssetContentReader` for original loose
  and PE/NE resource bytes, with text/hex pages, search and encoding selection.
  Metadata remains in an expandable panel; shared layout owns the splitter and
  session-only panel state. Exact catalog identity and source lease span worker
  opening and retirement. All 11 cases and Full portable/Windows builds pass
  (6/21 warnings, zero errors); no introduced findings remain. Native acceptance
  is queued. [Receipt](docs/validation/otv-content-20261013.json).
- MIDI uses the same native player/clock/transport as WAVE, with contextual SF2/DLS
  inputs, independent cached waveform cursors and bounded replay seeking. Shared
  owns replay and the one WAVE writer; OTV retains MeltySynth and bank interpretation.
  Separate MCI playback is removed. All 13 focused cases pass (nine new and four
  unchanged export cases), as do Full portable/Windows builds with 6/125 warnings
  and zero errors. Shared prerequisite passes 44 cases and its Full builds. Native
  playback/interaction remains queued. [Receipt](docs/validation/otv-midi-20261013.json).
- Shared tree/gallery filtering, thumbnail workers and 512 MiB cache; 22 focused
  cases pass. Original recursive checks, preview focus, language/palette identities
  and separate mode scrolling remain. [Receipt](docs/validation/otv-thumbnails-20261013.json).
- Shared owning WAVE session, Windows-first preparation and progressive cached
  waveform; 13 focused cases pass. Separate source leases survive playback/analysis
  drain; raw player ownership and extra WinRT copy are removed.
  [Receipt](docs/validation/otv-waveforms-20261013.json).
- Shared structured-details presentation for string blocks and RCDATA prose;
  15 focused cases pass. Original IDs, parser/layout/language and text remain;
  worker preparation rejects stale results/errors. Local display templates and
  row type are removed. [Receipt](docs/validation/otv-documents-20261013.json).

Scoped post-build WinUI reviews are complete; native interaction across these
adopted paths remains pending. Existing diagnostic debt is not cleared by these
component builds. Whole-module arrays are removed; selected resource extraction/rendering still allocates internally,
and artwork renders before persistent-cache lookup. MIDI preview bounds encoded
inputs, not all parser allocations; replay seek costs grow with target position.
Next integration: Bethesda posted pin-ready `d70d9063` / Shared `206d7629` at
05:52 October 13. The reserved Archive Browser DocumentsLibrary picker
and MainWindow service-wiring candidate is ready at posted hashes. Peer keeps
cycle 13 and the three-job shutdown observation. OTV native acceptance, remaining resource/decoder
buffering and common workflow gaps stay open. No complete migration,
memory/performance or release claim. Initial explicit-Platform build output
(304 MiB) remains because tool policy blocked cleanup; the inventory is in
`TestOutput/otv-content-20261013/redundant-output-inventory.json`. Final qualified
GUI output uses the usual Release Windows path.

Bethesda committed the eight submitted source files as `f0ef89e5`, `21edc484` and
`d96e0ca0`, preserving their acceptance gaps. The peer retains its comparable
three-job shutdown investigation and deliberate Shared pin adoption. Process
non-exit is confirmed but its introduced cause is unproved; saved DMP evidence
shows cancellation despite the original Complete caption. The owner posted pin-ready
`d70d9063` / `206d7629`; the refreshed two-file picker candidate is now applied.

Shared selected-table reconciliation is implemented with indexed occurrence
nodes: expected O((N + M) log(N + M)) managed work replaces repeated identity
searches and array shifts. References, duplicate/null occurrences, exact changes
and intermediate list access are retained; nested rebuilds and disposal stop
obsolete publication. All 26 focused cases pass, including seven new cases.
Affected locked Development/Release builds pass with no new unsuppressed findings;
one field-scoped S1450 exception documents required reentrant completion state.
The unchanged benchmark measures the 20,000-row reverse sort at 182 ms before
and 48 ms after. Additional allocation is about 2 MB; sparse changes remain slower
in this small shared-machine sample. This is not native GUI performance acceptance.
[Receipt and full measurements](docs/validation/shared-table-reconciliation-20261013.json).
No application pin moved for this Shared change. The Bethesda owner committed the
eight application sources and adopted Shared `206d7629`; Foundation has applied
the refreshed native picker adapters for its next scoped acceptance. Keep remaining common
implementation moving independently of that coordination and native acceptance.

Shared native picker support is ready for deliberate consumer adoption:
`IWindowWorkflowServices.cs` and `WindowWorkflowServices.cs` provide multiple-file
selection and per-request folder/file starting locations. The affected x64
Release WinUI build with Full analyzers passes537warnings/0errors in2m02s;
zero introduced findings, with two original filter assertions retained. Existing
defaults, filter ordering and captured HWND/thread ownership remain intact.
[Receipt](docs/validation/shared-picker-requests-20261013.json). Native dialog
interaction remains pending. Archive Browser wiring is applied against the
owner's committed `206d7629` pin. Recovery Documents/Computer starts and multiple
CSV inputs remain a separate component.

Committed in Bethesda `d96e0ca0`: MainWindow's recovery-service wiring and Repacker,
DMP-to-ESM and BatchMode now use Shared window status/progress at exact799ea467.
The final Release Windows/Development isolated build passes798warnings/0errors
in7m19s, with zero introduced findings. Four S8949 findings map to unchanged
statements. The initial five introduced findings have a passing successor.
Queued updates reject retired jobs and window closure; original picker bodies,
processing, options and ordering are retained. Whole-job shutdown, dynamic phase
localization and the remaining native checks remain open; the peer's October 13
interaction run is recorded in the canonical mailbox with its unresolved results. See the
[receipt](docs/validation/bmt-recovery-services-20261013.json) and
[scoped callable review](docs/complexity/bmt-recovery-services-20261013.json).
The peer committed these sources unchanged and owns final GUI checks, including
the unresolved close investigation. The earlier archive/scan sources also landed.

Historical coordination received October 13, 00:45: Bethesda verified all four posted
source hashes and will hold the files unchanged. Its cycle 11 lands first, then
the owner's 03:00 GUI window covers the Archive Browser and DDX/NIF interaction
checks, FULL build/default suite and two application commits. It then adopts the
canonical Shared tip and posts the committed pin. Foundation keeps these four
files unchanged during that cycle. MainWindow status/progress and output-selection
wiring is now allowed under exact hunk claims, alongside the reserved Archive
Browser constructor. ExploreTab and the EnableShadowkeyPreview call remain peer-owned.

Committed in peer `21edc484`: the primary Bethesda `FileConverterTabBase.cs`, `NifConverterTab.xaml.cs`
batch scan handlers and `DdxConverterTab.xaml.cs` now use pinned Shared's
`LatestOnlyJob` instead of local scan cancellation/publication. Clearing or
replacing input cancels obsolete publication, and queued progress rejects both
obsolete and completed preparation. Recoverable directory I/O/access failures
report their original message and install no rows. NIF viewer, codecs, conversions,
XAML, MainWindow and pin remain unchanged. Scoped review and one coherent
Release Windows/Development isolated build pass: 887 warnings, zero errors,
7m39s. Seven edited-file findings map to unchanged original statements; no
changed-statement finding or analyzer crash. [Receipt](docs/validation/bmt-tool-scan-ownership-20261013.json).
Final interaction remains with the active Bethesda owner; the source commit landed.
The [scoped callable review](docs/complexity/bmt-tool-browser-adoption-20261013.json)
records 28 boundaries, full source hashes, Shared costs and remaining selection
and scan-memory limitations; this is not repository-wide quality completion.

Bethesda Archive Browser now uses the existing Shared `SortedTableView` in its
reserved primary `BsaExtractorTab.xaml.cs`. Local filtered-list rebuilding and
sorting are removed. Original row identities, hidden checks and visible-only
selection/statistics/extraction are retained. Natural filename ordering and live
active-column sorting are deliberate GUI changes; CLI behavior is unchanged.
Projection and row subscriptions retire on disposal/replacement. The one affected
Windows application build passed through the maintained coordinator with
Development analyzers and isolated compilation: 1,634 warnings, zero errors,
12m28s. Scoped review found no regression. Truncated native child emission is not
a complete diagnostic inventory. [Receipt](docs/validation/bmt-archive-projection-20261012.json).
The active Bethesda session retains its pin and final consumer/native acceptance.
No MainWindow, XAML, renderer, reader, recovery algorithm or pin has changed.
Source landed in peer `f0ef89e5`; remaining native interaction is still open.
The old picker draft has now been refreshed against the current primary source.

Canonical Shared `784e30d6` adds optional preview composition to the existing
BrowserWorkspace. Browser and inspector layouts use one real splitter and the
existing collapse/width owners, without reserving an empty preview column. Default
three-column behavior is preserved. Full WinUI 104/0 and native-probe 298/0 builds
pass; 34 mapped findings are unchanged, with zero introduced diagnostics. The new
native case compiles but has not executed; consumer adoption remains pending.
[Receipt](docs/validation/shared-optional-preview-20261012.json).

NMT's common handoff remains committed at `631d74ae` / exact `2d7a0304`, with
126 affected cases passing. Bethesda primary is `d70d9063` / exact `206d7629`;
its Archive Browser/scan/recovery source checkpoints landed, and the reserved
picker candidate awaits peer qualification. OTV is `ff0d4a3` / exact `bb4f49dd`
with the common-control increments above; native/global acceptance remains open.

| Track | Current implementation/integration | Acceptance or remaining work |
| --- | --- | --- |
| AWE | Nine common destinations integrated at `0a7873b9` / exact `00d66df3` | Deferred desktop, richer game/export fidelity and release |
| NMT | Seven Explore panes, three tools and Settings adopt Shared; consolidated common handoff committed | Codec/reader buffering, richer materials/animation/world semantics, native and release gates |
| Bethesda | Archive projection, directory scan ownership and recovery services committed; picker wiring applied at d70d9063/206d7629 | Peer retains native/build qualification, shutdown observation and cycle13; wider adoption remains |
| Oregon Trail | `ff0d4a3` / exact `bb4f49dd` adopts workspace, filters/gallery, WAVE/MIDI/waveforms, documents/bytes, conversion/extraction jobs and compact PE/NE capture | Native acceptance, resource/decoder buffers, cancellation, remaining common gaps and quality/platform/release gates |

All optional-layout jobs are terminal; release only its four Shared paths.
Original staging, README, 46 locks, inherited test and raw peer remain intact.
Next: the Bethesda owner checks and commits these four exact source files.
Coordinate its
required pin, then its confirmed Archive Browser picker composition within its reserved
BsaExtractorTab.xaml.cs and MainWindow constructor/service-wiring hunk. Advanced
Shared fidelity and deferred acceptance proceed independently. Full M1–M6/TB1–TB6,
quality/licensing/platform/release and independent recovery obligations remain open.

## Historical scoped checkpoints

Primary NMT `4b18e0d2` retains exact clean Shared `4c75810f`. NDS listing and
extraction use bounded reads and one byte/stream metadata grammar, without ROM
or member arrays. GUI/CLI jobs retain one stable input; the existing CUT snapshot
and retirement holder is generalized and reused. Listing and borrowed APIs remain
uncopied; owning extraction closes the original before output aliases replace it.
Original Nitro, overlay, header, naming, size and cancellation rules remain.

Full portable311/0, tests614/0 and Windows308/0 pass. The affected ordinary cohort
has81passes/20new; three original Sk8land/DHJ/PG cartridge checks pass separately,
for84unique passes. Three CUT sweeps remain unrun. Actual CLI preserves six exact
files, banners/counters and valid0/malformed1 exits; synthetic inputs are removed.
The initial missing-import failure has a qualified successor. No introduced scoped
findings; two old portable JSON trimming findings remain. S112/CA2201 have one
narrow malformed-offset exception preserving the byte API, with a passing regression.
Post-build WinUI review is ready. [Source-bound receipt](docs/validation/nmt-nds-streaming-20261012.json).

All owned jobs are terminal; NDS component claims are released. Source/handoff are
committed, with original staging, README,46locks and raw peer preserved. Next:
remaining NMT common migration and native acceptance. BMT's two-path reservation
stays pending its owner's pin. M1-M6/TB1-TB6, wider fidelity, quality, licensing,
platform publishing and release work remain active. The earlier CUT checkpoint
below remains source-bound historical evidence.

Primary NMT `2918d0c1` adopts clean exact Shared `4c75810f`. CUT listing,
members, names and metadata use bounded streams; CIFstruct has one span/stream
grammar. Actual retained GUI/CLI operations keep original bytes in one bounded,
delete-on-close snapshot, closing the original before output/alias replacement.
Public listing and borrowed streams remain uncopied. Shared owns source-failure
observation; NMT audio is its thin compatibility facade.

Shared Full runtime188/0 and tests326/0, six API cases pass. Final consumer Full
portable311/0, tests613/0 and Windows308/0 pass; 94 runnable cases/35 new pass,
three explicit corpus sweeps remain unrun. Actual CLI preserves members/manifest
and exits0; malformed CUT retains1. Two unchanged portable JSON trimming findings
remain. Source/retirement review and scoped post-build WinUI review pass.
[Source-bound receipt](docs/validation/nmt-cut-streaming-20261012.json).

All owned jobs are terminal. Earlier held-handle alias failures and new findings
have qualified successors; existing assertions remain unchanged. Original staging,
README, locks and raw peer are preserved. The CUT/observer claims are released;
30 closed logs are verified losslessly compressed from3,636,000 to157,204 bytes.
Next: remaining NMT common migration and
deferred native acceptance. BMT's reservation stays pending its owner's pin.

The previous single-capture checkpoint passes Full portable/test/Windows,
33 affected checks and actual CLI extraction; three explicit corpus sweeps remain
unrun. [Retained evidence](docs/validation/nmt-cut-captured-input-20261012.json).
The successor above validates its committed source and exact pin. M1-M6/TB1-TB6
and wider fidelity/quality/licensing/platform/release work remain active.

Primary OTV `3f95b70f` adopts exact clean Shared `82f2fa0a`, after the inherited
76-path source checkpoint `7aa4b487`. `BrowserWorkspace` replaces its manual
cards, columns, splitter and discarded width clamp, retaining resource-language
identity, category export checks and native image/audio contents. Its tracked
wrapper now uses the pinned maintained build coordinator. Full portable189/0
and Windows358/0, locked solution restore, 28 existing focused tests and two
actual CLI smoke cases pass; no edited-page findings. Existing diagnostic debt
and native startup, resizing, collapse/focus, flyout and language interaction
remain open. [Evidence](docs/validation/otv-workspace-adoption-20261012.json).

All owned jobs are terminal; the OTV reconciliation/layout/build/pin claim is
released. Original README, staging, licenses/research and raw peer are preserved.
Terminal logs are losslessly compressed. Next: remaining NMT and applicable OTV
browser/media adoption, with native acceptance kept separate. BMT's two-path
composition stays pending its owner's pin; full M1-M6/TB1-TB6 remain active.

Previous NMT checkpoint: primary NMT `1503b6ff` adopts exact clean Shared
`82f2fa0a`. Audio, Bitmaps and Models join Textures and Video: all five gallery
browsers use Shared's retained focus controller. Bitmap width replacement
silently remaps the same occurrence with source-revision guards; Models preserve
selection-before-scroll reveal. Shared WinUI537/0 and actual NMT Windows1054/0
pass with no new changed-hunk findings. Three unchanged Shared loops remain.
Native interaction acceptance is still open; portable checks were not repeated.
[Evidence](docs/validation/shared-gallery-focus-followup-20261012.json).

All owned jobs are terminal and the five-path batch claim is released. Original
staging, README, locks and peer bytes are preserved; closed logs compressed.
Next: remaining NMT common workflow gaps and deferred native acceptance. BMT
composition remains pending its owner's pin; all M1-M6/TB1-TB6 stay active.

Previous checkpoint: primary NMT `7837fcf1` adopts exact clean Shared
`118eb9a8`. Textures and Video now reuse ThumbnailGallery's retained preview
focus, exact identity, queued-restoration guards and lifecycle; their duplicated
handlers are removed. Filters retain hidden focus without replay; explicit source
replacement clears it. Shared WinUI537/0 and NMT Windows1054/0 pass with no new
changed-hunk findings. Three unchanged Shared loop findings and thirteen unchanged
Video style findings remain. Native interaction acceptance is pending.
[Evidence](docs/validation/shared-gallery-focus-20261012.json).

Previous checkpoint NMT `6bf67ad2` / Shared `04a4559d` adopts the shared
failure-marker collector: five API and 57 unchanged consumer cases, portable/test/
Windows builds and six CLI checks pass. Existing quality debt remains.
[Evidence](docs/validation/shared-input-retirement-20261012.json).

All owned builds/checks are terminal; original staging, README, locks and peer
bytes remain preserved. Closed logs are losslessly compressed. The successor above completes all five NMT gallery-focus adapters; broader
workflow and native acceptance remains open. BMT composition remains
pending its owner's deliberate pin; native/fidelity/global release gates remain.

Previous checkpoint: primary NMT `f8a93354` keeps exact Shared
`4f881c59`. The unused duplicate VID1 native delivery bridge
and startup predicate are removed; active codec/provider and Shared playback
remain unchanged. The three production anchor assertions are retained; only
the obsolete ten-case legacy-start theory is retired. Three source/test paths
and the application handoff form this committed checkpoint.

Full portable/test/Windows builds pass without scoped findings. The existing
affected cohort reports 27 passes and 6 actual CLI compatibility cases
preserve descriptors/help. No new tests, native GUI, codec or fidelity claim.
Original staging/README/locks/peer remain preserved. All M1-M6/TB1-TB6 remain.
[Source-bound receipt](docs/validation/nmt-vid1-bridge-retirement-20261012.json).
The successor above completes this Shared collector adoption. Native,
fidelity, other consumers and quality/platform/release acceptance remain open.

Previous checkpoint: primary NMT `b3ab31d0` keeps exact clean Shared
`4f881c59`. Sectioned QB uses borrowed ranges without a complete encoded array;
DTRZ uses Shared bounded snapshots and owning publication. Original complete
source admission, grammar, size limits, partial outputs and cleanup ordering stay.
Existing GUI/CLI operations adopt both paths. Eight source/test paths and the
handoff are committed together.

Full portable/test/Windows builds pass with zero scoped findings.166 affected
cases/25new, five bounded actual-corpus checks, three CLI integrations and six
compatibility cases pass. Six explicit corpus cases remain unselected. Native,
broader fidelity, other consumers and full quality/platform/release remain open.
Original staging/README/locks/peer are preserved. Closed logs are compressed
losslessly; no corpus extraction copies or GUI/WSL/publication were used.
[Source-bound receipt](docs/validation/nmt-script-archive-streaming-20261012.json).
The VID1 successor above retires that duplicate bridge. No active QB/DTRZ source claim.

Previous checkpoint: primary NMT `4b58e2c0` keeps exact clean Shared
`4f881c59`. Twelve source/test paths plus the handoff are committed together.
VAGp/raw SPU/chunk-interleaved stereo/KVAG conversion and metadata use bounded
source paths, Shared WAV/output ownership and retained predictor state. GUI
scan/rows/metadata/export/audition and normal or renamed CLI avoid automatic
VAG/KVAG payload arrays. Six-byte classification preserves competing mobile
signatures, KVAG DAT extent/64 MiB admission and extensionless policy.

Full portable311/0, tests613/0 and Windows311/0 pass with zero scoped findings.
All170 affected checks pass,35new including one real archived Zodiac song and
two additional independent all-nibble checks. Six CLI compatibility cases and
two actual conversions/12 exact-sample outputs pass. Native interaction and
broader codec/corpus, remaining buffering, fidelity and release gates remain open.
All jobs are terminal; original staging/README/locks/raw peer are preserved.
Removed24 disposable synthetic files/3,542,474B; closed logs2,412,289->85,730B
are verified lossless. [Source-bound receipt](docs/validation/nmt-vag-streaming-20261012.json).
Next: remaining NMT common workflow gaps. No active VAG source/build claim.

Previous checkpoint: NMT `7f26565a` adopts exact clean Shared `4f881c59`.
Shared owns one output-writer lifecycle; PCM removes its local implementation
and SND reuses it. SND conversion uses bounded windows with retained engine
state, exact odd counts and its decoded-RIFF discriminator. Loose-path and GUI
metadata use bounded headers; forward SND uses the existing bounded snapshot to
establish its complete extent. GUI export/audition and normal/renamed CLI now
delegate to source operations; prepared bytes retain precedence.

Locked restores, Full portable846/0, tests613/0 and Windows1057/0 pass with
zero scoped findings. Shared runtime3/0, tests250/0 and10 checks pass. NMT178
ordinary cases and2 real-source executable-oracle cases pass, including25 new
synthetic cases. Six CLI compatibility cases and4 actual conversions/6 exact
sample outputs pass. Sixteen other explicit corpus cases remain unselected.
All jobs are terminal; source and pin are committed, original staging/README/
locks/peer are preserved and closed logs are losslessly compressed.
[Source-bound receipt](docs/validation/nmt-snd-streaming-20261012.json).
The VAG successor above closes that source/classification gap; other workflow work remains.
Native interaction, broader corpus/fidelity, quality and release readiness remain open.

Previous checkpoint: NMT `be3d762f` probes Xbox PCM metadata through bounded
source reads. Seekable inputs read only headers; forward inputs verify the first
declared data extent without payload arrays or snapshots. Existing RIFF rules,
duration and source retirement are reused. The GUI metadata worker delegates to
the portable probe while retaining its existing lease and publication guards.
Exact clean Shared `6d6c50c6` is unchanged.

Full portable311/0, tests613/0 and Windows311/0 pass with zero scoped findings.
149 affected cases/15new pass; nine explicit corpus tests are unrun. Six actual
CLI cases preserve63 descriptors/help. All jobs are terminal; source is committed,
original staging/README/locks/peer are preserved and closed logs are losslessly
compressed. [Source-bound receipt](docs/validation/nmt-pcm-metadata-20261012.json).
The SND successor above closes that source conversion/metadata gap. Native,
corpus, advanced fidelity, quality and platform release readiness remain open.

Previous checkpoint: NMT `69cb456d` streams Xbox PCM through the existing
audio operation. GUI conversion/audition and normal/renamed CLI no longer
prebuffer this route. Bounded complete blocks reuse the original decoder,
exact RIFF/PCM rules, Shared source snapshots/WAV serialization and owning
publication. Explicit byte APIs keep priority; exact `6d6c50c6` pin is unchanged.

Full portable311/0, tests613/0 and Windows311/0 pass with zero scoped findings.
120 affected tests/22new pass; nine explicit corpus tests unrun. Six CLI
compatibility cases and four actual conversions/six exact-sample outputs pass.
[Source-bound receipt](docs/validation/nmt-xbox-pcm-streaming-20261012.json).
All source is committed; jobs are terminal, original staging/README/locks/peer
are preserved and closed logs losslessly compressed. No active runtime claim.
The source-metadata successor above closes the former PCM metadata gap; other
encoded-source buffering and native/corpus/migration readiness remain open.

Previous checkpoint: NMT `d32be326` adopts clean exact Shared `6d6c50c6`.
Shared owns typed bounded process-input staging and ordered retryable exact
cleanup; NMT removes its local implementation while preserving codec rules,
byte/raw routes, outputs and retained original inputs. Full portable846/0,
tests613/0 and Windows1057/0 pass with references rebuilt;139 affected tests
and six CLI cases pass. Shared runtime3/0, tests250/0 and46 affected checks
pass. Zero new scoped findings; inherited diagnostics remain.

[Source-bound adoption receipt](docs/validation/shared-process-input-owner-20261012.json).
All jobs are terminal; source and exact pin are committed in canonical checkouts.
Original staging, READMEs, locks and raw peer are preserved. Closed logs are
losslessly compressed. Native/corpus and full rollout remain open. The source-conversion successor above closes this former code gap; metadata
and other buffering paths remain separate.

Previous NMT implementation checkpoint `961fce26` is committed in the primary checkout;
recorded/working clean Shared pin remains exact `1fdede08`. Physical FSB and
archived late-platform conversion/audition now stage bounded original ranges.
Only accepted MPEG padding is trimmed. Byte APIs, physical raw MP3/XMA routes,
names, strict WAV validation/publication and exact protected-input checks remain.
Existing owners retain process/output, prepared writer/file and original cursor/
snapshot before the caller's source lease. The current successor above replaces this adapter-local stage with Shared.
General Core PreparedMediaFile/StagedStreamExport hardening remains separate.

| Component | Implementation | Consumer integration | Acceptance |
| --- | --- | --- | --- |
| Late-platform conversion/audition | Five source/test paths, committed `961fce26` | Full portable311/0, tests613/0, Windows311/0 at unchanged exact1fd pin | 139 pass,16 new; two explicit corpus sweeps unrun. Six CLI cases preserve63 descriptors/help. Zero new scoped findings; two inherited exact-header warnings remain. Native/corpus checks open |
| Late-platform metadata | Previous `6b9634e5` | Portable311/0, tests613/0, Windows311/0 | 99 pass,21 new; native/corpus checks open |
| Scripts Contents | Previous `ae69731e` | Locked portable846/0, tests613/0, Windows1057/0, references rebuilt | 76 affected plus3 compatibility pass,10 new; native interaction open |
| PMF metadata | Previous `d9691763` | Portable312/0, tests619/0, Windows332/0 at its exact49 pin | 131 pass,19 new; three explicit corpus sweeps unrun |

[Current source-bound receipt](docs/validation/nmt-late-platform-conversion-20261012.json).
Initial new runtime/test findings have passing scoped successors. Source and built
payloads bind to the checkpoint. Inherited staging, READMEs, locks and raw peer
bytes are preserved. Closed logs 1,711,027->58,327B are verified lossless;
all builds/tests are terminal and the five-path claim is released. Continue the
remaining NMT common workflow gaps; native, corpus and full rollout stay open.

Historical preparation (October 12; superseded by the applied candidate above):
peer-approved narrow BMT Archive Browser window/picker composition.
Canonical Shared `3cf83f1b` adds the compatible picker start-location constructor;
Windows Full537/0 and post-build review have no new changed-hunk finding. Two
unchanged S3236 filter assertions remain recorded quality debt. Its source claim
is released; the primary BMT two-path constructor/picker claim remains owned.

The reviewable `TestOutput/bmt-window-composition-20261012/bmt-composition.patch`
is prepared but unapplied. BMT main4964e49b and working/recorded799ea467 pin remain
unchanged until its owner deliberately adopts exact3cf83f1b. Then apply only
`BsaExtractorTab.xaml.cs` and its MainWindow constructor/service wiring, preserving
DocumentsLibrary, existing archive inputs/algorithms/jobs and closing-result guards.
BMT builds/native picker and closing checks remain pending in its owner's existing
verification cycle; archive job/source retirement parity is outside this slice.
[Current prerequisite receipt](docs/validation/bmt-window-composition-20261012.json).
Closed logs310,237->19,906B verified lossless; inherited state and peer bytes intact.

The BMT patch now also rejects picker faults occurring after closure, with parsing
and extraction outside that filtered catch; primary BMT remains unchanged.
Earlier AWE interaction, codec/fidelity, other consumer adoption and full quality,
licensing, platform and release gates remain open. Peer GLB summary results remain
its own evidence, not this component's verification.

## Program-level progress

October 12 status: the independent applications now have a maintained shared
native foundation. AWE's applicable common implementation is integrated across
nine destinations; NMT's common handoff is also committed. Bethesda and OTV retain earlier
shared integrations and their own substantial domain implementations, with their
full remaining migration passes still open. No milestone is fully accepted
across all four applications.

| Milestone | Established implementation | Main remaining work |
| --- | --- | --- |
| M1 preservation | Canonical Git, checkpoints, original-note traceability and active records | Remaining inherited-source reconciliation and stale ledger states |
| M2 builds/shell | Exact submodules/project references, native shell/styles/settings/localization/lifetimes | Other consumer adoption, full interaction checks and platform publishes |
| M3 browsing/media/jobs | Shared browsing, images, transport, waveforms, thumbnails/cache and executable jobs | Remaining NMT/BMT/OTV adoption, buffering and codec/lifecycle gaps |
| M4 scenes/maps/portraits | Native renderer/camera/inspection/maps/capture and applicable AWE/NMT adoption | Richer material/animation/game-shader parity and remaining consumers |
| M5 domain features | Shared details/content, AWE scripts/dialogue, retained Bethesda records/actors/recovery | Full domain adoption, synchronized actor playback and Skyrim adapters |
| M6 quality/rollout | DevTools, scoped analyzer/complexity/benchmark/licensing work | Repository-wide coverage, distribution audit and final platform readiness |

The original ledger contains 36 requirement IDs plus TB1-TB6: 42 unequal scope
buckets. Their historical prose is not a current completed-item count. No
reliable overall percentage or date follows from those rows. Full completion is
currently a multiweek planning range with substantial uncertainty, not a promise.

Track functional closures separately from verification: PMF metadata is committed
and consumer-built; exact Contents opening is a committed Shared prerequisite;
Scripts, late-platform metadata and conversion integration are committed. Builds/tests qualify those
changes but are not additional completed features. Use the existing route matrix
for the next migration backlog. A rolling ETA needs estimated remaining tasks
and an observed closure rate; research/fidelity and deferred GUI checks stay
separate. This status does not replace the approved six-milestone program.

## Previous static-DDM component

Canonical Shared runtime `49beb855`; canonical NMT `migration/foundation-pin`
`baebc2f5` contains implementation `24bd80bc` and exact recorded/working clean
Shared pin `49beb855`. Code lives in the canonical primary checkouts. ImageSharp
remains3.1.12, with no upgrade/key. Inherited staging, READMEs, unrelated locks and
raw Bethesda coordination bytes remain preserved.

Current component complete for implementation and focused data integration:
strict ordinary static-DDM Shared Blender writer/package/importer adoption,
bounded diagnostic process ownership, retryable stage/package retention, and
complete native per-item diagnostics with256-line paging/navigation dismissal.
Specialized sources retain existing exporters; faults never select a fallback.
Copied presentation holds no source/handler/lease.

All168 distinct affected checks pass,31new; actual Blender5.1 saved-file checks
verify source geometry/winding/normals/UV/color/material/hierarchy, exact packed
original PNGs and complete decoded RGBA. Legacy luminance alpha synthesis on
opaque DDM is an explicit compatibility repair; every RGB byte remains exact and
all legacy alpha deviations are accounted. Original placed reference remains
unchanged and separate. Initial failed gates and the final physical-memory
admission failure have named passing successors; no test tolerance is loosened.

Final Full portable312/0, tests620/0 and Windows332/0 have no scoped findings.
Existing global debt and exact17 upstream exception remain separate. Both actual
CLI payloads preserve all63 descriptors/schema/help. Actual standalone-source
Windows export produces GLB876,848B/Blend2,805,257B; the temporary input pair is
removed. A640x480 front render of that actual Blender file is available.
24 frozen source/test inputs match committed blobs, with exact locks/pins and
three built payloads. Actual-compilation qualifiers explain earlier overbroad
captures of unrelated test/UI inputs rather than rerunning unchanged code.
[Source-bound receipt](docs/validation/nmt-static-ddm-blender-20261011.json).
[Actual static Blender render](TestOutput/nmt-static-ddm-blender-20261011/boombox-front-review.png).

Acceptance still open: native diagnostics/keyboard/resize/theme/localization,
source replacement/cancel/retirement interaction, original-game framebuffer and
advanced scene/animation fidelity, richer inverse-executable ownership, platform
publishes, global quality/graphs/callable reviews and licensing. No desktop
interaction, renderer/R6/BMT changes, publication, WSL, backup, clone or worktree
is claimed. The full M1-M6/TB1-TB6 program remains active.

Next action: continue NMT's remaining common workflow implementation using the
existing checklist; do not repeat these qualified cohorts without changed code
or a specific unresolved concern. Batch native acceptance on explicit desktop
availability. Advanced Shared fidelity and deferred AWE acceptance remain
independent; Bethesda handover retains its recorded ownership.

## Earlier verified components

NMT `00a681ef`: Models/Levels, animated Blender and actual common CLI exports
execute registered GLB/Blender/Both handlers with exact borrowed documents,
requests/options/tokens and publication observers. GBA item/batch routes retain
Viewer/Interchange, static poses, names and pre-canceled returned receipts; results
and mutable controllers remain per job. Default GBA writers use general registration.

Animated Viewer GLB keeps its existing graph/payload and now uses Shared staged
publication, reused with GBA. Main-source alias validation and failed/canceled
replacement preserve known source and prior destination; no postpublication check
erases confirmed output. Companion protection beyond captured paths remains open.

- 98 focused checks plus the separately configured original Blender 5.1 smoke pass;
  all 15 new cases pass. Original skipped smoke and its configured successor remain.
  Actual real GLBs/GBA static/Viewer, original worldzone regression and publication
  fault/cancellation paths qualify integration, not full renderer/animation fidelity.
- Full portable927/0 and Windows332/0 have no scoped findings; global debt remains.
  Both actual CLI payloads preserve all 54 old descriptors/schema/help with63 total.
  Post-build scoped WinUI review finds no blocker; native interaction remains open.
- 18 frozen runtime/test/catalog inputs match committed blobs and both validated
  builds, three artifacts and exact unchanged clean pin. Inherited indexes,
  READMEs/locks and raw peer bytes remain. Closed own logs compress losslessly
  from 986,428 to 34,620 bytes; no payload copy or routine backup.
- Blender's legacy package/importer duplication remains (process/publication
  lifecycle extraction is qualified in the later checkpoint above),
  alongside native/global quality/fidelity/platform/licensing/release acceptance.
  The complete program remains active.

[Source-bound receipt](docs/validation/nmt-model-export-registry-20261011.json).

Previous NMT `f008e41f`: actual GUI/CLI archive, texture and bitmap calls now execute
17 archive, 15 texture and one bitmap registration through existing Shared
infrastructure and original handlers. Conditional PAK/disc/NextGen routes retain
legacy dispatch. Bitmap scalar dimensions preserve CLI reporting; original CLI
fail-stop and GUI recoverable-item policy remain. Marked failures and cancellation
retain input owners before source leases after worker/presentation drain, including
skipped callbacks. Failed retirement stays retryable in pane/command ownership.

- 109 focused checks and one separately enabled original real-game TIFF check pass;
  21 cases are new. Initial fixture S6966/dead-assignment S1854 were repaired with
  narrow successor gates. Final tests620/0 and Windows332/0 have no scoped findings;
  initial portable928/0 and Windows333/0 remain recorded, global debt remains open.
- Both actual CLI payloads preserve all 21 preceding descriptors/schema/help and
  report 54 entries. Two actual bitmap/archive workflow smoke outputs pass.
  Post-build scoped WinUI review finds no blocker; native interaction is unverified.
- 26 frozen source/test/catalog inputs match committed source and their respective
  validated builds; three artifacts and exact unchanged clean pin are bound.
  Inherited indexes/READMEs/locks/raw peer bytes remain unchanged.
- Closed own logs compress losslessly from 1,729,491 to 59,191 bytes; own successful
  CAS input retired, no build payload copy or routine backup.
- Native export/replacement/cleanup retry, conditional registration, existing
  buffering/cancellation limits and wider fidelity/quality/platform/licensing/release
  remain open. The complete program remains active.

[Source-bound receipt](docs/validation/nmt-extraction-bitmap-registry-20261011.json).

Previous NMT `89dc6a3e`: common GUI/CLI inner audio dispatch executes registered managed
formats through one admission-adapter type and the unchanged handler. Seventeen
managed families plus companion-dependent SEQ join the registry together. WAV is
container copy, PSS keeps codec admission, and synthesis notices remain. Only a
matched item registration is constructed; conditional formats keep legacy paths.
CLI retirement, GUI workers/leases, bank/cue defaults, payloads and tokens remain.

- All94 selected checks pass without skips, seven new cases. Borrowed sources,
  VAB defaults, exact WAV containers/case, prepared payload/rates, foreign admission,
  cancellation, conditional companions and existing retirement/CLI/script pass.
- Full portable runtime/test927/0 and Windows App-only332/0 compile with no scoped
  findings. Both actual CLI payloads report21 entries,18 audio additions, preserving
  schema, original video/script fields and help. Post-build WinUI review passes.
- Eight frozen runtime/test/catalog blobs match source, three consumer artifacts
  and exact unchanged clean pin. Inherited indexes/READMEs/locks/raw peer remain.
- Closed own logs compress losslessly from984,698 to34,567 bytes; own successful
  CAS input retired immediately, no payload copy or routine backup.
- Native export/source replacement, conditional operations, existing buffering and
  cancellation limits, global warnings/quality/fidelity/platform/release stay open.

[Source-bound receipt](docs/validation/nmt-managed-audio-registry-20261011.json).

Previous NMT `e9c74281`: actual GUI and QB/TRG CLI invoke registered `script.export` and
`script.export.batch`. One existing script handler and Shared sequential processor
preserve captured parses/sources, leases, tokens, callbacks, publication receipts,
output planning and command conventions. Capability schema/video fields remain;
two actual managed script entries are additive, not a complete operation catalog.

- All27 selected checks pass without skips, four new registry cases; unchanged
  QB/TRG compatibility and existing publication/cancellation regressions pass.
- Full portable runtime/test927/0 and Windows App-only332/0 compile with no scoped
  findings. Both actual CLI payloads preserve help/video fields and list scripts.
  Scoped post-build WinUI review found no blocker; global diagnostics remain open.
- Nine frozen runtime/test/catalog inputs match committed blobs and exact clean
  pin. Inherited indexes/READMEs/locks and raw peer bytes are unchanged.
- Closed own logs compress losslessly from984,838 to33,213 bytes. The preceding
  successful CAS input copy (1,076,623 bytes) is retired; canonical mailbox remains.
- Native script export/source replacement presentation, conditional operation
  admission, fidelity/platform/quality/licensing/release and M1-M6/TB1-TB6 remain open.

[Source-bound receipt](docs/validation/nmt-script-registry-20261011.json).

Previous NMT `bbbc7c05`: distinct retained native Blender options sit beside Models/Levels
export and MIDI options beside Audio output. Shared owns reusable presentation;
the window retains settings, picker/admission, sources, jobs and preview lifetime.
The mixed dependency overlay/global source command is removed. Global settings
contain theme/language; expansion remains session-only and MIDI content scrolls.

- Shared537/0 and initial Windows978/0 compile. One new nullable finding repaired;
  final Windows App-only332/0 and actual portable745/0 have no scoped findings.
- Both payloads pass no-GUI CLI smokes with unchanged root help and capability
  schema/operations. Scoped post-build WinUI review found no blocker.
- Ten frozen application inputs match committed blobs and exact clean pin; actual
  Shared WinUI and patched SharpGLTF Release copies/notices match build outputs.
  Inherited staging, READMEs, locks and raw peer bytes remain unchanged.
- Closed own logs compress losslessly from1,780,566 to88,713 bytes; no payload copy.
- Native resizing/long strings/High Contrast, keyboard focus, picker cancellation,
  reentry/close and retained preview/language interaction remain open. Build/manual
  review does not establish GUI acceptance, warning clearance or release readiness.

[Source-bound receipt](docs/validation/nmt-workflow-dependencies-20261011.json).

Previous NMT `38373dab`: one validated GOB chunk copier supplies Shared's independent
seekable snapshots and the existing staged publisher for actual archive-source
browsing and GUI/CLI extraction. The complete reconstructed array remains only
in the explicit compatibility byte API. Checksums, trailers, chain order,
2GB limit, names/counts/callbacks remain. Failed later publication preserves the
prior destination and completed outputs; protected-source aliases are now rejected.

- All50 executed checks pass,18new, including actual streamed configuration bytes
  from each of the three DS carts. Four unchanged corpus sweeps remain unrun.
- Full portable931/0 had four new test-token findings. Corrected tests-only620/0
  and Windows application-only332/0 have no scoped findings; production stayed
  unchanged during the test repair. Existing diagnostic debt remains open.
- Four frozen source/test inputs match committed blobs, three consumer artifacts
  and18 unchanged qualified references. Exact pin, inherited staging, READMEs,
  locks and raw peer bytes remain. No clean-checkout/publish or native GUI claim.
- Closed own logs compress losslessly from1,489,862 to50,199 bytes; no payload copy.
- Codec scratch still scales with individual chunks, and nested parent/index
  memory remains. Native source replacement/storage faults, full buffering/fidelity,
  platform/quality/licensing/release acceptance remain open.

[Source-bound receipt](docs/validation/nmt-gob-cursors-20261011.json).

Previous NMT `e49f4394` integrates owning Strict/mobile/CLI process retirement
with process -> stage -> private input -> source ordering. All148 selected checks
pass,28new, including two identified AMR/Vorbis golden-PCM cases. Legacy contracts
and worldzone/orphan regressions remain. Actual Full portable/Windows compiles
pass; unmarked cleanup, native interaction and global readiness stay open.
[Receipt](docs/validation/nmt-owned-conversion-20261011.json).
Earlier components retain their source-bound receipts in
[the current matrix](docs/application-migration-workflows.md#neversoft-current-migration-october-11).

## Next application work and open gates

Use the [current NMT route dispositions and component receipts](docs/application-migration-workflows.md#neversoft-current-migration-october-11)
for the remaining common implementation and native interaction checks. Avoid
repeating unchanged corpus sweeps. The async retirement repair addresses a
concrete source-lease fault; assigned-job streaming retirement is now qualified
in canonical Shared and adopted by NMT. Its explicit owning conversion entry
now reaches Strict/mobile callers and their stages; unmarked input-cleanup paths
retain their separate existing failure boundary.
The inherited NMT inventory
contains research, tests/goldens, documentation and maintained tools; no inherited
dirty GUI/reader/media runtime implementation remains. Preserve its staged
deletions and root README; do not mass-commit unrelated research as acceptance.

BMT Archive Browser picker adoption is proposed for `BsaExtractorTab.xaml.cs`
and its exact `MainWindow.xaml.cs` service-wiring hunk. Canonical checkout and
hunk ownership still need peer agreement. No BMT source, pin, renderer or R6 work
is claimed. Read the live [coordination mailbox](INTER-SESSION.md) before edits.

| Milestone | Remaining program work |
| --- | --- |
| M1 preservation/traceability | Reconcile inherited application changes; retain original sources, requirement IDs, staging and historical evidence. |
| M2 builds/shell | Remaining consumer adoption and locked recursive builds/publishes; live localization, shared layouts and settings acceptance. |
| M3 browsing/media/operations | Remaining shared workflow extraction, checked/folder/archive jobs, custom-codec native qualification, ownership and bounded-memory coverage. |
| M4 scenes/maps/portraits | Material/animation/world fidelity, BYOS, picking, focus and capture parity; actor and prop portrait requirements. |
| M5 domain/recovery | Bethesda/other applicable records, actors, dialogue, sidecars and independent recovery; portable Oregon Trail processing. |
| M6 quality/rollout | Diagnostics, graphs, callable reviews, documentation, duplicate removal, benchmarks, eligible 0BSD licensing and Windows/Linux/macOS readiness. |

No route is declared complete by a source-only or focused component gate. Keep
missing fixtures/platforms, deferred desktop acceptance and fidelity gaps explicit.
GLB and Blender remain independent; preserve complete clips and bounded loss
reporting. Bethesda is the rendering reference; AWE is the visual-design reference.

## Plan and historical evidence

- [Current execution model and accepted revisions](docs/serial-application-migration.md)
- [Complete application/component matrix](docs/application-migration-workflows.md)
- [Six-milestone completion program](docs/completion-program-2026-09-12.md)
- [AWE common implementation handoff](docs/awe-common-implementation-handoff-20261007.md)
- [Shared requirement ledger](docs/shared-foundation.md)
- [Thumbnail/waveform additions](docs/browser-thumbnail-waveform-scope.md)
- [Export design and ownership](docs/model-export-coordination.md)
- [Original application notes](../Feedback/BMT-NMT-AMT_Notes.txt) and [thumbnail notes](../Feedback/npc_thumbs.txt)
- [Original sources and consolidated handoff](docs/foundation-handoff-2026-09-22.md)
- [Earlier checkpoint history](WORKING-HISTORY.md)

The superseded 4,991-line active record remains intact in Git at `c6a41f9b`:
`git show c6a41f9b:WORKING-STATE.md`. Its results belong to their recorded source,
not today's payload. Current component receipts remain in the workflow matrix.
Keep this file limited to active files, exact checkpoints, last verified result
and next action; do not accumulate another chronological ledger here.

## Operating constraints

Use canonical checkouts and ordinary explicit-path Git checkpoints. Preserve
dirty/staged files, intentional deletions, private corpora and peer ownership.
No routine backups, clones/worktrees, payload copies or implicit WSL startup.
Do not mutate source during its build/test. Batch desktop checks only when
available; do not launch windows or steal focus during use. Compress closed own
logs and remove disposable outputs. Public pushes, hosting, packages and releases
remain separate operations. Never access tcrf.net or any subdomain.
