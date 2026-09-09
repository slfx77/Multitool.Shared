# Linux acceptance, September 9, 2026

OTV, AWT's final package `.4` snapshot, NMT's `.3` snapshot, and an independent package consumer passed real Linux
execution. This record separates portable runtime evidence from
the Windows GUI checks in `verification.md`; macOS execution remains unverified because no
macOS host was available.

## Environment and isolation

Ubuntu 24.04 x64 ran under WSL2 kernel `6.18.33.2-microsoft-standard-WSL2`, with .NET SDK
`10.0.400`, MSBuild `18.9.6`, and runtime `10.0.11`. The persistent SDK location was
`/home/slfx77/.cache/multitool-modernization-20260909/dotnet`. Every accepted run used a new
source directory below that cache, with no copied `bin`/`obj` directories or inherited Windows
NuGet cache. No GUI or audio-device backend was exercised by these Linux commands.

`tools/validation/prepare-linux-acceptance.py` catalogs the isolated application's tracked and
untracked source through the workspace helper, excludes generated output and corpus directories,
and records each source file and immutable package's SHA-256 in `source-manifest.json`. It
also hashes the complete archive. Extraction checks the file and package hashes. The private
game corpus is an external `Sample` symlink to the existing Windows-mounted fixture directory;
game files and the host's sound bank are not included in the archives or packages.

The PowerShell wrapper uses `Global\DotnetSharedCompilerBuild`, the same machine-wide mutex as
the Windows build wrappers. `linux-acceptance.sh` contains the exact build, test, publish, CLI,
and output-validation commands. It limits compiler concurrency and saves all command output in
`TestOutput/linux-acceptance/<label>/`. The prepared source remains on Linux under the matching
label. These generated directories are intentionally ignored by Git.

## Reproduction

Run from the shared repository in PowerShell. Labels must identify new directories. The
preparation script snapshots the current isolated checkout and locally packed packages, so new
runs have their own source hashes.

```powershell
# The recorded OTV run also archived an earlier AWT snapshot; that AWT snapshot was not tested.
python tools/validation/prepare-linux-acceptance.py --label acceptance-20260909-v3
./tools/validation/run-linux-acceptance.ps1 -Label acceptance-20260909-v3 -Phase prepare
./tools/validation/run-linux-acceptance.ps1 -Label acceptance-20260909-v3 -Phase otv

# Independent, immutable .3 package consumer with an empty NuGet package cache.
python tools/validation/prepare-linux-acceptance.py --label acceptance-20260909-v3-consumer2 --consumer-only
./tools/validation/run-linux-acceptance.ps1 -Label acceptance-20260909-v3-consumer2 -Phase prepare
./tools/validation/run-linux-acceptance.ps1 -Label acceptance-20260909-v3-consumer2 -Phase consumer

# AWT final .4 source, including its final shared glTF boundary.
python tools/validation/prepare-linux-acceptance.py --label acceptance-20260909-awt-v4 --apps awt
./tools/validation/run-linux-acceptance.ps1 -Label acceptance-20260909-awt-v4 -Phase prepare
./tools/validation/run-linux-acceptance.ps1 -Label acceptance-20260909-awt-v4 -Phase awt

# NMT .3 Explore/exporter snapshot, before the later UserSettings migration.
python tools/validation/prepare-linux-acceptance.py --label acceptance-20260909-nmt-v3 --apps nmt
./tools/validation/run-linux-acceptance.ps1 -Label acceptance-20260909-nmt-v3 -Phase prepare
./tools/validation/run-linux-acceptance.ps1 -Label acceptance-20260909-nmt-v3 -Phase nmt
```

All application builds pass `-c Release -m:2 -nodeReuse:false -p:UseSharedCompilation=false
-p:TargetFrameworks=net10.0`. Publishing adds `-f net10.0 -r linux-x64 --self-contained true`.
OTV also passes `-p:PublishSingleFile=true`; AWT retains its existing portable publish settings.
The explicit portable framework override avoids restoring Windows UI targets on Linux.

## OTV: completed

