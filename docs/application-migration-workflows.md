# Application migration workflows

Each application has an independent migration workflow, source checkpoint and
acceptance record. Common components have one implementation owner in Shared;
application work adopts that implementation through adapters. A successful gallery
check does not complete an application's migration.

The [component ledger](shared-foundation.md) records shared implementation coverage.
This document records the consumer work and handoffs. It is a work checklist, not
a claim that four complete automated migration pipelines already exist.

## Work assignment

The current work is divided into bounded component and consumer tasks. The primary
agent owns Shared integration and AWT adoption. Separate workers own Bethesda's,
Neversoft's and Oregon Trail's next consumer checks. Assignments can change after
a checkpoint; the application workflow and its evidence remain with the repository.
Builds share the machine-wide compiler lock, and native interaction runs have one
desktop owner at a time.

| Application | Implementation checkout | Current accepted boundary | Next assigned gate |
| --- | --- | --- | --- |
| AWT / Jimmy Neutron | `.worktrees/JimmyPCTool` | Shared shell, source controls, settings and extracted image helpers; original workspace received the verified `91fb857` checkpoint | Adopt revised shared styles/settings; validate the isolated Archive WAVE native-player migration before copying it into the primary checkout |
| Neversoft | `.worktrees/NeversoftMultitool` | Shared shell/image helpers and native audio/video exist in the candidate; VID startup fix has separate fixture evidence; original workspace adoption pending | Finish actual stock seek/Play input diagnosis, then build and exercise the combined shared toolbar, below-video transport, timestamps and settings candidate |
| Bethesda | `.worktrees/Xbox360MemoryCarver` | Original workspace received `91fb857`; later AWT-style domain cards pass a separate clean build/publish and 24 native checks | Validate the new shared pin and compact actor/animation layout, then integrate the accepted style increment |
| Oregon Trail | `.worktrees/OTWINRe` | Original workspace received `91fb857`; native WAV and MCI compatibility playback have an accepted application checkpoint | Build and exercise the new shared pin with the remaining workflow-card styles, WAV timestamps and keyboard-focused settings; retain MCI behavior |

Shared revision `551650b` supplies the accepted card-style foundation. Subsequent
toolbar, settings-focus and native-media changes have shared-gallery evidence;
each consumer still needs its own adoption check. The exact source and gitlink
identities are stored in the receipts below. An original workspace receiving an
earlier checkpoint does not imply that it contains the latest isolated candidate.

## Per-component sequence in every application

1. Inventory the existing behavior, source lifetime, dependencies and fixtures.
   Record whether the code is common presentation, reusable processing or a
   game-specific adapter. Preserve modified and untracked source in an isolated
   checkout and keep private corpora external.
2. Reuse the existing implementation, or extract/extend it in Shared. Use AWT's visual baseline
   and retain the strongest applicable behavior from all applications. Review
   provenance before moving imported code.
3. Commit the shared source locally and advance the application's exact submodule
   pin. Replace the old control/controller with the shared implementation and keep
   format/game interpretation in the adapter. Remove superseded copies when parity
   is established; importing styles or wrapping an unchanged duplicate is partial
   adoption.
4. Capture a clean recursive consumer checkpoint. Restore committed locks using
   direct shared project references, build and publish the Windows executable, and
   verify that the tested source matches the built payload. Run affected portable
   tests and published CLI checks; record unavailable platforms or fixtures.
5. Exercise the actual application: its source paths, native keyboard/pointer
   input, resizing, themes, localization, selection, cancellation and disposal.
   Add the component-specific checks below. Record failed attempts separately
   from successful evidence.
6. Integrate only the accepted source and gitlink into the working application,
   retaining unrelated user edits and staged changes. Update the component and
   application ledgers. Public pushes, hosting and releases are separate operations.

## Application checklists

The current source inventory distinguishes actual shared controls from retained
application views:

| Application | Actual shared instances | Remaining application implementations |
| --- | --- | --- |
| AWT | `ImagePreviewControl` in Textures, Scenes, Gen4 and Archive; `ThumbnailLoader`/`ThumbnailItem`; common shell/settings/source controls | `AudioPlayer` and Audio/Archive/Scripts transports; `ModelViewerControl`; gallery/filter/selection markup and export orchestration |
| Neversoft | `NativeMediaPreview` in Audio/Video; `ImagePreviewControl` in Texture/Bitmap/Levels; common shell/settings/source controls | Workflow tables/options/progress and `FileTableBehavior`; `ModelViewerControl` and animation controls; decoder/source owners remain adapters |
| Bethesda | Common shell/settings/source controls, presentation lifecycle and shared style aliases | Asset gallery/tree/cache/loading, image/audio/video controls; native scene/maps and domain tables/toolbars |
| Oregon Trail | Common shell/settings/source controls; `NativeMediaPreview` for WAVE; `ExternalPlaybackTransport` for MCI | Recursive tree/filter/table presentation, image/scroll viewer, text inspection and conversion actions; MCI source owner remains an adapter |

