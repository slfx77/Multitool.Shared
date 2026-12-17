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

## Complete GLB clip conversion

Implementation `d3ea9ec8`, runtime correction `89fbfa70`, connects the retained
geometry context to production GLB lowering. One context covers rest and every
prepared original clip. Closed Float32 windows cover the complete source extent;
unsupported extents and unrepresented geometry clips fail before publication.
Successful ranges must meet the existing position and direction allowances.
Raw normal amplitude loss is separately bounded and reported.

Window subdivision tightens enclosures without changing output keys. An excessive
singleton result requests a new native sample only if that time is absent from
the original candidate input. Refinement rebuilds that clip through the existing
factorizer and channel emitter; it invalidates earlier bounds for that clip.
Existing exact-sample representation failures remain refusals. Source work and
retained-memory charges survive retries, including original and final factor
owners. Metadata uses the final accepted factors.

Animated source metadata version 3 retains original/prepared/final clip identities,
raw controls and their exact Float32 bits, clocks, source policies, bind frames,
precision modes and original palette order. Metadata-only clips remain present
without fabricated playback. Static versions 1 and 2 retain their layouts.
The writer publishes only after all retained clips and source metadata succeed;
cancellation and failure preserve an existing destination.

Core's 104 focused cases pass. Media's 141-case run passed 136 cases; fixture
ancestry and an obsolete blanket-refusal assertion caused the five failures.
Test-only `f6d95bf1` corrected these and all 15 cases in the affected classes pass
against unchanged runtime payloads. Test-only `25d05c88` clears the injected
exception warning; all four candidate-plan cases pass. Full builds retain
197/313 Core and 201/254 Media warnings, with zero errors or new findings.
These combined results include production export,
saved-GLB readback, two native clips with duplicate names, ordinary descendants,
source bits, interior singularity refusal, work/memory limits and cancellation.
The broad run took 6 minutes 2 seconds; the test process was observed using about
115 MiB. This is functional evidence, not a throughput benchmark or production
performance acceptance.

[Exact attempts, payload identities and remaining checks](validation/granny2-complete-clips-20261001.json).
No AWE pin or application source changed. Actual consumer, private-corpus,
rendered-pixel and release checks remain open. Full-program quality coverage is
also incomplete; this component does not establish M6 completion.

## Independent Blender conversion: implemented foundation and remaining work

`cda5a983` extracts one width-aware native F-curve implementation for scalar,
vector and matrix destinations. The matrix wrapper retains affine validation and
exact border lanes. Ordinary TRS now encloses Blender's own quaternion
normalization, binary64 rotation-matrix construction and stored component basis;
it does not reuse the source sampler as a destination approximation.

`ae15d48a` adds original rest/clip phases connecting `SceneSourcePoseBounds` to
the actual mixed Blender factors and conditional output root. Original clip
indices, source frames/palettes and the common output window remain independent
of destination controls. The phase preserves cumulative work across failed
queries and reserves source preparation, retained caches, legacy conversion peaks
and destination scratch before allocation. Its aggregate limit is 256 MiB; the
existing Granny 2 sampling limit remains 128 MiB. This is transform evidence,
not an armature or deformation certificate.

Final `8ec735fd` passes Full isolated Release builds with 103/112 runtime/test
warnings, zero errors/new findings, and all 342 selected tests pass without skips.
The first run also passed 342; four runtime and one test analyzer findings were
corrected. Existing build outputs were reused, no new test settings directories
remain, and this pass's compressed execution records occupy 49,233 bytes.
[Exact source, payloads, attempts and limits](validation/blender-mixed-hierarchy-20261001.json).

Production raw Blender admission remains closed. The new phase admits native
matrix and ordinary LINEAR/STEP/constant TRS source paths. General matrix source
channels, Euler/basis execution, rigid bindings and billboards need corresponding
integration. Wide independent quaternion boxes can require refinement; Granny 1
currently retains its complete source hull across every phase query. Whole-clip
refinement/global accounting, actual armature/skin/normal comparison, saved
Blender readback and deliberate AWE adoption remain outstanding.

