# Numeric curves and typed animation tracks

September 26, 2026. This records the contract and Core runtime slices of the accepted
SA3–SA5 proposal, retained at
`C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/design/sa3-sa5-curve-contracts-proposal-20260925.md`.
It does not complete SA3–SA5 or native animation adoption.

## Implemented

- `SceneCurve` owns one to four numeric components, keyed or constant, and reuses
  the existing Linear, STEP, CubicSpline, Hermite, TBC and B-spline samplers.
  Four components do not imply quaternion semantics. Sampling publishes a complete
  value atomically and preserves authored payloads, fallback values and tangents.
- `SceneAnimation` retains additive Euler rotation, typed property and individual
  morph-target collections. Curves have no clock or target; tracks own those
  declarations. Signed source times require a clip or controller clock when used
  by a document.
- Structural validation checks exact node/material/ordered-layer/target identities,
  numeric widths and competing drivers. Visibility requires binary STEP values.
  Euler declarations require explicit local TRS; vector and individual morph
  drivers cannot overlap on one node. No Gamebryo Base target is inferred or removed.
- Scene composition rebases node and material domains independently, retains layer
  occurrence ordinals and shares immutable curve payloads. Track rows participate
  in the existing aggregate admission limit. Structured dumps retain all new fields.
- Direct pose sampling and normal layer mixing support independent Euler axes and
  individual morph targets. Per-target participation also handles whole-vector
  channels from other clips; untouched targets retain authored mesh/instance
  defaults. The two double-precision participation banks are allocated and budgeted
  only when individual target tracks exist. Existing legacy budgets remain unchanged.
- Euler tracks participate in matrix/component conflict detection, transform-basis
  mixing and the existing animated-billboard ancestry restriction. They reuse the
  published matrices, morph weights and deformed positions consumed by inspection.
- Typed material factors, ordered texture-layer transforms and node visibility now
  publish through the existing atomic pose banks. Direct and layered sampling keep
  controller clocks, independent property weights and authored rest values. Unknown
  ambient rest remains unknown while its residual is positive. Original UV coordinate
  overrides and repeated source-layer occurrences remain distinct. Conditional fixed
  buffers are admitted before allocation; canceled sampling retains the prior pose.
- Core presentation combines sampled node visibility with ancestor visibility.
  Normal mixing averages binary values against visible rest, with an inclusive 0.5
  threshold. This is Shared's normal mixer policy, not engine sequence arbitration.
