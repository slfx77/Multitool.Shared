# Scene fidelity test callable review

This review covers every authored callable in the six frozen test files below,
including unchanged helpers. The maintained ledger is
`reviews/scene-fidelity-tests.json`: 41 exact method IDs and declaration hashes.
There are no explicitly authored constructors, accessors or local functions in
these files. Implicit class constructors are synthesized; the three constant
ten-element static field initializers in the skin fixture do not constitute an
authored constructor body. Assertion and LINQ lambdas belong to their enclosing
callable under the inventory policy and their work is included here.

Inventory: `TestOutput/pending-scene-fidelity/reviews-v4/inventory.json`.
Inventory SHA256: `F153EBD71487A775DFD5A26DFCCFC1CCEDD02AE182675F270ADAFD12D7DB9BDA`.

| Source file | Callables | Raw file SHA256 |
| --- | ---: | --- |
| `tests/Slfx77.Multitool.Core.Tests/SceneFidelityValidationTests.cs` | 5 | `822D570BB4F01D3C833D02F351AA1A29B58A5B9503ED2EB486744840DC706D64` |
| `tests/Slfx77.Multitool.Core.Tests/SceneMatrixCurveTests.cs` | 6 | `E0574E9826D3F3EF1F085F24F3972424EA008421063B7DD2D01EF2FD95D3CC67` |
| `tests/Slfx77.Multitool.Media.Tests/SceneAnimationFidelityTests.cs` | 10 | `DE63F89DC52BDB11DDB08531B7A27D7988CEFB56829A0B7CDD8C56C5C7A1DFEE` |
| `tests/Slfx77.Multitool.Media.Tests/SceneMatrixExportFidelityTests.cs` | 4 | `1CC025DBA269C00C96CED6B18B6C3F8A0E87D343A14916A85E948A75782ECD1E` |
| `tests/Slfx77.Multitool.Media.Tests/SceneSkinFidelityTests.cs` | 5 | `F3D965D0913B26C843AA2F26E862711EF654816F13B2E53E27D267DECBAADD2D` |
| `tests/Slfx77.Multitool.Media.Tests/SharpGltfValidationPatchTests.cs` | 11 | `DF4148BB15A4CEE031DA3200588FD763FC4590596CC0F5C8C61171D16104377F` |

## Cost conventions and external work

These are source-derived bounds for successful execution or the prefix before
failure/cancellation. They are not timing measurements. Most fixture sizes are
authored constants; the named variables expose sensitivity to future fixture or
helper changes instead of hiding serializer, validation and allocation work in
an O(1) label. Arrays/read-only scene snapshots have O(1) Count/indexing. Vector,
quaternion and 4x4 matrix arithmetic has a fixed component count. New fixture,
output and temporary storage counts toward auxiliary memory; preexisting inputs
do not. Live-storage bounds do not predict garbage collector working set.

All current enumeration sources are finite arrays or LINQ over those arrays,
not arbitrary user iterators. DTO constructors copy collection snapshots while
retaining immutable child objects. A fixture retaining a track or influences
object therefore does not recopy its already owned key or weight buffers.
The skin fixture's static arrays are never written by these tests; each new
scene takes owned snapshots. Helpers have no reusable result cache. Repeated
RoundTrip calls construct new graph/buffer state and repeat validation.

Hash operations use expected amortized costs only where stated. Conservative
collision alternatives remain explicit. Sorted attribute keys charge actual
string comparison work (C_str); generated keys use bounded integer suffixes in
the current fixtures. Runtime allocation, GC/JIT, exception stacks and xUnit
failure formatting are external effects. Assembly reflection and Toolkit model
construction are separately charged in the compatibility test. No method here
directly reads a file/network, decodes an image, renders, or opens a native view.

Let G include the complete logical scene graph, owned geometry/skin/animation
entries and metadata characters, and B be encoded GLB bytes. V_t/V_s denote
Core validation from `docs/reviews-scene-core.md`, including repeated scene
membership and hash-collision alternatives. Bld_t/Bld_s denote the remaining
shared SceneGltfBuilder work from `docs/reviews-scene-media.md`, excluding its
already counted Core validation. Enc_t/Enc_s denote GltfExporter plus the
imported strict writer, and Parse_t/Parse_s the imported strict GLB reader.
These imported terms are explicit costs, not claims of constant or linear
behavior for every library path.

Each of the three separately inventoried RoundTrip helpers has the composition

```text
R_t(G,B) = V_t(G) + Bld_t(G) + Enc_t(model,B) + Parse_t(B) + O(B+1)
R_s(G,B) <= V_s(G) + Bld_s(G) + Enc_s(model,B) + Parse_s(B) + O(B+1)
```

The B term accounts conservatively for in-memory stream growth and returned
byte-array copies; the writer/parser terms include their own graph and buffer
allocations. The built graph, encoded bytes and parsed graph can coexist.
ModelRoot is managed state, not an owner disposed by these helpers. The MemoryStream
inside Encode is disposed. No second private decoder or reflection-based
schema mutation is used. Test-context cancellation is passed to Build/Encode;
parser and library work between checks provide no fixed cancellation latency.