`04afee99` shares one bounded preparation cache across the two native animation
paths and replaces leaking planning-test settings directories with disposable
test ownership. `598eda38` adds package version 13 with per-node direct matrix
layouts, allowing ordinary component descendants to retain their own layout and
absent-track resets. It requires complete indexed hierarchy report rows; checking
those rows is not a new arithmetic proof or permission to export raw animation.

`04664497` extracts ordinary source-local TRS bounds and their numeric kernels
into Core. The GLB source callback delegates to this owner; destination sanitation,
comparison and GLB-specific admission remain in Media. `b0c4406b` corrects three
new analyzer findings. Final Core passes 45 focused cases. Media initially passes
123/124; `057e9c66` restores empty optional outputs before validation can fail,
and all 14 cases in the unchanged affected class pass. Combined passing evidence
covers all 124 selected Media cases. Blender `b9a7e1af` passes all 305 cases;
Python passes 149 with one existing native Blender storage skip. Full runtime/test
warnings are 197/314, 201/254 and 103/112, with no earlier complete Core.Tests
warning count for comparison. No test settings directories remain. Verified
compressed execution records occupy 147,674 bytes, with existing build trees
reused and no new backups, checkouts or payload copies. See the
[source and execution receipt](validation/blender-mixed-layout-20261001.json).
Complete Blender hierarchy/skin integration and actual saved readback remain open.

`eaa20508` extracts the existing native sample preparation into Core, retaining
original source identity, clocks, selector boundaries, cancellation and work/memory
limits. The GLB wrapper delegates to it. Blender independently prepares native
matrix candidates and destination-only LINEAR/STEP bounds that include frame
rounding, fuzzy key selection, native arithmetic and held tails. The existing
Granny 1 wrapper retains its source-error admission. These are conversion
components; they do not yet admit raw Granny 2 animation to the Blender writer.

`219a01fd` adds Blender package version 12 for documents containing original
animations. Every original clip has a source-ordered metadata record, including
clips with no executable action. Explicit source/output indices preserve duplicate
names and differing action order. Raw native controls and rest bits, both clocks,
events and extras are retained without deriving playback for source-only records.
The importer keeps the collection once on the scene; numeric actions remain a
separate collection. Older package versions and zero-animation schema selection
remain supported.

At the earlier checkpoint, Blender source `982d0960` passes all 277 affected managed cases. The shared
sampler extraction passes 23 Core and nine Media cases. Python source `3e67a39e`
passes 145 tests with one native-Blender-storage skip. The importer preserves the
original JSON spelling for byte accounting and persistence, and rejects stale
decoded mutations. This avoids rejecting writer-admitted metadata when Python
expands a scientific number during serialization.

Full Release builds pass; Blender runtime/tests report 103/112 warnings and zero
errors. Core runtime retains 197 warnings; Media runtime/tests retain 201/254.
Core.Tests compiler capture is incomplete, so its warning total is unverified.
Earlier admission, harness and obsolete-expectation failures remain in the
[execution record](validation/granny2-blender-candidates-20261001.json). These
checks do not establish saved `.blend`, consumer or rendering acceptance. Existing
build trees were reused; the two execution folders retain 84,376 bytes after
verified log compression, with no current-run fixture leftovers. Separately,
[old test Temp cleanup](validation/old-blender-test-temp-cleanup-20261001.json)
was rejected before execution; no old directories were removed or retry attempted.

Blender still needs complete writer integration of destination hierarchy and output-transform envelopes.
Its existing 16-component `LocalMatrix` channels write `matrix_parent_inverse`;
GLB helper factorization and GLB output are not prerequisites.

`BlendNativeHierarchyPhase` connects `SceneSourcePoseBounds.Enclose` and
`SceneHierarchyArithmeticCertificate.EncloseSourceWorlds` over common windows,
including ordinary descendants and raw rest frames. `BlendNativeHierarchyPreparation`
now visits independent rest and every original clip under one persistent work
allowance, including zero-duration and absent-track clips. It retains one phase
and current window, a bounded pending stack, original-node maxima and the existing
candidate cache. Failed attempts retain their charges. Core resource refusals keep
their exact `NotSupportedException` type and message with an explicit data marker,
so subdivision does not retry an exhausted budget or interpret error text.

