# AWT and OTV Windows publish acceptance

On September 9, 2026, both applications published from their verified isolated checkouts into
fresh ignored `TestOutput/windows-publish-awt-otv-v1/{awt,otv}` directories. The actual published
executables passed startup, navigation and CLI checks. These are local development artifacts;
no public release, signing, installer, or clean-machine certification was performed.

## Source and build provenance

The current complete source catalogs match the accepted Linux snapshots except for documentation
and AWT's local-artifact ignore rule. Project files, package locks, XAML, assets, and implementation
files are unchanged. Before publish, `verify-build-pdb.ps1` matched each assembly's CodeView GUID
to its portable PDB and compared physical source checksums: 311 AWT documents and 75 OTV documents
matched. The PDBs also contain 55 AWT and 10 OTV virtual generated documents under `obj/`; these
were generated in memory and are recorded separately, not claimed as independently matched files.
The complete source/configuration comparison complements the PDB check, which alone cannot detect
new compiler inputs or project configuration changes. All source/lock hashes still matched after
publishing and GUI/CLI execution.

| Artifact | SHA-256 |
|---|---|
| AWT current source set, 513 files | `cd1b6213b6e9b0d525cb6f3e5e9a4ca5102a9b340b5f44c006da93c46a9a7497` |
| OTV current source set, 1,156 files | `fe489a4ae72ad303e002a14a44cf118e94578764c1dee36eb3b6337a9af56c54` |
| AWT published executable, 95,716,106 bytes | `24745b79df8750f5713a2276650c579e5747b7d041731b822da0635317667652` |
| OTV published executable, 93,551,580 bytes | `0ee0605d894dc0eb95c1e5ae4e5d7759e3afa24c522c657bb772e7c6be9c9bfe` |
| AWT complete publish file set | `eca4bdf72a1613643538755397de5a9c98df114032e6dbb93d7fc60acae77978` |
| OTV complete publish file set | `0d92245111c40577471f5828ccd33d485a9bcc4ad0a77bac84b97c372856b88d` |

Source/file-set hashes use UTF-8 newline-joined path-sorted `path + NUL + sha256` records.
The source snapshots precede the documentation paragraphs recording these results.

## Options and execution

Both publishes ran under `Global\DotnetSharedCompilerBuild` with workstation-GC settings, two
MSBuild nodes, and compiler-server reuse disabled. Existing accepted Release outputs were reused;
there was no new restore or compilation. Publish logs contained zero warnings and errors.

```powershell
dotnet publish .worktrees/JimmyPCTool/src/AweMultitool/AweMultitool.csproj -c Release -f net10.0-windows10.0.26100.0 -r win-x64 --no-build --no-restore -m:2 -nodeReuse:false -p:UseSharedCompilation=false -o TestOutput/windows-publish-awt-otv-v1/awt
dotnet publish .worktrees/OTWINRe/src/OregonTrailViewer/OregonTrailViewer.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 --no-build --no-restore -m:2 -nodeReuse:false -p:UseSharedCompilation=false -o TestOutput/windows-publish-awt-otv-v1/otv
```

Evaluated properties retain AWT's compile target 26100, OTV's compile target 19041, and both apps'
minimum Windows version 17763. Both are `win-x64`, self-contained, WindowsAppSDK-self-contained,
compressed single-file publishes with `IncludeAllContentForSelfExtract=true`. `PublishTrimmed`
is unset for these Windows targets; CLI-only trimming options were not applied to the GUI.
AWT's output includes its third-party notices and both required license texts beside the bundle.
This evaluation does not certify runtime behavior on Windows 17763; the smoke ran on this host.

Five owned-process UI Automation runs passed and closed their processes: no-argument launch and
source navigation for each app, followed by AWT dialogue playback. AWT visited all seven native
panes, retained the Meshes subview across navigation, refreshed its source, and played the verified
voice through `00:01 / 00:02`; a missing next voice disabled playback and refresh cleared the preview.
OTV exposed Data and Assets, hid unsupported Maps, displayed original resource identity metadata,
retained checkbox state across navigation, and refreshed `OREGON32.DLL`.

Published CLI checks all exited zero with empty stderr: AWT `preferences --help` and
`dialogue-audio ... --row 1`; OTV `help`, `capabilities --json`, and `scan OREGON32.DLL --json`.
The JSON parsers verified AWT's single matched original line and OTV's schema/convert capability,
521 resources, and original language ID 1033. These runs use external fixtures; no game content
was added to the publish directories. Visual preview/layout was inspected from the published AWT
screenshot. This is focused acceptance, not a complete renderer/export or platform matrix.

Evidence is under the ignored run directory: `source-manifest.json`, `build-output-preflight.json`,
`published-manifest.json`, `published-binaries.json`, effective-property JSON, both publish logs,
GUI logs, `awt-dialogue.png`, CLI stdout/stderr, and `cli-summary.json`. Exact orchestration remains
in `TestOutput/publish-awt-otv-windows-v1.ps1`. The reusable read-only PDB verifier is
`tools/validation/verify-build-pdb.ps1`; it must be paired with source/configuration provenance.