| Area | AWT | Neversoft | Bethesda | Oregon Trail |
| --- | --- | --- | --- | --- |
| Shell and styles | Preserve donor cards, splitters and actual domain destinations | Adopt donor cards, compact source commands, rounded paths and preview layout | Preserve title icon, aligned history/help actions, Data/Maps/Assets and independent Recovery | Apply cards and settings to implemented views; no placeholder destinations |
| Browsing and images | Finish extracting gallery/controller behavior; retain folder and cabinet sources, alpha and texture controls | Adopt shared browser/image behavior while retaining archives, companions and format options | Preserve record-source selection and source leases across Data/Maps/Assets; migrate remaining gallery/image presentation | Preserve recursive checkbox exclusions, resource-language identity and embedded image behavior |
| Audio and video | Migrate Archive, then Audio and Scripts callers; retain loop semantics and eliminate redundant buffers | Validate WAV, STR, VID and conversion fallback with native transport below video; retain exact-size/pan behavior | Migrate asset and dialogue audio plus frame-based video; retain independent recovery jobs | Reuse native WAV controls and source lifetime; keep explicit MCI adapter and portable MIDI requirements |
| Models, maps and inspection | Move shared WebView host/assets and camera behavior; retain AWE scene/animation interpretation | Adopt the same host/assets and source-bound inspection; retain Neversoft scene interpretation | Adapt native scene/map machinery; preserve visibility, occlusion, hit cycling and 2D/3D focus | Not applicable to unsupported 3D/map capabilities |
| Domain presentation | Share scripts, tables, characters and dialogue controls through game adapters | Share applicable scripts, tables and character presentation | Preserve Records, Dialogue, Actors, Reports, saves, load order and reference navigation; finish synchronized dialogue/character integration | Share applicable text, hex, resource/property tables and diagnostics |
| Operations and cleanup | Route GUI/CLI through shared executable operations; remove migrated copies | Preserve existing CLI contracts while sharing conversion/export orchestration | Preserve donor ordering, reconstruction and provenance in independent recovery adapters | Preserve portable CLI and resource identity; replace platform-dependent common processing where applicable |

For every media caller, leaving its pane stops playback, resets position and
dismisses transient controls. Returning retains the selected source and volume,
without automatic replay. Language-only changes in the active pane retain the
player and position. Hover and scrubbing timestamps are checked against the native
slider range and source duration, including an uncommitted seek target; completed
seeks are checked against the source clock. Bounded decoding is a separate obligation from native-control
adoption.

For every viewer migration, preserve hierarchy, animation, material behavior and
game-specific extensions before removing the old backend. Inspection must identify
source generation and placement/node identity, reject stale results and distinguish
exact geometry from bounds fallbacks. These broader viewer migrations remain open.

## Checkpoints and local evidence

These paths are under the ignored `TestOutput/pending-stock-controls/` directory;
they are local validation artifacts, not published fixtures or CI guarantees.

| Boundary | Record |
| --- | --- |
| AWT accepted application source and integration | `awt-recursive-checkpoint-v6.json`, `awt-foundation-acceptance-v6.json`, `awt-settings-integration-applied.json` |
| AWT isolated Archive WAVE work, not yet built or accepted | `awt-archive-playback-source.json`, `awt-archive-playback-module.json`, `awt-archive-playback-validation-plan.md`; checkout `.worktrees/AwtArchivePlayback` |
| Neversoft VID startup | `nmt-vid-startup-evidence-v5.json`; later immediate seek/Play diagnosis remains separate |
| Bethesda accepted settings integration and later style candidate | `bmt-settings-integration-applied.json`, `bmt-styles-checkpoint.json`, `bmt-styles-acceptance.json`; compact layout source in `bmt-actor-responsive-source.json` |
| Oregon Trail accepted native playback and integration | `otv-final91-acceptance.json`, `otv-settings-integration-applied.json`; pending card source in `otv-card-styles-source.json` |
| Shared revised toolbar and settings focus | `settings-toolbar-acceptance.json` |
| Shared below-video transport, timestamps and lifecycle | `video-transport-final-acceptance.json` |

The source-preservation and integration mechanism is `tools/workspace.py`.
`tools/validation/clone-source-checkpoint.py` captures clean consumer checkpoints;
`tools/validation/check-shared-consumer.py` verifies the pin and restored source
dependency graph. A receipt identifies its source hashes, build flags, payload and
validation limits. Analyzer-disabled UI builds do not complete the quality gate.

The full [brainstorming ledger](brainstorming-coverage.md) remains in force,
including processing reuse, domain features, quality, documentation and licensing.
