# Brainstorming traceability

**NMT static PSX v6 producer integration (October17):** Source `11397c9b` at unchanged exact Shared `b26448c2` connects the actual parser and preview producer to an application-owned shader through Shared, without a GLB intermediate. The admitted profile is rigid, static, opaque, untextured and explicitly source-unlit; richer inputs keep compatibility. All82focused cases, final Full builds, six source/PDB bindings, two synthetic native captures and original integer picking pass. [Receipt](validation/nmt-psx-v6-static-native-20261017.json). This advances M4 consumer integration. Original-game raster/lighting/texture fidelity, native GUI and full M1-M6/TB1-TB6 remain open. No other consumer pin or Shared runtime changed.

**Application shader texture components (October17):** Shared `b1dd4f7f` exposes the existing prepared base-color mip-zero components and sampler. Three actual synthetic GPU cases discriminate encoded-component interpolation from hardware sRGB decoding and preserve the following stock draw. Full renderer/sample builds and exact source/PDB correspondence pass. [Receipt](validation/shared-base-color-component-view-20261017.json). This advances M4 shared implementation for NMT display-space shading; it does not admit PSX materials, dynamic lighting or a game viewer. No consumer pin changed.

**PSX source-state preservation (October17):** NMT `2e5f0768` retains original v6 lighting mode across rigid/skinned corner batching and direct Shared adaptation without changing existing GLB/public JSON. Eleven new cases and241 unchanged regressions pass, including the fixed original control.PSX; Full portable/Windows builds and two synthetic Khronos checks pass. [Receipt](validation/nmt-psx-v6-lighting-attribution-20261017.json). This closes the identified metadata loss for complete v6 corner domains; M4 native shader/producer integration and game rendering fidelity remain open.

**Direct PSX structural conversion (October17):** NMT source `f5693716` copies emitted v6 geometry, complete skin palettes and existing linear/step tracks into Shared without GLB serialization. Seventeen new cases and201 unchanged DDM/DFF regressions pass; actual portable/Windows app builds contain the adapter. [Receipt](validation/nmt-psx-v6-scene-adapter-20261017.json). M4 native producer integration, original lighting/material effects and game/GUI fidelity remain open; preview/export admission is unchanged.

**NMT native route integration (October17):** Source `33cee4e4` adopts exact Shared `b26448c2` and forwards optional application shaders through existing preview and independent PNG lifetimes. Full consumer builds,18planning cases and two actual offscreen consumer captures pass;17PDB bindings match. [Receipt](validation/nmt-native-scene-route-forwarding-20261017.json). This advances M4 consumer integration; actual GUI, PSX shader production and complete committed NMT source closure remain open.

**Retained output preservation (October17):** OTV source `66b21e6` uses the already-pinned Shared stage for retained WAVE copies and closes original inputs before publication. All17focused cases pass, including9new interruption/cancellation/ownership checks; Full portable and Windows builds pass. [Receipt](validation/otv-retained-wave-publication-20261017.json). This narrow M3 regression repair does not complete OTV migration or GUI acceptance.

**Native shader implementation checkpoint (October17):** `068a5d88` extends the existing scene host with its unchanged152-byte posed vertex layout, coherent normal status and borrowed prepared material tables. Nine portable and six synthetic native cases pass, including independently calculated Lambert lighting and following stock-state continuity. [Receipt](validation/shared-scene-material-bindings-20261017.json). This advances M4 shared implementation; application shader adoption, game parity and the remaining M1–M6/TB1–TB6 requirements stay open.

The [shared-foundation ledger](shared-foundation.md) distinguishes code actually
shared from application implementations retained during earlier navigation work.
Pinned submodule source builds replace the earlier mandatory package-adoption
decision. All functionality rows remain subject to component-level parity checks.
The [application workflows](application-migration-workflows.md) track each tool's
adoption sequence, current checkpoint and remaining UI/processing work.
The [native viewer migration](native-viewer-migration.md) records the requirement
to use native shared presentation and rendering in place of the planned common
embedded-browser backend. Existing browser previews remain temporary compatibility
paths; their presence is not native viewer migration evidence.

The later [thumbnail and waveform addition](browser-thumbnail-waveform-scope.md)
extends the unfinished Foundation program. Scope IDs TB1–TB6 map List/Thumbnail
modes, search and tooltips, audio/video tiles, persistent caching, resolved idle
actor portraits, interactive waveforms and acceptance to existing milestones 3–6.
These requirements are pending additions, not a new program or completed features.
All existing rows and accepted application checkpoints below retain their status.

