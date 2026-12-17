# Neversoft placed meshes in Models

Runtime: `d3ac1fbd02dcaefef1148b8904ea2d792417fd85` in the canonical
`NeversoftMultitool` checkout. Recorded and working Shared pin:
`09f6610ca10afb936c926e3ad578a0fbe92de201`. This is a scoped M3/M4 integration
within the existing M1–M6/TB1–TB6 program, not complete application or release acceptance.

## Implementation and integration

The old scanner routed a DDM with a same-name PSX placement companion exclusively
to Maps. The controller is still a mesh; companion placement does not establish
a semantic map role. DDM rows now appear in Models as well as their existing Maps
projection. Both use the same original rows, checks and scan order. No filename,
directory, size or object-count guess reclassifies the source or discards a level.

Models composes the existing Shared native world presenter in its existing layout,
with Orbit as its default. Maps retains Fly. Source generation, leases, original
transforms, ranked material offsets, camera retirement and compatibility admission
remain with the existing preview owner. No additional renderer implementation or
source scan was introduced.

Placed thumbnails use the same world composition and source-coordinate capture,
sharing immutable repeated geometry. Their distinct rendering recipe invalidates
older results; the bounded cache and retained outer input owner remain in effect.
The observer now fingerprints actual PSX/object/DDX/trigger reads. The parser's
physical-path shortcut had dropped placement when that observer concealed paths;
loose and virtual inputs now parse the supplied bytes instead of reopening paths.
Explicit CLI PSX overrides keep their existing precedence and descriptors.

**Deliberate compatibility repair:** a request already identified as placed DDM
now fails explicitly for a missing or unrecognized primary PSX layout. Previously
it silently returned rigid, unplaced geometry. Ordinary unplaced DDM behavior is
unchanged. A swallowed optional companion-read failure also prevents thumbnail
cache publication instead of finalizing an incomplete identity.

## Acceptance evidence

- Final coordinated Release/Full portable build: **931 warnings, 0 errors**.
- Final coordinated Release/Full x64 Windows build: **344 warnings, 0 errors**.
- **95 focused tests pass**, with no failures or skips, covering routing,
  original placements, ranked composition, repeated geometry, cancellation,
  source retirement, exact companion reads, overrides and cache refusal.
- **Six actual GUI checks pass** against the original THPS2X frontend folder:
  controller in Models/native Orbit; independent checks across List/Thumbnail;
  source/camera/collapsed-list navigation retention; Maps/Fly and shared checks;
  replacement with Earth; and successful controller thumbnail preparation.
- Both screenshots below were visually inspected. They are actual native previews
  of original inputs, not exported animation or Xbox engine comparison evidence.
- Normal close: **exit 0**, empty stderr. Owned GUI, builds and tests are terminal.
  The owned named compiler server was shut down; the unrelated BMT build was left alone.

The [machine receipt](nmt-placed-models-20261009.json) records all 19 committed
component paths, checkout/blob hashes, three built payload hashes and six original
fixture hashes. Fixture hashes still match the prior ranked-DDM receipt. About
**4.22 MiB** of evidence is retained under
`NeversoftMultitool/TestOutput/placed-models-20261009`; no payload or corpus copy was made.

![Actual Models native controller preview](../../../NeversoftMultitool/TestOutput/placed-models-20261009/nmt-models-controller.png)

![Actual native controller thumbnail and separate preview](../../../NeversoftMultitool/TestOutput/placed-models-20261009/nmt-controller-thumbnail.png)

## Earlier attempts and remaining work

Earlier successful builds and failed GUI checks remain separately named in the
evidence folder. They caught an incorrect UIA selector/non-peer wrapper assertion,
the scanner's `DDM (placed)` format label and the observer/path parser shortcut.
The first full parser build introduced one nested-ternary and five assertion-array
diagnostics; all six are repaired in the final candidate. Existing diagnostic debt
is not cleared by this scoped increment.

Actual pointer picking/source reveal, richer materials/animation and compatibility
retirement, complete corpus/platform/quality/licensing/release acceptance remain
open. QZip's reviewed streaming candidate is still unapplied and untested.
The four original staged SampleGenerator deletions, unrelated source/README work,
Shared dirty files and peer pins remain preserved. No WSL, routine backup,
hosting, push, package publication or release operation was performed.
