# Modernization coverage

This ledger tracks the approved program against implementation and verification.
An implemented parser, a passing build, and verified GUI behavior are separate
claims. Pending work remains part of the program until its acceptance evidence exists.

## Baseline

Source snapshots include tracked modifications and nonignored untracked source.
Original working state is preserved in immutable snapshots and integration backups. OTV metadata was recovered only in its copied
checkout, retaining its original HEAD and reading original objects through a Git
alternate. The copied repository passes `git fsck --connectivity-only --no-dangling`.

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
| M0.2 | Recover OTV Git metadata | Copied metadata with original object alternate | Original HEAD and connectivity verified | Verified in copy |
| M0.3 | Record current build, CLI, export and fixture baseline | Existing checks per app plus generated inventories | Fresh versioned logs and explicit missing fixtures | In progress |
| M1.1 | One Explore source for Data, Maps and Assets | BMT rich SingleFile plus AssetBrowser composition | Source propagation, record selection, native map and navigation preservation | Implemented; basic GUI source/navigation verified |
| M1.2 | Independent recovery inputs | Dedicated File Carver plus existing recovery tools | Explore changes do not change recovery jobs | Implemented; GUI input independence verified |
| M1.3 | Virtualized thumbnails and recursive selection | Shared bounded newest-first worker and LRU cache, existing tri-state nodes | Visibility recycling, exclusions, no duplicate exports, bounded memory | BMT/AWT adapters and nine shared tests pass; same-path and empty-source GUI refresh verified |
| M1.4 | Source lifetime | Shared BrowserSession snapshots and asynchronous leases | Cancellation, concurrent release and late decoder lifetime tests | Verified portable tests |
| M2.1 | Normalized mesh export | Preserve NMT/AWT scene and material/animation extensions | NIF/SPT/Travels adapters and existing visual/export gates | Shared GLB writer and fidelity tests implemented; neutral adapters pending |
| M2.2 | Normalized image/audio/video | RGBA8, streamed PCM and video contracts; shared WAVE exporter | Bounded buffers, clipping, cancellation, adapter parity | Contracts and WAVE tests implemented |
| M2.3 | Organize readers and conversion | Media category then format; game-specific adapters | Dependency checks and unchanged parser/export behavior | Pending |
| M2.4 | Remove Core-to-CLI orchestration | Move sprite/media operations to portable service layer | No Core references to CLI; thumbnail parity | Sprite pipeline moved to Core; focused parity tests pass |
| M2.5 | DDX gallery conversion | Checked identities captured with source leases | Exclusions, relative paths, per-item failures, successful outputs retained | GUI/CLI selected export implemented; synthetic failures/path tests pass |
| M2.6 | Recovery/repacker parity | Preserve baseline/donor ordering and existing conversion paths | Existing affected recovery fixtures and provenance checks | Pending |
| M3.1 | Adopt shared foundation in AWT | Shared shell and sources with existing media views | Windows GUI, portable CLI, independent package restore | Folder Explore/settings implemented; Windows build/tests/GUI verified |
| M3.2 | Adopt shared foundation in NMT | Shared shell/source lifecycle with existing render backends | Existing mesh and CLI compatibility gates | 63 focused tests, folder/JAR GUI and textured native preview verified; Linux acceptance in progress |
| M3.3 | Portable OTV CLI | Managed PE provider, stable asset identities, conversion operations | Synthetic PE/CLI/MIDI tests plus Linux execution | Verified Windows/Linux and integrated into original checkout |
| M3.4 | Portable OTV MIDI | Explicit SF2/DLS; streamed blocks | Cancellation, bounded memory, no Windows dependency for explicit fonts | Windows tests and explicit-DLS Linux published-binary rendering pass |
| M3.5 | GUI/CLI operation parity | Capability inventory and shared operations | Preserved commands, JSON schemas, defaults and exit codes | Pending full inventory |
| M4.1 | Accessible global/contextual settings | Global theme/language; options beside workflows | Registry migration, portable persistence and visible UI controls | App integrations verified; NMT workflow registry migration in progress |
| M4.2 | Internationalization | en-US catalog, fallback and pseudo-localization | GUI/CLI/viewer string coverage, invariant machine output | Shared infrastructure implemented; full extraction pending |
| M4.3 | Actor Statistics and Inventory | Existing BMT inventory/level resolver | Authored/inherited/leveled distinctions and consistent preview | Statistics, inventory provenance and level candidates implemented; seeded rolls pending |
| M4.4 | FO3/FNV dialogue audio | Plugin-local INFO/response/voice/source identity | Missing/ambiguous matches, playback and CLI export | Index/CLI tests and real FNV export pass; GUI play/pause/seek/repeated lookup verified; replacement checks in progress |
| M4.5 | Other verified dialogue bindings | AWT dialogue/audio catalogs and game-specific adapters | Scene-relative bindings and explicit ambiguity | Pending |
| M5.1 | FO3/FNV immersive dialogue | LIP timeline, verified morphs, native actor renderer | Audio-driven seek/pause, deformation resets, corpus fixtures | Corpus and engine evidence identified for LIP decoding; decoder/integration in progress; actor morph/body playback pending |
| M5.2 | Skyrim FUZ and animation | Verified container/codec and animation adapters | Supported revisions, malformed data and end-to-end fixture validation | Pending |
| M5.3 | Skyrim DialogueViews sidecars | Optional Data/DialogueViews/*.xml in folders/ZIPs | Preserve layout/text and stale links separately from plugin records | Parser, CLI and GUI implemented; synthetic parser tests pass; layout GUI checks pending |
| M6.1 | Dependency graphs | Evaluated project/package and Roslyn symbol/call graphs | JSON/text/DOT/SVG plus explicit dynamic-edge limits | Baseline graphs generated; current-source regeneration pending |
| M6.2 | All-method complexity review | Source-hashed authored symbol ledger | Reviewed time/space/input/external costs; changed methods invalidate reviews | Inventories and hash invalidation implemented; method reviews pending |
| M6.3 | Measured performance improvements | Scans, selection, archives, thumbnail queues, MIDI, conversion/rendering | Correctness and before/after benchmark evidence | MIDI implementation in progress; broader work pending |
| M6.4 | Type extraction and partial rule | One independent type per file; generator/GUI exceptions | Authored-code audit and builds | Pending full pass |
| M6.5 | XML documentation and American English | Current behavior, parameters/results/errors; no revision storytelling | Authored method coverage and prose review | Applied to new shared code; existing code pending |
| M6.6 | Analyzer and duplicate cleanup | Roslyn/Sonar/ReSharper/CPD with narrow documented exceptions | Fresh actionable-diagnostic triage and zero unresolved defects | Pending full pass |
| M6.7 | Ownership and distribution audit | 0BSD only for eligible code; preserve imported obligations | Source provenance and distributed package notices | New original shared code only; app audit pending |
| R1 | Independent packages and rollout | Exact pins, central versions, lock files and local prereleases | Consumer restore without shared source; no replaced versions | All four immutable .2/.3/.4 packages built; clean-cache Linux Core/Media .3 consumer passes ten checks |
| R2 | Platform validation | Windows GUI, Linux CLI tests/published binaries, retained macOS support | Executed platform-specific evidence | Windows GUI checks and Linux OTV/AWT published-binary corpus exports verified; NMT/BMT Linux and macOS matrix pending |
| R3 | Publication | Separate prepared release action | Notices, package identity and consumer checks complete | Not published |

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
A follow-up integration preview reports no remaining changes. Original OTV Git
metadata remains untouched; only the isolated copy has recovered metadata.
