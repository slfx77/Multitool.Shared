# Shared Foundation current task handoff

Prepared October 2, 2026, for a replacement session at the owner's request.
Implementation is stopped. The full modernization program remains unfinished;
this handoff describes the current AWE Granny 2 conversion subtask and preserves
the route back to the larger plan.

## Start here

Canonical Shared is `C:/dev/Multitool/Multitool.Shared`, branch `main`, at code
commit **`78c4ef426b3b860a7187bc667f0643d3bfefa014`**. All implementation changes
from this run are committed locally. There are **no unfinished code edits**.
The final proposal described below was not implemented before interruption.
No push, application pin update, release or new GUI acceptance occurred.

AWE is `C:/dev/Multitool/AweMultitool`, branch `migration/foundation-pin`, clean
at `886c49f5a48b55aa7457477a74b92cc966672a57`. Its Shared pin is still
`535f8b87586d09cc009cc6e552236e8583dbd03b`; its retained runtime is `dc10e59`
and test-comment checkpoint is `330d533`. Current Shared diagnostics load that
reader with explicitly identified canonical Shared binaries. They do not prove
that AWE has adopted the newer Shared implementation.

Read the canonical [mailbox](../INTER-SESSION.md) before editing. Consumer copies
of that file are historical. The final worker was interrupted, all owned build
and diagnostic commands finished, and no matching runner process was found at
handoff. No implementation worker should be resumed automatically.

## Current problem and progress

The active task is faithful, independent GLB and Blender conversion of original
Granny 2 scenes and clips. Earlier source parsing, sampling, matrix composition
and deformation discrepancies were investigated with Capstone and guarded calls
to the actual PC `granny2.dll`. Those corrections are qualified to the recorded
revision and tested inputs, not every Granny release. See the retained
[native runtime investigation](validation/lcp-native-runtime-20261001.json),
[hierarchy comparisons](validation/granny2-native-hierarchy-20261001.json) and
[deformation evidence](validation/granny2-source-deformation-20261001.json).
No new decompilation was performed in this run.

The latest reproduced failures are conversion error bounds. They are conservative
enclosures, not measurements showing the output visibly displaced by that amount.
Both original exports still refuse before a complete saved output and readback.

**Blender now passes complete rest geometry for the original Reporter fixture.**
The new inverse cover retains the dependence between object-world inversion,
its product with the world matrix, and the second inverse. It enumerates every
stored reciprocal outcome only when the whole set fits the fixed 32-branch cap.
Both admitted CPU inverse profiles, all product/store losses, ownership checks,
resource limits and original fallback remain. A production `[-0,+0]` interval
initially disabled this calculation; the signed-zero correction preserves both
endpoints while recognizing their exact numerical zero. Rest acceptance is
established by control flow reaching the subsequent animation phase. The exact
accepted rest maximum was not retained, and final saved-file correspondence has
not passed.

**Blender's next failure is animation geometry at clip 0, exactly 2 seconds.**
The completed singleton comparison reports position bound
`0.02267855980230327` meters against `0.0005`, and normal angle
`0.021768975005433247` degrees against `0.1`. The maximum context is node 42,
mesh 0, primitive 0, vertex 335, skin 0; the channel diagnostic identifies joint
41 with weight 1. The point proof, inverse witness and completed flags are false.
There is no absent native sample to add at this time, so adding keys cannot
repair the current singleton refusal. This does not itself establish a clock defect.

**GLB advances past the former failing vertex 149 and stops at vertex 155.**
At `0.0016666668` seconds, node 42 / primitive 0, the position bound is
`0.0005437378413307881` meters against `0.0005`. Source/reference differences
per axis are approximately `5.7943e-6`, `1.6618e-6`, `4.0601e-6` meters;
destination residuals are `0.000264066233`, `0.000428554689`,
`0.000190207528`. The destination allowance dominates. The run records 11
attempts, 143333 work items, 2011 visited vertices, four requested keys and zero
completed refinement passes. Only rest is accepted. These are a failed prefix's
results, not a complete-clip maximum or throughput benchmark.

## Next implementation steps

1. **Finish the existing Blender channel-proof integration.** In
   `src/Slfx77.Multitool.Media.Blender/BlendArmatureSceneBinding.cs`, `Enclose`
   currently returns immediately for every animated window. That bypasses
   `BlendArmatureChannelPointBounds` as well as measured rest data. The worker's
   source review found the former already accepts full interval matrices and
   checks the exact completed four-product channel graph; it has no rest-time
   premise. Proposed change: keep the measured `RestChannelOwner` and
   `_inputPointBounds` paths strictly rest-only, but construct the existing
   unmeasured factor/channel witnesses for each animation window. Preserve
   exact window ownership, original graph admission, memory/work charges,
   cancellation and atomic fallback. Add focused animated-window and ownership
   tests using existing fixtures. **This proposal has not been coded or tested.**
