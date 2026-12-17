# Win2D dependency notice

The native map renderer selects `Microsoft.Graphics.Win2D`
`1.4.0-multitool.source.x64.20261024.2`, an independent x64 build of Microsoft
Win2D source commit `25680382dd2136779e10ea6084f0c5ba437ae288`. Copyright (c)
Microsoft Corporation. All rights reserved. The acquired source is MIT licensed;
its byte-exact license accompanies the application at
`notices/Win2D/LICENSE.MIT.txt`. Shared-authored map presentation code retains its
own repository license.

## Package terms

This is not Microsoft's signed binary package `1.4.0`. That earlier package's
legacy EULA declaration remains unresolved historical evidence; its binaries
are not relicensed or mixed into this source-built package. Windows App SDK,
WinUI, Windows SDK and other dependencies retain their separate terms.

The package archive SHA-256 is
`141dadd080ab8f31eb9b27ee65e42531bc2ed3626209e047132644c797842f70`.
The application also carries its original `NOTICE.md` and `UPSTREAM.json` as
`NOTICE.source-package.md` and `UPSTREAM.source-package.json` in `notices/Win2D`.
Those immutable embedded documents describe the preparation state before the
archive was created. Their statements about pending packing/acquisition are
historical snapshots, not the current adoption status. Current source-build and
adoption instructions live in the repository's `third_party/Win2D/NOTICE.md`.

## Native deployment

This package supplies only the x64 native DLL. The four applications currently
declare Windows `win-x64`/`PlatformTarget=x64`. The Shared libraries and public
native-renderer sample retain their existing multi-RID restore declarations;
these have not been narrowed or newly qualified for this package. Explicit
x86/ARM64 deployment is not supplied by this candidate and requires a separate
architecture disposition before adoption outside the existing x64 applications.

Applications must retain `Microsoft.Graphics.Canvas.dll` and the required WinRT
activation metadata. The unchanged package targets select architecture from the
runtime identifier first, then the build platform. An `AnyCPU` build without an
applicable runtime identifier emits `WIN2D0001`; suppressing it does not arrange
native deployment. The package keeps its existing
`Microsoft.WindowsAppSDK.WinUI` dependency, version `1.8.260204000` or later.

Archive inspection has passed. Locked consumer restore/build, actual activation,
published notice/native payload inspection and clean-checkout qualification
remain separate acceptance gates; this notice does not claim them completed.
