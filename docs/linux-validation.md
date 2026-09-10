# Linux acceptance, September 9, 2026

All four applications and an independent package consumer passed real Linux
execution in the focused increments recorded below. This record separates portable runtime evidence from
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

## AWT scene dialogue/audio follow-up

The fresh `acceptance-20260909-awt-dialogue-v2` snapshot adds the verified
`lcp-pc-scene-vo-v1` resolver, JSON CLI, and original-WAVE export to the earlier `.4` AWT
acceptance. It retains the same immutable Core/Media `.4` packages. The default suite and
Windows preview evidence are recorded separately in AWT's `docs/modernization.md`.

```powershell
python tools/validation/prepare-linux-acceptance.py --label acceptance-20260909-awt-dialogue-v2 --apps awt
./tools/validation/run-linux-acceptance.ps1 -Label acceptance-20260909-awt-dialogue-v2 -Phase prepare
./tools/validation/run-linux-acceptance.ps1 -Label acceptance-20260909-awt-dialogue-v2 -Phase awt-dialogue
```

The Linux phase runs these operations inside the isolated snapshot, with the existing external
LCP PC corpus supplied read-only through the source's `Sample` symlink:

```bash
dotnet build awt/tests/AweMultitool.Tests "${build[@]}"
dotnet awt/tests/AweMultitool.Tests/bin/Release/net10.0/AweMultitool.Tests.dll --progress off --explicit on --filter-class '*DialogueAudioResolverTests' '*DialogueAudioCorpusTests'
dotnet publish awt/src/AweMultitool "${build[@]}" -f net10.0 -r linux-x64 --self-contained true -o "$validation_root/publish/awt"
"$validation_root/publish/awt/AweMultitool" dialogue-audio "$fixture" --row 1 -o "$validation_root/converted/dialogue"
```

`build` contains the reusable script's portable-target, restore-source and compiler-concurrency
arguments. `fixture` is the original LCP PC `DATA1/Dialogue/BM_Front.sbt` file; the export command
is run a second time to verify exit 1 and an explicit JSON overwrite refusal.

All eight final dialogue tests passed with zero failures or skips, including the available
99-table corpus: 3,148 rows yielded 1,082 unique matches, 140 missing, 13 ambiguous and 1,913
unsupported. Portable build and trimmed self-contained publish completed with zero warnings
and errors. The published executable's stdout parsed directly as JSON and selected original
line 1 with table hash `258dbede1741eedea8ffc20bb0fba3c89d9383418b27588461bc002e745beb21`.
It exported `VO/BM_Front/BM_Frontaaa.wav`, whose bytes exactly match the original `.sbv`:
SHA-256 `9019ca3385dbf7c7ad6bbc0950274a714aaf242b4eb0e76fc6a538e84ce81f63`, mono WAVE,
22,050 Hz, 49,338 frames. The second export refused the existing destination and preserved it.

The first `awt-dialogue-v1` run passed 16 dialogue and existing audio catalog/command cases,
but its published-executable JSON check failed because the application's existing ASCII startup
banner preceded the report. The entry point now suppresses that banner for `dialogue-audio`.
A fresh v2 source/cache/publish and the Windows GUI-target executable both verified valid JSON.
The failed attempt remains in the ignored evidence directory. The two test runs overlap.

| Final v2 artifact | SHA-256 |
|---|---|
| Source archive | `e544d37091279814033d0d47c59461e161575967fbc5cf87864918717b063f9a` |
| Source manifest | `d3005213272251609feaf82acf89408d4722c583d727380b67b15d6ee4180cc9` |
| AWT source set, 513 files | `43d3e56329847884fba21971299958b3247fbaf14baa0f4449c807b5a74085c6` |
| Published Linux executable | `b72f1ac74afe63ad58891c729a9da37c06b6710aa156478634082fa982c90415` |
| Immutable executed `linux-acceptance.sh` copy | `b15c9c46829d582be42c40233350b97573413211624b04cbaf503bad9d9d1e3e` |