The source retained shared Core/WinUI pin `0.1.0-preview.20260909.2`. Portable build completed
with zero warnings and errors. All 170 tests executed: **163 passed, zero failed, seven skipped**.
The seven skips explicitly identify tests that require the Windows-local `gm.dls` path. Private
PE/NE corpus tests ran with available fixtures, including icon/text conversion and native resource
catalog checks. These are explicit platform fixture skips, not missing-corpus skips or false passes.

The published self-contained executable passed `help`, `capabilities --json`, and:

- `scan OREGON32.DLL --json`: 521 original resources.
- `convert OREGON32.DLL -o <new-output> --json`: 421 supported assets, all successful.
- `convert GRUELING.MID --dls /mnt/c/Windows/System32/drivers/gm.dls -o <new-output> --json`:
  successful 16-bit stereo WAVE, 44,100 Hz and 2,015,998 frames.

The MIDI command separately verifies the managed DLS/MIDI route on Linux despite the seven
tests whose default fixture path is Windows-only. The run does not redistribute the host bank.
No item failure was hidden by checking process exit alone: the script parses the catalog and
conversion JSON and validates the WAVE header and frame count.

Evidence: `otv-build.log`, `otv-tests.log`, `otv-publish.log`, `otv-capabilities.json`,
`otv-scan.json`, `otv-convert.json`, `otv-midi.json`, `otv-published-summary.json` and
`otv-fixture-sha256.json` under `acceptance-20260909-v3`.

## Standalone .3 package consumer: completed

`tools/validation/package-consumer/PackageConsumer.csproj` contains only package references to
shared Core and Media `0.1.0-preview.20260909.3`, with central package management explicitly
disabled. Restore used a previously nonexistent `nuget-consumer` directory and an explicit NuGet
configuration mapping `Slfx77.Multitool.*` to the copied immutable packages. Build completed with
zero warnings and errors. Runtime performed ten checks covering:

- Folder metadata, source retirement cancellation, and reading a retired source through its lease.
- Preferences persistence and round trip.
- glTF hierarchy, parent relationships, and native extras surviving GLB encoding.
- Atomic GLB save, overwrite refusal, and canceled encoding.

The resulting GLB has two nodes and 192 bytes. The script also inspected `project.assets.json`:
every library is a package, the only shared dependencies are exact Core/Media `.3`, and the
package folder is the new run-local cache. No source project reference supplied the implementation.
WinUI is platform-specific and is not a portable consumer dependency; this does not claim Linux
execution of WinUI or DevTools GUI code.

Evidence under `acceptance-20260909-v3-consumer2`: `consumer-restore.log`, `consumer-build.log`,
`consumer-result.json`, `consumer-package-check.json`, and `consumer-packages.lock.json`.
An earlier consumer helper attempted a nonexistent SharpGLTF convenience API and failed compilation;
that attempt is preserved under the original `acceptance-20260909-v3` label. The corrected consumer
was snapshotted and restored into a second entirely new directory/cache for the accepted result.

## AWT final .4: completed

The final snapshot uses shared Core/Media/WinUI `0.1.0-preview.20260909.4` and the original
`BuildGlbBytes(document)`/`Save(document, directory, stem)` API surface forwarding final encoding
to shared Media. Portable build and the existing trimmed single-file publish completed with zero
errors and one existing `S108` warning for `AudioCatalog`'s empty malformed-input catch block.
The default suite passed **330 tests**, with zero failures and 186 tests excluded by explicit-test
filtering (516 total). A second invocation with `--explicit on` ran **43 tests**, all passing with
zero skips, across `SkinnedExportTests`, `GltfExportCorpusTests`, `Gr2ModelBuilderTests`,
`GrnModelBuilderTests`, `Gr2AnimationReaderTests`, `GrnAnimationTests`, `ExploreWorkspaceTests`,
`PreferencesCommandTests`, and `LatestOnlyJobTests`. The private model corpus was available.
These are separate overlapping suites; the counts should not be summed as distinct coverage.

The published executable passed root help and preferences help, then these actual exports:

