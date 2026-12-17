# Win2D source acquisition

Status: source-reviewed; unexecuted. `acquire-source.ps1` has not yet been
qualified on a clean checkout. It fills the acquisition entrypoint gap recorded
in the existing build/package notice without changing those prepared package
inputs. This document and the acquisition script are not package inputs.

The existing authoritative acquired source remains at
`TestOutput/deadline-win2d-source-20261024/source`. Do not acquire a duplicate
payload to use that existing tree. Its `acquisition.json` already supplies the
receipt consumed by `build-source.ps1`.

## Fresh checkout

From the Shared checkout root, use PowerShell 7.2 or newer and an unused workspace
whose parent already exists:

```powershell
$recipe = Join-Path (Get-Location) 'third_party\Win2D'
$null = [IO.Directory]::CreateDirectory((Join-Path (Get-Location) 'TestOutput'))
$workspace = Join-Path (Get-Location) 'TestOutput\win2d-source-clean-checkout'
pwsh -NoProfile -File "$recipe\acquire-source.ps1" -BuildOutputRoot $workspace
```

The script contacts only the pinned official GitHub codeload URL and refuses
redirects. It checks the archive SHA-256 and exact size before extraction, then
extracts once within entry/expanded-size bounds. It reconstructs the complete
pinned Git tree from the extracted file bytes and names, using regular-file mode
`100644` and directory mode `40000`, and checks the original version and license.
Only then does it remove its downloaded archive and issue `acquisition.json`.
The source remains at `BuildOutputRoot/source`, as required by `build-source.ps1`.

It refuses an existing workspace. A failed attempt remains for inspection
without a successful receipt; use another unused path for a later attempt. It
needs no Git CLI, SDK, restore or package-feed configuration and performs no build,
packaging or consumer changes. Build and package execution retain their existing
gates documented in [NOTICE.md](NOTICE.md). Use the same `$workspace` and `$recipe`
variables when following the build commands there; their historical workspace
example applies only to the existing acquisition.

## Pinned evidence

The pins come from
`TestOutput/deadline-win2d-source-20261024/acquisition.json` and the independent
complete-tree reconstruction in
`TestOutput/deadline-win2d-source-20261024/source-build-retrospective-r4.json`.
The new entrypoint performs its own tree reconstruction and does not claim to
have downloaded the historical GitHub tree-metadata response.

| Item | Pin |
| --- | --- |
| Upstream version | `1.4.0` |
| Commit | `25680382dd2136779e10ea6084f0c5ba437ae288` |
| Git tree | `1594242a34561b7d3c4a25b4914e52faa15c4d67` |
| Archive URL | `https://codeload.github.com/microsoft/Win2D/zip/25680382dd2136779e10ea6084f0c5ba437ae288` |
| Archive SHA-256 | `38818c99e2655737be1d45aa06803f43fd57ce195ff189b9231f41a65233a945` |
| Archive bytes | `3137808` |
| Original files / expanded bytes | `1174` / `9732992` |
| Root `LICENSE.txt` SHA-256 | `c3ba493105fa52657c4c60d9b1680da7c01b188a8665d7a823c2a187fd259808` |
| Bounds | 64 MiB archive; 256 MiB expanded; 10,000 entries; 120-second download |

No acquisition, download, SDK command or package operation was run while adding
this entrypoint. A source review does not establish execution or clean-checkout
qualification.
