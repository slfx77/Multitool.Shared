# Multitool.Shared

Shared .NET 10 foundations for BethesdaMultitool, NeversoftMultitool,
AweMultitool, and OregonTrailViewer. Each application remains independently
buildable and releasable.

| Project | Responsibility |
| --- | --- |
| Slfx77.Multitool.Core | Asset sources, leased browsing sessions, selection, media contracts, preferences, and localization |
| Slfx77.Multitool.Media | Portable processing and normalized exports |
| Slfx77.Multitool.WinUI | Shared application presentation, Explore, previews, controls and Windows adapters |
| Slfx77.Multitool.DevTools | Dependency and method inventories, graph generation, and review validation |

```powershell
pwsh -NoProfile -File tools/scripts/build.ps1
dotnet tests/Slfx77.Multitool.Core.Tests/bin/Release/net10.0/Slfx77.Multitool.Core.Tests.dll
```

The build wrapper uses the same machine-wide lock as the application repositories.
Compiler memory settings apply only to its child processes. Use `-Project` for a
specific project. Applications consume the shared source through a pinned Git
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

Development application checkouts live under the ignored `.worktrees/` directory.
Their adjacent baseline manifests capture original file hashes, including unfinished
edits. `tools/workspace.py integrate <manifest>` previews implementation changes;
`--apply` copies them only if original files still match the baseline or the last
integrated increment. Every overwritten working file is backed up beside the
manifest before integration. The immutable baseline and separate integration state
allow additional verified increments without overwriting concurrent user edits.
Private game corpora are not copied into these checkouts or packages.

Implementation coverage and remaining acceptance work are tracked in
[docs/program.md](docs/program.md). This repository does not imply that every
application has already adopted every shared component or that unreleased format support
has passed GUI validation.

Platform checks and their limits are recorded in [docs/verification.md](docs/verification.md).
Portable settings and migration behavior are documented in [docs/settings.md](docs/settings.md).
The package declaration inventory is described in [docs/dependency-licenses.md](docs/dependency-licenses.md).

Original shared code is available under 0BSD. Existing application and imported
code retains its existing license until its provenance and ownership are reviewed.
