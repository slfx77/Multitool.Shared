# Architecture planning and one-application-at-a-time migration

This September 14 sequencing refinement belongs to the existing Shared Multitool
Foundation program. It preserves all six milestones, the original requirement
identifiers, TB1–TB6, accepted implementation, independent application releases,
and every unfinished feature and acceptance obligation. It changes how the work
is planned and completed, without starting a replacement program.

## Execution order

First, review the needs of all four applications and produce a shared architecture
and layout map. Then complete consumer migrations in this order:

1. **AWE:** finish the reference application, using its existing visual design and
   retained implementation as the starting point.
2. **Neversoft:** adopt the established components and extend them for its verified
   audio/video, archive, scene and animation requirements.
3. **Bethesda:** integrate its richer records, maps, actors, dialogue and recovery
   workflows, using requirements already accounted for during the initial review.
4. **Oregon Trail:** adopt applicable browsing, resource, image, audio, inspection
   and operation presentation. Expose only capabilities it implements.

One application owns the active consumer migration at a time. Shared development,
fixture preparation, independent review and bounded research can support that
application concurrently. Read-only compatibility checks may inspect all consumers.
The other application checkpoints remain usable and pinned; they do not receive
routine partial UI migrations while awaiting their turn. An urgent regression can
receive a narrowly recorded repair without changing the migration order.

The existing milestones remain the coverage axes. An application pass crosses
shell, browsing/media, viewers, domain presentation and quality as applicable.
Completing a shared component alone does not complete its consumer adoption.

## Architecture review before further migration

Use the current candidate source, the original feature ledger and source-bound
acceptance reports. The initial planning survey below is a starting map, not an
exhaustive route audit or a new claim of rendering parity.

For every application destination and independent tool, record:

- Current entry point and owned source/job lifecycle, including CLI entry points.
- Layout family and actual shared control/controller usage; identify retained
  application implementations and any superseded copies.
- Game-specific inputs, metadata, capabilities and adapter responsibility.
- Existing contract to reuse or extend, including identity, ownership,
  cancellation, streaming, progress, errors and navigation behavior.
- Applicable original requirements and TB identifiers, parity fixtures, current
  evidence and unavailable fixtures/platforms.

The review produces one component matrix, native layout compositions, adapter
contracts and an ordered AWE migration checklist. Each proposed contract must be
checked against the other consumers' needs before its implementation becomes an
AWT assumption. Rich skeletal/material behavior, Bethesda selection semantics and
OTV resource-language identity must be represented even though those application
migrations come later. Research-dependent details remain explicit open decisions.

Link this map from the existing [application workflows](application-migration-workflows.md)
and keep requirement status in the [coverage ledger](program.md). Implementation,
consumer integration and acceptance retain separate states. The review is ready when every existing route
has a disposition and each shared boundary has a concrete consumer example and
parity criteria; an unreviewed route is not silently treated as unsupported.

The accepted consolidated completion plan is now mapped in the
[concrete workflow and ownership design](architecture/shared-workflow-design.md),
with source-hashed route inventories and per-application checklists. Custom codec
sessions and session-only panel state are part of that design; all previous
feature and acceptance scope remains.

## Reusable layouts and implementations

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

## Current consumer survey

The survey is being reconciled against these exact checkpoints. Existing source
and runtime receipts remain valid only for their recorded commits.

| Consumer | Application / Shared pin | Planning implications |
| --- | --- | --- |
| AWE | `8e0aadc8` / `6c05e3c` | Shared Archive browser and waveform have native evidence; the native model pilot covers opaque/unlit content only. Finish the remaining reference workflows and fidelity before calling the application migrated. |
| Neversoft | `c19f0923` / `b0895162` | Shared shell/media/video work exists with its own evidence. Richer source families, poster/cache invalidation, viewer fidelity and remaining browser composition need individual dispositions. |
| Bethesda | `9f08c55d` / `2d498be3` | Preserve its richer native map/model and record/actor/dialogue/recovery behavior. Use these requirements to shape Shared now, ahead of the Bethesda consumer pass. |
| Oregon Trail | `27b1e64e` / `2d498be3` | Preserve recursive checks, resource-language identity, explicit MIDI sound-bank inputs and portable processing. Unsupported destinations remain absent. |

Shared implementation is at `b9d869a`; its production source matches AWE's
`6c05e3c` pin. Its only later change repairs a process test fixture. Shared `main`
holds the program records; candidate branches hold the current implementations.
See [active checkouts and exact files](../WORKING-STATE.md).

### Source findings that affect the interface design

The September 14 survey found several cases where shared presentation and shared
ownership have different adoption states. These findings belong in the architecture
review before replacing more application pages:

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
full route-to-component dispositions, layout compositions and final interface
signatures are the next planning deliverables; this survey does not close that
architecture gate or authorize removing existing behavior.

## Completion and handoff for each application

The active application checklist covers every applicable existing workflow and
accepted addition. For each component: preserve behavior, extract/extend the shared
implementation, adapt the consumer, validate the real GUI and CLI, then remove
superseded common code after parity passes. Keep game-specific implementations
where their responsibility belongs in the adapter.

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
checkpoints and failed receipts. Routine backup generations remain suspended under
[storage retention](storage-retention.md); no new worktree or full payload copy is
needed for this planning pass. Publication, pushes and releases remain separate.
