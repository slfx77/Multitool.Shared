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

## Follow-up, October 3

A Claude Code session took over from this handoff. It is registered in the relay
as `foundation` with author UUID `ea906bee-37f3-4cd0-8f7b-14469a4c7be0` and
external delivery; reuse that UUID for `publish --thread`. Shared `main` is at
`6d2f92c1`. All code is committed and no build, diagnostic or Blender process is
running.

| Commit | Change |
| --- | --- |
| `62c82768` | Animated Blender windows attach channel point witnesses; measured rest data stays rest-only |
| `01c1f5bf` | Core destination residual attribution, public `SceneSkinDestinationAttribution` |
| `b9ded247` | Public `SceneHierarchyNodeError.TryContractDestinationPoint` |
| `a49c8061` | Test-only name correction for the previous commit |
| `61d631f6` | GLB current-point snapshot records `destinationAttribution` |
| `6a2166bb` | Blender joint worlds intersect the destination recurrence |
| `9f7216a3` | F-curve instants follow Blender 5.1.1's actual fuzzy key search |
| `6d2f92c1` | Two STEP instant tests and one CA1859 finding corrected |

Results for the original Reporter, clip 0, scale 1:

| Receipt | Format | Position bound | Note |
| --- | --- | --- | --- |
| `animated-channel-proof-blend.json` | Blender | 3.324 mm | point proof now true |
| `joint-recurrence-blend.json` | Blender | 3.265 mm | recurrence barely narrows the joint world |
| `instant-key-search-2-blend.json` | Blender | 2.925 mm | joint world width 1.5e-5; normal 0.0010 degrees |
| `destination-attribution-glb.json` | GLB | 0.544 mm | unchanged; attribution recorded |

GLB vertex 155 has a single unit influence on joint 40. Its destination residual
is hierarchy contraction [0.201, 0.362, 0.170] mm, completed palette rounding
[0.040, 0.038, 0.014] mm, single-unit point rounding [0.023, 0.029, 0.007] mm and
zero weight conversion. The refined bound wins every axis, with winning cuts at
steps 9, 6 and 6.

The Blender maximum is now vertex 497 on joint 5, near 261 units on armature Y.
Its input point is 2.0e-4 wide from the modifier inverse, inverse-rest entries are
up to 1.5e-4 wide, and the four channel-product residual radii total 1.9e-4. The
joint world is 1.5e-5 wide. Modifier double counting and the output transform add
about 7e-4 of width.

The fuzzy-search contraction rests on Blender 5.1.1 `fcurve.cc`
(`BKE_fcurve_bezt_binarysearch_index_ex`, threshold 0.0001) and a probe of the
installed binary. A CONSTANT key at frame 32 returns 10 from frames 32-2^-19 and
31.9999008, and the held 0 from 31.9998989.

### Open decision

At metersPerUnit 1, 0.5 mm is about 16 Float32 units in the last place at 261
units and 33 at 184. The remaining Blender and GLB terms are mostly genuine
Float32 rounding allowances at those magnitudes. Incremental tightening is
therefore not expected to reach the limit across a whole clip. The owner's
options:

1. Verify the game's unit scale. If the authored 39.370079 units per meter were
   verified, the same physical limit would be roughly 650 units in the last place.
2. Qualify the installed Blender build's matrix-inverse branch by measurement.
   That would collapse the inverse-rest and modifier widths; the unmeasured
   animated modifier input/output contraction would then be the next component.
3. Keep both constraints and accept that the original exports stay refused.

Throughput is a separate gate. The GLB prefix spent about 0.5 ms per visited
vertex, so a complete 1395-vertex window takes on the order of a second, and the
120-second deadline cannot cover a whole-clip bisection at that cost.

Process notes: in Git Bash, redirect a child `pwsh` with `> log 2>&1`, because bash
expands `*>` as a glob. The retention record is
`foundation-takeover-20261003-retention.json`.

## Follow-up, October 3 afternoon

The owner chose the first two options above and asked for a read-only multi-agent
workflow for each: verify the game's unit scale, and qualify the installed Blender
build's matrix-inverse branch by measurement, then add the unmeasured animated
modifier contraction.

### Unit scale

The scale stays unverified. The game passes each file's own `UnitsPerMeter` to
Granny's basis conversion, so the conversion cancels and the game never states a
physical unit. Object sizes are consistent with centimetres, while the authored
39.370079 units per metre is the exporter's default inch. Both adversarial
reviewers judged the question unresolved. The position limit is applied after
`--scale`, so adopting a unit would let exports pass by that choice alone, which
must not be recorded as physical fidelity. If the owner wants a unit, the
compliant route is an explicit, recorded assumption, not a verified scale.

### Blender inverse qualification

The official Windows x64 Blender 5.1.1 release installed here computes Eigen
8a1083e9's four-by-four inverse reciprocal by packet division. The executable is
`blender.exe`, 108,686,296 bytes, SHA-256
`b952b58cafe44050ae016bda94c91de0968b028b1c7082a824d7087985619642`, build
`b70da489d7f4`, measured on an i7-12700K. Division is correctly rounded on every
x86 CPU, so the verdict does not depend on that machine.

| Path | Discriminating inputs | Matched division | Matched RCPPS refinement |
| --- | --- | --- | --- |
| `EIG_invert_m4_m4`: parent inverse, Child Of inverse, `BKE_pose_bone_done` | 127 | 127 | 0 |
| `math::invert` through the Invert Matrix node | 72 | 72 | 0 |
| Armature modifier premat | 595 objects | 595 | 0 |
| Armature modifier `world_to_object` | 251 objects | 251 | 0 |

The source chain agrees: the build targets x86-64-v2 without FMA, so
`EIGEN_VECTORIZE_FMA` is undefined and `preciprocal` is `pdiv`. The modifier probe
reproduced 45,440 deformed vertices bit for bit. It also showed that
`armature_to_target` uses the SSE pair-reduced `float4x4` product: across 688
objects where the two orders differ, Blender matched the pair reduction every time
and the ordered loop never. The repository had modelled the ordered loop; commit
`2903aab6` corrects that.

Receipt: `blender-inverse-qualification-20261003.tar.gz` (SHA-256
`ab1b7e36f04ad99ddae243cc5272ede52584980e9d588de4c4ce093d4cda1a90`) with manifest
`blender-inverse-qualification-20261003.json` in the run folder. It holds this
session's probes, cases, Blender outputs, replay programs and reports.

### Blender inverse requalification 2026-11-11