Evidence under `TestOutput/linux-acceptance/acceptance-20260909-awt-dialogue-v2` includes
`awt-dialogue-build.log`, `awt-dialogue-tests.log`, `awt-dialogue-publish.log`,
`awt-dialogue-export.json`, `awt-dialogue-overwrite.json`, and
`awt-dialogue-published-summary.json`. All app source hashes matched the snapshot after final
Windows verification; later changes only record evidence and ignore local verification artifacts.
No Linux audio device or GUI ran. The fixture establishes path/content identity, not semantic
speaker recognition, lip synchronization, or mappings for other games. macOS remains unverified.

## BMT exact lockfile preservation audit

The accepted `acceptance-20260909-bmt-v4` Linux run compiled and published the portable app and
passed 154 focused tests, but its restore used `BuildTestsOnly=true` without locked mode. A
subsequent manifest check found one changed source lock: the app's `packages.lock.json` lost its
four Windows-TFM target groups. Its four retained `net10.0` and runtime-specific groups have
exactly identical dependency records, including resolved versions, content hashes and dependency
edges. Tests and tool locks did not change. This is target-matrix pruning, not package-version drift.
The structural comparison is retained in `TestOutput/bmt-lock-drift.json`.

A separate `bmt-locked-restore-v1` fixture was extracted from the original acceptance archive into
`/home/slfx77/.cache/multitool-modernization-20260909/bmt-locked-restore-v1`. All source/package
hashes matched the archive manifest before execution. It used its own NuGet package directory and
the same SDK 10.0.400, under the machine-global compiler mutex. Neither the accepted Linux tree
nor an application source/lockfile was edited. The archive manifest SHA-256 is
`068772165ffde4268455d0820f9dfdc76b9c88407d681032de42e02205ae8f22`.

These commands restored the complete framework/RID graph, then resolved portable references and
Linux-RID packages without restoring or compiling application code:

```bash
dotnet restore bmt/tests/BethesdaMultitool.Tests/BethesdaMultitool.Tests.csproj --locked-mode --configfile NuGet.Config -p:EnableWindowsTargeting=true -p:Configuration=Release -m:2 -nodeReuse:false
dotnet build bmt/src/BethesdaMultitool/BethesdaMultitool.csproj --no-restore -f net10.0 -t:ResolveReferences -c Release -m:2 -nodeReuse:false -p:UseSharedCompilation=false -p:BuildProjectReferences=false -p:BuildTestsOnly=true -p:EnableWindowsTargeting=true
dotnet build bmt/src/BethesdaMultitool/BethesdaMultitool.csproj --no-restore -f net10.0 -r linux-x64 -p:SelfContained=true -t:ResolvePackageAssets -c Release -m:2 -nodeReuse:false -p:UseSharedCompilation=false -p:BuildProjectReferences=false -p:BuildTestsOnly=true -p:EnableWindowsTargeting=true
```

All commands succeeded; both resolution targets reported zero warnings and errors. All eight app
framework/RID groups remain in the lock and assets graph. All four source lockfiles remained
byte-for-byte identical before restore and after both resolution targets:

| BMT lockfile | Unchanged SHA-256 |
|---|---|
| `src/BethesdaMultitool/packages.lock.json` | `2ffe350cebc7a9c132aecc09ada58d1eeb3de79e1626f49f38a3bb884b16e750` |
| `tests/BethesdaMultitool.Tests/packages.lock.json` | `599bfca6ed4a39f41bcd16d1d07241518844fffa70b1d16dba14b566ecd906d0` |
| `tools/EsmAnalyzer/packages.lock.json` | `38caec220a02ac7b606505d2e2d17d00d2e6ae4328f7eb588af05f1bb2358f3e` |
| `tools/Shared/packages.lock.json` | `2241481b7e74dcdcd600303146b730ecc12cbd8e49aa55755ef95ee499fe229a` |

