# Granny 2 playback extent

Canonical Shared `05833529` fixes the omitted raw Granny 2 duration in Core and
Blender. Both use `SceneClockConversion.MatrixSourceExtent`; original controls,
empty generic key arrays and zero generic track duration remain unchanged.

The helper takes the maximum original terminal knot among non-singleton
translation, rotation and scale channels. It ignores the generic quadratic
duration policy for raw Granny 2. Singleton and absent channels do not establish
a finite source-time limit and contribute zero. Ordinary matrices, legacy
quadratic matrices and Granny 1 retain their existing extent rules.

The result is a candidate endpoint. It cannot authorize holding a shorter channel
or filling a positive source-time prefix. `SceneGranny2SourceWindows.Partition`
still rejects reached times outside any channel. Explicit clock periods and
Blender's existing authored-duration precedence, including zero, are preserved.

Full isolated builds pass: Core/tests have 197/313 existing warnings and
Blender/tests 109/112, with zero errors or new findings. All 58 Core and 50 Blender
focused cases pass, including 17 new cases. These checks include actual
writer-plan and package-manifest refusal of raw animation, retention of neighboring
clip identities, duration/clock behavior, mixed source extents and cancellation.
They do not establish complete animated export or application adoption.

[Exact validation and scoped callable review](validation/granny2-playback-extent-20261001.json).
Existing output directories were reused; no backup or payload copy was made.

## Document source bounds

Canonical `beced1ce` adds `SceneSourcePoseBounds.Enclose` over the existing
validated evaluator. It retains the original document and clip identities and
composes complete local, world and skin-palette ranges over one requested window.
Each raw track partitions its actual clip-then-track clock; every reached cell
must pass defined source arithmetic before its stored frame ranges are united.
Missing tracks retain rest frames. Present empty tracks still execute native
finalization and the local composite, even if world dispatch later ignores it.

Mixed ordinary/Granny 1/Granny 2 hierarchies and both rigid palette interpretations
use the evaluator's existing dispatch and arithmetic. Ordinary animated locals
require an explicit callback covering their complete defined stored output,
including all channels, basis operations and clocks. The adapter checks finite
Float32 storage compatibility but does not prove the callback's semantics.

Traversal, palettes and source cells share a bounded work allowance. Cancellation
publishes no partial result; completed result collections are immutable. These
bounds cover stored Float32 output instants. Morph/property sampling, deformation
and continuous destination-time correspondence remain separate obligations.

Full isolated Core/tests builds retain 197/313 existing warnings, zero errors and
no new findings. All 120 focused cases pass without skips, including eight new
cases comparing actual evaluator locals, worlds and palettes at fixed samples.
The first run's five fixture/assertion failures remain recorded; test-only
`f291c5b6` corrects them without changing the runtime. Tests also check invalid
source domains, unsafe interior arithmetic, missing callbacks, storage projection,
work limits, cancellation and retained results. Sampling supplements the source
arithmetic review; it does not establish whole-window correctness by itself.

[Exact validation and scoped callable review](validation/source-pose-bounds-20261001.json).
Both runs reused existing output trees and retained 513,090 bytes of records.
No payload copies, backups, checkouts or consumer pin changes were made.

## Actual written GLB hierarchy

Canonical `107e5814`, checked at `fa4ecd7f`, encloses the final written nodes,
TRS channels and helper topology. Static Granny 2 evidence now reads those
actual factors instead of reconstructing them from the lowering plan. Selected
source identities map explicitly to written node indices; source and written
clip indices are independent. Coordinate-root execution is counted once and
requires an exact match to the declared output transform.

The destination adapter supports the existing qualified Float32 LINEAR/STEP
profile and ordinary rest nodes. It rejects clocks, native channels and other
unsupported written representations. Source clocks map the requested output
window inside the source evaluator; destination channels use that same output
window directly. Bounded traversal, cancellation and immutable results remain.

Full Media/tests builds pass with 201/254 existing warnings and zero errors or
new findings. All 59 focused cases pass without skips, including actual encoded
GLB readback, repeated display names, helper factors, mismatched wrappers,
malformed graphs, cancellation and existing static Granny 2 exports. The earlier
admission timeout and fixture compilation error remain recorded. This supplies
the GLB destination factor provider; raw animated writer admission is unchanged.