The coordinator subdivides complete closed time windows of fixed candidates. It
does not yet refine native animation keys or admit production raw conversion.
Legacy converters without accounting callbacks retain their separate adaptive
limits; the coordinator charges their prepared keys, not every internal operation.
The production Granny-1-only hierarchy guard and rigid palette bindings still need
explicit integration.

The adapter's transform arithmetic argument uses actual stored Float32 frame,
parent and inverse-bind provenance. The current
transform schedule multiplies two stored operands before retained sums and the
next store. Its nonzero x87 intermediates therefore remain on a grid no finer
than `2^-298`, excluding PC24's binary64-subnormal hole. This argument does not
apply to arbitrary real-valued envelope contents; finite endpoint/store checks
and provenance are enforced by the adapter. It also encloses the animated track's
local composite, which the evaluator executes before world dispatch even
when a later branch ignores that local matrix.

Blender's conditional armature kernel now includes actual group formation,
Float32 weighted displacement, the strict contribution threshold, division by
total weight, and both modifier-space transformations. Original four-slot byte
weights remain separate and ordered in Core's native source evaluation. The
position comparison combines those independent calculations and the exact-real
source output transform versus the stored destination mesh world. Nonfinite
comparisons cannot publish a zero displacement bound.

`BlendArmatureSceneBinding` now connects the hierarchy window to actual helper,
constraint, pose-channel and modifier-space products. Skinned primitive and
armature objects both retain their identity placement under `mt_root`; the mesh
scene node is not applied again. Object inverses preserve Blender's perturbation
and identity fallbacks, while direct bone/modifier inverses retain the singular
zero result. Complete sixteen-component runtime matrices preserve inverse
roundoff. C hierarchy/constraint pair reductions and C++ modifier ordered
reductions remain distinct. The inverse profile covers the documented Blender
5.1.1 Windows x86 arithmetic; other architecture/compiler profiles are not implied.

`BlendArmatureStaticBounds` carries source-associated conditional envelopes for
actual post-edit-mode bone rests and helper parent inverses. The importer validates
the recipe before scene mutation and checks all stored components before saving.
This avoids claiming that supplied envelopes predict edit-bone projection or NumPy
inverse arithmetic. Canonical `4998148e` constructs conditional reference envelopes
and adds a mandatory version-fourteen protocol gate. The existing scene coordinator
prepares every original skin once and includes it in aggregate storage and work.
The Python importer suite passes 165 cases with one existing native-storage skip.
The initial C# attempt timed out before compilation. The resumed runtime build
at `fdf7f8ce` passed with 105 warnings and zero errors, but test-project admission
then timed out. `95e17efd` records the narrow exception for the two new exact
structural-comparison warnings; that annotation follow-up is uncompiled. The new
managed cases and explicit Blender save/reopen test remain unexecuted. See the
[static-preparation receipt](validation/blender-armature-static-20261001.json).
These changes do not open raw writer admission. The static reservation and
one-query scratch are included in complete-scene memory admission; preparation
and query charges survive failures.

The current importer still rejects duplicate-positive, clamped and nonunit
animation weights. Group projection does not bypass that guard.
Morphing point domains, point-weld correspondence and normal transport remain
separate obligations. No GLB destination arithmetic is reused for Blender skinning.
Verify all-original-clip metadata through saved `.blend` readback, including
original controls, clocks, rest frames, rigid bindings and byte-weight slots.

Canonical `badebc3b` and the endpoint cleanup `315947c6` pass Full isolated Release
checks: 96 Core cases, 376 Blender cases and four actual-importer group tests, with
no failures or skips. RNA storage is mocked in the Python group tests; no saved
Blender session was exercised. Core runtime/tests report 197/314 warnings and
final Blender runtime/tests 103/112. The new Blender analyzer finding was corrected.
The [source/payload receipt](validation/blender-native-skin-phases-20261001.json)
also records the initial invalid test-filter invocation and its reuse of the
already built Core binaries. Execution records occupy 72,520 bytes after verified
log compression; no new test settings directories, backups or payload copies remain.