The repeatable sequence is full-matrix `--locked-mode` restore with `EnableWindowsTargeting=true`
and no portable-only TFM override, followed by portable build/publish with `--no-restore`. The
maintained BMT runner now uses that sequence and compares every source lock to its original
manifest before restore, after restore, and after publish. It fails if any lock bytes differ.
The modified shell script passed `bash -n`. The full 154-test/build/publish acceptance was not
repeated solely for this runner correction: it already exercised the identical portable package
records. This new evidence establishes locked restore and reference resolution, not another full
compile/publish or a Windows GUI build on Linux. Other app runner phases are unchanged and their
earlier execution does not retroactively become locked-mode evidence.

Evidence is in `TestOutput/bmt-locked-restore-v1`: `initial-hashes.json`, `locked-restore.log`,
`portable-resolve-references.log`, `linux-rid-resolve-packages.log`, and `final-lock-check.json`.
The executed experiment script `TestOutput/bmt-locked-restore-v1.sh` has SHA-256
`cea2b806f2f416e8c7fad5c1ca86b4afd18b7c310b56860a210ae46ed3d3a3a3`;
the maintained `tools/validation/linux-acceptance.sh` immediately after this correction has SHA-256
`15971a30a42fa5fe3876ba2c57726858decac56ae483dd29a92ae01cfedadb67`.

## BMT portable integration acceptance

The `acceptance-20260909-bmt-v4` archive contains 5,209 captured BMT source files,
including the required DDX submodule source. SHA-256 of the archive is
`5cebc444d76998b3f2658517b74f4c18330fe579d54b61bc1bb9b2aabf307e5d`.
The immutable executed shell copy is
`931e1df8e868f1aa630d635f52ea37b18b9e38fa579e79a88913bc36dc65820d`.

The test build completed in 10m52s with zero errors and 70 existing test-project
warnings. All 154 focused tests passed. The published self-contained Linux binary
passed all 17 commands in `tools/validation/bmt-published-smoke.py`: folder/ZIP
enumeration, overlapping selections and exclusions, unique relative outputs,
partial failure preservation, overwrite and traversal refusals, LIP samples and
malformed inputs, unique/missing/ambiguous voice identity and selected export, and
XML sidecar/stale-link handling. These fixtures are synthetic and contain no
private corpus bytes. The same helper passed against the Windows-hosted portable
entrypoint. Its float validation compares the resulting float32 representations,
avoiding an invalid comparison between source float32 and Python float64 values.

The published executable SHA-256 is
`c1622f8c700622d906ab703302eb0c86238c41aa7fd73fe0e4fc7a08d79d0f6b`.
The executed Python helper SHA-256 is
`5336581bdfca08e001f8452af3ec1cea9bcd2700e9f63615cdc7f8f838b16522`.
Evidence under the label includes `bmt-build.log`, `bmt-tests.log`,
`bmt-publish.log`, and `bmt-published-summary.json`. Later runner revisions capture
the Python helper in the immutable source archive. The lock preservation audit
above states the precise restore limitation and its separate verification.

## NMT workflow migration acceptance

`acceptance-20260909-workflow-v5-final` contains 3,629 NMT source files and uses the
exact Core `.5` package. Its archive SHA-256 is
`54f0296aea82e158eeafd53129f94210a245d029bee3276a6b27f034323ea1db`.
The workflow phase built successfully in 3m39.54s with zero errors and 522 existing
warnings. All 12 portable workflow tests passed; the thirteenth test explicitly
skipped Windows registry access. This checks portable persistence, path precedence,
and settings semantics; the actual one-time registry import passed on Windows.
No new NMT publish is implied by this test-only follow-up. Evidence is
`nmt-workflow-build.log` and `nmt-workflow-tests.log` under that label.

## Shared cleanup and package `.6` acceptance

The `acceptance-20260909-shared-cleanup` source archive SHA-256 is
`9bd7a269f4be64e54a2ef1c39fb417ed1d93f7b5abaf63f057023f5e3a1e86cf`.
It contains the final cleaned C# source before the package-version metadata bump
from `.5` to `.6`. Core passed 44 tests, Media eight, and DevTools five, all with no
failures or skips. All three builds have zero warnings and errors. The reusable
runner no longer forces `TargetFrameworks` on single-target shared test projects,
so xUnit imports its correct entrypoint properties without CS8892 warnings.