The [accepted scene foundation](native-viewer-migration.md#accepted-scene-foundation)
now includes GPU buffer readback, the 12-PSO/52-readback pixel gate, strict PNG
preparation, portable camera math including [orbit/pan/dolly](camera-navigation.md),
posed bounds/framing and atomic CPU pose/normal sampling. The paired
renderer also passes eleven analytic native frames with complete GPU attribute
checks, including cancellation, failed sampling, camera changes and remounting. Its combined
main build is separately qualified; it is not another native run or an application
pin update. The shared [native scene control](native-scene-view.md) also passes
three actual presentation/source-ownership/callback processes, including stale
cancellation, late cleanup failures and mounted retirement. The additional public
preparation gate passes factory failure, corrupt-PNG admission and retained cleanup
failure through healthy replacement. The animation transport foundation passes
42 clock/interval and ownership cases on Windows and Linux. The
[native animation gallery](native-scene-animation-gallery.md#validation) passes
14 actual control, seven physical gesture and five pending-source shutdown checks;
the composed build and separate stock media/presentation regressions pass.
The portable [inspection selection controller](inspection-selection.md) passes
39 new cases on Windows and Linux, retaining exact target identity and history
while rejecting stale queries. The shared [posed-triangle provider](scene-triangle-inspection.md)
adds 35 passing cases on both platforms, using complete deformed positions and
preserving original placement identity. The isolated native camera candidate
`8a0f36d` passes 25 pointer cases, six rebinding checks and one natural-playing
orbit check, including normal source/native retirement. Browser leases, remaining
camera input/lifecycle checks, native inspection admission and visibility,
highlighting and shared map/application adapters remain outstanding.
These shared development checks do not complete an application's viewer migration.

This maps every distinct request in the supplied two-part brainstorming document
to the approved program. The program supersedes the brainstorm where it made a
more precise decision. Status and acceptance limits are maintained in
[the coverage ledger](program.md) and [verification report](verification.md).

| Original idea | Program IDs | Existing implementation and selected integration | Evidence or remaining work |
| --- | --- | --- | --- |
| Select a folder or archive in an asset browser | M1.1, M3.1–M3.3 | BMT `ExploreSourcePlanner`/`BethesdaBrowseSource`; application-owned source adapters | BMT/NMT folder and archive flows exercised; AWT folder and InstallShield 5/7 archive flows integrated with Windows GUI and published Linux checks |
| Separate Data, Maps, and Assets within the main workspace | M1.1 | Shared `ExploreShell`, preserving each application's native panes | Windows navigation checks; capability-specific domain panes remain application-owned |
| Keep Records and Dialogue and expand NPC data | M1.1, M4.3 | Existing BMT `SingleFileTab` and actor renderer; new `ActorInspector` | Statistics, inventory provenance, level candidates and dialogue playback checked |
| Preserve both 2D and 3D map viewers | M1.1 | Existing BMT native map panes stay mounted in Explore | Navigation preservation checked; full map corpus/rendering matrix pending |
| Mesh, audio, texture, and video previews | M2.1, M2.2, M3.1–M3.3 | Shared native transport/image controls plus portable contracts; AWT Audio/Archive/Scripts and BMT asset/dialogue audio use shared media ownership; NMT combined native audio/video and OTV image increments integrated | AWT45 Audio/Archive plus 27 dialogue checks; BMT82 asset-audio plus 49 dialogue checks; NMT VID seek/replay/lifetime, WAV and toolbar gates; OTV31 image plus 15 responsive checks; remaining callers, bounded decoding and full adapter/media parity pending |
| Borrow Jimmy/AWT texture thumbnails | M1.3 | Shared virtualized tile template/recycling, bounded newest-first loading and LRU cache; AWT Textures uses the shared gallery | Nine shared scheduler/cache tests; six isolated and eight combined gallery checks; AWT clean build/publish and 13 application checks, with duplicate template/handler removed; other gallery adapters pending |
| Propagate the opened source between panes | M1.1, M1.4 | Window-owned `BrowserSession` with source generations and leases | Replacement, cancellation, retained reads, GUI source propagation |
| Keep recovery inputs independent | M1.2, M2.6 | Dedicated Recovery panes and existing operation settings | BMT GUI verifies Explore changes leave recovery inputs intact |
| Group build repacking under Recovery | M1.2, M2.6 | Existing Xbox 360 repacker retained | Regression coverage now exists where there was none: a frozen 7-phase output oracle and the first 8 tests for `Core/Repack/**` ([repacker-baseline.md](repacker-baseline.md)). Provenance is the artifact's recorded fixture, head and ffmpeg build. One fix-required defect found and recorded; PS3 repacking still excluded |
| Use texture selection for DDX conversion | M2.5 | Existing `AssetSelection` path rules and BMT `AssetExportService`; fixed-catalog check state is a separate shared contract | Existing include/exclude, deduplication and provenance tests retained; AWT Archive adoption adds no texture checkboxes or DDX workflow |
| Select whole folders and individual files independently | M1.3, M2.5 | Shared `AssetCheckSelection<TNode>` owns fixed-tree descendants, exclusions and coherent check state; AWT Archive, BMT Assets and OTV use snapshot-bound adapters with independent preview identity | AWT: six UI selection cases/four exports at `3c6615d`; BMT: 34 UI checks/three exports, eight new adapter tests and seven published Linux CLI checks at `1f420da`; OTV: 50 UI checks/four exports at `31b6bf8`; all original/primary transfers verified; late-discovery semantics remain open |
| Retain DMP-to-ESM conversion | M1.2, M2.6 | Existing converter and donor/reconstruction options under Recovery | Broader recovery acceptance remains pending |
| Hide dump-only raw/gap diagnostics for plugins | M1.1 | BMT native record views retain their input-specific visibility rules | Plugin input navigation exercised; all applicable report combinations pending |
| Remove main-browser output path and add a carver pane | M1.2, M4.1 | BMT Explore has source controls; File Carver has its own destination/options | GUI workflow controls and independent inputs checked |
| Introduce common format interfaces | M2.1, M2.2 | Core asset/media contracts and capability registry | Shared source, PCM, image, video, and export contracts implemented |
| Route NIF, Shadowkey, Oblivion PSP through one mesh interface | M2.1 | Shared normalized scene model, pose/normal sampling and bounded native scene foundation; existing game-specific readers and native extensions preserved | The neutral contract is implemented; these game adapters and rendered parity remain pending |
| Generalize related parsers when layouts permit | M2.3 | Application adapters retain variant detection | Format-by-format layout and regression review pending |
| Organize readers by category, then format | M2.3 | New BMT audio/dialogue/LIP services use media-category directories; `multitool-dev layering` now enforces the order | Measured, not assumed: BMT's tree is already ordered to within **15 of 46,009** judged dependencies once the omitted contract and dispatch tiers are named. Consolidation is those 15, not a tree move. An earlier run said 7 of 21,203 and was an undercount, caused by a resolver blind spot found and fixed afterwards. **AWT behaves the same way (98 → 8) and so does OTV (70 → 1), but NMT does not: 474 crossings survive the right taxonomy, and its two ROM carvers have no valid rank in any linear layering. Three trees of four confirm this row; the fourth is a measured exception rather than an unfinished classification** ([reader-layering.md](reader-layering.md)) |
| Remove manual non-GUI partial classes | M6.4 | Source audit identifies authored partial declarations | New shared independent types split; full application extraction pending |
| Keep conversion outside reader directories | M2.3, M2.4 | Shared Media exporters; BMT sprite orchestration moved into Core | Core-to-CLI sprite dependency removed. The sprite move landed in a media-category directory but is a cross-game orchestrator - one file causing 146 of the first census's 296 crossings - and is now classified as dispatch. Two conversion-out-of-reader crossings remain recorded (`BsaExtractor` to `FormatRegistry`) |
| Normalize before one implementation per output format | M2.1, M2.2 | Shared GLB writer adopted by NMT/AWT; shared WAVE exporter | GLB hierarchy/skin/morph/animation/material tests; full normalized adapter work pending |
| Use the same export route for NIF and SpeedTree | M2.1 | Preserve both existing readers before adapting output | Pending |
| Add Statistics and Inventory beside actor rendering | M4.3 | BMT `ActorInspector`, GUI panels and `esm actor-details` | Authored/inherited/candidate distinctions and no-mesh fallback exercised |
| Generate leveled inventory for a chosen level | M4.3 | Existing level eligibility retained; candidates exposed in inspector | Bounded seeded generation, exact rendered equipment and GUI controls pass Windows gates; 247 focused Linux tests pass; 46 published Linux and Windows commands and two full published Windows actor GUI runs pass |
| Compare all four forks and extract their strongest implementations | M0.3, M1.3, M2.1, M3.1–M3.3 | Baseline inventories; AWT thumbnails, BMT cache, OTV tree semantics, NMT/AWT exports | Shared project families and exact submodule adapters implemented; per-caller adoption documented separately; full consolidation pending |
| Share GUI look and dependency management | M3.1–M3.3, R1 | Shared Core/Media/WinUI projects, optional Direct3D 12 backend, tooling, exact submodule pins, central dependency files and committed locks | Per-application recursive source build and native adoption receipts in the workflow ledger; prior package-only checks remain historical |
| Put workflow options beside their workflows | M4.1 | Explore/export/recovery/audio controls; global preferences limited to theme/language | Windows controls exercised; NMT migration passes 13 Windows tests and 12 Linux tests with one explicit registry skip |
| Centralize application strings for localization | M4.2 | Shared `StringCatalog`, en-US resources, pseudo-localization and invariant JSON | Infrastructure and new GUI strings implemented; full GUI/CLI/viewer extraction pending |
| Expose portable GUI functionality through CLI | M3.5 | Existing commands retained; new asset/dialogue operations and OTV portable CLI | Published Linux binaries checked for all four applications; full capability/operation inventory pending |
| Generate visual and textual dependency graphs | M6.1 | DevTools project/package/type/static-call analysis, JSON/text/DOT/SVG | The historical [scene/selection snapshot](neutral-scenes.md) has 1,292 nodes and 5,004 edges with eight explicit unresolved edges; imported binding inputs are separately hashed; these counts exclude later scene-foundation additions, and current combined WinUI, DevTools and application coverage remains outstanding |
| Review every method's complexity and improve bottlenecks | M6.2, M6.3 | Source-hashed review queues and invalidation | The historical scene/selection inventory has 452 callables; four ledgers cover its 143 callables in 29 selected files, including the [32-callable selection review](reviews-browser-selection.md); the separate [retirement review](reviews-retired-resource-disposal.md) covers 15 callables; these are scoped counts, not current scene-foundation or repository-wide coverage |
| Run ReSharper type extraction and cleanup | M6.4, M6.6 | Pinned ReSharper command tools; new shared type extraction | Shared .6 cleanup/inspection completed with explicit diagnostic decisions; subsequent increments and full application pass remain open; GUI type extraction not claimed |
| Resolve Roslyn/Sonar and Visual Studio diagnostics | M6.6 | Existing compiler analyzers retained; fresh diagnostics required | New diagnostics fixed during work; full backlog pending; installed VS Community lacks Enterprise clone analysis |
| Find duplicate code | M6.6 | Pinned PMD CPD, exact source manifests | Initial shared run has five raw-string lexer gaps; no clean-coverage claim |
| Remove unnecessary AI credits, decorative prose and revision stories | M6.5, M6.7 | Current authored files describe behavior; preserve required provenance | Broad current-file prose audit pending; approved program preserves Git history |
| Standardize American English | M6.5 | New authored prose and localization defaults | Full existing-source review pending |
| Document every method, including private methods | M6.5 | XML documentation plus authored callable audit | The new 32-callable selection scope has zero XML findings, including private helpers and test constructors; its XML-only follow-up preserves executable lines; broader source/application coverage remains pending |
| Review permissive licensing and imported obligations | M6.7 | New original shared code is 0BSD; package/license inventory | Existing/imported terms retained; complete ownership and distribution review pending |
| Match and play dialogue audio | M4.4, M4.5 | BMT plugin/INFO/response/voice/provenance resolver; verified AWT scene adapter | BMT real audio export/play/pause/seek and explicit ambiguity; AWT verified scene-table GUI playback and Linux JSON/export checks pass |
| Render the speaker with dialogue animation and lip sync | M5.1, M5.2 | Verified FO3/FNV LIP decoder and inspector; existing actor renderer retained | LIP comparison, TRI topology binding and EGM shape-domain fixture checks pass; native clock/setting and the documented Eee/Ee compatibility mapping pass 25 staged tests; actor playback integration remains pending |
| View Skyrim DialogueViews XML alongside records | M5.3 | Optional folder/ZIP sidecars, XML preservation, diagram nodes/routes/stale links | Parser/CLI and GUI geometry/navigation checked; complete table-cell styling pending; treated as Creation Kit diagrams, not prototype backups |

The accepted selection increment and integration of three files plus the gitlink are
recorded in the [AWT workflow](application-migration-workflows.md#accepted-archive-check-selection).
Its native Archive input checks, published ASE export, retained WebView model
sanity and exact Linux Core run are distinct evidence. They do not complete the
other browser adapters, export orchestration or native renderer migration.

CorpusTool assists fixture preparation. Its redesign, OTV native game reconstruction,
future PS3 repacking, history rewriting, and public release publication are outside
the authorized implementation increments described here.
