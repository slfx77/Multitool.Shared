# Local Windows publish acceptance: NMT and BMT

Verified on 2026-09-09 from isolated application checkouts. These are local validation outputs under ignored `TestOutput/windows-publish-nmt-bmt-v1`, with no public package/application release or release tag. Current Windows tested was build 26200; the declared minimum OS was preserved rather than tested on a Windows 10 1809 machine.

| Application | Published executable | Bytes | SHA-256 |
| --- | --- | ---: | --- |
| NMT | `nmt/NeversoftMultitool.exe` | 110,337,467 | `8c3f92ac9dcb560416f40199ad3143d851c168ac0e73a9135394102072d3743f` |
| BMT | `bmt/BethesdaMultitool.exe` | 120,384,766 | `6edbe7bd238494f6c0a0c06990ceda5ac9da1aadb86ed24f96d720112ee945cd` |

Both retain Release, `net10.0-windows10.0.19041.0`, minimum Windows `10.0.17763.0`, `win-x64`, self-contained .NET and Windows App SDK, compressed single-file publishing, and no IL trimming. NMT retains the accepted shared `.5` package pins and BMT the accepted `.4` pins. Later shared `.6` packages are outside these outputs.

## Exact build boundaries

NMT's 1,885 production/root files match the immutable `acceptance-20260909-workflow-v5-final/source-manifest.json`. Its latest combined-target Release build is `TestOutput/nmt-workflow-windows-build.log`: zero errors and 328 existing analyzer warnings. Portable-PDB verification matched its assembly GUID, stamp and age, plus all 1,874 available document checksums. Another 2,049 generator documents have virtual paths and were recorded explicitly as unavailable generated text.

BMT's pre-TRI source was captured before subsequent actor/TRI changes as `TestOutput/linux-acceptance/windows-pre-tri-20260909/source.tar`: 5,210 files, SHA-256 `7e8361d18c0f533155ea876996236b2df00f4011bdd67396e6627cd3e7763674`. Its accepted Windows build is the isolated application's `TestOutput/actor-explore-smoke/dialogue-lip-windows-build.log`: zero warnings/errors, with `SkipAnalyzers=true` and shader generation disabled during that compile. This compile result does not clear BMT's analyzer backlog. PDB verification matched the assembly identity and 3,032 available source checksums; 143 virtual generated documents were recorded separately. Future worktree edits do not become part of this published bundle.

The C# metadata verifier and reports are under `TestOutput/BuildPdbVerifier` and `windows-publish-nmt-bmt-v1/{nmt,bmt}-pdb.json`. It rejects missing authored documents and mismatched source bytes, and validates the PE CodeView GUID/stamp/age against the PDB. Source/configuration manifests additionally guard changes that a PDB cannot detect, such as newly added compile inputs. The temporary verifier build has one CA5350 warning for its legacy SHA-1 PDB-checksum branch; package/app publish logs have no warnings. Checksums identify exact build inputs and are not an authentication mechanism.

## Publish commands

Run from the shared root under the machine-wide compiler mutex supplied by `tools/scripts/build.ps1`:

```powershell
./tools/scripts/build.ps1 -Action publish `
  -Project .worktrees/NeversoftMultitool/src/NeversoftMultitool/NeversoftMultitool.csproj `
  -BuildArgs @('-f','net10.0-windows10.0.19041.0','-r','win-x64',
    '--no-build','--no-restore','-o','<fresh-output>/nmt')

./tools/scripts/build.ps1 -Action publish `
  -Project .worktrees/Xbox360MemoryCarver/src/BethesdaMultitool/BethesdaMultitool.csproj `
  -BuildArgs @('-f','net10.0-windows10.0.19041.0',
    '--no-build','--no-restore','-o','<fresh-output>/bmt')
```

BMT obtains `win-x64` from its GUI project. An initial attempt with global `-r win-x64` failed with NETSDK1047 because that override also requested an unrestored RID target for DDXConv. The successful command preserves the dependency's existing configuration. It generated and validated all 124 embedded shader permutations and shipped the 1,512,361-byte DXBC pack. Neither successful publish rebuilt or restored the accepted application assemblies.

## Published executable checks

- NMT started without arguments. The real folder picker opened the bounded pigeon fixture, and Data/Maps/Assets each showed the same canonical source in both the shared header and the visible native input. Archive Extractor, Game Unpacker, Hash Reviewer, Explore and Settings remained reachable. Theme and language showed the existing System selections.
- NMT's published `--no-gui --help` and native `mesh ... --format glb -o ...` returned zero. The 45-triangle pigeon GLB was 12,248 bytes, SHA-256 `1ff16db1ebdcb694296e3018c6df7be1f7a9c2bdd26cf05b392255df7a189e6f`, matching the previously accepted Windows/Linux output. The Khronos validator reported zero errors and warnings. This was CLI export, with GUI source/navigation verified separately.
- BMT started without arguments and with the bounded synthetic FalloutNV plugin folder. Data/Maps/Assets controls, File Carver, Game Repacker, Texture Tools, DMP to ESM Converter, Batch Dump Analysis, Archive Browser, Model Tools, Diagnostics and Settings remained accessible. File Carver retained an independent empty recovery input after Explore loaded a source, and returning from tools preserved the Explore path. Opening the converters validates their published startup, not a complete conversion/repacking matrix.
- BMT's published INFO response button resolved the real private voice sample. Repeated Find retained a playable candidate; native playback advanced, pause/seek worked, and source replacement cleared the old transport/player cache. The LIP inspector showed 124 frames, 33 tracks and 30 Hz, with frame 30 at 1.0 second. The sidecar preserved authored node dimensions and offsets, displayed a scrolled route label, and reported the missing record reference.
- BMT's published `--no-gui --help`, `dialogue audio --help`, and `lip --help` returned zero. These establish CLI routing from the GUI bundle; the earlier portable export tests remain separate evidence.

The existing preference files stayed byte-identical. NMT created its previously absent `workflow.json` through the accepted one-time migration: the imported `PlayerVolume` string matched the existing read-only legacy registry value, and the legacy key remained readable. No theme/language/tool-path setting was edited by the harness.

All four owned GUI processes exited: NMT 98312; BMT 71372, 78664 and 40364. Scoped GUI logs contain no fatal/error entries. Validation used UI Automation without screenshots or global keyboard input. Private game fixture bytes remain under ignored test output/corpus paths.

Receipts, complete published-file hashes, commands/exit codes, settings hashes, migration checks, UIA source audit and logs are in `TestOutput/windows-publish-nmt-bmt-v1/`. Main files are `publication-receipts.json`, `{nmt,bmt}-published-files.json`, `cli-results.json`, `nmt-gltf-validator.json`, `nmt-gui.audit.json`, `bmt-dialogue-gui.log`, and `bmt-source-navigation-gui.log`.