[Exact validation and scoped callable review](validation/written-hierarchy-20261001.json).
Existing build trees were reused. Three duplicate runner scripts were removed
after hash comparison with the retained run script; run logs and receipts now
total 601,869 bytes. No payload copies, backups or new checkouts were created.

## Stored normal ranges

Canonical `f9eb86cc` extends the existing direction certificate to complete
stored-source normal component ranges. It preserves the original forward skin
deformation and raw amplitude; only the explicit ideal output conversion and
the qualified destination use inverse-transpose direction transport. A range
that may contain the zero vector is refused instead of silently normalizing it.
The caller still owns complete source definedness and common output-time bounds.

The existing single-pose API shares this interval arithmetic through a stack
singleton box, without allocating the new range result per vertex. The range
API copies its three lanes into immutable results. No source map inversion,
weight normalization or ordinary-source substitution is introduced.

Full isolated Core/tests builds pass with 197/313 existing warnings, zero errors
and no new findings. All 68 focused cases pass, including nine new cases for
singleton parity, varying singular forward palettes, repeated joints, nonunit
byte weights, reflected output, malformed input, ownership and cancellation.
These are Core checks; AWE and writer adoption remain unfinished.

[Exact validation and scoped callable review](validation/stored-normal-ranges-20261001.json).
The complete log is retained as a verified lossless gzip replacement. The run
now occupies 27,024 bytes, with current build trees reused and no payload copies.

## Explicit GLB clip correspondence

Canonical `aa979dd5`, checked at `add19d1f`, records original-to-prepared and
original-to-final clip ordinals from actual lowered objects and pointer channels.
Geometry, property/visibility output, exclusive-morph duration preservation and
source metadata consume that same immutable map. Metadata-only clips retain
null output identities; duplicate names never identify a clip. Legacy direct
metadata callers retain their documented inference behavior.

Full isolated Media/tests builds pass with 201/254 existing warnings, zero
errors and no new findings. All 197 focused cases pass without skips, including
seven new cases and actual GLB readback. Two initial invalid fixtures and five
introduced analyzer warnings were corrected; the failed run remains recorded.
Raw animated writer admission and AWE's pin remain unchanged.

[Validation and scoped callable review](validation/glb-clip-map-20261001.json).
Existing build trees were reused. Both complete logs are retained as verified
lossless gzip replacements; one identical runner was removed. Combined run
records occupy 52,158 bytes. This does not resolve older accumulated storage.

## Native animation candidates

Canonical `66f9a9dd`, checked at `7273ab4f`, samples original Granny 2 tracks
through the existing nested clocks and native selector partition. Both adjacent
Float32 sides of transitions are retained. Caller refinement keys form a bounded
union; native `SampleFrame(...).ComposeWorld(identity)` produces owned matrix
chords without inverse-parent reconstruction or source normalization.

Those candidates now use the existing two-TRS factorizer and shared helper
channel emitter. Explicit origins distinguish qualified Granny 1, exact singleton
matrices and raw candidates. Candidate source/clock/combined-error getters refuse
access, and legacy local certification and fidelity rows reject candidates.
Track ownership retains factors independently of a source-qualified destination;
singleton metadata no longer classifies every non-Granny-1 input as a singleton.

Full Media/tests builds pass with 201/254 existing warnings, zero errors and no
new findings. All 122 affected cases pass, including 19 new cases. Saved GLB
readback checks the actual helper path at retained native sample keys. Continuous
source/written geometry, engine GPU/pixel parity and full animated publication
are not established by those samples. Raw writer refusals and AWE's pin remain
unchanged. The initial fixture enum error and iterator warning are recorded.

[Validation and scoped callable review](validation/granny2-candidate-animation-20261001.json).
Existing build directories were reused. Both complete logs are losslessly
compressed with verified decoded hashes; the duplicate runner was removed.
Combined execution folders occupy 50,658 bytes; no fixture directories remain.

## Animated geometry windows

