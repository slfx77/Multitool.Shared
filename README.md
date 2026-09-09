# Multitool.Shared

Shared .NET 10 foundations for BethesdaMultitool, NeversoftMultitool,
AweMultitool, and OregonTrailViewer. Each application remains independently
buildable and releasable.

| Project | Responsibility |
| --- | --- |
| Slfx77.Multitool.Core | Asset sources, leased browsing sessions, selection, media contracts, preferences, and localization |
| Slfx77.Multitool.Media | Portable processing and normalized exports |
| Slfx77.Multitool.WinUI | Persistent Explore workspace controls |
| Slfx77.Multitool.DevTools | Dependency and method inventories, graph generation, and review validation |

```powershell
pwsh -NoProfile -File tools/scripts/build.ps1
dotnet tests/Slfx77.Multitool.Core.Tests/bin/Release/net10.0/Slfx77.Multitool.Core.Tests.dll
```

The build wrapper uses the same machine-wide lock as the application repositories.
Compiler memory settings apply only to its child processes. Use `-Project` for a
specific project. Produce immutable development packages with:

```powershell
./tools/scripts/pack-local.ps1 -Version 0.1.0-preview.20260909.3 -OutputDirectory C:/path/to/local-feed
```

The package command refuses existing versions. Choose a new prerelease number for
changed source. Consumers restore with `-p:RestoreAdditionalProjectSources=C:/path/to/local-feed`;
they do not need a shared source checkout. Public NuGet publication remains separate.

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
application has already adopted every package or that unreleased format support
has passed GUI validation.

Platform checks and their limits are recorded in [docs/verification.md](docs/verification.md).
Portable settings and migration behavior are documented in [docs/settings.md](docs/settings.md).
The package declaration inventory is described in [docs/dependency-licenses.md](docs/dependency-licenses.md).

Original shared code is available under 0BSD. Existing application and imported
code retains its existing license until its provenance and ownership are reviewed.
