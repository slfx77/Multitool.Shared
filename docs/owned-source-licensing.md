# Owned source licensing

The accepted program calls for 0BSD across eligible code owned by the application
owner. Copying an implementation from another of the owner's tools does not make
its previous application license the permanent target. Retain source provenance,
audit imported portions, then apply the authorized 0BSD terms to the owned scope.
Unreviewed scopes retain their current terms until their ownership is resolved.
Imported licenses and distribution obligations remain separate from this policy.

## Completed scope: shared image buffer conversion

The owner reiterated ownership of the tools and the requested licensing change
on September 13, 2026. This review covers only
`src/Slfx77.Multitool.Media/Images/PixelBuffers.cs`.

- AWT's `BitmapHelper.cs` was introduced by `slfx77` in commit
  `5f25952a4535ce7d761c2b0247eac5c0c7c10ecb` and renamed with the application in
  `224f5484caf72372dd60c83a2b360de437f0296a`.
- NMT's helper was introduced by `slfx77` in
  `2a25d8689bebcc8cf26b34f33d697285f6205e33` and reformatted in
  `a5020df1ef90d98e430d829aa244d05f5e730185`.
- The reviewed donor helpers implement RGB/RGBA channel conversion,
  premultiplication and calls to native bitmap APIs. The shared file contains
  only the channel/premultiplication loops. No third-party decoder code or
  third-party source attribution was identified in this scope.
- AWT's imported-code notices separately identify Bink, Granny and ImageSharp;
  they do not identify this bitmap helper as imported source. NMT's copied
  application license included a Blender distribution paragraph, but this
  extraction contains neither Blender nor its export helper.

The owner authorization, inspected code and donor history support applying the
root 0BSD license to this helper. Author names alone are not an ownership audit
for every other file. The exact extraction snapshot hashes remain in
`src/Slfx77.Multitool.Media/Images/NOTICE.md`; they describe the original preserved
working snapshots, not necessarily a clean donor commit. Original application
working trees and Git history were not changed for this review.

The two copied application MIT license files in this directory have been removed.
Pixel conversion behavior is unchanged; its class remark now states the 0BSD
scope. Source comparison verifies that both method bodies are preserved. There
is no need to execute media tests for this license/comment-only change.

## Remaining ownership and distribution work

The other donor-derived Shared scopes, application source roots, imported
renderers/decoders, maintained tools and distributed dependencies remain in the
program's licensing review. Their current notices must be reviewed individually;
this result is not blanket permission to remove third-party attribution.

Media's current `0BSD AND MIT` package declaration and generic notice-copy rules
remain unchanged because other MIT scopes and the patched SharpGLTF dependency
remain. Final published artifacts still need their own distribution checks. No
public publication, package release or application-wide relicense is claimed by
this scoped change.
