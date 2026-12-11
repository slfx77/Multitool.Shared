# Modernization coverage

**Current milestone completion target is December 31, 2026.** The owner updated the target on November 18. The [December delivery plan](../WORKING-STATE.md#december-31-delivery-plan) orders the remaining workflows and links to the 24-row checklist. Historical dates below identify earlier checkpoints. Windows GUI/CLI, Linux CLI, all original requirement IDs and TB1–TB6 remain in scope.

The [shared GUI and processing foundation](shared-foundation.md) is the current
architecture and component-adoption ledger. During migration, every application
must converge on the latest canonical Shared through reviewed submodule updates.
Once complete consumer adoption is stable, versioned NuGet packages replace
submodule consumption. Actual common control and controller implementations
remain required. Rows below retain prior feature evidence; an
application-owned view preserved by Explore is not a completed shared component.

This ledger tracks the approved program against implementation and verification.
An implemented parser, a passing build, and verified GUI behavior are separate
claims. Pending work remains part of the program until its acceptance evidence exists.
The [brainstorming traceability table](brainstorming-coverage.md) maps every distinct
original idea to these program requirements.

The accepted [September 12 completion sequence](completion-program-2026-09-12.md)
updates execution order after the handoff while retaining these requirements and
the thumbnail/waveform additions.

The September 14 [architecture review and serial application migration](serial-application-migration.md)
further refines sequencing: plan shared layouts, behavior and adapter contracts
against all four applications, then complete consumer passes one application at a
time. This preserves the requirements and separate implementation, integration and
acceptance states below.

The approved [October 7 progress-reconciled completion plan](serial-application-migration.md#october-7-progress-reconciled-completion-plan)
separates common application migration, shared rendering/conversion fidelity and
acceptance/release work. After AWE's common implementation, builds and focused
portable checks pass, unrelated NMT background migration may proceed while AWE
desktop checks and advanced fidelity remain explicitly open. This changes
sequencing, not the scope or completion state of any requirement below.

The [active-work record](../WORKING-STATE.md) identifies current Git commits,
checkouts and changed files. The [video archive continuation](completion-program-2026-09-12.md#video-archive-ownership-and-preview-retirement)
separates implementation, consumer integration and acceptance. Historical build,
codec and native results below retain their original source boundaries.

## Current architecture and adoption boundary

The accepted consolidated completion plan retains all rows below. Its
[source-hashed route/component map](architecture/shared-workflow-design.md)
provides current route dispositions and ordered AWE, NMT, BMT and OTV checklists.
Historical measurements below remain tied to their original source. In
particular, the current Bethesda route census includes the classic raster/layer
Maps path; the earlier measured absence of classic maps is not its current route
inventory and does not establish current per-game rendering acceptance.

| Scope | Shared implementation | Consumer integration | Acceptance |
| --- | --- | --- | --- |
| Retained ASE texture input streaming (M3) | Shared `1fac23d` provides bounded seekable temporary snapshots, exact hashes and explicit ownership | AWE `f46be31` / `24efa31` removes complete non-PNG companion arrays and forward-only OMT memory copies | Locked builds and 28 Core / 89 AWE focused cases pass; final 11 affected cases and Windows build pass. Actual archive/native textured ASE preview passes. [Scope and remaining limits](retained-ase-texture-streaming.md); broader lifecycle, corpus and release gates remain open |
| Native image capture and reproducible viewport commands | Shared `827bd1f` owns live readback, PNG processing, portable view state, JSON, capture controls and offscreen replay | AWE `45fde23` pins Shared and supplies Models/Levels source recipes plus `capture --view-state` | 88 focused tests pass across the scoped batch; copied command reproduces the retained 553×439 orthographic/wireframe animated ASE frame exactly after the alpha correction. Menu, paused-state retention and clipboard-after-close checks pass. [Active work](../WORKING-STATE.md) records exact revisions and build status; richer fixtures, keyboard/locale, other consumers and release gates remain open |
| Workflow registration, injected context and shared layouts | Shared `e8ef7f1` implements retained pane/route registration using existing shell/lifetime owners | AWE `2a6e81e` / `4a50477` passes scoped route adoption; existing context/localization remain | Architecture gate passed at `7ff5a25`; [Shared registration](explore-registration-native-20260914.md) passes 10 native cases / 69 assertions at `4a50477`. [AWE native adoption](awt-explore-registration-20260914.md) passes all three segments and eight reviewed captures; status adoption has separately recorded scoped consumer acceptance; broader context and publish gates remain open |
| Workflow status and captured authority | Shared `64862fdd` retains bounded pane slots and publishes settled successful presentation | AWE `3e54e624` commits captured snapshot/request services and passes corrected GUI Build 2 | [Shared status checks](workflow-status-ownership-20260914.md) pass Core 673/6 and native 15/107; AWE Build 2 passes with 20 emitted application warnings; actual native footer/routing passes 786 observations / 43 exact readings and eight reviewed captures, with broader request races and visual gaps retained |
| Exact-snapshot catalog loading | Shared `281c7ab` owns the extracted loader and stale-request guard | AWE `ef8e979` removes the local copy; seven folder bindings use Shared | Core647/AWE605 ordinary cases pass, scoped native Models source/inspection/navigation/shutdown passes; [current results](shared-catalog-load-20260914.md). Full migration/platform/release gates remain |
| Custom decoded-media bridge | Shared `fd4fc9a` implements owning track/sample/session contracts, serialized bounded decoding, PCM indexed seek and one MediaStreamSource bridge with native command/lifetime handling | Game-specific playback paths and application pins retained; ordinary AWE file playback remains appropriate | 51 Core / 84 Media checks pass at recorded portable checkpoints; current gallery builds and two identical-payload native runs pass 11 checks each, including replay, overlapping targets, departure and retirement. [Working state](../WORKING-STATE.md) records source, memory limits and remaining codec, pixel/A-V, failure-injection and consumer gates |
| Collapsible panels | Shared native composition and responsive selector; `bc7a71e` adds readable splitter names, with corrected French 14/143 at `9322344`; production unload suspension remains `fe610d3` | AWE `b646235` / `fe610d3` passes Models integration and normal shutdown; historical Scenes remains `4404803` / `bc7a71e` | [Shared lifecycle Probes 12/13](splitter-lifecycle-native-20260914.md) pass 15/164 twice at `4a50477`, preserving original naming/ownership checks and all failed attempts. The [Models report](awt-direct-model-catalog-race-20260914.md) retains the earlier AV. AWE routing passes its separate scoped gate at `2a6e81e`; status acceptance is recorded separately, while other consumers, locale gaps and broader fidelity remain open |

The Models record retains portable 615 passed / 191 explicitly filtered at
`1eccd0a` / `bc7a71e`; Windows-only changes and the `b646235` / `fe610d3` native
rerun do not relabel that suite. Native Models integration does not force the
catalog race; controlled portable tests establish request ordering. Shared
`4a50477` closes the focused native lifecycle and routing gates; AWE `2a6e81e`
passes [scoped route adoption](awt-explore-registration-20260914.md), where the
status gap was observed. The [status increment](workflow-status-ownership-20260914.md)
is now committed and passes separate Shared and AWE build/native checks. The
earlier route build's 23 emitted warnings do not erase its 25 dependency
warnings from the earlier build; only the new CA1861 is repaired.
The [lifecycle report](splitter-lifecycle-native-20260914.md) preserves all failed
attempts and qualified source observations. No original requirement or TB
completion state changes with these scoped results.

## Baseline

Source snapshots include tracked modifications and nonignored untracked source.
Original working state is preserved in immutable snapshots and integration backups.
OTV metadata was first recovered in a copied checkout, retaining its original HEAD
and reading original objects through a Git alternate. A later independent copy
verified that the original metadata lacked only the `refs` directory. After backing
up and hashing its metadata, creating that empty directory restored the original
repository. Its HEAD remains unchanged, existing metadata file hashes match, and
connectivity checks pass. The repair receipt is
`TestOutput/pending-submodule-foundation/otv-original-metadata-repair.json`.


The repositories were relocated to `C:\dev\Multitool` on 2026-09-11 and two were renamed:
`Xbox360MemoryCarver` is now `BethesdaMultitool` and `JimmyPCTool` is now `AweMultitool`.
Original HEADs and every recorded identifier are unchanged. Directories under
`.worktrees/` and `.worktrees/.integration-backups/` retain their original names on disk
and are cited by those names throughout this ledger. The repair and its evidence are
recorded in [verification](verification.md#repository-relocation-and-substrate-repair-2026-09-12).

| Application | Original HEAD | Snapshot source files |
| --- | --- | ---: |
| BethesdaMultitool | c94ac2f1c18922919a231f689238bb768e427191 | 5,151 |
| NeversoftMultitool | 83b7ec3d3d9d8930c951b745a3400cdd411ed296 | 3,619 |
| AweMultitool | 2a4a8503df7bbfc2cc406f7781bf49f95ea13402 | 498 |
| OregonTrailViewer | 94cd669df0cbd11350ff7038ceaa0cc422d01332 | 1,132 |

The immutable baseline manifests are local under `.worktrees/`. Snapshot file counts
include configuration and documentation, not just application source. Existing
corpus changes belong to the baseline and must not be reverted or included as new
modernization work.

## Coverage and acceptance

| ID | Requirement | Existing implementation / selected approach | Acceptance | State |
| --- | --- | --- | --- | --- |
| M0.1 | Preserve working state | Isolated current-source snapshots and conflict-checked integration | Hash manifests; original source remains unchanged until integration | Implemented |
| M0.2 | Recover OTV Git metadata | Copied metadata validation followed by original empty-refs-directory repair | Original HEAD, unchanged metadata hashes and connectivity verified | Verified; source content unchanged by repair |
| M0.3 | Record current build, CLI, export and fixture baseline | Existing checks per app plus generated inventories | Fresh versioned logs and explicit missing fixtures | In progress |
| M1.1 | One Explore source for Data, Maps and Assets | BMT rich SingleFile plus AssetBrowser composition | Source propagation, record selection, native map and navigation preservation | Native sidebar, one source toolbar, retained selection and compact layout verified. All four applications measured live against real sources ([explore-matrix.md](explore-matrix.md)): one source populates every destination each implements, with BMT's 2D and 3D map panes both mounted. Rendering parity per pane remains M2/M3 work. **The one-or-two-source-kinds limit this row carried is now closed** ([explore-breadth.md](explore-breadth.md)): NMT 16 of 19 families, BMT all 13 classic games plus the plugin, AWT both cabinet generations, OTV both input shapes. BMT's Maps is empty for every classic game - the worldspace map is plugin-specific - so "one source feeds Data, Maps and Assets" holds for the plugin kind and not for the classic ones. Three NMT families are absent from the corpus and remain a named gap |
| M1.2 | Independent recovery inputs | Dedicated File Carver plus existing recovery tools | Explore changes do not change recovery jobs | Implemented; GUI input independence verified |
| M1.3 | Virtualized thumbnails and recursive selection | Shared bounded newest-first worker and LRU cache, existing tri-state nodes | Visibility recycling, exclusions, no duplicate exports, bounded memory | BMT/AWT adapters and nine shared tests pass; same-path and empty-source GUI refresh verified. Shared `f280ba0` adds optional operation checks and actual shared table behavior; NMT `2312cce8` adopts the retained video List/Thumbnail/filter presentation. This source candidate and its 34 new portable cases remain unrun; see [current boundary](completion-program-2026-09-12.md#shared-tables-and-nmt-video-browser-candidate). |
| M1.4 | Source lifetime | Shared BrowserSession snapshots and asynchronous leases | Cancellation, concurrent release and late decoder lifetime tests | Verified portable tests |
| M2.1 | Normalized mesh export | Preserve NMT/AWT scene and material/animation extensions | Neutral adaptation for **NIF, SpeedTree, Shadowkey and Oblivion PSP**, plus preservation of existing scene/material/animation paths. SpeedTree can reuse NIF composition; Oblivion PSP first needs geometry decoding. Missing reader support remains an implementation gap rather than reducing the approved scope; see the boundary note below | NIF adapter written at the `GlbWriter.BuildGltfScene` boundary and mutation-tested, with a corpus parity gate; Shadowkey carries **193 of 226** retail records; SpeedTree carries **0 of 10** retail trees, every one declining on maps beyond diffuse, so the binding constraint is multi-map material support in shared `Core/Models` and not vegetation semantics. **Multi-map materials landed in shared `Core/Models` on 2026-09-12** — normal, metallic-roughness, specular (`KHR_materials_specular`) and occlusion bindings, emitted to their own glTF channels, mirroring exactly what the native writer already does so nothing is synthesized. The trees still carry 0 of 10, and measuring the remaining step reframed it: the native `GlbWriter.GetOrCreateMaterial` is **534 lines** of interdependent policy whose outputs the bindings need, so the step is **extracting shared material preparation**, not editing a census. The extraction and shared preparation use are now authored in isolated Bethesda `59c63252d1d983f919d1d01bfc30b205965fc0a9`, with 16 unexecuted cases; this does not change the 0-of-10 measured boundary. Still pending: compiling and validating that extraction, production adapter integration behind a stronger per-vertex corpus gate and a Khronos receipt, and preservation of existing Granny export paths at their own adapter boundaries |
| M2.2 | Normalized image/audio/video | RGBA8, streamed PCM and video contracts; shared WAVE exporter | Bounded buffers, clipping, cancellation, adapter parity | Contracts/WAVE exporter implemented. Bounded PCM and envelope/lifetime helpers pass on recorded Windows/Linux portable payloads; shared native waveform compiles, and AWT has an unvalidated application adapter. Native interaction, whole-payload extraction removal and consumer acceptance remain open; see [combined checkpoint](completion-program-2026-09-12.md#combined-implementation-checkpoint) |
| M2.3 | Organize readers and conversion | Contract, then media category, then format, then game-specific adapters, then cross-game dispatch - **five tiers, not three** ([reader-layering.md](reader-layering.md)) | `multitool-dev layering` against a tracked per-repository policy, plus unchanged parser/export behavior. **Not** `dependencies check`: that validates central NuGet versions and cannot express a layering rule, so the enforcement this row named did not exist and was built here | Enforcement implemented and mutation-tested (40 cases). Shared repository clean: 497 dependencies judged, 0 violations. BMT `b29007b2` repairs five of nine allowance pairs; canonical policy adopts `940cc1e`. The retained peer report classifies **2,321** files, judges **47,221** dependencies, and has zero unclassified files or unallowed violations. **Four allowance pairs remain** (18 allowed dependency records), so M2.3 stays incomplete. Foundation reviewed the committed repairs and policy/report correspondence without repeating the inventory or application suite. Earlier 15-crossing measurements and resolver limits remain in [reader-layering.md](reader-layering.md). Policies now exist for all four applications and the shared library. OTV measured: 54 files, 998 dependencies, 1 crossing (70 on the first pass, all three causes my own misclassification). AWT measured: 215 files, 2,768 dependencies, 2 crossings. **NMT measured: 1,477 files, 22,069 dependencies, 474 crossings over 120 dispositioned file pairs - the first tree where naming the right tiers did not resolve it, and 14 of those pairs have no valid rank at all** |
| M2.4 | Remove Core-to-CLI orchestration | Move sprite/media operations to portable service layer | No Core references to CLI; thumbnail parity | Sprite pipeline moved to Core; focused parity tests pass |
| M2.5 | DDX gallery conversion | Checked identities captured with source leases | Exclusions, relative paths, per-item failures, successful outputs retained | GUI/CLI selected export implemented; synthetic failures/path tests pass |
| M2.6 | Recovery/repacker parity | Preserve baseline/donor ordering and existing conversion paths | A frozen per-phase output oracle - relative path, sha256 and byte length for every emitted file - plus tests that re-derive it ([repacker-baseline.md](repacker-baseline.md)) | Baseline frozen before any change: 7 phases, from 42 files to 155, captured against the full 4.8 G retail Xbox 360 build and shown deterministic across two runs. `Core/Repack/**` went from **0 tests to 8**. The freeze found a fix-required defect and it is now **repaired**: the retail `update.esp` was absent from every converted build while the run reported success, because `EsmProcessor` lacked the endianness guard its sibling caller has and `RepackAsync` set `Success` without consulting any phase. The plugin is now copied through byte-identical, per-phase failure reaches `RepackResult`, and the two frozen-defect cases are **inverted rather than deleted**. The 246 MB ESM conversion is byte-identical to its frozen hashes, which is what proved the guard surgical. The four large BSAs and an order-independent oracle are still pending |
| M3.1 | Adopt shared foundation in AWT | Shared shell and sources with existing media views | Windows GUI, portable CLI, pinned recursive source builds. **Phase 4.0 prerequisite met**: the shared projects are now in AWT's solution, without which a purged tree fails its GUI target on `PRI252` ([phase4-prerequisites.md](phase4-prerequisites.md)). Note AWT's solution build is **19 warnings, not zero**, so the "any delta is unambiguous" rationale for going first needs a freshly measured baseline | In progress: current runtime integration is AWE `3de7d42` (tested `da60d70`, records `73a8445`), exact Shared `31605bc`. Native shared shell, browsing, media, images, map/scene presentation, inspectors, jobs and editable export destinations are adopted in recorded workflows. Files resolves verified source-bound idle portraits; native GLB transmission is now implemented and adopted with portable/GPU and actual AWE rendering/inspection/retirement evidence. See [transmission scope](native-surface-transmission.md). Static transmission with animated texture transforms is now integrated through native preview, thumbnails and independent export paths; see [animated transmission evidence](animated-transmission-materials.md). Remaining renderer fallbacks, other actor profiles, complete GUI/lifecycle/corpus quality and locked publish/platform gates keep migration incomplete. Historical package/pin-only results remain in [phase4-gate1.md](phase4-gate1.md); use [current consumer record](application-migration-workflows.md) and WORKING-STATE for exact current evidence. |
| M3.2 | Adopt shared foundation in NMT | Shared shell/source lifecycle with existing render backends | Existing mesh and CLI compatibility gates | 63 focused Windows/Linux tests, folder/JAR GUI and native preview verified; published Linux GLB byte-identical to Windows. **Gate 1 measured, commit withheld**: suite totals are identical (8,923 total, same single known failure) but warnings go 685 → 702. All 17 are vendored SharpGLTF entering the build graph for the first time via `Media`; Reanalysis corrects the earlier 248 figure: 164 application and 357 test warning identities are unchanged, with 17 imported additions (521 → 538 distinct). These exact upstream warnings have a documented exception; the failed suite, unmeasured publish and mixed Debug/Release dependency build keep the full gate open ([phase4-gate1.md](phase4-gate1.md)). NMT `2312cce8` additionally adopts Shared `f280ba0` tables and video browser controls from its complete source checkpoint. Existing CLI/controller bodies are preserved; cached posters, current builds, tests and native acceptance remain open ([source increment](completion-program-2026-09-12.md#shared-tables-and-nmt-video-browser-candidate)). |
| M3.3 | Portable OTV CLI | Managed PE provider, stable asset identities, conversion operations | Synthetic PE/CLI/MIDI tests plus Linux execution | Verified Windows/Linux and integrated into original checkout |
| M3.4 | Portable OTV MIDI | Explicit SF2/DLS; streamed blocks | Cancellation, bounded memory, no Windows dependency for explicit fonts | Windows tests and explicit-DLS Linux published-binary rendering pass. **Pin checkpoint committed** `c0a10ee`: 34 warnings unchanged, 186 tests identical; full gate unverified because publish was not measured ([phase4-gate1.md](phase4-gate1.md)) |
| M3.5 | GUI/CLI operation parity | Capability inventory and shared operations | Preserved commands, JSON schemas, defaults and exit codes | Shared executable original-asset export and AWT's Archive GUI/CLI adapter are committed candidates; 31 Shared and three application cases remain unrun. Existing cabinet tests and CLI serialization are unchanged. Three actual donor CLI checks establish preserved bytes, Unicode filenames and partial-failure behavior, with the candidate's earlier invalid-size preflight recorded separately. Full inventory, other operations and consumer acceptance remain open; see [current candidates](completion-program-2026-09-12.md#original-export-and-native-startup-candidates) and [runtime baseline](completion-program-2026-09-12.md#runtime-baseline-and-windows-cache-checks) |
| M4.1 | Accessible global/contextual settings | Global theme/language; options beside workflows | Registry migration, portable persistence and visible UI controls | App integrations verified; NMT workflow migration passes 13 Windows tests and 12 Linux tests plus one explicit registry skip |
| M4.2 | Internationalization | en-US catalog, fallback and pseudo-localization | GUI/CLI/viewer string coverage, invariant machine output | Shared infrastructure implemented; full extraction pending |
| M4.3 | Actor Statistics and Inventory | Existing BMT inventory/level resolver | Authored/inherited/leveled distinctions and consistent preview | Statistics, provenance and level candidates integrated; bounded seeded generation, exact rendered equipment and GUI controls pass Windows gates; 247 focused Linux tests and 46 published commands pass; published Windows CLI and two full actor GUI runs pass |
| M4.4 | FO3/FNV dialogue audio | Plugin-local INFO/response/voice/source identity | Missing/ambiguous matches, playback and CLI export | Index/CLI tests, real FNV export and GUI play/pause/seek/repeated lookup/source replacement pass |
| M4.5 | Other verified dialogue bindings | AWT dialogue/audio catalogs and game-specific adapters | Scene-relative bindings and explicit ambiguity | AWT LCP PC scene binding, GUI playback and Windows/Linux CLI verified; other layouts remain unsupported |
| M5.1 | FO3/FNV immersive dialogue | LIP timeline, verified morphs, native actor renderer | Audio-driven seek/pause, deformation resets, corpus fixtures | Strict LIP decoder/CLI/GUI inspector pass 19,405-file comparison; strict TRI/parser/topology and explicit rest-pose binding pass 17 Windows tests including 49 private TRI files and real NIF bindings; the Eee/Ee compatibility repair and staged clock/pose evaluator pass 25 focused tests; actor morph/body/clock integration pending |
| M5.2 | Skyrim FUZ and animation | Verified container/codec and animation adapters | Supported revisions, malformed data and end-to-end fixture validation | Pending |
| M5.3 | Skyrim DialogueViews sidecars | Optional Data/DialogueViews/*.xml in folders/ZIPs | Preserve layout/text and stale links separately from plugin records | Parser/CLI and exact GUI node/route/scroll geometry verified; complete table-cell styling remains pending |
| M6.1 | Dependency graphs | Evaluated project/package and Roslyn symbol/call graphs | JSON/text/DOT/SVG plus explicit dynamic-edge limits | Historical shared graph has 1,444 nodes/4,691 edges and four SVG projections; refresh required for extracted controls and source dependencies |
| M6.2 | All-method complexity review | Authored symbol ledger with change-aware review at the M6 checkpoint | Reviewed time/space/input/external costs; changed methods invalidate reviews | Historical checkpoint covers 373/373 callables; extracted and changed methods invalidate that current-coverage claim, and full application reviews remain pending |
| M6.3 | Measured performance improvements | Scans, selection, archives, thumbnail queues, MIDI, conversion/rendering | Correctness and before/after benchmark evidence | Core path/selection fixes pass Windows/Linux; final overlap benchmark reduces allocation from 74.2 MB to 2.9 MB and median time from 138.1 to 104.2 ms; broader bottlenecks remain pending |
| M6.4 | Type extraction and partial rule | One independent type per file; generator/GUI exceptions | Authored-code audit and builds | Pending full pass |
| M6.5 | XML documentation and American English | Current behavior, parameters/results/errors; no revision storytelling | Authored method coverage and prose review | Applied to new shared code; existing code pending |
| M6.6 | Analyzer and duplicate cleanup | Roslyn/Sonar/ReSharper/CPD with narrow documented exceptions | Fresh actionable-diagnostic triage and zero unresolved defects | Historical InspectCode checkpoint: zero errors, 36 warning decisions and 62 notes; current extraction and full application analysis remain pending |
| M6.7 | Ownership and distribution audit | 0BSD only for eligible code; preserve imported obligations | Source provenance and distributed package notices | New original shared code only; app audit pending |
| R1 | Pinned shared source and rollout | Git submodules, direct project references, common production dependency versions and tracked locks | **R1-a owner-reproducible:** fresh recursive clone with the owner's credentials, no sibling checkout, nuget.org only. **R1-b publicly reproducible:** the same anonymously | **R1-a demonstrated for BethesdaMultitool** 2026-09-12 - gitlink committed at pin `276b1643`, submodule resolved from the private remote, and a credential-removed negative control fails on authentication ([verification](verification.md#r1-a-is-now-demonstrated-for-one-consumer-updated-2026-09-12)). AWT and OTV subsequently committed pin checkpoints, but their current clean-checkout builds/publishes remain unverified; NMT's older `cd274212` pin remains staged while its submodule worktree is at `276b1643`. R1-b is a named gap owned by R3 |
| R2 | Platform validation | Windows GUI and CLI, Linux CLI tests and published binaries. macOS support and validation are excluded by the owner's scope decision (see the [completion record](../WORKING-STATE.md)) | Executed platform-specific evidence | Earlier application checkpoints passed focused Windows/Linux publish checks; the final shared-source consumer matrix remains pending |
| R3 | Publication | Separate prepared release action | Notices, package identity and consumer checks complete | Not published |


### Accepted additions

Five additions to the original requirements carry `G-` ids in the [finite delivery checklist](../WORKING-STATE.md#finite-delivery-checklist).
Only the first was written down as its own statement when it was accepted. The other four were introduced as
tags on a checklist row, so that row's criteria are their definition; this table records that, and adds nothing.

| Id | Checklist row | What it requires |
| --- | --- | --- |
| G-BMT-MATRIX | 6, BMT common journeys | Complete BMT's compatibility matrix (accepted November 16, 2026, on the owner's direction). The matrix census maps the work to original ids; its 73 otherwise unmapped functional items keep their item ids under this addition. |
| G-CUSTOM-VIDEO | 9, media correctness | Timestamped custom-video playback on Shared's native clock: named tracks, readiness and timestamps, seek, sync and listening, waveform interaction and retirement, as row 9 states them. |
| G-CLASSIC-MAPS | 12, Shadowkey and Oblivion PSP | Export and adoption coverage and rendering parity for the classic and mobile map readers, with documented lighting, blend and sky approximations, as row 12 states them. |
| G-NATIVE-FIDELITY | 14, native scenes, maps and inspection | Required game rendering, programmable shaders, streaming, visibility and collision, camera, picking and source reveal, focus continuity and capture and replacement parity, with the Performance section the owner asked for on November 11, as row 14 states them. |
| G-DIALOGUE | 18, Fallout 3 and New Vegas immersion | Selected dialogue with its speaker, original lip data and full-actor facial playback: face, body and audio together, pause, seek and reset, replacement and retirement, as row 18 states them. |

### M2.1 adapter boundaries, reconciled 2026-09-12

The approved NIF, SpeedTree, Shadowkey and Oblivion PSP coverage remains in scope.
Implementation boundaries need not correspond one-to-one with format names:
SpeedTree geometry can reuse the NIF path, while Oblivion PSP needs upstream
geometry decoding before a neutral adapter can carry useful content.

The earlier reconciliation excluded Granny because it was absent from two
remaining-work lists. Those lists do not override the approved requirement to
preserve existing rendering and export fidelity. Existing Granny paths remain
within that preservation requirement. Bethesda's `Gr2ModelGlbExporter` and AWT's
Granny implementation require their own adapter boundaries; neither is covered
by changing Bethesda's `GlbWriter` alone.

| Format/path | Recorded implementation and remaining evidence |
| --- | --- |
| **NIF** | Adapter implemented: 22 mutation-tested cases; recorded corpus gate over 120 files, 99 adapted and compared, zero failures. Wiring into the production writer, stronger per-vertex parity and Khronos evidence remain pending. |
| **SpeedTree** | Geometry composes through NIF. The recorded census carries 0 of 10 retail trees because of maps beyond diffuse. Shared multi-map bindings are now implemented; BMT still needs extraction of its 534-line material-preparation policy and a new parity measurement. |
| **Shadowkey** | Adapter implemented; the current recorded census carries 193 of 226 retail records. The earlier "feasible and unwritten" statement is superseded. Declined records and production integration remain explicit coverage gaps. |
| **Oblivion PSP** | The measured format layer exposes archives/chunks without decoded mesh geometry. Reader implementation and fixture validation precede neutral adaptation; this remains outstanding. |
| **Existing Granny paths** | Preserve current geometry, skinning, animation and material behavior during adapter/exporter consolidation at each application's actual boundary. Existing code is not evidence of shared migration. |

**December 10 implementation update.** Bethesda `815afdca` produces textured Oblivion PSP world and placed-object model documents for native composition and scene export. The exact Windows CLI `53f21de9` on Shared `010a88c0` exported `Rhalta_2` from the original January 31 CHD and extracted tree as byte-identical 5,300,684-byte GLBs with 82 textures. The writer reports blend approximations. Row 12 fidelity acceptance and wider coverage remain open. [Export parity receipt](../../BethesdaMultitool/TestOutput/mobile-20261111/row12-s2-retail-20261210/psp-rhalta2-export/parity.json)

These figures are retained implementation evidence, not fresh corpus executions
from the [handoff reconciliation](handoff-reconciliation-2026-09-12.md). An adapter
that declines an input does not satisfy that input's conversion acceptance.

## Fixed decisions

- Four related managed applications are in scope. CorpusTool supports validation.
- OTV native reconstruction, corpus redesign, and PS3 repacking are excluded.
- Existing commits and their identifiers remain unchanged.
- Generator-required partial declarations are permitted and documented.
- FO3/FNV precede other dialogue immersion adapters.
- Production localization initially ships en-US; pseudo-localization validates layout.
- Performance review includes every authored managed method in maintained app,
  shared, tool and test code. Generated/imported exclusions must be accounted for.
- Unsupported formats and unavailable fixtures remain outstanding; placeholders do
  not satisfy completion.

## Verification artifacts

Generated logs, graphs, review queues, corpus evidence, and packages live under
ignored `TestOutput/`. Tracked documentation records the exact commands, scope,
results and limitations. Run local builds through the shared machine lock.

## Applied increments

OTV's verified portable CLI, Explore, preferences, managed resource reader, and
MIDI changes were integrated into `OTWINRe` after Windows and Linux acceptance.
The integration report is `TestOutput/otv-integration-applied.json`; every
overwritten original working file is backed up under
`.worktrees/.integration-backups/OTWINRe/669b82c71f9d481ebac43fccfd959e34`.
A follow-up integration preview at that checkpoint reported no remaining changes.
The later original metadata repair is recorded in the baseline section above.

AWT's verified Explore, portable preferences, thumbnails, shared GLB writer and
scene dialogue/audio increment is integrated into `AweMultitool`. Its report is
`TestOutput/awt-integration-applied.json` (54 changed files); preservation backups
are under `.worktrees/.integration-backups/JimmyPCTool/b79022f4d1334e8694806fe1216f7d86`.
A subsequent integration preview reports no remaining changes.

BMT's accepted Explore, recovery-input separation, selected asset export, actor
inspection, dialogue audio, LIP and sidecar increment is integrated into
`BethesdaMultitool`. The report `TestOutput/bmt-integration-applied.json` records
106 changed files and preservation backups under
`.worktrees/.integration-backups/Xbox360MemoryCarver/8b3e1c34147f4b20afc3270913ef04d2`.
Its follow-up preview was empty before the next TRI increment began.

NMT's accepted Explore, shared GLB export, preferences and workflow registry
migration is integrated into `NeversoftMultitool`. Its report
`TestOutput/nmt-integration-applied.json` records 29 changed files and backups under
`.worktrees/.integration-backups/NeversoftMultitool/e41f634932724ff885e378203feffbce`.
The follow-up preview was empty. The stable-release root README remains untouched.

Bethesda's compact native Explore navigation, retained recovery inputs, wrapping
export controls and explicit feedback are integrated into `BethesdaMultitool`.
The final Windows bundle passes eight native navigation/export checks, and the
same final source passes 247 focused Linux tests and 46 published Linux checks
with all four locks unchanged. The report is
`TestOutput/pending-navigation/bmt-integration-applied.json` (15 changed files);
backups are under
`.worktrees/.integration-backups/Xbox360MemoryCarver/8c1bc10c558f48d2905d0e5278fa22d5`.
See [the navigation report](compact-navigation.md) for binary boundaries and
remaining coverage, including the existing analyzer backlog.

OTV's native Explore navigation and eleven-category checkbox dropdown are
integrated into `OTWINRe`. Its final Windows bundle passes the compact layout,
localized accessibility and keyboard checks. Linux passes 163 tests with seven
explicit platform-fixture skips and the published resource/MIDI checks, with
unchanged app/test locks. The report is
`TestOutput/pending-navigation/otv-integration-applied.json` (12 changed files);
backups are under
`.worktrees/.integration-backups/OTWINRe/3b62fc5eb74a4155a398320158b48bde`.
Original Git metadata was unchanged by that source integration; the subsequent
metadata-only repair is recorded above.