2. **Attribute GLB's remaining destination residual before further arithmetic
   changes.** Reuse the already-computed split in Core's
   `SceneSkinBindError.DestinationErrors` and `SceneSkinPositionRefinement.Refine`:
   hierarchy contraction before palette loss, completed palette-rounding loss,
   weight conversion, and the maximum of weighted-point/grouped-matrix rounding.
   Record which original/refined bound wins the final minimum in the existing
   current-point snapshot. Use the completed `_destinationRoundoff`, not raw DP
   scratch returned during preparation. No repeated proof or additional source
   sampling is needed. This split is not yet implemented.
3. After a component's focused checks pass, retry its original-file path once.
   Retain all original clips, scale 1, source bytes, fixed tolerances and resource
   limits. Keep GLB and Blender independent. Do not apply measured rest channels
   to animation or introduce a feature flag to bypass the remaining failures.
4. Finish original export/readback before deliberate AWE pin adoption and its
   consumer/GUI/render checks. Continue the broader program; this export subtask
   does not complete AWE or replace the remaining milestones.

## Commits and checks

| Commit | Change |
| --- | --- |
| `839fcc32` | Current-point GLB source/reference/residual diagnostics |
| `6b0f61ff` | Typed diagnostic assertions; removes five introduced test findings |
| `81b1b1d7` | Complete bounded Blender inverse/product reciprocal cover |
| `3ab4797f` | Production signed-zero admission correction and regression cases |
| `09d50071` | Destination-only hierarchy contraction, GLB integration, work/storage accounting |
| `78c4ef42` | Matched Blender animation refusal context and explicit phase reservation |

All checks use Full Release, isolated compilation, existing `bin/obj`, locked
dependencies, no restore and the normal 4 GiB admission gate. Counts overlap;
they are not a new full-suite result. Warning counts are existing baselines after
the introduced assertion/style findings were corrected.

| Receipt prefix | Runtime/test warnings | Passed | Errors/skips |
| --- | --- | --- | --- |
| `reciprocal-cover-zero` | Blender 103 / 112 | 65 | 0 / 0 |
| `destination-point-core` | Core 197 / 314 | 21 | 0 / 0 |
| `destination-point-media` | Media 201 / 254 | 27 | 0 / 0 |
| `animation-geometry-attribution` | Blender 103 / 112 | 49 | 0 / 0 |

Core and Media runtime/test binaries correspond to `09d50071`; current Blender
runtime/tests correspond to `78c4ef42`. Each receipt records exact DLL hashes.
The earlier `reciprocal-cover` run passed 63 cases but left the original model
unchanged because the signed-zero guard disabled the cover; retain that result.
The initial attribution run's five test findings and the initial cover's one
style finding were corrected and rebuilt. Original-file refusals are expected
nonzero diagnostic exits, not passing export tests.

## Reproduction and retained evidence

Reuse `TestOutput/archive-waveform-20260914/BlenderNativeCandidates02` under
canonical Shared. Latest authoritative original-file receipts are
`destination-point-glb.json` and `animation-geometry-attribution-blend.json`.
The preceding `reciprocal-cover-zero-blend.json` first established passage beyond
rest. Build/test receipts use the prefixes in the table. Complete logs are
retained as gzip; `position-reciprocal-retention.json` records verified hashes
and cleanup. The completed cleanup removed 1,326,483 raw bytes, retained
72,911 new gzip bytes and a 5,408-byte manifest, freeing 1,248,164 bytes net.
The folder totals 2,386,771 bytes, up 156,872 from the run baseline; existing
compressed runners and all JSON receipts remain. The larger `docs/validation/blender-armature-static-20261001.json`
ends at the preceding checkpoint; use this handoff and latest receipts for the
new results rather than assuming that older aggregate was refreshed.

The original fixture is external application corpus under:

```text
C:/dev/Multitool/AweMultitool/Sample/Builds/SpongeBob SquarePants Lights Camera Pants (2005-9-16, PC - Final)/DATA1
  granny2.dll
  Models/NewsReporter/reporter_model.GR2
  Models/NewsReporter/reporter_idle1.GR2
```

