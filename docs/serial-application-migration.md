# Architecture planning and one-application-at-a-time migration

**Current execution authority (October 23, 2026):** [WORKING-STATE.md](../WORKING-STATE.md) contains the single finite checklist, November 1 target and November 14 hard deadline. Historical status and sequencing below retain their recorded evidence; they are not the current backlog. Windows GUI/CLI and Linux CLI are in scope; macOS support and validation are excluded. Original requirement IDs and TB1-TB6 remain required.

This September 14 sequencing refinement, updated October 7, belongs to the
existing Shared Multitool Foundation program. It preserves all six milestones, the original requirement
identifiers, TB1–TB6, accepted implementation, independent application releases,
and every unfinished feature and acceptance obligation. It changes how the work
is planned and completed, without starting a replacement program.

## October 7 progress-reconciled completion plan

The owner approved three coordinated work tracks:

1. **Application migration:** finish AWE's common workflows, then migrate
   Neversoft, Bethesda and Oregon Trail.
2. **Shared rendering and conversion fidelity:** continue advanced animation,
   materials, programmable native rendering and independent GLB/Blender export
   qualification alongside application migration.
3. **Acceptance and release readiness:** finish deferred GUI checks, platform
   validation, quality remediation and ownership/distribution licensing.

Advanced animation fidelity does not block unrelated Neversoft migration. When
AWE's common implementation, relevant builds and focused portable checks pass,
background Neversoft implementation may begin even if desktop-dependent AWE
acceptance is queued. Neither advancement nor a scoped passing test declares AWE
fully migrated. Preserve all original requirement IDs, M1-M6 and TB1-TB6; keep
each unresolved fidelity, integration and release gate explicitly open.