The runtime binding at `d3cda286` plus correction `aa107885` passes 133 focused
managed tests and 161 Python importer tests. One existing native Blender RNA
storage test remains skipped. Initial binding tests failed on an invalid empty-clip
fixture before entering the runtime path; an explicit identity Clamp clock fixes
that fixture without changing its assertions. Final Full isolated Release builds
retain Core runtime 197 and Blender runtime/tests 103/112 warnings, zero errors
and no new findings. Core tests were not repeated for the additive getter-visibility
change; dependent integration tests exercise that getter. No actual Blender or
consumer was run. The [binding receipt](validation/blender-armature-binding-20261001.json)
records exact source/payload identities, the initial failure and final checks.
Execution records occupy 42,605 bytes after verified compression; 410,508 raw-log
bytes were removed and no test settings directory was left behind.

The next normal check must use evaluated corner normals after armature deformation,
not just stored mesh attributes or vertex positions. Source inspection of Blender
5.1.1 shows its [armature modifier](https://github.com/blender/blender/blob/v5.1.1/source/blender/modifiers/intern/MOD_armature.cc#L106-L129)
passes positions into deformation, and [mesh evaluation](https://github.com/blender/blender/blob/v5.1.1/source/blender/blenkernel/intern/mesh_data_update.cc#L329-L353)
invokes that position path. Its [corner-normal accessor](https://github.com/blender/blender/blob/v5.1.1/source/blender/blenkernel/intern/mesh_normals.cc#L452-L460)
returns a Float3 corner custom-normal attribute directly. The current importer
writes that exact attribute. This raises an unresolved animated-normal transport
issue; it is a source-based finding, not a measured saved-output defect. Check a
rotated single-bone triangle and a mixed-weight case before choosing the normal
transport implementation. Preserve the Float3 storage precision and original
source-normal attributes; reverting to quantized corner-fan storage is not a fix.
No native run was started during the second memory check (free RAM fell from
1.56 GiB to 0.41 GiB). The existing 4 GiB build admission was retained.

Blender raw admission stays closed until these paths are integrated. GLB also
retains explicit refusals for unsupported source policies, tangent/morph content,
undefined normal domains and exceeded conversion limits. Successful-value ranges
alone never establish complete geometry coverage or rendered fidelity.

## Native static construction and package number precision

The first actual static-armature run at `9282950f` rejected the parented singular
bind fixture: Blender's object-mode bone finalization moved a rest component
outside the conditional reference width. Changing parenting order did not change
that result. The width was not increased to admit the result.

`3e9cd989` instead invokes the same native bone/helper constructors used by final
import. Its bounded request carries only topology, original joint identities,
binds and display scale; no provisional scene or geometry copy is created.
The response identifies its exact request hash and Blender 5.1.1 profile. The
host validates every original skin, joint and affine Float32 component before
retaining immutable singleton bounds. Final import must check the actual stored
matrices against those bounds again before saving. Cancellation drains the native
process before the owned request/response files are retired.

That run passed 171 managed cases and 187 Python cases (one existing native-only
skip), but actual import exposed a numeric serialization defect. On the installed
.NET 10.0.12, binary64 bits `3E60000000000000` formatted as
`2.980232238769531E-08`; both .NET and Blender's Python read that token as
`3E5FFFFFFFFFFFFF`. An exact singleton Float32 interval therefore no longer
contained its original stored value. This was reproduced independently of bone
construction. `f9f244e4` writes typed binary64 and binary32 package fields with
explicit G17/G9 precision and preserves negative zero as `-0.0`. Source JSON
payloads remain verbatim. The native preparation request uses the same writer.

This replaces the intended static preparation path; the older conditional
predictor remains temporarily for its existing managed consumers/tests and must
be retired after replacement checks pass. Complete animated normal transport,
native-key refinement, production writer admission and AWE adoption remain open.
Native matrix correspondence alone does not certify geometry or animation.

The corrected runtime passes the actual Blender save/reopen and false-condition
rejection case in 15.109 seconds. Full isolated locked Release builds retain
103/112 runtime/test warnings and zero errors. The expanded managed run passed
243/244 cases; its legacy display-decimal assertion was repaired at `721778e4`,
and all 11 affected display/numeric cases pass against the unchanged runtime.
All 244 distinct cases therefore have passing evidence across those runs. The
final Python guard check passes 12 cases; the earlier complete Python run passed
187 with one existing native-only skip. The initial invalid test-filter invocation
is recorded separately and did not execute tests. See the
[static-armature receipt](validation/blender-armature-static-20261001.json).