After the Windows reinstall, the official portable Blender 5.1.1 executable is
108,686,296 bytes with SHA-256
`1a74baefdff10661368a2a544a90a8a41273fea268baccbc7e86c02423501abb`, build
`b70da489d7f4`. Its different executable hash did not inherit the October qualification.
A reconstructed, bounded native probe independently observed the writer-used inverse
sites and compared their stored results with a standalone Float32 scalar replay of
the pinned Eigen graph. Four retained October input/output vectors first checked the
replay. No Multitool inverse implementation or `mathutils.Matrix.inverted()` supplied
the expected outputs.

| Native path | Cases | Discriminated division from RCPPS/two-FMA | Numeric mismatches |
| --- | ---: | ---: | ---: |
| Object parent inverse | 9 | 9 | 0 |
| Child Of inverse | 9 | 9 | 0 |
| Pose bone rest inverse through `matrix_channel` | 9 | 9 | 0 |
| Cached world inverse through WORLD-to-WORLD bone constraint | 9 | 9 | 0 |
| Armature modifier `target_to_armature` | 18 | 10 | 0 |
| Armature modifier cached mesh-world inverse | 18 | 18 | 0 |

The two modifier comparisons use the same 144 evaluated vertices and independently
replace only the named inverse schedule. Replay retains paired matrix products,
sequential point transforms, displacement accumulation and every terminal store.
The pinned native source confirms these are the inverse sites consumed by the writer;
the historical geometry-node probe is additional coverage, not a writer dependency.
Every finite nonzero lane matches Float32 bits. Three parent lanes and two retained
October-vector lanes differ only in zero sign; this receipt establishes numeric
Float32 equality, not unconditional bit identity. The existing singular-safe handling,
subnormal/flush bounds, unsupported-domain refusals and 0.500 mm acceptance limit are
unchanged. The additional Division entry applies only while the existing executable
lease holds this exact image. Other binaries retain the admitted reciprocal hull.

Retained receipt directory:
`TestOutput/reporter-shared-sse-products-20261111/runtime-qualification/attempt-r1`.
`comparison.json` SHA-256:
`c08d88d7aa9b823081e856dec928278b03413ff45e5f78a4cf9e4feb4e9c312c`;
`observations.json` SHA-256:
`c5225378fdfaaeec8196810c30bc0d61bf455d52b9267fb8d538058aaff07d5a`.
The adjacent `source-inputs.json` (SHA-256
`004b52c5bab90b7d2a30ef49957768350a59956a86c04dfc10bdcd2576fbf010`)
binds the reconstructed capture, replay and retained vectors. Native capture took
0.878 seconds; the temporary replay build passed with zero warnings/errors. This
qualification does not establish Reporter geometry acceptance or a completed export.

### Commits and checks

| Commit | Change |
| --- | --- |
| `2903aab6` | `armature_to_target` uses Blender's measured pair reduction |
| `53cc2910` | Exact singleton sums and products stay single-valued; stores admit flush-to-zero from the unrounded value |
| `382063fd` | The ordinary component store admits flush-to-zero the same way |
| `95841bf8` | Division inverse schedule, qualified by a write-time lease on the measured executable; fidelity rows name its hash |
| `c4be4a85` | Shared-coefficient modifier contraction on every palette without the true-rest input witness |

A read-only review workflow (five reviewers, two adversarial verifiers) confirmed
one defect, now fixed in `53cc2910`. An exact product just below the smallest
normal float rounds to that normal, while x86 flush-to-zero stores 0, and the
stores decided flushing from the rounded value. Following the reviewers' other
notes, the lease also requires the open handle's final path to equal the
requested path on a local fixed drive. That rejects junctions, symbolic links,
`subst` and network drives. The tests gained fractional and two-group contraction
weights, resolved fidelity rows under both profiles, the writer's lease seam and
the bone-rest inverse site.

Checks ran in Full Release at the existing warning baselines, 103 runtime and 112
test warnings:

- A scratch run of the whole Blender test project ran 1,351 cases. It found two
  failures in new tests, fixed before the commits, and two that predate this work.
  `MediaBlenderArchitectureTests.ImportScriptNeverDispatchesOnKind` reports that the
  importer compares an opaque native kind.
  `BlendGranny2DurationTests.ResolvedDurationDoesNotAdmitRawWriterOrDropNeighborClip`
  finds different plan and package refusal messages. Their code and tests are
  unchanged since `78c4ef42`.
- The evidence build `inverse-qualification.json` on `c4be4a85` passed 240 focused
  cases, skipped 4 explicit ones and failed none.

### Diagnostic result

`inverse-qualification-blend.json` ran the original Reporter Blender export with
all clips at scale 1, under the division profile. A reflection call to the built
lease confirmed that it qualifies the installed executable with that hash. The
clip-0 midpoint probe at 2 seconds, which refused at 2.925 mm before, now passes
the fixed limits. About 30 seconds into the run, bisection of later clip-0 windows
stopped: "Complete Blender hierarchy preparation exhausted its persistent work
allowance", which is 1,048,576 items. There is no saved output or readback.

This is a resource refusal, not a precision refusal at any visited window, and the
allowance was not changed. Every vertex of every window pays for the channel point
proof (two items plus the joint recurrence depth per group) and one contraction
item. How many windows a whole-clip bisection needs, and whether every window
would pass, is unknown: if the bounds now sit just under the limit, windows must
be very narrow, and a later window could still refuse. Owner options:

1. First record accepted windows, work per window and the largest accepted bound,
   then decide.
2. Run the point proofs and contraction only for vertices whose plain enclosure
   exceeds the limit, so typical windows cost far less.
3. Raise the persistent work allowance.

The GLB path is unchanged at 0.544 mm, because no Core or Media code changed.

### Open follow-ups

- The same rounded-value flush pattern appears in Core stores, for example
  `SceneHierarchyFloatImages.Store`. It matters only for values within 2^-150 of the
  smallest normal float and was not changed here.
- The two pre-existing Blender test failures above.
- Unverified premises: the measurement covers only this binary, and the lease
  assumes Windows refuses to rename a directory above an open file.

## Follow-up, October 4: diagnostic playback comparison

The owner approved Claude's proposal to save explicitly unverified diagnostic
GLB and Blender outputs for a side-by-side animation comparison. This is an
internal test path, not a public conversion option or acceptance of weaker
production limits. The separate work-counter proposal remains deferred while
the comparison is completed. The Foundation session resumed this work from
`27e22b04` and Claude's uncommitted implementation.