The nested OMT candidate and bounded ASE follow-up are now committed; see the
[AWE common implementation handoff](awe-common-implementation-handoff-20261007.md).
NMT reconciliation and adoption now proceed while the
[current AWE route matrix](application-migration-workflows.md#awe-route-dispositions)
keeps remaining acceptance and fidelity visible. Do not repeat the historical
pilot or completed map/control work. NMT's recovered source and exact Shared
`00d66df3` adoption and later source-lifetime, browsing/media/operation increments
are committed. The [current NMT route matrix](application-migration-workflows.md#neversoft-current-migration-october-11)
records the exact present checkpoint and remaining implementation/acceptance.
The October 11 inherited-state inventory has no dirty GUI/reader/media runtime
implementation; research, tests/goldens, docs and tooling remain. Four original
staged deletions and root README are preserved. These unrelated changes are not
accepted by a focused migration checkpoint.
OTV's recorded and working Shared pins still need
reconciliation before its application pass. Preserve unrelated changes and
existing behavior.

The retained original sources are now
`C:/dev/Multitool/Feedback/BMT-NMT-AMT_Notes.txt` and
`C:/dev/Multitool/Feedback/npc_thumbs.txt`, relocated from the owner's original
`BMT-NMT-AMT/_Notes.txt` and `MultitoolFeedback/npc/_thumbs.txt` paths. Later
accepted corrections control: native WinUI, AWE styling, Windows-first codecs,
Bethesda-derived programmable rendering, actors facing right with supported gaze
toward the viewer, and props facing bottom-left in isometric portraits.

No desktop interaction is permitted while the owner is using the computer.
Queue interactive checks until explicit availability; proven windowless renders
may supply scoped visual evidence. Do not provision an isolated GUI environment
without a separate setup decision. Keep ordinary changes to affected checks,
bounded evidence and Git checkpoints. No routine backups, clones, payload copies,
implicit WSL startup or publication. Full quality and platform obligations remain.

## Execution order

The all-application architecture review and layout map are complete within their
recorded static scope. Continue the existing consumer checklists in this order:

1. **AWE:** finish the reference application's common implementation, using its
   existing visual design and retained implementation as the starting point.
2. **Neversoft:** adopt the established components and extend them for its verified
   audio/video, archive, scene and animation requirements.
3. **Bethesda:** integrate its richer records, maps, actors, dialogue and recovery
   workflows, using requirements already accounted for during the initial review.
4. **Oregon Trail:** adopt applicable browsing, resource, image, audio, inspection
   and operation presentation. Expose only capabilities it implements.

One application owns active common-consumer implementation at a time. Shared
fidelity, fixture preparation, independent review and bounded research may proceed
concurrently; deferred acceptance may still concern an earlier consumer. Read-only
compatibility checks may inspect all consumers.
The other application checkpoints remain usable and pinned; they do not receive
routine partial UI migrations while awaiting their turn. An urgent regression can
receive a narrowly recorded repair without changing the migration order.

**September 20 owner-authorized exception:** Bethesda may proceed in a separate
session while the foundation session continues Shared/AWE. The BMT session owns
its application work; Shared API and implementation work is coordinated with the
foundation owner through [INTER-SESSION.md](../INTER-SESSION.md). Use the
[BMT handoff](bethesda-session-handoff.md) for exact checkout and pin boundaries.
Do not advance another session's pin or edit its files without coordination.
This exception does not complete AWE or remove any application acceptance gate.

The existing milestones remain the coverage axes. An application pass crosses
shell, browsing/media, viewers, domain presentation and quality as applicable.
Completing a shared component alone does not complete its consumer adoption.

## Maintained architecture map

The [workflow and ownership design](architecture/shared-workflow-design.md)
contains the completed static route review, component boundaries and ordered
application checklists. Maintain affected entries as implementation changes;
do not restart the all-application survey before continuing AWE. Static coverage
does not establish rendering or workflow parity.

For each changed application destination or independent tool, maintain:

- Current entry point and owned source/job lifecycle, including CLI entry points.
- Layout family and actual shared control/controller usage; identify retained
  application implementations and any superseded copies.
- Game-specific inputs, metadata, capabilities and adapter responsibility.
- Existing contract to reuse or extend, including identity, ownership,
  cancellation, streaming, progress, errors and navigation behavior.
- Applicable original requirements and TB identifiers, parity fixtures, current
  evidence and unavailable fixtures/platforms.

Extend the existing component matrix, native layout compositions and adapter
contracts. Check changed shared boundaries against concrete consumer needs:
rich skeletal/material behavior, Bethesda selection semantics and OTV
resource-language identity remain required even though those migrations come later.
Research-dependent details remain explicit open decisions.

Link this map from the existing [application workflows](application-migration-workflows.md)
and keep requirement status in the [coverage ledger](program.md). Implementation,
consumer integration and acceptance retain separate states. Each changed route
needs a disposition and concrete parity criteria; an unreviewed route is not
silently treated as unsupported.

The accepted consolidated completion plan is now mapped in the
[concrete workflow and ownership design](architecture/shared-workflow-design.md),
with source-hashed route inventories and per-application checklists. Custom codec
sessions and session-only panel state are part of that design; all previous
feature and acceptance scope remains.

## Reusable layouts and implementations

Shared is a reusable foundation for future and third-party applications as well
as the four current consumers. Existing code may come from any tool, and one
current consumer is sufficient when the behavior is reusable. CorpusTool and
DocumentMultitool may contribute or consume components without adding their
broader redesign or migration to this program. Briefly inspect relevant existing
implementations before extraction; Bethesda remains the rendering, camera,
animation and inspection reference, and AWE remains the visual/layout reference.

These are composition families, not a request to create a new framework for each
row. Reuse the existing WinUI implementation, extend it where required, and use
shared resource dictionaries and native control templates for visual differences.

| Family | Shared ownership and reusable presentation | Application extension |
| --- | --- | --- |
| Shell and workspace | AWT-derived title bar, left navigation, one Explore source toolbar, rounded cards, splitters, spacing, settings, live labels, status and view lifetime | Branding, supported destinations, source-opening policy and specialized tools |
| Browser and preview | Optional tree/group pane, searchable table or thumbnail gallery, checkbox filter flyout, independent focus/export checks, metadata tooltips, bounded caches and preview retirement | Enumeration, columns and domain search fields, format detection, companions, thumbnail/portrait producers and exact occurrence identities |
| Image and media preview | Image zoom/pan/filter/channels and applicable frame/mip/palette presentation; native MediaPlayerElement transport, artwork/poster region, waveform, timestamps, scrubbing and controls below video | Decoders, format-specific metadata, loops/cues, prepared inputs and explicit external/native playback requirements |
| Scene and map workspace | Native viewport host, camera/animation controls, layers, inspector, selection/history, native 2D presentation and coordinated 2D/3D focus | Normalized scene/map construction, world/cell units, hit providers, collision/projection calculations and admitted rendering extensions |
| Record, property and text inspection | Searchable records/table, property tree, references, text/hex/script presentation and applicable export actions | Schemas, record resolution, text encoding, script grammar/decompilation and source navigation |
| Character and dialogue workspace | Viewport/portrait, animation transport, properties/statistics/inventory presentation, dialogue rows and one synchronized playback controller | Actor/equipment/level rules, seeded generation, face and body bindings, voice matching and provenance |
| Operations and recovery | Contextual option/destination areas, shared executable jobs, progress/cancellation, per-item failures and retained successful outputs | Operation-specific options, readers, recovery algorithms, donor ordering and provenance; each recovery workflow retains independent inputs and jobs |

Content slots and data templates supply domain-specific columns, properties and
option panels inside these common layouts. Shared controllers own common behavior
and lifecycle. Interfaces describe the variable game/source/backend behavior;
applications register adapters and supported capabilities. Core remains portable
and receives no application record classes, UI controls or GPU objects.

## Existing contracts to build on

The current Shared candidate already contains these implementation seams. Use
them as the starting points; proposed domain documents remain design work.

| Existing seam | Responsibility to retain or extend |
| --- | --- |
| `IAssetSource`, `AssetReference`, `BrowserSession`, snapshots and leases | One source owner per window, exact source/occurrence identity, enumeration/stream reads, stale-generation rejection and resources retained until dependent work drains |
| `BrowserFilterController`, `AssetCheckSelection`, `ThumbnailGallery`, `BrowserFilterToolbar`, `FileTableBehavior` | Shared visibility/search, recursive export checks, List/Thumbnail presentation, scheduling and table behavior; finish missing shared tree/workspace composition |
| `ApplicationShell`, `SourceToolbar`, `ThemeLanguageSettings`, localization bindings and layout helpers | One maintained shell, native styling, settings and immediate text updates; complete consumer composition without losing live state |
| `PreparedMediaInput`, `NativeMediaSession`, `NativeMediaPreview`, `IPlaybackSession` | Native playback ownership, bounded waveform inputs and a single playback clock; pane departure stops playback, language-only changes retain the session |
| `SceneDocument`, camera/pose contracts, `IInspectionProvider<TContext>`, `InspectionTarget` and `InspectionSelection` | Complete scene fidelity, stable picking identities, provider-specific hit/visibility rules and shared presentation; add portable map, character and script documents where still absent |
| `INativeViewportRenderer` and existing native viewport/graphics leases | Explicit backend admission, surface lifecycle and rendering extensions; retain required old capture/viewer assets until their native replacement passes parity |
| `IExecutableOperation<TRequest,TResult>`, `CapabilityRegistry` and shared operation implementations | GUI and CLI execute the same processing, with owned inputs, cancellation, progress and per-item results; preserve existing CLI serialization and exit behavior |

An interface declaration is not implementation reuse. The acceptance evidence must
show that the application instantiates the shared control and executes its shared
controller/operation. A copied page or an application-owned controller behind a
common interface remains an unfinished extraction when its behavior is common.

## September 14 consumer survey

These are the source checkpoints used for the original survey, retained as
historical context. Current commits and edited files are in
[WORKING-STATE.md](../WORKING-STATE.md). Existing source and runtime receipts
remain valid only for their recorded commits.

| Consumer | Application / Shared pin | Planning implications |
| --- | --- | --- |
| AWE | `8e0aadc8` / `6c05e3c` | Shared Archive browser and waveform have native evidence; the native model pilot covers opaque/unlit content only. Finish the remaining reference workflows and fidelity before calling the application migrated. |
| Neversoft | `c19f0923` / `b0895162` | Shared shell/media/video work exists with its own evidence. Richer source families, poster/cache invalidation, viewer fidelity and remaining browser composition need individual dispositions. |
| Bethesda | `9f08c55d` / `2d498be3` | Preserve its richer native map/model and record/actor/dialogue/recovery behavior. Use these requirements to shape Shared now, ahead of the Bethesda consumer pass. |
| Oregon Trail | `27b1e64e` / `2d498be3` | Preserve recursive checks, resource-language identity, explicit MIDI sound-bank inputs and portable processing. Unsupported destinations remain absent. |

At that survey, Shared implementation was at `b9d869a`; its production source
matched AWE's `6c05e3c` pin. Its only later change repaired a process test fixture.
Shared `main` holds the program records; candidate branches hold the current implementations.
See [active checkouts and exact files](../WORKING-STATE.md).

### Source findings that affect the interface design

The September 14 survey found several cases where shared presentation and shared
ownership have different adoption states. These findings belong in the architecture
map; subsequent implementation and acceptance are recorded in the workflows:

| Finding | Evidence in the identified consumer checkout | Planning consequence |
| --- | --- | --- |
| AWT folder-bound workflows and the exact InstallShield Archive browser have different source paths | `src/AweMultitool/App/Helpers/SharedFolderBinding.cs`, `App/Tabs/ArchiveTab.cs` | Define a common workflow load/activation context around the existing snapshot and leases, with source capabilities and companions. Preserve native catalog rules in adapters. |
| Only NMT Video has snapshot-aware Explore callbacks; the other six registered workflows receive paths | `src/NeversoftMultitool/App/MainWindow.xaml.cs`, `App/ExploreWorkspace.cs` | Complete source/lifetime adoption alongside control adoption. A shared toolbar alone cannot supply the missing ownership guarantee. |
| NMT's `FileTableBehavior` already forwards common behavior to Shared | `src/NeversoftMultitool/App/Helpers/FileTableBehavior.cs` | Count the thin compatibility facade as shared behavior with an adapter; do not plan another extraction of the same sorting/sizing/copy implementation. |
| AWT uses `NativeMediaSession`; NMT audio/video and OTV WAVE retain local player/preparation ownership despite using shared transport controls | NMT `App/Tabs/AudioConverterTab.xaml.cs`, `VideoConverterTabPreviewController.cs`; OTV `App/Pages/BatchConverterPage.xaml.cs` | Finish actual common session ownership. Accommodate NMT's custom STR/VID seek streams and OTV's explicit MCI adapter, as well as prepared files and PCM factories. |
| AWT Scripts and NMT TRG/QB inspection retain file/node/detail compositions and game semantics | AWT `App/Tabs/ScriptsTab.xaml` and `Core/Formats/Script/DialogueAudioResolver.cs`; NMT `App/Tabs/ScriptDecompilerTab.xaml` | Share native structured/text/property presentation; keep script grammar, decompilation and verified voice bindings in domain adapters. |
| BMT already uses the shared native surface/graphics lifetime, while rendering, camera, animation and capture remain Bethesda-owned | `src/BethesdaMultitool/App/Controls/BethesdaSceneViewer/BethesdaSceneViewerControl.NativeViewport.cs`, `Core/Formats/Nif/Rendering/Export/NifNeutralSceneAdapter.cs` | Preserve specialized rendering behind the existing host contracts. Host adoption does not prove camera/material/animation consolidation; normalized-scene admission must preserve actual fidelity. |
| BMT maps carry terrain/visibility/occlusion rules, bounds fallbacks, repeated-click cycling and history; current focus transfers application records | `App/Controls/WorldView3D/WorldView3DControl.Input.cs`, `WorldViewFocus.cs`, `App/Controls/WorldMap/`, `Level2dMapControl.cs` | Define portable world/cell/coordinate/layer focus and complete placement identities before sharing maps. Preserve hit quality and navigation, and distinguish input drags from inspection. |
| BMT records, actors, inventory generation, dialogue matching and native sidecar diagrams already have substantial domain implementation | `App/Tabs/SingleFile/SingleFileTab.xaml`, `SingleFileTab.ActorDetails.cs`, `SingleFileTab.Navigation.cs`, `Core/Actors/ActorInspector.cs`, `DialogueAudioControl.cs`, `DialogueViewsControl.cs` | Extract common presentation while reusing current resolution. Couple inventory and appearance through one resolved actor document; carry seed/provenance into portraits. Preserve existing native XML diagram behavior and unresolved links. Audio/LIP inspection does not establish synchronized actor playback. |
| BMT recovery workflows retain separate options, ordered donors and owned jobs | `RepackerTab`, `DmpToEsmConverterTab`, `DdxConverterTab`, `SingleFileTab`; `App/Tabs/AssetBrowser/AssetBrowserTab.Export.cs` | Shared operation composition must preserve independent recovery ownership, donor order, partial success and provenance. Keep recovery source changes independent of Explore. |
| OTV Categories rewrites export checks rather than filtering visible rows | `src/OregonTrailViewer/App/Pages/BatchConverterPage.xaml.cs`, `ApplyTypeFilters` | Preserve this explicit selection action while adding visibility-only search/filters. The new browser must not silently change export selection semantics. |
| OTV resources distinguish type, name and language, including numeric versus named identifiers | `src/OregonTrailViewer/Core/Browsing/OregonAssetSource.cs` and managed PE/NE resource readers | Carry complete resource identity and provenance through rows, cache keys, preview, inspection and output planning. Application UI language is independent of resource language. |
| OTV GUI and CLI already share a local batch conversion engine, including grouped resource outputs | `src/OregonTrailViewer/Core/Converters/BatchConverter.cs`, `MidiToWavConverter.cs` | Extract reusable orchestration once; retain many-input-to-one-output aggregation, language directories and converter dispatch. Surface explicit SF2/DLS workflow inputs and preserve CLI conventions. |

The proposed workflow context is a composition of existing source, localization,
capability and lifetime services, with activation/deactivation hooks. Its final
shape must come from these use cases; no parallel source generation, playback
clock or navigation owner is authorized by this plan. Proposed map, character and
script presentation documents also remain portable and source-aware.

Paths in the table identify representative implementation evidence, not a complete
file census. Unqualified BMT filenames name types in its application tree. The
full route-to-component dispositions, layout compositions and interface direction
are in the linked workflow design. Neither static review nor a successful corpus
sample authorizes removing existing behavior.

## Completion and handoff for each application

The active application checklist covers every applicable existing workflow and
accepted addition. For each component: preserve behavior, extract/extend the shared
implementation, adapt the consumer, validate the real GUI and CLI, then remove
superseded common code after parity passes. Keep game-specific implementations
where their responsibility belongs in the adapter.

Retire browser viewers, capture callers and assets only after native parity for
their existing supported workflows. Corpus coverage alone is insufficient, and
relabeling formerly supported behavior as unsupported does not close migration.
Prioritize renderer features required by the active application; richer Bethesda
lighting and world features remain in scope without becoming unrelated AWE gates.
The October 7 sequence also separates advanced AWE export fidelity from unrelated
Neversoft adoption; it does not waive affected reader, renderer or writer refusal
rules, losses, tolerances or acceptance requirements.

Use exact submodule pins and direct project references during migration. After
AWE's applicable integration gates, validate Core/Media package readiness,
including symbols, source links, dependency identity and notices. Validate WinUI
and Direct3D12 packaging when their XAML and shader assets are ready. Later NuGet
adoption is optional; hosting, pushes and public publication remain separate.

An implementation handoff permits the next application's background work after
common workflow implementation, relevant builds and focused portable checks pass.
It records the exact source/pin, any retained compatibility backends, deferred GUI
acceptance, shared fidelity dependencies and release obligations. It is not a
completed integration or release claim.

An application integration handoff requires a complete committed source checkpoint
with an exact submodule pin; current build and normal startup; end-to-end source,
browse/inspect/play/export workflows; cancellation and shutdown checks; preserved
CLI behavior; and evidence that common functionality actually uses Shared.
Original requirements remain tracked by their existing identifiers.

Implementation completion, integration acceptance and release readiness remain
distinct. A fixture/platform limitation may leave a release gate open without
rewriting it as a pass. Any handoff with remaining applicable work names that work
and its blocking evidence; it cannot be labeled a completed migration. Research
or placeholder presentation does not complete a feature.

Keep one visible active-application status with current files, last verified
checkpoint, remaining work and the next acceptance step. Preserve earlier
checkpoints and failed receipts. Use affected tests and a relevant build per
meaningful implementation batch, with actual GUI/CLI checks when a consumer route
changes. Record a short working-state entry and workflow update; do not generate
new review JSON or validation documents for routine increments. Full quality and
release acceptance remain application gates.

Use ordinary Git checkpoints. Routine backup generations, clones, worktrees and
payload copies remain suspended under [storage retention](storage-retention.md).
Publication, pushes and releases remain separate.
