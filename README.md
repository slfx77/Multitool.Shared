# Multitool.Shared

Shared .NET 10 foundations for BethesdaMultitool, NeversoftMultitool,
AweMultitool, and OregonTrailViewer. Each application remains independently
buildable and releasable.

| Project | Responsibility |
| --- | --- |
| Slfx77.Multitool.Core | Asset sources, leased browsing sessions, selection, media contracts, preferences, and localization |
| Slfx77.Multitool.Media.Processing | External process ownership, bounded pipes, streaming and input retirement; independent of model writers |
| Slfx77.Multitool.Media | Portable processing and normalized exports |
| Slfx77.Multitool.Media.Blender | Direct model-to-Blender package and external writer; independent of Media and SharpGLTF |
| Slfx77.Multitool.WinUI | Shared application presentation, Explore, previews, controls and Windows adapters |
| Slfx77.Multitool.DevTools | Dependency and method inventories, graph generation, and review validation |

```powershell
pwsh -NoProfile -File tools/scripts/build.ps1
dotnet tests/Slfx77.Multitool.Core.Tests/bin/development/Release/net10.0/Slfx77.Multitool.Core.Tests.dll
```

The build wrapper uses the same machine-wide lock as the application repositories.
Compiler memory settings apply only to its child processes. Use `-Project` for a
specific project. Ordinary builds use the `Development` analyzer profile; see
[analyzer profiles](docs/analyzer-profiles.md) for Full quality gates, Fast iteration,
output paths and profiling commands. Applications consume the shared source through a pinned Git
submodule at `shared/Multitool.Shared` and direct project references:

```powershell
git submodule update --init --recursive
```

Common production dependency versions live in `build/Multitool.Dependencies.props`.
Consumer builds require no sibling checkout or private shared-package feed. The
[foundation ledger](docs/shared-foundation.md) records actual component adoption,
remaining application implementations and local-only remote availability. Existing
immutable packages remain historical artifacts; public publication is separate.

Common presentation composes stock WinUI controls before adding custom behavior.
The [control audit](docs/stock-winui-controls.md) records the platform controls,
public configuration and narrow compatibility requirements used by the foundation.

Shared implementation is authored in the canonical `Multitool.Shared` checkout,
not a consumer's submodule. Active AWE work is authored in its main application
folder. [WORKING-STATE.md](WORKING-STATE.md) identifies current commits, pins,
validation and the next implementation step; [INTER-SESSION.md](INTER-SESSION.md)
coordinates the separately authorized Bethesda session. Preserve historical
checkouts and receipts, but use ordinary Git checkpoints for ongoing work.
Routine backup generations, clones and payload copies remain suspended.
Private game corpora stay external.

Implementation coverage and remaining acceptance work are tracked in
[docs/program.md](docs/program.md). This repository does not imply that every
application has already adopted every shared component or that unreleased format support
has passed GUI validation.

Platform checks and their limits are recorded in [docs/verification.md](docs/verification.md).
Portable settings and migration behavior are documented in [docs/settings.md](docs/settings.md).
The package declaration inventory is described in [docs/dependency-licenses.md](docs/dependency-licenses.md).

Original shared code is available under 0BSD. Existing application and imported
code retains its existing license until its provenance and ownership are reviewed.