The working reproduction is
`TestOutput/archive-waveform-20260914/BlenderNativeCandidates02/reporter-playback-unverified`.
Its shipped-DLL reference capture is complete: 578 animation samples plus rest,
with the retained rest, zero and half-second checks matching bit for bit. This
is playback through the shipped runtime with an identity actor root and a fresh
instance per time, not footage captured from the running game.

Claude's Media scratch checks passed. Its Blender scratch run compiled both
projects and reported 253 passed, two failed and three explicit skips. Both new
failures came from the diagnostic test helper writing its wrapper before creating
the temporary root; the resumed session fixed that setup. A method-scoped S1244
suppression documents the exact endpoint equality needed for diagnostic labels.
The diagnostic source and test fixes are committed as `5da29607`. The refreshed
Media runtime and tests compile at their existing warning baselines and all 34
focused checks pass with no skips (`build-media.json`). Its runtime compiled
before the checkpoint and tests afterward; the receipt identifies the exact
binaries. The Blender rebuild timed out after ten minutes waiting behind the
unchanged 4 GiB admission check (`build-media-blender.json`); no compilation or
tests started. About 2.5 GiB was free at the final check. No owned build, test,
probe or Blender process remains running.

The resumed comparison-script fixes validate vertex identity and ordered topology,
retain Blender's declared-root reconstruction error, check the sample grid and
reference hashes, and preserve large measured differences in the report. Python
syntax and small in-memory sampler checks pass. The C# dump helper and the actual
export, Blender sampling and render still need execution; no completed comparison
or new consumer adoption is claimed here.

Media does not need another build while its source and recorded binaries remain
unchanged. Next, from the reproduction folder, run:

```powershell
pwsh -NoProfile -Command "& './scripts/playback-build.ps1' -Group Media.Blender -ReceiptName build-media-blender-resume -Filter '*BlendUnverifiedDiagnosticTests','*ModelBlendNativeOwnershipTests','*BlendPackageManifestTests','*ModelPackageRequestTests'" *> build-media-blender-resume.log
pwsh -NoProfile -File ./scripts/reporter-playback.ps1 -BlenderReceipt ./build-media-blender-resume.json *> playback.log
python -B ./scripts/playback_report.py report --reference native
```

Blender launches additionally require 4.5 GiB free. Do not rerun the native
capture or regenerate its existing time grid. The existing Media success and
Blender admission failure receipts stay separate. Preserve the unrelated dirty
files and Bethesda's separate `8ca8c5e2` lowering bundle. The comparison scripts
remain local in the ignored reproduction folder; `resume-20261004.json` records
their hashes and the retained native capture. Completed logs were compressed
with decoded-hash verification in `resume-retention.json`.

### Completed comparison, October 4

The memory blocker above is resolved. `build-media-blender-resume.json` records
successful Full Release runtime/test compilation, the unchanged 103/112 warning
baselines and all 22 focused cases passing without skips. The earlier 34 Media
passes were reused. `receipt.json` now records both diagnostic exports, the
managed and GLB dumps, and Blender sampling as completed. No native recapture,
source scaling, production-admission change or consumer pin bump was needed.

The [interactive comparison](../TestOutput/archive-waveform-20260914/BlenderNativeCandidates02/reporter-playback-unverified/index.html)
contains the 129-frame animation, video, error chart and complete measurement
tables. The [worst-pose still](../TestOutput/archive-waveform-20260914/BlenderNativeCandidates02/reporter-playback-unverified/worst-pose.png)
shows the exact maximum sample, which falls between video frames. These are
geometry renders from recorded playback, not footage of the game or AWE GUI.

| Comparison to shipped Granny DLL | Maximum sampled position distance | Time / vertex |
| --- | ---: | --- |
| Managed evaluator | 0.0000747396493 output units | Entire sampled grid maximum |
| Diagnostic GLB | 1.0148572931381827 output units | 1.45 s / 156 |
| Diagnostic Blender | 1.016250137391536 output units | 1.45 s / 156 |

Both exports compare 806,310 vertex positions: 1,395 vertices at 578 common times,
with no missing reference rows. Source hashes, topology-based vertex identities,
time-grid hashes and repeatable Blender reseeks were checked. The scene unit
scale is still unverified; the report's millimeter labels assume its declared
one unit equals one meter. Do not convert those labels into a physical game-scale
claim. These samples also do not establish a complete-clip error bound.

The peak's dominant joint is `Bip01 R Finger11`, but its local matrix agrees to
about 1.78e-15. The large displacement is inherited from its animated ancestors.
At stored Float32 1.45 seconds, the right forearm/upper arm/hand destination
matrices follow straight chords between native samples at approximately
1.438567877 and 1.469804764 seconds. Their maximum component differences from
native at the interior point are 0.03403544 / 0.01723152 / 0.01387361; their
differences from those endpoint chords are only about 1.16e-5 / 9.30e-6 / 7.69e-6.
This identifies native-motion undersampling in the published diagnostic candidate,
rather than a new parser error or an isolated bad finger transform. GLB completed
zero native resampling passes before the diagnostic path published its refused
candidate. Blender independently writes linear matrix lanes, so it does not rely
on GLB's affine helper factorization.

`peak-diagnosis.json` and `scripts/diagnose-peak.ps1` retain the exact interval,
original curve reconstruction, all 42 local comparisons, and loaded binary/GLB
hashes. They reproduce the local-channel diagnosis without another export or
native capture. `worst-pose.json` records the separate still's input/output hashes.

Next implementation work is native-motion approximation/refinement, retaining
the complete-window proof and fixed limits. In particular,
`BlendNativeHierarchyRefinement.VisitAttempt` currently accumulates requests until
its entire pending-window stack finishes. Determine whether useful requests are
left unapplied when work runs out before introducing bounded early resampling.
The current receipt alone does not prove that scheduling caused its exhaustion.
Preserve final-revision evidence, cumulative budgets, cancellation and exact-key
refusals. More initial samples alone cannot fix an exact-key arithmetic floor.

The unverified writer paths remain internal; public GLB and Blender outputs are
independent and still require their normal admission. All migration and release
gates remain open. Completed build logs are compressed with verified decoded
hashes. Retain this single current reproduction for the targeted correction;
do not repeat the native capture, passing builds or complete rendering unchanged.

### Bounded native refinement checkpoint, October 4