| CLI operation | External fixture | Validated result |
|---|---|---|
| `mesh ... --no-entities -o ...` | Jimmy Neutron `DATA1/omt/level1.omt` | One GLB v2 containing 141 meshes |
| `canvas ... -o ...` | Same OMT | 47 PNG files with valid signatures |
| `script ... --tsv ... --json ...` | Employee of the Month `DATA1/dialogue/c1l2s1.sb2` | 26 TSV rows and one valid JSON document |
| `audio ... -o ...` | Movie `DATA1/Elements/Effects/EffectModels/anemone_click.sbv` | One mono WAVE, 22,050 Hz, 87,455 frames |

The self-contained binary was executed directly, so the export checks cover its trimmed deployment
as well as the SDK-driven tests. Evidence under `acceptance-20260909-awt-v4` includes
`awt-build.log`, `awt-default-tests.log`, `awt-focused-tests.log`, `awt-publish.log`, all four
`awt-published-*.log` command logs, and `awt-published-summary.json`. The `.4` thumbnail UI adapters
are included in the source manifest but are Windows-only and therefore covered by separate
Windows validation, not these Linux tests. The remaining explicit AWT tests were not all enabled;
this record does not claim a full all-explicit corpus run.

## NMT .3: completed

The NMT snapshot retains exact Core/Media/WinUI `0.1.0-preview.20260909.3` pins and precedes the
subsequent portable UserSettings migration. Portable app/test build completed with zero errors
and 522 warnings; those warnings remain visible in the full log. The requested focused suite ran
**63 tests**, all passing with zero skips: `ExploreArchiveSourceTests`, `GltfModelExporterTests`,
`GltfAuthoredNormalTests`, `GltfCollisionGroupExtrasTests`, `GltfSingularBindTests`,
`GltfSkinnedTopologyTests`, and `ModelExportServiceSkinningTests`. This is focused validation,
not a claim that NMT's complete corpus suite ran on Linux.

Its existing trimmed, self-contained Linux publish succeeded. The published executable ran
`--no-gui --help` and `mesh <Anl_Pigeon.skin.xbx> --format glb -o <new-output>` against the
external THUG2 PC corpus with the original adjacent texture file. The result was one GLB v2,
12,248 bytes, containing 45 triangles, one material and one embedded image. Independent binary
header and JSON checks passed. Its SHA-256 exactly matches the earlier Windows-target and
Windows-hosted portable export, so this fixture preserved the final glTF output across platforms.

Evidence under `acceptance-20260909-nmt-v3`: `nmt-build.log`, `nmt-focused-tests.log`,
`nmt-publish.log`, `nmt-help.log`, `nmt-published-mesh.log`, and `nmt-published-summary.json`.
The GUI/source picker and visual preview checks remain separate Windows evidence in NMT's
`docs/shared-explore-adoption.md`. NMT's stable-release README was not changed for this work.

## Source and package fingerprints

All values are SHA-256. The manifest contains individual file hashes; the source-set hash below
is the UTF-8 encoding of newline-joined, path-sorted `path + NUL + sha256` records. Source snapshots
precede documentation-only additions recording their results.