- The planned GLB writer now lowers supported individual scalar morph tracks;
  numeric spline runtime **02be711** generalizes analytic lowering to widths one
  through four without quaternion semantics. Scalar morph B-splines of degrees
  zero through three support Float32 and compact signed Int16 controls, including
  negative multipliers. Signed source domains survive until clock lowering.
  Spline conversion and clocks share a continuous `5e-7` absolute weight allowance;
  packing retains its separate `5e-7` allowance and existing admission limits.
  See [independent target export](scene-morph-target-export.md) for supported curves,
  bounded packing and remaining refusals. Admitted source-projected color/alpha,
  emission, specular and source-layer UV transforms now use required GLB pointers; see [material export](scene-material-property-export.md).
  [Euler XYZ export](scene-euler-export.md) now preserves independently keyed axes and
  windings through bounded quaternion channels. Blender lowers material factors, source-layer UV transforms and inherited node visibility as native node-tree and object actions, checked in headless Blender 5.1 against `ScenePoseEvaluator` (`BlendPropertyAnimationIntegrationTests`); Blender converts Gamebryo Squad rotations to certified LINEAR quaternion keys under the Core Squad certificate, the Xbox 360 estimate policy at its unit-normalization center with the hardware-estimate term ([Gamebryo Squad](scene-gamebryo-squad.md#blender-lowering)). [Native property rendering](native-animated-properties.md) now
  consumes admitted color, alpha, emission, specular, layer UV and visibility poses.
  Ambient, unsupported lighting profiles and unresolved source programs still refuse;
  numeric pose support does not establish complete material or game fidelity.

## Next implementation

Finish remaining native source-material behavior and visual fidelity. Preserve unknown
ambient values, independent axis/target keys, source clocks and controller declarations. Euler XYZ means positive-radian rotations
composed as `qZ * qY * qX`.

Writers need explicit lowering and fidelity evidence, including the maintained
SharpGLTF cubic animation-pointer path for representable property curves.
[Gamebryo Squad](scene-gamebryo-squad.md) has PC Float32 source sampling and, since
Bethesda's SA6 change of 2026-09-26 on `bethesda/gamebryo-squad-certificate-v1`, a
GLB certificate for that policy, which moved to Core with the Blender Squad slice
(`bethesda/blender-gamebryo-squad-v1`) so Blender lowers PC Float32 Squad under the
same certificate; the Xbox 360 estimate policy converts under it at the unit-normalization center since `bethesda/gap-x360-squad-v1` ([Xbox 360 estimate policy](scene-gamebryo-squad.md#xbox-360-estimate-policy)). No application pin advanced during the initial contract/runtime checks. AWE now adopts `52aa148`
at **0dec9df**, including Euler, projected material/UV pointer and scalar export
and the admitted [native property subset](native-animated-properties.md). Bethesda is unchanged.

## Validation

Contract checkpoint **84c6486** passed Release Core/Media/Blender builds and
**162 Core**, **451 Models**, and **46 Blender** selected cases (no failures/skips).
Receipts under `TestOutput/archive-waveform-20260914`: `CurveTracksCoreBuild01`,
`CurveTracksCoreTests01`, `CurveTracksMediaBuild01`, `CurveTracksMediaTests01`,
`CurveTracksBlenderBuild01`, `CurveTracksBlenderTests01`. Build logs reported
44 Core, 79 Media and one Blender warning; Blender retained NU1900 vulnerability
lookup failure for nuget.org. These are incremental scoped builds, not complete
warning censuses. No new-curve source/test diagnostics were emitted.

Runtime checkpoint **23d1617** passes Release Core (44 existing warnings) and
Media (79 existing warnings), zero errors. **239 selected Core cases** and
**519 selected Media cases** pass with no failures/skips, including direct/layered
Euler and morph sampling, prior pose/publication/presentation behavior, existing
clock exports and coherent pose/normal samples. Receipts: `CurvePoseCoreBuild01`,
`CurvePoseCoreTests01`, `CurvePoseMediaBuild01`, `CurvePoseMediaTests01`.
The new runtime code/test files emitted no diagnostics. Existing original tests
were retained; the new contract-stage pose-refusal cases now assert actual
Euler/morph support while retaining property and writer refusals at that checkpoint.
Existing regression assertions are unchanged. This is not GUI, private-corpus,
clean recursive restore, publication or release-readiness evidence.

Property/Squad runtime **7b246d3** (implementation **c1995ac**, compile repair
**7b246d3**) passes these incremental Release checks, all at the default 4 GiB
admission threshold with isolated compilation and no restore:

| Receipt prefix | Build | Selected tests |
| --- | --- | --- |
| `PropertySquadCore` | `Build02`: 44 warnings, zero errors | `Tests01`: 390 passed |
| `PropertySquadMedia` | `Build01`: 79 warnings, zero errors | `Tests01`: 523 passed |
| `PropertySquadBlender` | `Build01`: one NU1900 warning, zero errors | `Tests01`: 176 passed |
| `PropertySquadNative` | `Build01`: two NU1900 warnings, zero errors | `Tests01`: 69 passed |
| `PropertySquadGallery` | `Build01`: seven warnings, zero errors | Compilation only |

Receipts are under `TestOutput/archive-waveform-20260914`; all 1,158 selected cases
passed with no failures or skips. The first Core build failed on an ambiguous
vector constructor and is retained as `PropertySquadCoreBuild01`; Build02 includes
the explicit `Vector3` repair. New property tests cover original source defaults,
layer occurrence identity, nested clocks, independent normal weights, unknown
ambient, visibility propagation and exact budget/cancellation publication. Squad
checks retain machine-code-derived numeric observations and unsupported-policy
and mixed-clip export guards. Earlier original regressions remain unchanged.

The Windows gallery build compiled the actual Direct3D12 preparation call sites.
It emitted two NU1900 occurrences and five existing gallery diagnostics; it was
not launched. NU1900 reports unavailable cached NuGet vulnerability data. These
receipts do not establish clean restore, GPU interaction, private-corpus fidelity,
application adoption, publishing or complete SA3–SA6 acceptance.

GLB scalar-target checkpoint **b680901** and AWE adoption **65c071d** are recorded
in [independent morph export](scene-morph-target-export.md). This supersedes the
initial scalar-writer refusal; the historical runtime receipts above remain tied
to their original source and test filters.

Numeric spline runtime **02be711** passes all **494 Models cases** in
`NumericSplineExportTests01`. At current checkpoint **0d3a9a5**,
`NumericSplineExportBuild02` passes Release Media with 101 warnings and zero errors;
`NumericSplineExportTests02` passes **23 focused new cases**. These cover generalized
numeric widths and serialized scalar spline playback, compact controls, independent
grids, clocks, metadata and precision refusals. The receipts use the same directory
above. AWE adoption has its separate consumer checks in the target-export record;
Blender lowering remains incomplete; the admitted native property subset and its
separate validation are recorded in [native properties](native-animated-properties.md).

Material-pointer runtime **e30f175**, verified at **ba8c92f**, passes Release Media
and **572 Models/SharpGLTF cases** (`MaterialPointersBuild03`, `MaterialPointersTests02`).
AWE **2e691c9 / ba8c92f** passes portable and Windows GUI Release plus 1,567 selected
cases; 132 explicit corpus cases remain excluded. These are ordinary color/alpha
and shared packing checks, not complete property/source/renderer fidelity. See
[material-pointer export](scene-material-property-export.md) for exact bounds and gaps.

Extended material runtime **bc54406**, verified at **cb02e3b**, passes Release
Media/Core/native builds and 618 Models/SharpGLTF, 21 Core and 92 native material
cases. AWE **f8a3f03 / cb02e3b** passes portable/Windows Release and 1,567 selected
cases; 132 explicit corpus cases remain excluded. Receipts use the
`ExtendedProperties` prefix. Source equations, independent timing, UV occurrence
identity, default-valued extension objects and actual serialized accessors are
covered. Ambient/visibility pointers, coupled conversions, Euler/Squad export,
Blender and game/GPU fidelity remain open; no milestone is declared complete.

Euler runtime **c2910b7**, repaired and verified at **52aa148**, passes Media Release
and **635 Models/SharpGLTF cases** (`EulerExportBuild02`, `EulerExportTests02`).
AWE **0dec9df / 52aa148** passes portable/Windows Release and **1,567 selected
cases** (132 explicit corpus cases excluded). The new source-indexed metadata,
negative source-time preparation, continuous winding certificate and runtime
premise are described in [Euler export](scene-euler-export.md). These results
supersede earlier Euler refusal statements for the admitted subset; Squad,
Blender and broader reader/platform/visual fidelity remain outstanding.