`ModelGltfGranny2StaticEvidence` now retains one reusable geometry context and
compares original source pose ranges with actual written helper channels over
synchronized output windows. Original and prepared clip indices remain explicit.
The existing static geometry visitor also handles raw palette ranges, positions,
forward normals and ordinary descendants; static fidelity rows remain unchanged.
Per-window maxima do not publish a complete clip or silently accept excessive loss.

Raw skinning now has defined-domain position and direction entries. They retain
every byte slot, including zero weights, and prove finite intermediate stores
across the supplied original palette box. Source palette generation and complete
time coverage remain separate prerequisites. The existing source pose provider
supplies the former for each measured window.

The persistent work allowance includes off-scene palettes, source channels and
native cells from abandoned attempts. Callbacks charge source work before result
allocation/publication; narrowing a window does not reset the allowance. Failed
attempt maxima are discarded with their private measurement instance.

Runtime `9be73105`, corrected at `833a353f`, passes 104 affected Core cases.
The same checked runtime passes 126 Media cases with test-only corrections through
`35655757`. Full builds retain 197/313 Core and 201/254 Media warnings, with no new
diagnostics or errors. Encoded GLB readback, altered written controls/normals,
singular maps, clip identity and failed/canceled attempts are covered. Initial
fixture construction, source event and ordinary-normal failures are retained.

[Validation and scoped source review](validation/granny2-geometry-windows-20261001.json).
Complete logs are compressed after decoded-hash checks, and identical runners
are removed. Four execution folders total 120,920 bytes, with existing build trees
reused and no payload copies or new checkouts. Production raw animated publication
remains closed until complete clip refinement and metadata are wired.

## Remaining writer integration

Feed these source worlds into
`SceneHierarchyArithmeticCertificate.EncloseSourceWorlds`. Each writer must supply
destination factor envelopes covering its actual emitted buffers over the same
window, including storage, snapping, helper order and the existing output
transform. The GLB provider above is available; Blender still needs its independent
provider. The geometry context connects qualified original ordinary-local ranges
and the explicit prepared clip map above. Smaller common output cells can tighten bounds;
keep aggregate cell/node visits bounded before allocation.

The adapter's transform arithmetic argument uses actual stored Float32 frame,
parent and inverse-bind provenance. The current
transform schedule multiplies two stored operands before retained sums and the
next store. Its nonzero x87 intermediates therefore remain on a grid no finer
than `2^-298`, excluding PC24's binary64-subnormal hole. This argument does not
apply to arbitrary real-valued envelope contents; finite endpoint/store checks
and provenance are enforced by the adapter. It also encloses the animated track's
local composite, which the evaluator executes before world dispatch even
when a later branch ignores that local matrix.

The geometry visitor feeds original raw normal ranges into `EncloseStoredNormalRange`
alongside actual destination maps and errors. Use the retained original-to-prepared and original-to-final map when standard
and property-only clips occupy different output domains.
The explicit candidate origin above keeps sampled chords separate from already-
certified Granny 1 conversions and exact singleton matrices; missing prior evidence
remains unavailable. Production admission must now consume complete source/written
geometry evidence before these candidate factors become publishable animation.

Complete clip refinement/publication, independent animated writers and
consumer/render acceptance remain unfinished. Existing raw writer refusals
stay in place until the complete conversion path is integrated.

Candidate factorization can use `SampleFrame(mappedTime).ComposeWorld(identity)`
without inverse-parent reconstruction. The outer acceptance still compares
authoritative source worlds with actual written worlds, including arithmetic
differences and singular parents. Candidate tracks now own factor buffers
without fabricating the existing source-local destination certificate and are
excluded from singleton metadata classification. Factorizer subdivision only
refines its retained matrix chord; source approximation failures require new
native sample keys, not merely smaller proof windows. Blender needs its own
actual emitted-buffer/timeline provider.

Lowering must drive the reusable geometry context across every retained clip
and preserve its budget through proof-window and native-key refinement.
Retain the final accepted factors for metadata instead of the initial plan.
Source policies beyond the admitted ordinary-local bounds, complete original
curve/clock metadata and independent Blender destination bounds remain required.
Successful-value ranges alone do not establish those obligations.