The subsequent `acceptance-20260909-consumer-v6` run contains only the maintained
package-consumer source, its exact package lock, validation helper, and immutable
packages. Archive SHA-256 is
`d955b8b85dc745fa873c85433e5c984c7a36e96557f3d2a5bea03eb9ad1d2177`;
executed shell SHA-256 is
`5a0becd7fd5b1268e59eb7b2b5910de869800414e15b590aebdbab8d05380ee7`.
An empty Linux package cache restored Core/Media `.6` in locked mode. All ten
source-lifetime, preferences and GLB checks passed with zero build warnings/errors.
The resolved graph contains packages only, with no sibling source/project
references; the committed lock remained byte-identical. This portable consumer
does not load the Windows-only WinUI package. No packages were publicly published.

## AWT InstallShield archive Explore acceptance

`awt-archive-v1` captured 524 AWT source/configuration files with unchanged exact shared `.4` package
pins, the independent executable-smoke helper and immutable package archives. Source archive SHA-256:
`3bb4ce7d55ca7eb8f7363766eeb0b7997440640bf141d707db98c5ccc8114a84`.
Source manifest SHA-256:
`2bc85571b4a97d671b40caf7f5e50530d2aef49ef8681ce21d01272d272e797b`.
The AWT source-set digest is
`f9981874a63567ea8529deceb22041c02ad08c992d396ad39cc8ec4cf347904b`, computed over manifest-order
UTF-8 `path<TAB>sha256<LF>` records. All 524 snapshot files still matched after the Windows/Linux
acceptance runs; subsequently added UI automation and documentation are separate validation material.
The immutable executed shell digest is
`bee8e3c26ff0a5a029fb225c92c976e7514bd100b8dc0af4766c5e5d8dd1f785`.

Windows orchestration:

```powershell
python tools/validation/prepare-linux-acceptance.py --label awt-archive-v1 --apps awt
./tools/validation/run-linux-acceptance.ps1 -Label awt-archive-v1 -Phase prepare
./tools/validation/run-linux-acceptance.ps1 -Label awt-archive-v1 -Phase awt-archive
```

The maintained phase uses Ubuntu 24.04 WSL2, SDK 10.0.400, the persistent SDK path recorded above,
a fresh source directory and independent `nuget-apps` cache. The compiler mutex serializes restore,
build and publish with Windows work. Core commands, with `$validation_root` set to the fresh label:

```bash
dotnet restore awt/tests/AweMultitool.Tests/AweMultitool.Tests.csproj \
  --locked-mode --configfile "$validation_root/NuGet.Config" \
  -p:EnableWindowsTargeting=true -p:Configuration=Release -m:2 -nodeReuse:false
dotnet build awt/tests/AweMultitool.Tests -c Release -m:2 -nodeReuse:false \
  -p:UseSharedCompilation=false -p:EnableWindowsTargeting=true \
  "-p:RestoreConfigFile=$validation_root/NuGet.Config" --no-restore
dotnet awt/tests/AweMultitool.Tests/bin/Release/net10.0/AweMultitool.Tests.dll \
  --filter-class '*CabinetBrowsingTests' '*CabinetCorpusTests' '*ExploreWorkspaceTests' \
  --explicit on --show-live-output on --no-ansi
dotnet publish awt/src/AweMultitool -c Release -m:2 -nodeReuse:false \
  -p:UseSharedCompilation=false -p:EnableWindowsTargeting=true \
  "-p:RestoreConfigFile=$validation_root/NuGet.Config" --no-restore \
  -f net10.0 -r linux-x64 --self-contained true -o "$validation_root/publish/awt"
python3 "$validation_root/validation/awt-archive-smoke.py" \
  "$validation_root/publish/awt/AweMultitool" "$validation_root/archive-smoke" \
  --corpus "$validation_root/awt/Sample/Builds"
```

