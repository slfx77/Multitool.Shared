# ImageSharp dependency decision and historical upgrade review

Reviewed October 11, 2026 against canonical Shared `47aeba88` and Neversoft
`9bd5e827` (exact Shared runtime pin `42cdb1d3`). That review changed no
dependency or consumer pin. The subsequent replacement scope is recorded below;
remaining application dependencies keep the M2/M6 gate open.

## Owner decision (October 11)

The owner has no Six Labors license file and does not want the proposed upgrade.
Keep the existing dependency pin; do not request a key or pursue 3.2.0 adoption.
When additional format support or replacement is needed, evaluate another
dependency or replace ImageSharp. The upgrade proposal below is historical
research, not an active task or a build prerequisite. The recorded advisories
and broader dependency review remain open; this decision does not clear them.

## Shared runtime replacement, November 11

Shared production decoding, PNG normalization, texture/export preparation and
alpha inspection now use the existing native image adapter and authored bounded
PNG paths. The Media runtime package reference is removed rather than upgraded.
Media.Tests and Media.Blender.Tests retain explicit test-only ImageSharp 3.1.12
references for independent historical pixel and malformed-input oracles.

Three ImageSharp-typed public entry points are removed:

- `ImageFrameDecoder.DecodeFirstFrame(Stream, IImageDecoder, DecoderOptions, CancellationToken)`.
- `PngExporter.WriteImage(Image, Stream, CancellationToken)`.
- `PngExporter.WriteImage(Image, string, CancellationToken)`.

This is an explicit source/binary SDK break. No owned app calls the supplied-decoder
overload; its arbitrary decoder, allocator and options behavior is not represented
by the retained format-name overload. The 18 NMT and four OTV typed PNG-write calls
move to their existing direct ImageSharp encoder, preserving borrowed image/output
ownership and OTV's before/after token checks. No new compatibility assembly keeps
the vulnerable dependency in Shared runtime. Neutral/raw APIs and actual owned
application CLI behavior remain the acceptance boundary.

Shared malformed or unrecognized image input now throws `InvalidDataException`
instead of ImageSharp exception types. Explicit unsupported-capability refusals
remain `NotSupportedException`; source I/O and caller cancellation retain their
existing propagation. Callers catching ImageSharp exceptions for Shared operations
must migrate their catches. Decode-time missing-IEND tolerance is confined to
alpha inspection; texture decoding requires IEND. Signature-only original-PNG
passthrough remains unchanged and does not validate the container. Malformed later
APNG frame data is now explicitly refused where the historical decoder tolerated it.

AWE, NMT and OTV still have direct ImageSharp operations and their own package
references; BMT also retains ImageSharp through its compiled-in DDXConv code.
This Shared removal does not remove those dependencies, close their
security advisories, establish new license eligibility or qualify every consumer
and release. Test-only dependencies also retain their own maintenance obligations.
The final removal and consumer adoption require their scoped validation; historical
receipts below remain evidence for their original versions only.

## Historical fixed-version proposal

The centrally declared `SixLabors.ImageSharp` version is **3.1.12**.
**3.2.0** is the smallest fixed v3 release for all five advisories surfaced by
the October 11 Neversoft restore:

- [ICC allocation: GHSA-gwg2-r3hj-4w44](https://github.com/SixLabors/ImageSharp/security/advisories/GHSA-gwg2-r3hj-4w44)
- [Histogram indexing: GHSA-j3p4-wp97-rph4](https://github.com/SixLabors/ImageSharp/security/advisories/GHSA-j3p4-wp97-rph4)
- [TIFF T4 encoding: GHSA-j9gm-c75j-xc9q](https://github.com/SixLabors/ImageSharp/security/advisories/GHSA-j9gm-c75j-xc9q)
- [TIFF T6 encoding: GHSA-jjfr-hcj7-qf5w](https://github.com/SixLabors/ImageSharp/security/advisories/GHSA-jjfr-hcj7-qf5w)
- [BigTIFF directory loop: GHSA-wmxv-xphr-5c9g](https://github.com/SixLabors/ImageSharp/security/advisories/GHSA-wmxv-xphr-5c9g)

The package retains its net6.0 target. Its stricter malformed-image validation
needs the existing decoding/export checks; this does not add a native codec.
[Release notes](https://github.com/SixLabors/ImageSharp/releases/tag/v3.2.0).

## Historical upgrade build prerequisite

The license text is unchanged between 3.1.12 and 3.2.0; the upstream LICENSE
blob is `a68eb6783459854cdd4c79cb9ea68cd523576636`. Eligible open-source use
retains the Apache-2.0 grant and the existing distributed Apache terms.
[License](https://github.com/SixLabors/ImageSharp/blob/v3.2.0/LICENSE).

Version 3.2.0 adds `SixLabors_ValidateLicense` before `CoreCompile`. A failed
Release validation stops compilation. It accepts `SixLaborsLicenseKey` first,
then `SixLaborsLicenseFile`, otherwise a recursive project-local
`**/sixlabors.lic` search. No issued key or existing configuration was found
locally. A community key must cover the direct-reference assembly names:
`Slfx77.Multitool.Media`, `NeversoftMultitool`, `NeversoftMultitool.Tests`,
and `ThawZoneTexAnalyzer` for that proposed adoption scope. No such upgrade was
applied; consumers keep their recorded pins until deliberately migrated.

The guidance captured in that review allowed public assembly-scoped community keys;
unrestricted keys remain private. Keys require renewal. The owner has been
asked for an existing license-file path and declined the upgrade. No account or key request was made,
and validation will not be disabled. The packaged validator's offline/network
behavior remains unverified.
[Official announcement](https://sixlabors.com/posts/security-support-and-license-enforcement/),
[configuration](https://docs.sixlabors.com/articles/imagesharp/index.html).

## Withdrawn adoption proposal

The withdrawn proposal would have updated the canonical declaration in
`build/Multitool.Dependencies.props` and the PNG notice's dependency version.
Regenerate and review the eight Shared locks containing ImageSharp: Media,
WinUI, Direct3D12, Core.Tests, Media.Tests, Direct3D12.Tests, ControlGallery,
and NativeRendering.Sample. Keep the imported SharpGLTF upstream declaration
unchanged; the maintained patched project does not reference ImageSharp.

It would have committed the qualified Shared source, adopted that exact commit in
Neversoft, and update its runtime, test and video-browser probe locks. Use
locked portable/Windows builds and the existing focused image-frame,
thumbnail, channel/alpha, PNG and Neversoft image/export compatibility tests.
Do not repeat unrelated native-retirement or corpus suites. New validation
must identify the exact source, pin and package. Public publication remains
separate.

Remaining ImageSharp 3.1.12 uses retain the recorded advisory obligations.
Historical upgrade research and removal from Shared runtime do not close the
remaining application remediation gate or global dependency/licensing work.
