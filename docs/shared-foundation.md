# Shared GUI and processing foundation

The approved architecture uses one maintained implementation of common controls,
controllers, viewer assets and processing. Applications register supported
capabilities and supply game-specific readers, interpretation and rendering
extensions. Hosting four independent preview implementations inside Explore does
not complete a component migration.

## Use platform controls before adding custom behavior

The shared GUI composes and configures WinUI's existing controls. Shared ownership
does not require replacing the platform's implementations. Prefer the stock control,
then its public configuration and styling APIs, and add application behavior only
where a verified requirement remains unmet.

Native audio/video presentation uses `MediaPlayerElement` with
`AreTransportControlsEnabled` and `MediaTransportControls`. WinUI supplies transport,
seeking, volume, resizing behavior and system media integration. The shared layer
owns source/lease lifetime, decoder adapters and game-specific commands. Microsoft's
[media guidance](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/media-playback)
and [customization guidance](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/custom-transport-controls)
favor the built-in implementation for ordinary playback. Copying its template also
creates an obligation to maintain that copy when WinUI changes.

The initial custom `PlaybackTransport` extraction is preserved as a candidate, not
accepted as the common native media UI. Its general use is being replaced by the
stock media controls. A backend such as OTV's existing MCI sequencer needs a separate,
documented compatibility path until it can supply a supported media source; that
exception must not determine the controls for ordinary audio/video playback.

The same review applies to shell/navigation, command bars, flyouts, trees, galleries,
scrolling, settings, progress and diagnostics. Custom parsing, source ownership,
pixel inspection, scene rendering and game-domain resolution remain legitimate
shared responsibilities where platform controls do not implement those behaviors.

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
| Submodule source builds | Four isolated applications use pinned source references; one clean recursive NMT checkout and locked restore pass | Final consumer snapshots, complete locks, fresh recursive checkout builds |
| AWT-derived shell/styles | All four window sources instantiate ApplicationShell and common settings; stock TitleBar adoption in progress | Final shared styles/shell/settings build and native interaction checks in all applications |
| Localization | One shared binding/settings implementation replaces the four pending kernels; gallery live refresh passes | Application-specific immediate text refresh, unopened menus and state retention |
| Browser/gallery/images | Shared AWT image control, thumbnail scheduler/items, pixel conversion and layout helpers adopted in AWT/NMT source | Application gallery/viewer checks, recursion, alpha, cache and cancellation parity |
| Audio/video | Native MediaPlayerElement/MediaTransportControls adoption replaces the initial general custom transport candidate | Stock shared media hosts, bounded sources, retained backend semantics; narrow MCI exception |
| Models/maps/inspection | Rigid/morph normalized scenes and selected exporters shared | Skeletal fidelity, shared render hosts, source-bound picking and 2D/3D continuity |
| Records/scripts/characters | Domain views remain application-owned | Shared presentation with source-specific schemas and resolution adapters |
| Jobs/conversion | Selected shared exporters; broader operation extraction outstanding | Executable operations used by both GUI and CLI; per-item failures/provenance |
| Immersive dialogue/Skyrim | Verified individual formats and staged clock work | Actual actor/audio/morph integration and fixture-backed GUI/CLI acceptance |
| Quality/licensing | Historical accepted checkpoints retained | Current graphs/reviews/diagnostics, duplication reduction and preserved notices |

The accepted compact-navigation checkpoint uses shared package version
`0.1.0-preview.20260909.10`. Shared source revisions `3215a57` and `794b1b2`
extract actual controls and correct live selected zoom captions; consumers currently
pin `593f2ef`. The combined Core/Media suite passes 140 tests with one Windows
symlink privilege skip. The development gallery passes 20 native checks, including
live selected/unopened zoom captions. These receipts do not establish native
application parity or acceptance of the superseded custom media transport design.
Broader shared quality coverage must be refreshed after extraction.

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