Unlike the earlier AWT portable runs, this restore preserves the complete committed Windows/portable
framework and RID matrix: it does not override `TargetFrameworks`. Locked restore, portable build and
trimmed self-contained publish all passed without warnings or errors. The phase checks committed lock
hashes before restore, after restore and after publish; both remained exactly:

| Lock | SHA-256 |
|---|---|
| `src/AweMultitool/packages.lock.json` | `fb3f39c724d77e8d5c101c41197592dd33f5e6d6d5d4d0b048a7cce6e45b02ba` |
| `tests/AweMultitool.Tests/packages.lock.json` | `5d8747b6abdc0ce15532291dc38989b24e3369d05ab92ed78a8f5ae881187be5` |

Linux passed **19/19 focused tests with no skips**. The included corpus sweep decoded all **18,653
records / 4,103,343,018 bytes** from the nine available cabinets and compared **27 SHA-256 values**
against independently installed originals. This checks the changed inflater's rejection of excessive
decoded output against every available record, rather than validating only synthetic files. Counts by
game: Jimmy Neutron 524, Jimmy vs Negatron 1,002, Employee of the Month 1,440, Battle for Bikini Bottom
1,202, Scooby-Doo 2 1,680, Movie 6,109, Lights Camera Pants 4,658, Nighty Nightmare 1,743 and Operation
Krabby Patty 295. Four cabinets are IS5; five are IS7.

The actual published executable passed **14 invocations**: independent synthetic metadata, required
selection, invalid selection, four exact original exports with duplicate paths, refusal to overwrite,
and all nine real cabinet catalogs. All nonempty stdout reports parsed as JSON. The binary SHA-256 is
`392666f6516a9524788a95a2f82635679529ea8c38d97717aad440ab3632e502`.
Evidence is `TestOutput/linux-acceptance/awt-archive-v1/{host.log,awt-archive-*.log,awt-archive-*.json}`.

The matching Windows build passed with zero warnings/errors; 351 default tests passed, with 188
explicit cases unselected, and the same focused 19 passed with no skips. The Windows GUI executable
passed the same 14 CLI checks. Its implementation assembly hash is
`0e1cc3b16d2f702005372aebb8af33ac28f626f9ec1bbddd8794c8d77f5e6c4d`; its matching portable PDB hash is
`f87a0a7cbe0f94d3da25d0cf84b1378ce969e79e84bc9dba1bc1238becadf367`. The PDB/PE GUID and 319 physical
source-document checksums matched; 55 virtual generated documents were recorded separately.

Actual owned-process GUI automation passed duplicate selection, filtering without losing checks,
standalone image preview, WAVE playback progression, stopping on view changes, unsupported native
preview, four exact-hash exports through the real picker, refresh, folder Maps restoration and archive
reopening. The process exited cleanly. Evidence is `TestOutput/awt-archive-pdb-final.json`,
`TestOutput/awt-archive-windows-cli-final`, and isolated AWT `artifacts/modernization/archive-*.log`.
Windows evidence here uses current build outputs; the earlier Windows publish bundle predates this
archive increment. Linux did not exercise a GUI or sound device, and macOS remains unverified. Maps,
companion-based native previews, dialogue binding and nested archive browsing are not claimed for the
new archive adapter; its supported surface and explicit limits are documented in AWT
`docs/formats/archive-explore.md`.


## Shared selection and immutable package .7

`acceptance-20260909-shared-selection-v7` captures 146 shared files and the
consumer/validation helpers. Archive SHA-256:
`471b862bc9b7a1b378f9375073c86d4248f6803ae01c741078390c891b64df17`.
All 75 Core, eight Media and five DevTools tests pass without skips. Each build
has zero warnings/errors. The Windows Core gate passes 74 with one explicit
symlink-privilege skip. Both platforms cover dot-hidden drive roots, different-
length linguistic ancestors and comparer-equivalent root replacement.

