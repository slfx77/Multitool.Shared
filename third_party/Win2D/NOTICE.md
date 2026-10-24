# Win2D source build recipe

This directory contains a build/package recipe and provenance for Microsoft Win2D
1.4.0 source commit `25680382dd2136779e10ea6084f0c5ba437ae288`. The acquired source
is MIT licensed: Copyright (c) Microsoft Corporation. All rights reserved. It is
not relicensed under the parent repository's 0BSD license. Preserve upstream
source notices. Every package produced by this recipe includes the original,
byte-exact `LICENSE.txt` from the acquired source at its root, together with this
notice and `UPSTREAM.json`. Multitool-authored recipe scripts and the projection
adapter are provided under 0BSD; see the repository root [LICENSE](../../LICENSE).
Those separate terms do not change the upstream Win2D MIT license.

The single authoritative acquired source remains under
`TestOutput/deadline-win2d-source-20261024/source`; this directory does not vendor
that source tree. It retains one approved immutable package under `packages/`,
so consumer restoration need not depend on that ignored workspace or a rebuilt
package. The recipe consumes the verified acquired source and its receipt. The
[fresh-checkout acquisition entrypoint](ACQUISITION.md) is source-reviewed but
unexecuted; clean-checkout consumer and source-rebuild qualification remain open.
`UPSTREAM.json` identifies the package identity, original acquisition receipt,
commit, tree, license hash, proven r4 recipe and historical output hashes. The
receipt records all 1,174 original files matching official Git blobs. The
retrospective r4 binding independently reconstructs their exact pinned Git tree,
excluding only generated root `bin`, `obj` and `packages` directories. Revalidate
original-file integrity before a release. Do not infer source identity from the
enclosing Shared Git HEAD.

## Immutable package adoption

The selected package is
`packages/Microsoft.Graphics.Win2D.1.4.0-multitool.source.x64.20261024.2.nupkg`,
1,369,578 bytes, SHA-256
`141dadd080ab8f31eb9b27ee65e42531bc2ed3626209e047132644c797842f70`.
It was created using recipe commit `5ffbae38` and independently archive-checked:
all 19 payload hashes and four generated metadata entries matched the prepared
inputs and declared dependencies; the original MIT license is byte-exact. This
is an independent source build, not an official Microsoft signed binary release.

Shared's root `NuGet.Config` maps the exact `Microsoft.Graphics.Win2D` package ID
to this repository feed, and the central version is an exact range. Adopting
applications need their own root configuration pointing to
`shared/Multitool.Shared/third_party/Win2D/packages` with the same exact-ID
mapping. Their other packages retain nuget.org as their source. This does not
change user/global NuGet settings. Consumer pins, regenerated committed locks,
locked builds and clean-checkout restoration still require integrator acceptance.

The WinUI project copies the package's original MIT license and embedded
provenance into `notices/Win2D` in build/publish output, outside single-file
bundles. The package's embedded `NOTICE.md` and `UPSTREAM.json` are immutable
snapshots from preparation; their pending-packaging/acquisition statements do
not describe this later adoption candidate. Preserve those original documents
alongside the current map-renderer notice. Their hashes are recorded separately
in this repository's `UPSTREAM.json`; do not rewrite the approved archive when
updating repository documentation.

The supplied native payload is x64 only. All four GUI applications and the
ControlGallery declare x64 Windows execution. Shared libraries and the public
native-renderer sample retain their existing x86/x64/ARM64 restore-graph
declarations; this candidate neither removes those declarations nor qualifies
x86/ARM64 deployment. That wider graph needs explicit disposition before any
non-x64 adoption. Other dependency versions and platform contracts are unchanged.

Preserve this exact archive for repeatable consumer restores. A source rebuild
has not been shown to produce identical package bytes and cannot replace this
version under its existing lock-file content hash. Any future rebuilt package
requires a new version and deliberate adoption. The package retains upstream
NU5128/NU5129 layout warnings and the missing-readme warning; archive inspection
does not imply runtime acceptance or general distribution readiness.

The successful r4 build used x64 native production projects, VC 14.44.35207 with
the v145 UWP targets, Windows SDK 10.0.26100.0/minimum 10.0.17763.0, .NET SDK
10.0.401, and the original AnyCPU/net6 Windows projection. The promoted wrapper
retains those settings, original assembly names and upstream signing-key behavior.
The external projection adapter changes only the native input from an AnyCPU
project reference to the freshly built x64 WinMD. It preserves the original
projection props/targets and dependency versions. No upstream source file changes.