U_access/S_access charge imported accessor creation, lookup, joint/bind views
and typed reads; U_keys/S_keys charge channel lookup and decoded key materialization;
U_sample/S_sample charge imported channel search and sampling. Repeated WorldMatrix
reads may traverse H ancestors and use S_world(H) imported working storage.
The ledger charges each weighted slot's ancestor-dependent work separately from
constant matrix multiplication. Public schema construction uses U_construct,
U_buffer, U_set, U_registry and U_bind (with matching S terms): buffer reuse scans,
accessor bounds scans, collection growth and bind checks cannot be inferred O(1)
from short caller statements. U_attr/S_attr are the Attribute helper's full
compositions. C_t/C_s are CreateDocument; A_t/A_s are AssertRoundTrip.

## Meaningful coverage and review boundaries

The Core validation tests independently author malformed skin/channel domains
and check rejection without source-array mutation. They also distinguish owned
palette/order snapshots, duplicate labels and derivative quaternions from unit
rotation values. Matrix curve tests cover both exact step conventions, before
and after endpoints, final extrapolation, repeat-time sampling and rejection of
invalid tracks. Construction scans K keys; each ordinary Sample uses binary
search in O(log(K+1)) time and constant new working storage.

Animation tests inspect actual encoded/parsed key buffers and independently
computed poses. Cubic cases compare complete derivative triples, then use the
authored fixed-arithmetic Hermite helper with the interval multiplier. They do
not rely on the known SharpGLTF 1.0.6 convenience cubic sampler defect or alter
correct derivative data to compensate. Twelve-target morph coverage includes
all scalar triples, the weight array and its allocated slice, complete fixture
morph deltas, and the independently calculated displaced point. Rigid clips
check repeated samples and distinct targets sharing names/geometry.

Matrix export tests preserve exact raw matrix accessor values, interpolation
policy, rest-matrix metadata, source clip identity and mixed standard-animation
association. Interchange rejection is a separate second Build, so its repeated
validation is charged. These assertions do not implement the future viewer's
required matrix-metadata handling. Skin cases preserve all palettes/binds,
four/eight/ten influences and independent shared-mesh bindings. Weighted point
checks traverse actual joint ancestry; transformed skin-node/child checks
distinguish mesh deformation semantics from retained standard child transforms.

The validator compatibility fixture uses only public schema APIs with independent
raw three-vertex attributes. Valid FLOAT counts 4/8/10/12 and raw normalized
8/16-bit integer weights round-trip unchanged. Malformed third-set tests cover
finite/range/total errors, zero-weight out-of-palette joints, component format,
normalization, dimension, vertex count, missing partners and set gaps. The
first-eight-sum-one case specifically exposes a formerly ignored extra set.
Negative assertions require an exception but do not pin an exact diagnostic
type/message; they are rejection coverage, not error-taxonomy guarantees.

AssertRoundTrip snapshots **each complete SourceBufferView for every attribute**,
then recopies each view after encoding. Its Q is the sum of those logical view
lengths, including repeated aliases, not unique physical bytes. Expected local
work is O(Q + W + A log(A+1)*C_str + J), plus strict export/parse and accessor
costs; dictionary collision alternatives add O(A^2*C_key). The snapshots,
sorted key buffers and current recopy are included in space. The helper checks
the first primitive and first skin of these fixtures, while strict export
validates the complete model. It does not claim a generic all-model comparator.

The packaged Toolkit test checks a real public conversion returns the single
identified patched Core assembly: compatible assembly identity, explicit patched
file/informational versions and no second loaded Core. It scans the loaded
assembly array and allocates reflection metadata. This does not establish NuGet
distribution or every Toolkit operation. Patch coverage is the strict dense
attribute path. Inherited sparse-override, FLOAT-joint, per-instance palette,
duplicate-influence and TryFix limits remain separately documented in
`third_party/SharpGLTF/PATCHES.md`; these tests do not remove those limits.

## Maintained coverage and invalidation

The scoped checker input `reviews-v3/scene-tests-inventory.json` is derived from
the complete current inventory by exact file path. It retains inventory
diagnostics, including excluded vendor-project resolution and unenumerated
reflection/virtual/generated call targets. Completeness means all authored
callables in these six files, not the whole repository or imported dependency.
The ledger records both declaration hashes and the containing raw file hashes.

Any declaration/documentation change requires a fresh hash and review. Fixture
data, theory count, field initializer, referenced helper, production validator,
builder, exporter, package version, buffer representation or assertion overload
changes also require examining affected callers even if their declaration hash
is unchanged. Tests rely on whole-call composition, not cached costs. A fresh
inventory plus the maintained review-check command verifies coverage/hash
agreement; it does not infer semantic adequacy or asymptotic bounds.

This review itself runs no tests or compiler. Windows/Linux execution receipts,
independent Khronos/raw accessor conformance and any later viewer/consumer
acceptance remain separate evidence. No renderer adoption is claimed here.

## Current source binding

The v4 inventory binds the imported SharpGLTF wrapper from explicitly selected source inputs. Those inputs carry raw source hashes and remain excluded from authored-body and audit coverage. Every declaration and raw source file in this review is unchanged; the binding receipt records qualified identity corrections and retains the previous ledgers. Complexity conclusions still describe the inspected source and imported costs.

Current inventory SHA256: `F153EBD71487A775DFD5A26DFCCFC1CCEDD02AE182675F270ADAFD12D7DB9BDA`. Receipt: `TestOutput/pending-scene-fidelity/reviews-v4/combined-scene-review-receipt.json`.