All four immutable `.7` packages then built with locked restore and zero
warnings/errors. `acceptance-20260909-consumer-v7-final` contains only three consumer
files, four validation helpers and immutable packages; it has no shared/application
source checkout. Archive SHA-256:
`10f9fcec4daa49bbfbe3c37b0683a6d8e0befe8664127c6e3b11d9104a989486`.
Its empty-cache locked restore and build pass with zero warnings/errors. The
actual consumer passes 14 checks, including both linguistic replacement fixes,
relative-path validation, source leases, preferences and GLB hierarchy/metadata.
The committed lock is byte-identical after the run, and all restored library
entries are packages with exact Core/Media `.7` identities.

The shared suite executed immutable Bash SHA-256
`fa1f692637b18930c68fd8b5d33ac964bc5574ca5ed0e494ea26bb19d89cc4ce`;
the final consumer used
`32a7370fd2448bb632b8c046cb7cf7690a3fcbf0f72a296b720f165f6641fbd5`.
The final consumer lock uses committed LF line endings (SHA-256
`e23215db27ed745dbed65ef8f33c3c644cfbfdbb32e28063874080a862f134ab`).
Detailed evidence is in `TestOutput/linux-acceptance/<label>`; benchmark source,
raw measurements, review coverage and limits are in
[selection performance](selection-performance.md). At this package checkpoint, accepted app pins remain
BMT/AWT `.4`, NMT `.5` and OTV `.2`; package availability does not claim application
adoption or a public release.


## Bethesda actor, TRI, EGM and portable-path acceptance

`acceptance-20260909-bmt-actors-tri-egm-v2` captures 5,241 application files.
Archive SHA-256:
`6ef83613c6d395cdf9dfc7716d5a237fed8b11b509f33abda434ee2cfb02d4cc`.
The complete committed framework/RID lock matrix restored unchanged before
portable compilation. All **247 focused tests passed**, without skips. The
analyzer-enabled build completed in 8m08.04 with zero errors and 70 diagnostics
attributed to unchanged test files. New actor/path/TRI/EGM diagnostics had been
resolved; the remaining backlog is not cleared by this gate.

The initial publication failed because global `linux-x64` flowed into DDXConv,
which the application uses as a managed library. Its project reference now
removes `RuntimeIdentifier`, `SelfContained`, and `PublishSingleFile` from that
reference invocation. The application's existing self-contained executable
reference exception now applies to portable and Windows targets. DDXConv's
standalone configuration remains independent.

A fresh `acceptance-20260909-bmt-publish-v3` snapshot restored the complete matrix
in locked mode and published the self-contained, trimmed Linux binary with zero
warnings/errors. Archive SHA-256:
`bb160ee978e579e6fe65cacdd68e49e0a24435094756a1952515b4baffebb9e8`.
Its source comparison with the tested snapshot contains exactly the project
configuration and two documentation files; every application/test C# file is
identical. The `bmt-publish` phase intentionally runs restore, publish and actual
CLI smoke tests; it does not rerun the preceding 247-test suite.

All **46 published commands** pass: 17 existing asset/dialogue/LIP/sidecar checks,
12 generated-inventory cases, and 17 TRI inspection/data/malformed-input cases.
The actor cases include repeatable seed, level eligibility, explicit empty output,
partial missing/cyclic results, invalid input and overwrite refusal. Fixtures are
synthetic; the separate Windows private-corpus geometry checks remain separate.
Final Linux executable SHA-256:
`a1d178838c767a0cf89bc346cc0dd12eb6705babdbb73502c71ad42595252b2d`.
All four committed package locks remain byte-identical after publication.

The test run used immutable Bash SHA-256
`32a7370fd2448bb632b8c046cb7cf7690a3fcbf0f72a296b720f165f6641fbd5`;
the successful publish used
`8dbeeeb5109122d65f86d95c691161df1d11bcb0232700892b53379a5740c575`.
Receipts, commands, individual exits and the source comparison are in
`TestOutput/linux-acceptance/<label>`, including `tested-source-delta.json` in the
publish run. This validates the actor and strict format-reader increment;
EGM reader adoption into CLI/rendering, synchronized facial/body playback, and
broader recovery/game/platform coverage remain outstanding.