| Artifact | Hash |
|---|---|
| OTV archive (also contains untested earlier AWT source) | `62fb7c2905e4114bfe81083863ccf99cfb57b1b5658d436a07abbe9cd08b1a5f` |
| OTV archive manifest | `b23c9deb3242d63353ad51fe48aa1b5f7547686cb8ffc86d4bee5dff541534be` |
| OTV source set, 1,156 files | `0e3feca66d4a62eee6b4c051cb474b3af5038fc86627c027852edbb1966af2d9` |
| OTV published Linux executable | `13e50c9f16229d7f0e1b35b80855c6ad07509d12450da4d6542dc33898a9c669` |
| Consumer2 archive | `d5b78226449157587272d4a139de6b8796762d24c6c663be1af3f1587ac58df0` |
| Consumer2 manifest | `a9279569fb033b8facff1d0d5c3d9cee8947edf39ee3778bafcac5283675a71c` |
| AWT .4 archive | `8654137e6a548b8a659bc2c5f6afbc55dc77608157323000746ea0bb3bc9e821` |
| AWT .4 manifest | `d274ee7c5b7058843e831dfeefc85c85fdcec74034f99fd8e9fc3debbd984614` |
| AWT .4 source set, 505 files | `fd3ea49a4479b6161e8c371351aeb8588a9f6087bd4f52f11ab17f0ae3773f98` |
| AWT .4 published Linux executable | `69e6467a3e5f13391df760130c1a489f0d6eedd9f185354317a7c04f25cda678` |
| NMT .3 archive | `4b73e96573c768f47a547d9bce013016f95cbe995a1582c0823ce32e6edd57ed` |
| NMT .3 manifest | `3acd7ae83df7c062525a8c95878cb0bc98380b70848eb34ac0fbe01c8daad000` |
| NMT .3 source set, 3,628 files | `c5513eb5f5e10661e4feeb3b7f0f712bab81e8ff32ec4051acaeacad74acfb68` |
| NMT .3 published Linux executable | `c8bf155b4cac096e4edea0d38db5fd429450262d763503134a0cae2f12618f22` |
| NMT textured pigeon GLB, both platforms | `1ff16db1ebdcb694296e3018c6df7be1f7a9c2bdd26cf05b392255df7a189e6f` |
| Core .2 package (OTV portable) | `89d37e5795b0a1d3848ba9b128b1d243f909b015e7701cfe41af7af034108e8f` |
| Core .3 package (consumer) | `05f0ef60c2e512337ad0547ac4fc3e1b6e9c7870bee4560c1869d0b098e5d92a` |
| Media .3 package (consumer) | `745b7b0ed04a4746d369e153dab7bbe1fae1e591286eb2edf9f4363fb4d3b1e1` |
| Core .4 package (AWT portable) | `bbf7ecef28f4dee3265a458a76035d1bf07ba48b0a391550dc2b4e4a66cc9e43` |
| Media .4 package (AWT portable) | `ebfc16d449d2eb6e2218f715e56ee2d0f178dd7b78b3663fcedaef328ff840aa` |
| External OREGON32.DLL | `44982bcff6a5339e99e43ac07d4f41c144f1ab634deb8eba55f59afc0f06000d` |
| External GRUELING.MID | `d0310bdb39399398101964725f81bc9fdd849f26b813321ae1749eda5787b3e2` |
| External Windows gm.dls | `3229b09b9d7d9f3f4793b0d9b34fe6abc75cfa4a2503c0c90f43ff651ba7f2c0` |
| External Jimmy Neutron level1.omt | `a1b525c433c613fc7e63b8fa69abb51a7a91565dce78970745afe158a05e7f6b` |
| External Employee of the Month c1l2s1.sb2 | `0980d31d1b837c1594e4e49045a5dae549e83bd1f2d3d9da3ed4f8c9139d2f44` |
| External Movie anemone_click.sbv | `fdf16125e593341836332aef4be93089685d177fc2c1786f7fee0f2f202c719d` |
| External Anl_Pigeon.skin.xbx | `05c7a47ef0b69d3b36b7c6baf0311c0e284d25686e3fe7c08688623231759744` |
| External Anl_Pigeon.tex.xbx | `1e8221ec2653911ab6a8507502f43237fc6b56bb0cdffe852a7ac251e5798271` |

The reusable scripts at completion of these runs have these hashes. Their later evolution is
separate from the retained source archives and command logs.

| Script | SHA-256 |
|---|---|
| `linux-acceptance.sh` | `63841819de52fa250ecc524b3f82416ccf9568d2c6e8a9714e8a781b150553c7` |
| `prepare-linux-acceptance.py` | `c72773ba0130bc235be12e4367a100f90c4f975f39bee9036e001dfbc73178b7` |
| `run-linux-acceptance.ps1` | `52c44392df1a06ce273bbd181dd2fc7d7a534c8f17ca4e2bc61dc2501f2df826` |