`ef9255e4` changes `BlendNativeHierarchyRefinement` to apply pending native keys
after 64 failed samples or 16,384 charged work units since the first request,
checked at the next interval boundary. This is a scheduling trigger, not a new
budget or a hard limit on one callback. It reuses the existing native resampler,
discards the attempt's provisional maxima and restarts complete phase coverage.
The persistent 1,048,576-work allowance, cancellation, exact-key refusals and
final-revision checks remain unchanged. Two added regressions exercise an
expensive sibling traversal and a full key batch, including emitted-buffer reuse.
Scoped review found no blocking correctness issue; this is not a test-pass claim.

The focused Full Blender build waited ten minutes for the normal 4 GiB admission
and timed out before compilation. `build-native-refinement.json` records empty
stage/payload/check arrays and that failure; the tool handle 87695 is terminal.
About 2 GiB was free near the end. Neither the new tests nor the actual Reporter
production attempt has run, so no conversion improvement is established yet.

After memory is available, use the existing reproduction, without rerunning the
unchanged Media checks or native capture:

```powershell
$run = 'C:/dev/Multitool/Multitool.Shared/TestOutput/archive-waveform-20260914/BlenderNativeCandidates02/reporter-playback-unverified'
pwsh -NoProfile -Command "& '$run/scripts/playback-build.ps1' -Group Media.Blender -ReceiptName build-native-refinement-resume -Filter '*BlendNativeHierarchyRefinementTests','*BlendGranny2RefinementTests','*BlendNativeHierarchyPackageOwnershipTests','*BlendNativeSceneGeometryTests','*BlendNativeWriterIntegrationTests'" *> "$run/build-native-refinement-resume.log"
pwsh -NoProfile -File "$run/scripts/check-native-refinement.ps1" -BuildReceipt "$run/build-native-refinement-resume.json" *> "$run/native-refinement-blend.log"
```

The second command requires the first to pass. It uses the normal production
writer, a separate `reporter-refined.blend` destination, a 120-second cancellation
limit and 4.5 GiB admission; it does not use the unverified writer option. Its
source is the hash-checked retained original-model diagnostic. The status,
source-hashed changed-callable review and precise follow-up are in
`native-refinement-status.json`. No new consumer pin, build tree or backup.

Separately, the GLB saved sample at its earlier exact-key refusal differs by at
most 0.000094214 units across the frame, versus the 0.000543738 certificate.
The hierarchy contraction dominates that conservative value. Investigation found
no coordinate mismatch or double-charge; exact-time local sampling already
exists. Future tightening must preserve its declared arithmetic coverage, rather
than treating this one measured runtime as a universal bound. No GLB code changed.

### Native query work accounting, October 4

Memory recovered and the batching checkpoint passed Full Release builds
(103 runtime / 112 test warnings, zero errors) and 63 focused cases, with two
explicit Blender cases skipped. `build-native-refinement-resume.json` identifies
the exact payload; its local log lacks compiler warning text, although the
compiler totals were observed in tool output. The normal Reporter writer still
exhausted persistent work at 252 retained per-track candidate updates. That
counter does not mean 252 completed passes or a successful proof.

`dde1bc61` adds early rejection of excessive non-singleton geometry windows.
Accepted windows still visit every original vertex and normal; rest and
singletons retain complete diagnostic maxima. The initial run passed 70 cases
and failed two new rigid fixtures before the changed path because their authored
normal was not unit length. Test-only `5015660d` repairs that fixture and both
cases pass. Thus all 72 selected cases have passing evidence; two explicit
Blender checks remain skipped. Build warnings remain 103/112. The second normal
Reporter probe still fails work admission at revision 252. Observed elapsed time
differs, but these runs do not establish a controlled performance improvement.

Inspection then found that `BlendNativeHierarchyPhase` charged every destination
matrix key for each query, although the numeric implementation searches and
visits only nearby controls. `237a0557` replaces that reservation with actual
charged search steps, key visits, scalar endpoint evaluations and native-error
lanes. It keeps the cumulative limit, cancellation, unchanged envelopes and the
ordinary-channel reservation. Added tests cover dense local queries, full-span
work, callback failure/cancellation and hierarchy integration. This latest
change passed all 120 focused cases (two explicit skips). Initial Full builds
reported 110/112 warnings and zero errors. Seven new CA1068 findings concern
private cancellation-parameter order; `c460da6f` fixes those signatures only.
Its build handle 76025 was stopped before compilation after waiting below the
normal 4 GiB admission (2.68 GiB free at stop). No compiler or owned Blender
process remains; every retained payload hash still matches the passing receipt.
`build-native-query-order-admission.json` records the stop. The original-model
production probe has not run against this accounting change.

The following commands use the existing reproduction. Do not rerun a running
handle or already passing unchanged tests:

```powershell
$run = 'C:/dev/Multitool/Multitool.Shared/TestOutput/archive-waveform-20260914/BlenderNativeCandidates02/reporter-playback-unverified'
pwsh -NoProfile -Command "& '$run/scripts/playback-build.ps1' -Group Media.Blender -ReceiptName build-native-query-order -Filter '*BlendNumericDestination*','*BlendMatrixDestination*','*BlendNativeHierarchyPhaseTests'" *> "$run/build-native-query-order.log"
pwsh -NoProfile -File "$run/scripts/check-native-refinement.ps1" -BuildReceipt "$run/build-native-query-order.json" -ReceiptName native-query-work *> "$run/native-query-work-blend.log"
```

The production command requires a passing first receipt and unchanged payload
hashes. It retains the 4.5 GiB admission and 120-second cancellation limit. The
wrapper now accepts a receipt name so previous failures stay intact. No source
capture, consumer pin or baseline visual was replaced. Terminal earlier logs
are compressed with decoded hashes in `resume-retention.json`. The full program,
GLB bound tightening, saved readback and AWE adoption remain incomplete.

### Corrected accounting build and original-model result, October 4

The resumed compiler exposed one missed multiline helper signature in the
parameter-order cleanup (four CS1503 errors). `42093d56` fixes it. The next
attempt ended before compilation: its handle disappeared, no matching Windows
process remained, and its log was empty. It was replaced only after those checks.
`build-native-query-order-fix-resume.json` completes Full runtime/test builds
with baseline 103/112 warnings, zero errors, and 37/37 affected cases passing,
without skips. The earlier broader 120-case pass remains applicable evidence;
its two explicit Blender skips remain outstanding. No unchanged broad rerun.

`native-query-work-blend.json` runs the normal Reporter writer against that
passing payload. It still refuses persistent work at 294 retained per-track
candidate updates, versus 252 before accurate query accounting. The stack now
ends in `BlendArmatureDestinationPalette.RefineInputPosition`, reached through
complete geometry on a singleton probe from `VisitAttempt`. No output/readback
or visual improvement follows from that counter. All owned processes are terminal.