## Build after separate SDK admission

Run each phase in a fresh PowerShell 7 child. Pass the existing acquired tree and
its containing workspace explicitly; `SourceRoot` must equal
`BuildOutputRoot/source`. Upstream-generated `source/bin`, `source/obj` and
`source/packages` are intentional. Dependency caches and timestamped logs stay in
`BuildOutputRoot`; no source copy, global cache configuration or feed is created.

```powershell
$workspace = 'C:\dev\Multitool\Multitool.Shared\TestOutput\deadline-win2d-source-20261024'
$recipe = 'C:\dev\Multitool\Multitool.Shared\third_party\Win2D'
pwsh -NoProfile -File "$recipe\build-source.ps1" -Phase Restore -SourceRoot "$workspace\source" -BuildOutputRoot $workspace
pwsh -NoProfile -File "$recipe\build-source.ps1" -Phase Build -SourceRoot "$workspace\source" -BuildOutputRoot $workspace
```

`RestoreProjection` is available only when the native dependencies are already
restored. Restore may access the original upstream NuGet sources; it requires its
own authorization/admission and is never performed by the package recipe. Build
does not invoke restore. A successful build emits `source-build-<timestamp>.json`
binding the generated package inputs to their SHA-256 values. The promoted build
wrapper has not been executed; the prior successful r4 build does not qualify
every change in that wrapper. Existing r4 outputs can instead use
`source-build-retrospective-r4.json`, which explicitly records the historical
script/log hashes, current source-tree verification and generated-input hashes.
That retrospective binding does not claim a new build or runtime execution.

## Prepare and pack after separate authorization

Choose an unused version and pass a successful build receipt or the explicit
retrospective r4 binding. `Prepare` writes a derived nuspec and input-hash manifest
under `package-preparation/<version>` without copying payloads or creating a
package. `Pack` independently writes under `packages-local/<version>` and requires
an explicit existing `NuGetExe`, or `DotNetExe` plus SDK `MSBuild.dll`; it never
downloads tools. The SDK route reads the existing projection assets directory
without restoring or adding dependencies to the prepared nuspec. Each output directory
is immutable, so use a new version after a failed or completed attempt.

`Prepare` and `Pack` have completed for
`1.4.0-multitool.source.x64.20261024.2`; archive inspection passed as recorded
above. Consumer use remains unqualified. The commands below illustrate a future
new version; do not rerun the completed version or overwrite its archive.

```powershell
$newVersion = '<unused 1.4.0-multitool.source.x64.YYYYMMDD.N version>'
pwsh -NoProfile -File "$recipe\pack-source.ps1" -Phase Prepare -SourceRoot "$workspace\source" -BuildOutputRoot $workspace -Version $newVersion -BuildReceipt "$workspace\source-build-retrospective-r4.json"
# Only after package execution is separately authorized:
pwsh -NoProfile -File "$recipe\pack-source.ps1" -Phase Pack -SourceRoot "$workspace\source" -BuildOutputRoot $workspace -Version $newVersion -BuildReceipt "$workspace\source-build-retrospective-r4.json" -DotNetExe 'C:\Program Files\dotnet\dotnet.exe' -SdkMSBuild 'C:\Program Files\dotnet\sdk\10.0.401\MSBuild.dll'
```

The derived nuspec retains `Microsoft.Graphics.Win2D` as its package ID solely for
existing dependency/build-import compatibility, uses a distinct local prerelease
version, and clearly labels itself an independent source build. It retains the
upstream native/managed build imports and original `Microsoft.Graphics.Canvas`
assembly/WinMD names. It removes x86/ARM64 payload entries, uses the x64 WinMD for
both shared metadata entries, includes the x64 generated header and original
published native header, and delivers the original MIT license as a NuGet file
license. This package supports x64 consumers only; it cannot replace the official
multi-architecture package in x86/ARM64 deployments. Do not fill missing assets
from Microsoft's signed package or replace official version 1.4.0 in any cache.

Windows App SDK/WinUI, Windows SDK, compiler tools and other dependencies retain
their own licenses, notices and redistribution obligations. Win2D's source MIT
license does not relicense those components or Microsoft's separately distributed
signed Win2D binaries. The package retains its original WinUI package dependency;
it does not bundle those dependency payloads.

Package archive inspection is complete for the immutable package above. Consumer
restore/activation, source-graph adoption, remaining architecture/runtime
acceptance and any publication are separate gates. Neither this recipe nor the
earlier offscreen source-DLL checks closes them.
