# Multitool.Shared

Shared .NET 10 foundations for BethesdaMultitool, NeversoftMultitool,
AweMultitool, and OregonTrailViewer. Each application remains independently
buildable and releasable.

| Project | Responsibility |
| --- | --- |
| Slfx77.Multitool.Core | Asset sources, browsing sessions, scene documents, animation and skin evaluation, media contracts, preferences, and localization |
| Slfx77.Multitool.Media.Processing | External process ownership, bounded pipes, streaming and input retirement; independent of model writers |
| Slfx77.Multitool.Media | Portable processing and normalized exports |
| Slfx77.Multitool.Media.Blender | Writes editable `.blend` files from `ModelDocument` using an installed Blender |
| Slfx77.Multitool.WinUI | Shared application presentation, Explore, previews, controls and Windows adapters |
| Slfx77.Multitool.WinUI.Direct3D12 | Native viewports, scene presentation and GPU resource lifetime |
| Slfx77.Multitool.WinUI.Direct3D12.Shaders | Shader compilation, pipeline descriptions and bytecode packs |
| Slfx77.Multitool.DevTools | Dependency and method inventories, graph generation, and review validation |

When adding a game, start in the consuming app. Give it a profile for detection,
record layouts and supported features. Reuse a reader across games that share a
format, and select a separate parser when the representation changes. For
example, Bethesda selects the record header size for Oblivion and Fallout 3
through their profiles. Neversoft selects a separate animation parser for THPS3.
Both approaches let the viewer and exporters consume the same `ModelDocument`.
For export, pass that document directly to the writer for the requested destination.
The GLB writer lives in Media and the `.blend` writer lives in Media.Blender.
[Reader layering](docs/reader-layering.md) describes the dependency direction.

## Start a portable consumer

An asset-listing CLI needs only Core. The existing apps declare
`https://github.com/slfx77/Multitool.Shared.git` as their submodule origin. For a locally developed
revision, use a checkout or team mirror containing that commit. From the new app's Git repository,
run `git submodule add <accessible-Shared-origin> shared/Multitool.Shared`, check out the intended
revision in that directory, and commit the gitlink with the app. Use project references
while the apps migrate. The planned switch to versioned NuGet packages follows stable
consumer adoption. [Distribution plan](docs/program.md#modernization-coverage)
Use the .NET 10 SDK selected by Shared's `global.json`.
Keep the console project in its own directory so its default compile glob covers only its own source.

```powershell
Copy-Item shared/Multitool.Shared/global.json .
dotnet new console --name AssetList --output src/AssetList --framework net10.0 --no-restore
dotnet add src/AssetList/AssetList.csproj reference shared/Multitool.Shared/src/Slfx77.Multitool.Core/Slfx77.Multitool.Core.csproj
```

Replace the generated `Program.cs` with this folder browser.

```csharp
using Slfx77.Multitool.Core.Assets;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: AssetList <folder>");
    return 2;
}

await using var source = new FolderAssetSource(args[0]);
await foreach (var entry in source.EnumerateAsync())
{
    Console.WriteLine($"{entry.Reference.Path}  {entry.Length} bytes");
}
return 0;
```

Run `dotnet run --project src/AssetList -- shared/Multitool.Shared/build` from the new repository root.
The browser enumerates metadata. To read a selected asset, call `source.OpenReadAsync(entry.Reference)`
and dispose the returned stream while the source is still open.

A game-specific archive can implement the same [asset source interface](src/Slfx77.Multitool.Core/Assets/IAssetSource.cs).
For a game model format, implement `IModelSourceReader` in the app and register the instance
in its `ModelSourceRegistry`. AWE's `ModelWorkflow.CreateReaders()`, for example, registers
ASE, OMT and both Granny readers once for its GUI and CLI. An app can list the registered
formats before opening a file with `ModelFormatCatalog.Capture(readers, writers)`.
[Reader contract](src/Slfx77.Multitool.Core/Models/Sources/IModelSourceReader.cs) · [Format catalog](src/Slfx77.Multitool.Core/Models/Catalog/README.md)
For a Windows desktop host, follow [Start a desktop consumer](docs/new-desktop-app.md)
for project setup, shell registration, source ownership and a focused build command.
The [renderer sample](tools/Slfx77.Multitool.NativeRendering.Sample/README.md) demonstrates an external renderer.

## Build Foundation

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
