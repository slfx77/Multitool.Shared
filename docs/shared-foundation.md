# Shared GUI and processing foundation

The approved architecture uses one maintained implementation of common controls,
controllers, viewer assets and processing. Applications register supported
capabilities and supply game-specific readers, interpretation and rendering
extensions. Hosting four independent preview implementations inside Explore does
not complete a component migration.

## Source builds

Each application owns a Git submodule at `shared/Multitool.Shared`, pinned by its
gitlink. Its projects reference Core, Media and, for Windows targets, WinUI directly.
Portable builds must not acquire a WinUI or GPU dependency. No sibling checkout or
private shared-package feed is part of the consumer build.

`build/Multitool.Dependencies.props` is the authority for common production package
versions and is imported by consumer central dependency files before restore.
Compiler/build-tool, analyzer, test-framework and game-library compatibility
versions remain explicitly application-owned. Consumer lock files remain tracked.
Source changes require a shared commit and a reviewed consumer gitlink update;
existing immutable NuGet packages remain historical artifacts.

The intended shared remote is `https://github.com/slfx77/Multitool.Shared.git`.
Remote creation and publication are separate operations. Until that remote is
published, local submodule URL configuration may resolve that identity to the
existing local repository. This local configuration is not written into the
tracked `.gitmodules` file and cannot establish public-clone availability.

## Component acceptance ledger

| Component | Current boundary | Required completion evidence |
| --- | --- | --- |
| Submodule source builds | Migration in progress | Pinned gitlinks, complete locks, fresh recursive checkout builds |
| AWT-derived shell/styles | Explore navigation shared; application shells remain | Shared styles, shell and settings instantiated by all applications |
| Localization | Live catalog service shared; pending app binding implementations preserved | One binding/settings implementation, immediate text refresh, state retention |
| Browser/gallery/images | Core sessions/selection/cache shared; preview extraction in progress | Shared gallery/viewer adoption, recursion, alpha, cache and cancellation parity |
| Audio/video | Streaming media contracts shared; common transport extraction in progress | Shared transport/controllers, bounded sources, retained backend semantics |
| Models/maps/inspection | Rigid/morph normalized scenes and selected exporters shared | Skeletal fidelity, shared render hosts, source-bound picking and 2D/3D continuity |
| Records/scripts/characters | Domain views remain application-owned | Shared presentation with source-specific schemas and resolution adapters |
| Jobs/conversion | Selected shared exporters; broader operation extraction outstanding | Executable operations used by both GUI and CLI; per-item failures/provenance |
| Immersive dialogue/Skyrim | Verified individual formats and staged clock work | Actual actor/audio/morph integration and fixture-backed GUI/CLI acceptance |
| Quality/licensing | Historical accepted checkpoints retained | Current graphs/reviews/diagnostics, duplication reduction and preserved notices |

The accepted compact-navigation checkpoint uses shared package version
`0.1.0-preview.20260909.10`. Subsequent live-localization work is preserved separately
and is not an accepted four-application GUI migration. The standalone shared live
catalog checkpoint builds cleanly and passes 83 tests with one Windows symlink
privilege skip. Broader shared quality coverage must be refreshed after extraction.

## Interaction requirements

Data, Maps and Assets remain in the left navigation under Explore. A single source
toolbar supplies the workspace. Category filters use expandable checkbox controls;
preview focus is independent of recursive export selection. Recovery inputs/jobs
remain independent. Theme and language update existing controls without replacing
views, source leases, selection, camera or playback state.

AWT supplies the visual baseline. Existing specialized rendering behavior is
preserved behind shared presentation contracts. Inspection identities include the
source generation, document and placement/node identity; adapters may additionally
provide records, blocks and primitives. Picking preserves visibility, occlusion,
repeat-click cycling and explicit bounds fallbacks. Unsupported capabilities do not
create empty destinations, particularly OTV's absent 3D/map/character/video views.

The original brainstorming obligations remain open until their actual integrations
and validation pass. Existing Git history and imported licenses remain intact.
CorpusTool assists fixtures; its redesign, OTV native game reconstruction and future
PS3 repacking remain outside this program.
