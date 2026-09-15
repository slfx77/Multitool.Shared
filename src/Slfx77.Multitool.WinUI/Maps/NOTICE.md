# Win2D dependency notice

The native map renderer uses the `Microsoft.Graphics.Win2D` NuGet package,
version `1.4.0`, published by Microsoft. Copyright Microsoft Corporation. All
rights reserved. Shared-authored map presentation code remains covered by the
repository's applicable source license; that license does not replace the
dependency's terms.

## Package terms

The package's `microsoft.graphics.win2d.nuspec` declares
`requireLicenseAcceptance=true` and identifies the
[Microsoft Win2D binary license](https://www.microsoft.com/web/webpi/eula/eula_win2d_10012014.htm).
The [NuGet license page for version 1.4.0](https://www.nuget.org/packages/Microsoft.Graphics.Win2D/1.4.0/License)
identifies the same URL. The published package contains no license-text file.

That URL currently redirects to an unrelated Microsoft Learn page. The upstream
[broken-license-link report](https://github.com/microsoft/Win2D/issues/997)
also records this problem. The actual binary license text and its redistribution
conditions remain unresolved distribution evidence. This notice supplies
attribution and the declared license reference; it does not claim to supply the
missing terms or establish release readiness.

The [Win2D source repository's MIT license](https://github.com/microsoft/Win2D/blob/winappsdk/main/LICENSE.txt)
is a separate source-license record. It is not substituted for the license
identified by the consumed binary package. No Win2D source is copied into this
directory, and the package binaries are not relicensed as 0BSD or MIT here.

## Native deployment

The versioned package's
`build/net6.0-windows10.0.19041.0/Microsoft.Graphics.Win2D.targets` selects a CPU
architecture from the runtime identifier first, then the build platform. The
package supplies `Microsoft.Graphics.Canvas.dll` under `runtimes/win-x64/native`,
`runtimes/win-x86/native`, and `runtimes/win-arm64/native`.

Applications must publish with the intended architecture or runtime identifier
and retain the corresponding native DLL and required WinRT activation metadata.
An `AnyCPU` build without an applicable runtime identifier emits `WIN2D0001`;
suppressing that warning does not arrange native deployment. The package targets
register `Microsoft.Graphics.Canvas.winmd` for MSIX tooling, and their comments
assign the native publish copy to NuGet.

The package declares a dependency on `Microsoft.WindowsAppSDK.WinUI` version
`1.8.260204000` or later. Its supplied common platform check requires Windows SDK
`10.0.19041.0` or later. These are package build/dependency requirements, not
evidence that every supported application runtime or publication layout has been
validated.
