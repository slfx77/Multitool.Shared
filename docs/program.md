# Modernization coverage

The [shared GUI and processing foundation](shared-foundation.md) is the current
architecture and component-adoption ledger. It replaces mandatory shared-package
adoption with pinned submodule source builds and requires actual common control
and controller implementations. Rows below retain prior feature evidence; an
application-owned view preserved by Explore is not a completed shared component.

This ledger tracks the approved program against implementation and verification.
An implemented parser, a passing build, and verified GUI behavior are separate
claims. Pending work remains part of the program until its acceptance evidence exists.
The [brainstorming traceability table](brainstorming-coverage.md) maps every distinct
original idea to these program requirements.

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
| M1.3 | Virtualized thumbnails and recursive selection | Shared bounded newest-first worker and LRU cache, existing tri-state nodes | Visibility recycling, exclusions, no duplicate exports, bounded memory | BMT/AWT adapters and nine shared tests pass; same-path and empty-source GUI refresh verified |
| M1.4 | Source lifetime | Shared BrowserSession snapshots and asynchronous leases | Cancellation, concurrent release and late decoder lifetime tests | Verified portable tests |
| M2.1 | Normalized mesh export | Preserve NMT/AWT scene and material/animation extensions | Neutral adapters for **NIF and Shadowkey**, with SpeedTree routed through the NIF adapter as composition rather than a third adapter, plus existing visual/export gates. "Travels" denotes Shadowkey and Oblivion PSP per [neutral-scenes.md](neutral-scenes.md), but **Oblivion PSP is impossible today**, so the real set is **two, not four** - see the scope note below. Granny is **not** in this set | NIF adapter written at the `GlbWriter.BuildGltfScene` boundary and mutation-tested, with a corpus parity gate; Shadowkey carries **193 of 226** retail records; SpeedTree carries **0 of 10** retail trees, every one declining on maps beyond diffuse, so the binding constraint is multi-map material support in shared `Core/Models` and not vegetation semantics. **Multi-map materials landed in shared `Core/Models` on 2026-09-12** — normal, metallic-roughness, specular (`KHR_materials_specular`) and occlusion bindings, emitted to their own glTF channels, mirroring exactly what the native writer already does so nothing is synthesized. The trees still carry 0 of 10, and measuring the remaining step reframed it: the native `GlbWriter.GetOrCreateMaterial` is **534 lines** of interdependent policy whose outputs the bindings need, so the step is **extracting shared material preparation**, not editing a census. Still pending: that extraction, wiring the NIF adapter into `GlbWriter.BuildGltfScene` behind a stronger per-vertex corpus gate and a Khronos receipt, and the Granny owner question |
| M2.2 | Normalized image/audio/video | RGBA8, streamed PCM and video contracts; shared WAVE exporter | Bounded buffers, clipping, cancellation, adapter parity | Contracts and WAVE tests implemented |
| M2.3 | Organize readers and conversion | Contract, then media category, then format, then game-specific adapters, then cross-game dispatch - **five tiers, not three** ([reader-layering.md](reader-layering.md)) | `multitool-dev layering` against a tracked per-repository policy, plus unchanged parser/export behavior. **Not** `dependencies check`: that validates central NuGet versions and cannot express a layering rule, so the enforcement this row named did not exist and was built here | Enforcement implemented and mutation-tested (40 cases). Shared repository clean: 497 dependencies judged, 0 violations. BMT measured: **2,209** files classified, 0 unclassified, **46,009** dependencies judged, **15 crossings remain**, each a counted allowance with a disposition. The first run said 7; that was an undercount caused by a resolver blind spot found later and fixed, and the corrected figure is recorded rather than the old one edited away. The reorganization premise did not survive measurement - naming the two omitted tiers took 296 crossings to 7 without moving a file. Repairing the 15 is pending. Policies now exist for all four applications and the shared library. OTV measured: 54 files, 998 dependencies, 1 crossing (70 on the first pass, all three causes my own misclassification). AWT measured: 215 files, 2,768 dependencies, 2 crossings. **NMT measured: 1,477 files, 22,069 dependencies, 474 crossings over 120 dispositioned file pairs - the first tree where naming the right tiers did not resolve it, and 14 of those pairs have no valid rank at all** |
| M2.4 | Remove Core-to-CLI orchestration | Move sprite/media operations to portable service layer | No Core references to CLI; thumbnail parity | Sprite pipeline moved to Core; focused parity tests pass |
| M2.5 | DDX gallery conversion | Checked identities captured with source leases | Exclusions, relative paths, per-item failures, successful outputs retained | GUI/CLI selected export implemented; synthetic failures/path tests pass |
| M2.6 | Recovery/repacker parity | Preserve baseline/donor ordering and existing conversion paths | A frozen per-phase output oracle - relative path, sha256 and byte length for every emitted file - plus tests that re-derive it ([repacker-baseline.md](repacker-baseline.md)) | Baseline frozen before any change: 7 phases, from 42 files to 155, captured against the full 4.8 G retail Xbox 360 build and shown deterministic across two runs. `Core/Repack/**` went from **0 tests to 8**. The freeze found a fix-required defect and it is now **repaired**: the retail `update.esp` was absent from every converted build while the run reported success, because `EsmProcessor` lacked the endianness guard its sibling caller has and `RepackAsync` set `Success` without consulting any phase. The plugin is now copied through byte-identical, per-phase failure reaches `RepackResult`, and the two frozen-defect cases are **inverted rather than deleted**. The 246 MB ESM conversion is byte-identical to its frozen hashes, which is what proved the guard surgical. The four large BSAs and an order-independent oracle are still pending |
| M3.1 | Adopt shared foundation in AWT | Shared shell and sources with existing media views | Windows GUI, portable CLI, pinned recursive source builds. **Phase 4.0 prerequisite met**: the shared projects are now in AWT's solution, without which a purged tree fails its GUI target on `PRI252` ([phase4-prerequisites.md](phase4-prerequisites.md)). Note AWT's solution build is **19 warnings, not zero**, so the "any delta is unambiguous" rationale for going first needs a freshly measured baseline | Earlier package-based folder and InstallShield 5/7 archive acceptance retained; source-build controls and other archive families require their current gates. **Gate 1 (gitlink advance) passed and committed** `24f5348`: 38 warnings unchanged, 577 tests identical ([phase4-gate1.md](phase4-gate1.md)) |
| M3.2 | Adopt shared foundation in NMT | Shared shell/source lifecycle with existing render backends | Existing mesh and CLI compatibility gates | 63 focused Windows/Linux tests, folder/JAR GUI and native preview verified; published Linux GLB byte-identical to Windows. **Gate 1 measured, commit withheld**: the suite is identical (8,923 total, same single known failure) but warnings go 685 → 702. All 17 are vendored SharpGLTF entering the build graph for the first time via `Media`; NMT's own 248 are unchanged, 0 added and 0 removed. Substance passes, wording does not - an owner decision, not a measurement one ([phase4-gate1.md](phase4-gate1.md)) |
| M3.3 | Portable OTV CLI | Managed PE provider, stable asset identities, conversion operations | Synthetic PE/CLI/MIDI tests plus Linux execution | Verified Windows/Linux and integrated into original checkout |
| M3.4 | Portable OTV MIDI | Explicit SF2/DLS; streamed blocks | Cancellation, bounded memory, no Windows dependency for explicit fonts | Windows tests and explicit-DLS Linux published-binary rendering pass. **Gate 1 (gitlink advance) passed and committed** `c0a10ee`: 34 warnings unchanged, 186 tests identical ([phase4-gate1.md](phase4-gate1.md)) |
| M3.5 | GUI/CLI operation parity | Capability inventory and shared operations | Preserved commands, JSON schemas, defaults and exit codes | Pending full inventory |
| M4.1 | Accessible global/contextual settings | Global theme/language; options beside workflows | Registry migration, portable persistence and visible UI controls | App integrations verified; NMT workflow migration passes 13 Windows tests and 12 Linux tests plus one explicit registry skip |
| M4.2 | Internationalization | en-US catalog, fallback and pseudo-localization | GUI/CLI/viewer string coverage, invariant machine output | Shared infrastructure implemented; full extraction pending |
| M4.3 | Actor Statistics and Inventory | Existing BMT inventory/level resolver | Authored/inherited/leveled distinctions and consistent preview | Statistics, provenance and level candidates integrated; bounded seeded generation, exact rendered equipment and GUI controls pass Windows gates; 247 focused Linux tests and 46 published commands pass; published Windows CLI and two full actor GUI runs pass |
| M4.4 | FO3/FNV dialogue audio | Plugin-local INFO/response/voice/source identity | Missing/ambiguous matches, playback and CLI export | Index/CLI tests, real FNV export and GUI play/pause/seek/repeated lookup/source replacement pass |
| M4.5 | Other verified dialogue bindings | AWT dialogue/audio catalogs and game-specific adapters | Scene-relative bindings and explicit ambiguity | AWT LCP PC scene binding, GUI playback and Windows/Linux CLI verified; other layouts remain unsupported |
| M5.1 | FO3/FNV immersive dialogue | LIP timeline, verified morphs, native actor renderer | Audio-driven seek/pause, deformation resets, corpus fixtures | Strict LIP decoder/CLI/GUI inspector pass 19,405-file comparison; strict TRI/parser/topology and explicit rest-pose binding pass 17 Windows tests including 49 private TRI files and real NIF bindings; the Eee/Ee compatibility repair and staged clock/pose evaluator pass 25 focused tests; actor morph/body/clock integration pending |
| M5.2 | Skyrim FUZ and animation | Verified container/codec and animation adapters | Supported revisions, malformed data and end-to-end fixture validation | Pending |
| M5.3 | Skyrim DialogueViews sidecars | Optional Data/DialogueViews/*.xml in folders/ZIPs | Preserve layout/text and stale links separately from plugin records | Parser/CLI and exact GUI node/route/scroll geometry verified; complete table-cell styling remains pending |
| M6.1 | Dependency graphs | Evaluated project/package and Roslyn symbol/call graphs | JSON/text/DOT/SVG plus explicit dynamic-edge limits | Historical shared graph has 1,444 nodes/4,691 edges and four SVG projections; refresh required for extracted controls and source dependencies |
| M6.2 | All-method complexity review | Source-hashed authored symbol ledger | Reviewed time/space/input/external costs; changed methods invalidate reviews | Historical checkpoint covers 373/373 callables; extracted and changed methods invalidate that current-coverage claim, and full application reviews remain pending |
| M6.3 | Measured performance improvements | Scans, selection, archives, thumbnail queues, MIDI, conversion/rendering | Correctness and before/after benchmark evidence | Core path/selection fixes pass Windows/Linux; final overlap benchmark reduces allocation from 74.2 MB to 2.9 MB and median time from 138.1 to 104.2 ms; broader bottlenecks remain pending |
| M6.4 | Type extraction and partial rule | One independent type per file; generator/GUI exceptions | Authored-code audit and builds | Pending full pass |
| M6.5 | XML documentation and American English | Current behavior, parameters/results/errors; no revision storytelling | Authored method coverage and prose review | Applied to new shared code; existing code pending |
| M6.6 | Analyzer and duplicate cleanup | Roslyn/Sonar/ReSharper/CPD with narrow documented exceptions | Fresh actionable-diagnostic triage and zero unresolved defects | Historical InspectCode checkpoint: zero errors, 36 warning decisions and 62 notes; current extraction and full application analysis remain pending |
| M6.7 | Ownership and distribution audit | 0BSD only for eligible code; preserve imported obligations | Source provenance and distributed package notices | New original shared code only; app audit pending |
| R1 | Pinned shared source and rollout | Git submodules, direct project references, common production dependency versions and tracked locks | **R1-a owner-reproducible:** fresh recursive clone with the owner's credentials, no sibling checkout, nuget.org only. **R1-b publicly reproducible:** the same anonymously | **R1-a demonstrated for BethesdaMultitool** 2026-09-12 - gitlink committed at pin `276b1643`, submodule resolved from the private remote, and a credential-removed negative control fails on authentication ([verification](verification.md#r1-a-is-now-demonstrated-for-one-consumer-updated-2026-09-12)). The other three consumers still hold their gitlinks in the index only. R1-b is a named gap owned by R3 |
| R2 | Platform validation | Windows GUI, Linux CLI tests/published binaries, retained macOS support | Executed platform-specific evidence | Earlier application checkpoints passed focused Windows/Linux publish checks; final shared-source consumer matrix and macOS validation remain pending |
| R3 | Publication | Separate prepared release action | Notices, package identity and consumer checks complete | Not published |


### M2.1's adapter set, reconciled 2026-09-12

Two ledgers disagreed. This row previously read "NIF/SPT/Travels adapters", while
[neutral-scenes.md](neutral-scenes.md) states that "Bethesda NIF, SpeedTree, Shadowkey, and
Oblivion PSP adaptation is still required". Those are the same set once "Travels" is expanded, so
the row now names all four explicitly and the ambiguity is gone.

**Granny is deliberately excluded, and that is a recorded decision rather than an omission.** It
appears in neither ledger's remaining-work list. Both BethesdaMultitool and AweMultitool own Granny
code, and BethesdaMultitool's `Gr2ModelGlbExporter` is a *second, independent* GLB writer separate
from `GlbWriter` — so "add a Granny adapter" would not even mean the same integration point in the
two applications. Shipping three adapters against an unexamined four-adapter claim, or building a
fourth against a requirement no ledger states, would both be worse than naming the question:

> **Open for the owner.** Does M2.1 require a Granny neutral adapter? If yes, whose — and for
> BethesdaMultitool it must be placed at `Gr2ModelGlbExporter`'s boundary, not `GlbWriter`'s. If
> no, M2.1 closes at four adapters and Granny moves to M2.2's scope or out of the program.

Until that is answered, M2.1's acceptance is the adapters named in the row above — **but that set
was measured on 2026-09-12 and is smaller than four.**

| Adapter | Measured state |
| --- | --- |
| **NIF** | **Done.** 22 mutation-tested unit cases; corpus gate over 120 real files, 99 adapted and compared against the native writer, 0 failed |
| **SpeedTree** | **Needs no adapter** — the geometry builder and NIF export path already compose. Routed, but **carries none of the 10 retail trees**: all decline on *"Maps beyond diffuse"*. Was blocked on multi-map material support in shared `Core/Models`, not on anything here; **that shared support now exists** and the remaining step is BMT's census |
| **Shadowkey** | **Feasible and unwritten** — the remaining real adapter work. Geometry exists (`ShadowkeyVertex`, `ShadowkeyFace`, `ShadowkeySequence`, `ShadowkeyZoneSceneBuilder`), with no existing route to `GlbScene`, so it is genuine conversion. Vertices are quantized shorts and UVs fixed-point `/256`; the authored domain must be carried exactly or declined, never silently requantized |
| **Oblivion PSP** | **Impossible today, not merely hard.** The entire format layer is 557 lines across three files — an archive reader, an archive entry and a chunked resource reader — with **no mesh, vertex, triangle or geometry type anywhere**. A neutral adapter cannot be written for geometry that is not decoded. This is a format-layer gap upstream of M2.1, not an adapter gap inside it |
| Granny | Open question, unchanged |

**So M2.1's real adapter count is two: NIF, done, and Shadowkey, feasible.** This was measured
before writing adapters 3 and 4 precisely because SpeedTree had just demonstrated that an adapter
can be written, compile, pass its tests and carry nothing. Scheduling an Oblivion PSP adapter and
producing a file that declines everything would have claimed a milestone while delivering nothing.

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
