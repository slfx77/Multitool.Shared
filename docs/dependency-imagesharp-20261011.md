# ImageSharp dependency decision and historical upgrade review

Reviewed October 11, 2026 against canonical Shared `47aeba88` and Neversoft
`9bd5e827` (exact Shared runtime pin `42cdb1d3`). This is an outstanding
M2/M6 dependency gate; no dependency or consumer pin has changed.

## Owner decision (October 11)

The owner has no Six Labors license file and does not want the proposed upgrade.
Keep the existing dependency pin; do not request a key or pursue 3.2.0 adoption.
When additional format support or replacement is needed, evaluate another
dependency or replace ImageSharp. The upgrade proposal below is historical
research, not an active task or a build prerequisite. The recorded advisories
and broader dependency review remain open; this decision does not clear them.

## Fixed version

The centrally declared `SixLabors.ImageSharp` version is **3.1.12**.
**3.2.0** is the smallest fixed v3 release for all five advisories surfaced by
the current Neversoft restore:

- [ICC allocation: GHSA-gwg2-r3hj-4w44](https://github.com/SixLabors/ImageSharp/security/advisories/GHSA-gwg2-r3hj-4w44)
- [Histogram indexing: GHSA-j3p4-wp97-rph4](https://github.com/SixLabors/ImageSharp/security/advisories/GHSA-j3p4-wp97-rph4)
- [TIFF T4 encoding: GHSA-j9gm-c75j-xc9q](https://github.com/SixLabors/ImageSharp/security/advisories/GHSA-j9gm-c75j-xc9q)
- [TIFF T6 encoding: GHSA-jjfr-hcj7-qf5w](https://github.com/SixLabors/ImageSharp/security/advisories/GHSA-jjfr-hcj7-qf5w)
- [BigTIFF directory loop: GHSA-wmxv-xphr-5c9g](https://github.com/SixLabors/ImageSharp/security/advisories/GHSA-wmxv-xphr-5c9g)

The package retains its net6.0 target. Its stricter malformed-image validation
needs the existing decoding/export checks; this does not add a native codec.
[Release notes](https://github.com/SixLabors/ImageSharp/releases/tag/v3.2.0).

## Build prerequisite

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
and `ThawZoneTexAnalyzer` for the current adoption scope. Other consumers keep
their recorded pins until deliberately migrated.

Current upstream guidance allows public assembly-scoped community keys;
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

The current dependency still has the five advisories. Research and a candidate
version do not close the remediation gate or global dependency/licensing work.