The DLL revision is 2.4.0.10. Model SHA256 is
`5075c22256bb07187ac2fdbb7b12f9bd950a12b2bd79dfd029b06f034288aa28`;
idle SHA256 is
`e4fa9174e0b83e9537cc04a4e9466e49d9dbb586c9e8187e59ce7acf59bde08d`.
The runners recheck input/payload identities. Do not copy the corpus or substitute
the authoring UnitsPerMeter value as a newly verified game unit scale.

Restore only the two small runners from their existing gzip copies when needed:
`current-writer-build.ps1.gz` and `original-writer-diagnostic.ps1.gz`.
The build runner accepts `-Group Core|Media|Media.Blender`, `-ReceiptName`,
`-Filter` and `-TestsOnly`. Filters allow endpoint wildcards; middle wildcards
caused a prior invocation failure. It has no `-SkipBuild` or `-RuntimeOnly`.
Run it in a child PowerShell process and redirect the whole child so compiler
output is retained. For example, from canonical Shared with `$run` set to the
existing run folder:

```powershell
$run = 'C:/dev/Multitool/Multitool.Shared/TestOutput/archive-waveform-20260914/BlenderNativeCandidates02'
pwsh -NoProfile -Command "& '$run/current-writer-build.ps1' -Group Media.Blender -ReceiptName next-channel-check -Filter '*BlendArmatureSceneBindingTests','*BlendArmatureChannelPointBoundsTests'" *> "$run/next-channel-check.log"
pwsh -NoProfile -File "$run/original-writer-diagnostic.ps1" -Format blend -BuildReceipt "$run/next-channel-check.json" -ReceiptName next-channel-check *> "$run/next-channel-check-blend.log"
```

Choose an unused receipt prefix. The original runner requires the appropriate
group's passing receipt and verifies all loaded canonical DLL hashes. Run it
before rebuilding another library identified in that receipt, or use a newly
verified coherent receipt. It retains the 120-second cancellation deadline,
full original clip and scale 1, and refuses to overwrite an existing export.
On successful conversion it runs saved-file readback. No successful output from
these latest original runs exists.

## Preserve the workspace

Unrelated dirty state observed at handoff:

```text
docs/bethesda-session-handoff.md
src/Slfx77.Multitool.WinUI.Direct3D12/LICENSE.BMT.txt (deleted)
src/Slfx77.Multitool.WinUI.Direct3D12/packages.lock.json
src/Slfx77.Multitool.WinUI/packages.lock.json
tools/Slfx77.Multitool.NativeRendering.Sample/packages.lock.json
```

`INTER-SESSION.md` and `WORKING-STATE.md` also contain unrelated edits outside
the Foundation row/current-work block. Preserve those edits and staging. Do not
add either entire file merely to checkpoint Foundation updates. Stage the owned
row/block against the HEAD version if necessary. The index was empty before
this handoff's documentation checkpoint. Do not reset, clean or mass-copy repos.

Use [bounded storage retention](storage-retention.md): no routine full backups,
new clones/worktrees, payload copies or build trees. Compress completed logs with
decoded SHA256 verification, then remove only owned redundant raw files. Never
retry a historically rejected deletion target. The current cleanup is small and
does not establish resolution of the older hundreds-of-gigabytes storage issue.
Never access `tcrf.net` or any subdomain by any route.

## Larger plan and accepted direction

The six milestones, original requirement IDs and TB1-TB6 remain in scope. Use
the [shared component ledger](shared-foundation.md),
[brainstorming ledger](brainstorming-coverage.md),
[application workflows](application-migration-workflows.md), and
[cross-application adoption map](architecture/cross-application-adoption-map-20260930.md).
The order remains AWE, Neversoft, Bethesda, Oregon Trail, with coordinated BMT
work described in the live mailbox. Other consumers were not re-audited here.

Preserve actual native Shared implementations, AWE styling, BMT-derived robust
rendering/BYOS, exact submodule adoption, independent applications, Windows-first
media with FFmpeg/application codecs as fallbacks, shared playback ownership,
and all thumbnail/waveform requirements. Actor portraits face right with eyes
toward the viewer when supported; prop fronts face bottom-left isometrically.
Do not infer GUI, renderer, release or platform acceptance from these numerical
checks. Continue implementation with focused validation and occasional actual
visual results rather than repeated broad reviews.

The owner named these original brainstorming documents:
`C:/dev/MultitoolFeedback/npc/_thumbs.txt` and
`C:/dev/Multitool/Feedback/BMT-NMT-AMT/_Notes.txt`.
Both exact paths were absent at this handoff check; their current location was
not searched. Preserve their identity and the existing ledger coverage. This
handoff adds no replacement plan and removes no accepted feature work.
