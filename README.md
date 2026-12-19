# Multitool.Shared

The shared .NET 10 framework behind the Multitool apps: [Bethesda Multitool](https://github.com/slfx77/bethesda-multitool), [Neversoft Multitool](https://github.com/slfx77/neversoft-multitool), [AWE Multitool](https://github.com/slfx77/awe-multitool) and [Oregon Trail Viewer](https://github.com/slfx77/oregon-trail-viewer). It holds what the apps have in common: asset sources and browsing, the model document with its GLB and Blender writers, media processing, the WinUI shell with Explore and its previews, and the Direct3D 12 renderer. Each app stays independently buildable and releasable.

## Projects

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

## Using it in an app

An app adds this repository as a submodule at `shared/Multitool.Shared` and references its projects directly. Versioned NuGet packages are planned once the apps have adopted it.

```powershell
git submodule add https://github.com/slfx77/Multitool.Shared.git shared/Multitool.Shared
```

- [Start a portable consumer](docs/portable-consumer.md): a small asset-listing command line on Core, and where a game's readers belong
- [Start a desktop consumer](docs/new-desktop-app.md): project setup, shell registration and source ownership for a Windows app
- [Reader layering](docs/reader-layering.md): the dependency direction between readers, documents and writers
- The [renderer sample](tools/Slfx77.Multitool.NativeRendering.Sample/README.md) demonstrates an external renderer

## Build

Use the .NET 10 SDK that `global.json` selects.

```powershell
pwsh -NoProfile -File tools/scripts/build.ps1
dotnet tests/Slfx77.Multitool.Core.Tests/bin/development/Release/net10.0/Slfx77.Multitool.Core.Tests.dll
```

Ordinary builds use the `Development` analyzer profile; [analyzer profiles](docs/analyzer-profiles.md) covers the full quality gates, fast iteration and output paths. Common production dependency versions live in `build/Multitool.Dependencies.props`.

## Documentation

- [Program and coverage](docs/program.md): what each app has adopted and what remains
- [Foundation ledger](docs/shared-foundation.md): component adoption per app
- [Verification](docs/verification.md): platform checks and their limits
- [Settings](docs/settings.md): portable settings and migration
- [Stock WinUI controls](docs/stock-winui-controls.md): the platform controls the shell builds on
- [Dependency licenses](docs/dependency-licenses.md): the package declaration inventory

## License

Original shared code is available under 0BSD. Existing application and imported code retains its existing license until its provenance and ownership are reviewed.