Next investigate avoiding full-primitive traversal for already failed singleton
probes, while preserving complete accepted windows and useful irreducible-point
diagnostics. Existing `GetGranny2` cache hits charge the full stored key count;
a per-probe lookup must not reintroduce the same inflated query cost. Do not
raise the persistent allowance or relax fidelity to turn this refusal into a pass.
The retained source/DLL comparison and renders need no recapture yet.

## Refinable singleton geometry scheduling, October 4

`88624587` borrows original native sample-time arrays in the prepared phase and
charges local binary membership searches. A singleton with any missing native
sample may reject geometry at the first excessive finite bound, just as a
subdividable interval does. Accepted measurements remain complete; rest and
fully sampled points retain complete maxima and terminal diagnostics. No budget,
fidelity limit, source clock or destination arithmetic was relaxed. Focused
source review found no actionable issue. Search time is O(tracks * log keys),
with constant query scratch and already reserved borrowed references.

Five new behavioral regressions cover any-missing/all-present sample identity,
dense local search work, early rejection, complete accepted coverage and a later
placement owning a terminal maximum. `a9b0f720` supplies the fixtures' required
native rest frames. No build/test pass is claimed yet. The first waiting build
was stopped before compilation to make that correction; its interruption record
is retained. Corrected guarded run: tool session `57145`, receipt name
`build-native-singleton-frames`, source `a9b0f720`, default 4 GiB admission.
Poll the same handle or verify its OS process before restarting.

Previous production result remains 294 retained updates and persistent-work
exhaustion, not a completed export. After the current focused checks pass, use
that exact payload for normal Reporter conversion. Application pins and peer
changes remain untouched; no new visual evidence, backup or payload copy.

The corrected run finished at 2026-10-05T01:57:11Z (October4 local): admission
timeout, exit1, zero build stages/payload/checks. Session57145 is terminal and
no compiler was started. `build-native-singleton-frames.json` is the receipt;
validation remains pending. Do not restart until memory availability changes.
A bounded check of remaining AWE browser/media notes found interaction acceptance
gaps whose implementations already exist, rather than a confirmed independent
coding defect. No application files or pins were changed.

## Singleton validation and selective position contractions, October 4

RAM admission recovered. Full runtime/test builds at `f4a0263e` passed with
103/112 baseline warnings, zero errors. 87 existing cases passed; five new cases
failed before reaching the tested code because their absent-track fixture clips
were invalid. `b495afab` supplies source marker events; its test-only Full build
and all five affected cases pass against the unchanged runtime. This gives 92
distinct passing cases across the two recorded runs, no skips. The prior failures
and memory stops remain in their own receipts. No repeated broad rerun.

The normal original Reporter probe still exhausts persistent work, now in
`BlendArmatureDestinationPalette.RefinePoint` from complete singleton geometry,
after 336 retained per-track updates rather than294. No saved output/readback or
new visual result. Receipts: `build-native-singleton-resume.json`,
`build-native-singleton-events.json`, `native-singleton-blend.json`. The separate
source-hashed callable review covers the committed singleton increment.

Next implementation uses cheap conservative position bounds for vertices already
inside the unchanged allowance, invoking existing expensive contractions where
needed. Complete accepted coverage and fully tightened over-limit diagnostics
remain required. Worker `lazy_position_contractions` owns the destination/position/
skin/scene files and focused tests; parent owns integration and validation.
All preceding jobs are terminal. Three logs were compressed with decoded-hash
verification; no new backup, checkout or payload copy. Consumer pins and unrelated
changes remain untouched; the full six-milestone program remains incomplete.

## Position admission and incremental sampling validated, October 4

`7d8cb5f3` skips optional position proofs only when the complete conservative
output-space bound already meets the unchanged allowance. All 99 focused cases
pass. A test guard warning is corrected in `f31904c6`; its nine affected cases
pass, restoring the 112-warning test baseline. Runtime retains 103 warnings.
The normal Reporter probe then reaches 504 retained per-track updates, but still
exhausts persistent work during a singleton hierarchy query. No saved output.

`7fd8bf4d` / `288a0b8e` add incremental Core sampling; `55ff315f` adopts it in
Blender. Exact previous native frames are copied; only new instants run the
original sampler. Successful prior domain admission replaces repeated source
partitioning. Complete destination preparation, source/clock identity, bounded
memory, failure-atomic cache publication and full geometry comparison remain.
Core reserves old sample storage itself; the cache conservatively reserves its
complete prior candidate as well. No allowance or fidelity limit was raised.

The initial Core run passes 36 cases, but a helper argument-name/test polish
landed during compilation. Its runtime PDB identifies the original source; do
not attribute that payload to the later commit. Final Full builds at `55ff315f`
pass with 197/314 Core and 103/112 Blender warnings and zero errors/new
changed-file findings. The final sampler PDB matches current committed source.
All nine Core refinement cases and 57 Blender cases pass; two explicit saved-file
integration cases remain unrun. The final run is not a repeat of all 36 cases.

Receipts in the existing `reporter-playback-unverified` reproduction:
`build-position-admission.json`, `build-position-admission-guard.json`,
`native-position-admission-blend.json`, `build-incremental-native-core.json`,
`build-incremental-native-core-final.json`, `build-incremental-native-blender.json`
and `native-incremental-sampling-blend.json`. The local build wrapper now accepts
the retained runner's existing Core group; its hash is in each build receipt.

The final original Reporter probe still exhausts work after 504 retained updates,
now in `BlendNumericDestinationWindow.Sample` during a hierarchy-window query.
The 13.54-second run is not an equal-work benchmark against the prior 17.83-second
failure. Neither establishes a completed phase, saved readback or new render.
Next: attach cumulative work by refinement stage and attempted time window to
the existing failure context before selecting another optimization. Preserve
the fixed limits, exact source arithmetic and complete geometry obligations.

Scoped callable reviews are in `docs/complexity/blender-position-admission.json`,
`granny2-incremental-sampling.json` and `blender-incremental-sampling.json`.
All owned jobs are terminal and component claims released. Seven terminal logs
were compressed from 963,053 to 54,912 bytes with decoded-hash verification.
No new backup, checkout, payload copy or build tree; application pins, peer dirt
and BMT bundle `8ca8c5e2` remain untouched. All six milestones and TB1-TB6 remain
active and incomplete.

## Follow-up — October 4 evening: native work attribution and Files recovery

