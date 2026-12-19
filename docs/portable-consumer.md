# Start a portable consumer

An asset-listing CLI needs only Core. The existing apps declare
`https://github.com/slfx77/Multitool.Shared.git` as their submodule origin. For a locally developed
revision, use a checkout or team mirror containing that commit. From the new app's Git repository,
run `git submodule add <accessible-Shared-origin> shared/Multitool.Shared`, check out the intended
revision in that directory, and commit the gitlink with the app. Use project references
while the apps migrate. The planned switch to versioned NuGet packages follows stable
consumer adoption. [Distribution plan](program.md#modernization-coverage)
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

A game-specific archive can implement the same [asset source interface](../src/Slfx77.Multitool.Core/Assets/IAssetSource.cs).
For a game model format, implement `IModelSourceReader` in the app and register the instance
in its `ModelSourceRegistry`. AWE's `ModelWorkflow.CreateReaders()`, for example, registers
ASE, OMT and both Granny readers once for its GUI and CLI. An app can list the registered
formats before opening a file with `ModelFormatCatalog.Capture(readers, writers)`.
[Reader contract](../src/Slfx77.Multitool.Core/Models/Sources/IModelSourceReader.cs) · [Format catalog](../src/Slfx77.Multitool.Core/Models/Catalog/README.md)
For a Windows desktop host, follow [Start a desktop consumer](new-desktop-app.md)
for project setup, shell registration, source ownership and a focused build command.
The [renderer sample](../tools/Slfx77.Multitool.NativeRendering.Sample/README.md) demonstrates an external renderer.

## Adding a game

When adding a game, start in the consuming app. Give it a profile for detection,
record layouts and supported features. Reuse a reader across games that share a
format, and select a separate parser when the representation changes. For
example, Bethesda selects the record header size for Oblivion and Fallout 3
through their profiles. Neversoft selects a separate animation parser for THPS3.
Both approaches let the viewer and exporters consume the same `ModelDocument`.
For export, pass that document directly to the writer for the requested destination.
The GLB writer lives in Media and the `.blend` writer lives in Media.Blender.
[Reader layering](reader-layering.md) describes the dependency direction.