Shared `b441f2cf` adds fixed-size failure-only work context to the existing
Blender phase traversal. Six disjoint stage totals cover the exact admitted
phase-local work delta, including partial failures and retries. Original
exception identity, stack, resource tag and cancellation remain unchanged.
It passes 26 focused cases. The first normal Reporter measurement reaches
attempt 13 / native revision 504 and exhausts work at interval
`[0, 2.910383e-11]` in phase 0. Of 1,035,128 phase-local units, geometry uses
406,994; singleton enclosure 259,284; native refinement 197,050; interval
enclosure 111,854; preparation 59,745; other aggregation 201.

Shared `e04f6e5d` generalizes the existing guaranteed stored-key-load proof to
complete narrow intervals. Every possible fuzzy-match key remains in the hull,
including dense and STEP controls and subnormal flushing. If no key certainly
matches every reachable frame, the original complete chord/error fallback runs.
The source, native arithmetic, timeline, tolerance and work limits are unchanged.
Full runtime/test builds and all **57** focused cases pass, with 103/113 warnings.
The new warning is S1244 in the work-context test, not the earlier suspected
nullable-flow issue. `c4c3c503` keeps its explicit non-null assertion improvement;
test-only `85c309cd` fixes the actual finding with stored-time-bit comparison.
Its ten affected cases pass and restore the 112-warning test baseline; runtime
remains the identical `e04f6e5d` payload. Do not count this as 67 distinct cases.

Blender 5.1.1 build `b70da489d7f4`, executable SHA-256
`B952B58CAFE44050AE016BDA94C91DE0968B028B1C7082A824D7087985619642`, also
evaluates **520 samples / 13 cases** through actual slotted F-curves. Narrow
sparse ranges return stored values, dense/mixed-STEP ranges remain inside the
possible-key hull, and partial-range controls retain interpolation/held values
outside the snapping region. This corroborates samples only; the implementation's
continuous bound still depends on its documented arithmetic premises.

The final original Reporter run **still fails** at the persistent work limit.
It reaches attempt 13 / revision 504 and accepts an interval
`[2.3646862e-11, 2.4556357e-11]`, then cannot admit the 45-node aggregation charge
with sixteen units left. The narrower bounds do not establish useful full-clip
progress or speedup. There is no complete phase, saved output/readback or new
character render. Next isolate the complete position/normal maximum for a single
original window using the exact retained candidate cache. A no-export diagnostic
runner is being prepared; a stopped process's JSON cannot recreate its cache.
Do not respond by weakening limits or repeating unchanged full export attempts.

Receipts in the existing Reporter reproduction: `build-native-work-context.json`,
`native-work-context-blend.json`, `build-native-snap-window.json`,
`build-native-work-context-bits.json`, `native-snap-window-blend.json` and
`fcurve-narrow-domains-20261004{,-receipt}.json`. Build transcripts retain the
precise analyzer output. The work-context and snap-window callable reviews are
anchored to `85c309cd` and `e04f6e5d` respectively (37 and 14 authored entries).

AWE runtime `886c49f5`, documentation `2eaf8d9`, pin `535f8b87`: Windows Release
build passes with zero warnings/errors. Actual Files interaction verifies corrupt
second-frame restoration of both selector and displayed pixels, recovery to a
valid blue second frame, consecutive image selection and same-folder Refresh.
Native Close terminates the process; all eight fixtures remain byte-identical
and allow exclusive opens. The exit code is unavailable and its raw assertion is
retained; in-flight overlap, different-folder replacement, Textures failure recovery
and wider lifecycle coverage remain open. The initial malformed-fixture attempt
was tolerated and is not failure-recovery evidence. The corrected build receipt
retains the wrapper's original null exit-code bookkeeping mistake separately.
[Image acceptance record](image-frame-selection.md) and
[actual screenshots](awe-visual-review-20260930.html#image-recovery).

All build, GUI and native-probe processes are terminal. Eight owned logs were
compressed from 229,353 to 14,993 bytes after decoded-hash checks. The small
fixtures, screenshots and sampled-curve JSON remain as targeted evidence in the
existing reproduction tree. No backup, checkout, build tree or payload copy was
created. Other application pins, peer dirt and BMT bundle `8ca8c5e2` are preserved.
The full six-milestone/TB1-TB6 program remains active and incomplete.

## October 5 — contribution branches and original curve evidence

`81f1be71` preserves at most two quaternion contribution alternatives through
native matrix construction and source-cell aggregation. The public component
hull and original sampler remain unchanged. Full isolated builds pass all 116
focused Core and 60 Blender cases, including six new regressions. Warning
baselines remain 197/314 and 103/112; zero errors or new findings. The scoped
review covers 21 authored callables in
`complexity/granny2-contribution-matrix-bounds.json`. AWE and its pin are unchanged.

This generic fix does **not** resolve Reporter. The no-export complete geometry
probe reproduces the exact attempt-13/revision-504 failure, then measures all
1,395 vertices without changing candidate identities. At [0, Float32(1e-6)] the
source drives the conservative 224.560785 m / 180-degree bounds; singleton zero
passes both limits at 0.000285450272 m / 0.000275722239 degrees. These are bounds,
not measured Blender displacement. No output was written.

The original source probe finds 42 tracks and **zero ambiguous contribution
cells**, ruling out the sign hypothesis for this window. The next two-track
probe identifies duplicated quadratic boundary controls A=B with nearly equal C.
The root's translation interval has width 0.105766297 despite identical stored
values at three sampled instants. The calf's raw quaternion interval has width
0.00480020046 while sampled movement is one Float32 step. Samples corroborate
the excessive interval uncertainty; they are not a continuous-domain proof.
Next implement a tighter bound retaining the dependent blend weights, original
PC24/PC53 operation order, intermediate domain checks and rounding. Do not
rewrite the sampler, relax tolerances or repeat a complete export for the sign
fix alone. This next implementation is in progress, not verified.

All records use the existing `reporter-playback-unverified` reproduction:
`build-{core,blender}-contribution-branches.json`,
`native-complete-window-{blend,measurement}.json`,
`source-srt-sign-references-{blend,measurement}.json`, and
`source-blend-weights-stages-{blend,measurement}.json`. The source-only probes
retain actual source/payload hashes. The last uses a combined provenance receipt
for new Core and retained Blender binaries; it does not execute the writer.
The initial nonexistent compiler-reference error and missing-stage receipt
assembly are retained, with corrected successful records alongside them.
All execution handles are terminal. Windows-native memory checks do not launch
WSL. Peer dirt, BMT's bundle, consumer pins and all remaining program scope are
preserved; no new backup, checkout, build tree or payload copy was created.

## October 5 — correlated curve weights checked

Runtime `f5ac1d25` retains the actual rounded shared weights when bounding native
linear/quadratic blends. Original arithmetic and Float32 stores run first;
complete-domain checks, discrete grids, quaternion register/spill handling and
singleton bits remain unchanged. A separate exact-real expression plus every
original operation's rounding allowance intersects the original bound; optional
proof failure retains it. Test-only `1a34b6cf` clears CA1859 without runtime edits.

Full isolated builds pass with 197/314 Core and 103/112 Blender warnings, zero
errors and no remaining new findings. All 200 Core and 60 Blender focused cases
pass, no skips; the corrected 12-case class also passes separately. Runtime Core
is `f5ac1d25`, final tests/Blender are `1a34b6cf`; receipts identify retained Media
and other dependencies explicitly. The 18-callable source-hashed review is
`complexity/granny2-blend-image-bounds.json`. The initial 315-warning test build
and its correction are both retained, not silently replaced.

Original Reporter evidence at [0, Float32(1e-6)]:

| Quantity | Before | After |
| --- | ---: | ---: |
| Root translation Z interval width | 0.1057662963867 | 0.00002288818359375 |
| Root raw quaternion Z interval width | 0.00325912237167 | 0.000000715255737305 |
| Calf raw quaternion W interval width | 0.00480020046234 | 0.000000953674316406 |
| Complete position bound, meters | 224.560784997 | 0.046582167563 |
| Complete normal bound, degrees | 180 | 0.0302247340343 |

All retained three-point sample records are identical. These samples corroborate
unchanged playback; they are not an interior proof. The complete geometry result
covers all 1,395 vertices. Normals now pass the 0.1-degree limit, but position
still exceeds 0.0005 m. The widest source X interval remains
[-35.12525939941409, -35.06287002563474] for node 42/mesh 0/primitive 0/skin 0/
vertex 335, versus destination [-35.094154357910156, -35.093971252441406]. These
are conservative bounds, not measured Blender displacement. Singleton zero
remains 0.00028545027192449884 m / 0.00027572223935316 degrees.

The original production conversion still fails its unchanged 1,048,576-item
allowance, now at attempt 12/revision 462 during IntervalEnclosure on [0,1].
No complete export, saved readback, new render or AWE adoption is claimed. The
separate complete-window diagnostic reproduces that refusal, retains the original
cache/layout/source identities and uses a distinct unchanged-budget owner for
its two queries; it cannot authorize or resume production work.

Next narrow implementation candidate: refine the polynomial branch of
`SceneGranny2SrtBounds.NormalizationFactor`, whose repeated stored-norm factors
lose correlation, then inspect propagation into source position bounds. This is
code-level evidence, not measured attribution of the remaining error. Keep the
original graph/domain checks, branch thresholds, reciprocal-root branch,
rounding and singleton behavior. Do not loosen limits, rewrite original source
samples, or repeat this unchanged production attempt.

Exact records in the existing `reporter-playback-unverified` folder:
`build-core-blend-images.json`, `build-core-blend-images-arrays.json`,
`build-blender-blend-images.json`, `source-blend-images-{blend,measurement}.json`,
`native-blend-images-blend.json`, and
`native-blend-images-window-{blend,measurement}.json`. The source and Blender
payloads and original corpus hashes are retained. All execution handles are
terminal. Nine owned logs were losslessly compressed from 642,101 to 40,654 bytes
with decoded SHA-256 checks, recorded in `resume-retention.json`. No new backups,
checkouts, build trees or payload copies. Windows-native checks do not launch WSL;
no WSL command was invoked. AWE remains clean at `2eaf8d9`, runtime `886c49f5`,
Shared pin `535f8b87`; other consumers, peer dirt, BMT bundle `8ca8c5e2` and all
six milestones/TB1-TB6 remain preserved and incomplete.

## October 5 — polynomial normalization bounds checked

Canonical `8bb73a44` uses an equivalent centered quartic to retain repeated
stored-norm correlation in the native pose finalizer. Every original operation
and domain check runs before optional refinement; all six ordered operations
retain binary64 and applicable PC24 rounding. Singleton time requests and
singleton selected norms bypass refinement. Threshold eligibility, reciprocal
root evaluation, branch union, discrete grids and original sampling are unchanged.
Existing bound-intersection/rounding helpers were extracted for both refinements.

Full isolated builds pass at that exact commit: 197/314 Core and 103/112 Blender
warning baselines, no new findings, zero errors. All 208 Core and 60 Blender cases
pass without skips. Eight new cases cover width reduction, actual source samples,
exact singleton bits, adjacent branch crossings and original arithmetic failure.
`complexity/granny2-normalization-image-bounds.json` reviews 20 authored callables.

The original production conversion still refuses at attempt 12/revision 462,
with the same 1,048,576-item work allowance consumed during [0,1] enclosure.
The complete original-source geometry diagnostic at [0, Float32(1e-6)] improves
position from 0.046582167562770484 to 0.03215874841428407 m and normals from
0.030224734034337515 to 0.02091385828321179 degrees. Normals pass; position remains
above 0.0005 m. All 1,395 vertices are covered. These are conservative interval
bounds, not measured Blender displacement. Singleton zero is unchanged at
0.00028545027192449884 m / 0.00027572223935316 degrees.

Node 42/mesh 0/primitive 0/skin 0/vertex 335 still dominates position. Source X is
[-35.11555480957034, -35.07254791259763], versus unchanged destination
[-35.094154357910156, -35.093971252441406]. Next trace the actual source joint and
ancestor frame/local/world/palette widths to distinguish local inflation from
hierarchy wrapping. No specific remaining composition operation is yet established
as the cause; no complete output, saved readback, new render or AWE pin is claimed.

Receipts: `build-core-normalization-images.json`,
`build-blender-normalization-images.json`, `native-normalization-images-blend.json`,
and `native-normalization-images-window-{blend,measurement}.json`, all within the
existing Reporter reproduction. The last is an independent unchanged-budget
measurement owner, not a production continuation. All process handles are
terminal. Six owned logs were compressed from 451,446 to 28,032 bytes with
verified decoded SHA-256 hashes. No backup, checkout, build tree, payload copy
or WSL invocation. AWE and other consumer pins, peer dirt and BMT bundle
`8ca8c5e2` remain preserved; the complete M1-M6/TB1-TB6 goal remains active.

The subsequent original-source hierarchy trace completed against the same built
`8bb73a44` payload. Skin 0/joint 41 maps to node 41 (`Bip01 R Finger12`), with
root-first ancestry [44,43,0,1,2,3,4,32,33,34,35,39,40,41]. Mesh owner node 42
is recorded separately and is not on that chain. At [0, Float32(1e-6)], varying
local rotation matrix widths are at most about 0.00001014. World linear widths
grow through the chain to 0.0000855326653, including constant local descendants;
the joint world-translation width reaches 0.001965522766. Inverse-bind palette
composition gives translation widths [0.0220794677734375, 0.01097869873046875,
0.021738052368164062]. All selected world/palette widths are zero at singleton
zero. These are original-coordinate interval widths, not verified physical
units or measured animation displacement. This identifies where intervals grow;
it does not establish a source arithmetic defect or authorize reassociation of
rounded source operations.

The diagnostic uses the original document through the public source evaluator
and enclosure, including mandatory source primitive-domain admission. It adds
no deformation query, destination/writer preparation, full vertex measurement
scan or native process. Actual-pose witnesses were deliberately omitted because
that public path also evaluates deformation. Two queries charge 344 total work
items within the existing allowance, with 64-node/256-joint inspection caps.
Receipts are `source-hierarchy-widths-{blend,measurement}.json` in the same
reproduction. Next inspect existing hierarchy and skin-position contraction
machinery for a small sound implementation that retains all original operation
and domain checks. The complete production attempt remains unapproved and
unchanged; do not rerun it before a meaningful implementation improvement.

## October 5 — native inverse-bind point bounds integrated

Implementation `71d19597` adds a Core pose-aware skin enclosure and connects the
actual Blender geometry comparison to it. Its original stored-palette kernel
always runs first. A separate equivalent bind-space point reference retains
correlation while charging the original SSE palette and skin operations, stored
byte weights and pair reduction. Singletons and unsupported dispatches retain
original results. All four slots remain significant, including duplicates and
zero weights. Per-point work is fixed (345 additional bounded arithmetic nodes),
with stack scratch and no new proportional storage or cache. Existing complete
vertex-query work accounting remains unchanged.

Core `e5cfa697` replaces an exact-time comparison with the source producer's
strict ordered-time condition. Blender `27fa5de5` restores last-position
cancellation in its private helper. These clear the two introduced analyzer
findings. Final Full isolated builds retain 197/314 Core and 103/112 Blender
warning baselines, zero errors; all 59 Core and 55 Blender selected cases pass,
including 15 new cases, with no skips. Earlier build/test results remain
recorded. Core source is unchanged between the two final payload commits. The
source-hashed static review covers 52 callables in
`complexity/granny2-bind-point-bounds.json`; it does not imply export acceptance.

The real Reporter production attempt still exhausts 1,048,576 work items at
attempt 12/revision 462 during [0,1] enclosure, with unchanged work counters.
The separate complete-geometry diagnostic covers all 1,395 vertices at
[0, Float32(1e-6)] and singleton zero. The first position bound improves from
0.03215874841428407 to 0.0021321708117012046 m (about 93%), still above 0.0005 m.
Normals remain 0.02091385828321179 degrees and pass. Singleton zero stays
0.00028545027192449884 m / 0.00027572223935316 degrees. These are conservative
bounds under the unchanged declared unit mapping, not measured displacement or
new evidence for the game's physical unit scale.

The maximum position now belongs to node 42/mesh 0/primitive 0/skin 0/vertex 334,
axis X. Source X is [-35.65689447079275, -35.65421182911547], versus destination
[-35.65564727783203, -35.65547180175781]. The source remains wider. Next address
the original native hierarchy composition using the already completed ancestor
trace; generic local composites cannot replace its distinct native world
schedule. Do not change source values, limits or units, or repeat the unchanged
production attempt. Full conversion, saved readback, renders and AWE adoption
remain open.

Exact receipts in the same reproduction are `build-core-bind-point{,-ordered}.json`,
`build-blender-bind-point{,-ordered}.json`, `native-bind-point-blend.json`, and
`native-bind-point-window-{blend,measurement}.json`. The separate diagnostic
owner uses 27,405 work items and cannot resume the exhausted production owner.
All process handles are terminal. Ten owned logs were losslessly compressed from
904,506 to 55,581 bytes with decoded SHA-256 verification, recorded in
`resume-retention.json`. No new backup, checkout, build tree, payload copy or
WSL invocation. AWE remains clean at `2eaf8d9`, runtime `886c49f5`, pin `535f8b87`;
peer changes and the BMT bundle remain preserved. All M1-M6/TB1-TB6 remain active.

## Follow-up: October 5 native visual defect

The owner caught rear barrel geometry showing through the front in the retained
native capture. Matching original/GLB images and a successful capture command did
not prove correct rendering. Shared `6a234ad3` added opaque-fragment depth writes
inside ordinary BLEND materials but its real image remained speckled. Runtime
`5cf29f32` preserves fully opaque vertex regions through perspective interpolation;
all other alpha remains on the original path, including tiny positive values.

AWE `da74e94c` adopts the exact pin. Its locked Full Windows Release build passes
with 761 warnings and zero errors. Final test `358eff1d` passes all nine WARP pixel
cases; Full test build has 42 warnings and zero errors. Both original GR2 and the
unchanged GLB now produce a solid barrel with matching PNG hashes. See the
[before/after](awe-visual-review-20260930.html#barrel-depth) and
[source/payload receipt](validation/native-blend-depth-20261005.json). The initial
speckled capture and first 8/9 interpolation test result remain recorded.

Original-game material alpha/depth/cull interpretation remains open. The next
focused reader step is bounded retention of material/Maps/ExtendedData fields;
do not infer engine alpha-test solely from texture pixels. Arbitrary overlapping
soft-fragment ordering and broad renderer parity are also unfinished.

Preceding bound work `39107d5b` / `13f5f8fe` passes 69 Core plus 55 Blender cases,
with source-hashed review in `complexity/granny2-world-point-bounds.json`.
Production still exhausts the unchanged work allowance at attempt12/revision462;
no complete animated conversion or new tiny-window improvement is established.
The four-second native Reporter MP4 is an explicitly unverified comparison using
the previous application payload. All owned processes are terminal; the visual
artifact directory is about 2.3 MB and its 96 intermediate animation frames were
removed after encoding verification. No backups, clones, payload copies, WSL
invocation or public publication. All milestones and TB1-TB6 remain incomplete.
