# Neutral scene conversion

The shared `Core.Models` contracts snapshot normalized scene data before `Media.Models.SceneGltfBuilder` constructs an owned glTF graph. The existing `GltfExporter` still performs binary encoding, cancellation checks, stream ownership, and atomic file export. Core uses only BCL types. SharpGLTF remains a Media dependency.

The [direct pose evaluator](scene-pose.md) consumes the same owned document without GLB serialization. It samples exact indexed transforms and complete morph/linear-skin positions into caller-owned workspaces; application animation policy and native rendering remain separate.

## Preserved data

`SceneMaterial.EmissiveStrength` is a finite nonnegative scalar, defaulting to one,
applied after the bounded linear `EmissiveFactor` and decoded emissive texture.
Zero and HDR values are retained without folding them into RGB or clamping them.
GLB import/export uses
[`KHR_materials_emissive_strength`](https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_materials_emissive_strength);
default-one output omits the extension. Unlit materials cannot carry the extension.
Additive interchange and native-presentation copies preserve the scalar. Native
material admission rejects nondefault strengths until renderer support and parity
are implemented; a portable material contract does not imply rendering support.

Scenes, nodes, meshes, images, samplers, materials, and animation targets use explicit indices. Names are labels and may repeat. The builder retains child-before-parent node order, hierarchy, local matrices, shared mesh instances, coincident vertices, exact triangle indices, and original encoded PNG bytes. Separate image and sampler identities allow one image to be sampled differently by two materials. Colors explicitly select normalized byte, normalized unsigned short, or floating-point components. Scoped JSON metadata is copied independently of the source.

Morph tracks identify an exact node and carry complete key-major weight vectors, including more than eight targets. Each mesh instance can have its own times. Linear, previous-key step, and cubic spline interpolation are explicit. Cubic keys retain incoming derivative, value, and outgoing derivative in that order. Constructors own their input buffers; exporters cannot mutate parser arrays. The builder does not infer frame rates or join animation by mesh names.

Validation rejects cycles (including unreachable components), multiple parents, invalid indices, inconsistent target domains, invalid materials, non-finite values, incomplete triangles, and malformed key timing. Normals must already be unit length within a 0.0001 squared-length tolerance. Index component width depends on the actual maximum referenced index; the all-ones primitive-restart value is reserved, so index 65,535 uses unsigned int. Cancellation is observed during large validation and conversion loops.

## Skin and animation contract increment

The scene-fidelity increment adds contracts and encoding paths; it has no application adapter or renderer adoption yet. `SceneSkin` owns an ordered palette of exact node indices, parallel authored inverse-bind matrices, an optional skeleton root, and scoped metadata. `SceneNode.SkinIndex` binds each mesh instance to its own palette. `SceneSkinInfluences` owns complete vertex-major joint indices and weights with an explicit stride. Validation checks palette identity, common ancestry, scene membership, every primitive's influence domain, and nonnegative per-vertex weights summing to one within 0.0001. It does not prune or normalize source values. The writer emits successive `JOINTS_n`/`WEIGHTS_n` VEC4 sets and pads only absent trailing slots with zero weight; joint-palette indices above 65,535 are explicitly unsupported by this glTF encoding.

`SceneTrs` retains authored translation, unit quaternion, and scale, including zero and negative scale. Its row-vector composition is scale times rotation times translation. `SceneTransformTrack` targets one exact node/component; standard transform channels require an explicitly authored `LocalTrs` base or linear-slot components (`LocalLinearTrs`) whose slot is the stored matrix, so a matrix-only node is never implicitly decomposed. `SceneLinearTrs` keeps a source's stored translation, 3x3 rotation slot and scale exactly as stored, for any finite slot, including a non-orthonormal, reflected, sheared or singular one; the node's `LocalTransform` composes them element by element, so its rest is the stored matrix bit for bit. Channels replace components the way Gamebryo's transform controller writes them: a driven quaternion or Euler rotation replaces the whole slot, so that clip composes `SceneTrs(translation, rotation, scale)`; a driven translation or scale replaces only its own component; and every undriven component keeps its stored value, so a translation-only or scale-only clip keeps the stored slot, non-orthonormal included. Translation, rotation, scale, and morph channels retain complete linear, step, or cubic keys. Rotation derivative vectors are preserved without normalization; a runtime must normalize the quaternion produced by cubic evaluation. An optional authored clip duration is retained separately as standard animation extras `multitoolDurationSeconds`, rather than changing key times.

`SceneMatrixTrack` owns one finite affine local matrix per strictly increasing source time. Shear and singular scale remain representable. `SceneMatrixCurve` implements four explicit policies: preceding-key hold; the first key strictly after the sample time; component-wise linear interpolation clamped at both ends; and linear interpolation with only the final pair extrapolated beyond the last key. Repeated native knots require an explicit adapter policy before construction; this increment does not silently deduplicate them. A clip cannot simultaneously drive full matrix and TRS components on the same node.

## Export representation and validation boundary

The standard glTF node matrix must be decomposable to TRS; shear requires another representation. A skin-bearing node can still carry a local transform. That transform is excluded from the skin-deformed mesh calculation, but remains part of the node hierarchy for children and descendant joints. Preserving it therefore must not be replaced with identity or folded into authored inverse binds merely to satisfy a library setter. See the [glTF transform and skin rules](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#transformations).

SharpGLTF 1.0.6 imposes stricter mutation guards: setting `Node.Skin` rejects any existing local transform, and setting a local transform rejects an existing skin. The builder uses its public schema reader to seed the small, internally generated node/skin hierarchy in exact source order, then attaches actual mesh objects and fills the existing palettes with the public `(Node, Matrix4x4)` `BindJoints` overload. This overload preserves supplied inverse binds without computing joint world matrices. No private reflection, node renumbering, or second complete GLB round trip is used. [Pinned node implementation](https://github.com/vpenades/SharpGLTF/blob/5153478a209ca2e276d8092f7166ff9d7ae4974f/src/SharpGLTF.Core/Schema2/gltf.Node.cs), [pinned skin implementation](https://github.com/vpenades/SharpGLTF/blob/5153478a209ca2e276d8092f7166ff9d7ae4974f/src/SharpGLTF.Core/Schema2/gltf.Skin.cs).

Only that incomplete, trusted hierarchy uses `ReadContext.Validation = Skip` when skins are present. Core has already validated its source relationships; no external resources are admitted by the hierarchy reader. `Build` returns the assembled graph without claiming completed SharpGLTF validation. The existing `GltfExporter.Write` subsequently calls `WriteGLB` with the pinned default `WriteSettings.Validation = Strict`. Read settings are not inherited by the independent write context. [Pinned write settings and public encoding path](https://github.com/vpenades/SharpGLTF/blob/5153478a209ca2e276d8092f7166ff9d7ae4974f/src/SharpGLTF.Core/Schema2/Serialization.WriteSettings.cs).

For a matrix-only static node, the writer tests the pinned `MatrixCheck.LocalTransform` boundary without writing a decomposed approximation. This check requires finite, nonzero, invertible, decomposable affine matrices. A failure is a pinned representation limit, not proof that every such matrix is forbidden by glTF: an explicitly authored zero TRS scale is valid. `Interchange` rejects unsupported local matrices and all full-matrix animation. `Viewer` preserves them through the two reserved root-extras protocols below. [Pinned matrix classification](https://github.com/vpenades/SharpGLTF/blob/5153478a209ca2e276d8092f7166ff9d7ae4974f/src/SharpGLTF.Core/Transforms/Matrix4x4Factory.cs).

| Root extras key | Version 1 shape and meaning |
| --- | --- |
| `multitoolNodeMatrices` | `{ "version": 1, "nodes": [{ "node": 7, "matrix": [16 authored components] }] }`. `node` is the exact logical node index. The standard node carries no replacement transform; the matrix is its preserved local rest transform. |
| `multitoolMatrixAnimations` | `{ "version": 1, "clips": [{ "clip": 2, "name": "label", "duration": 5, "animation": 1, "tracks": [{ "node": 7, "input": 4, "output": 5, "interpolation": "STEP_NEXT" }] }] }`. `clip` is the exact source clip index. Optional `animation` identifies the standard animation containing that clip's portable channels; a matrix-only clip omits it and creates no invalid empty standard animation. Optional clip `extras` retains source metadata. |

Each matrix-animation `input` references a FLOAT SCALAR accessor containing source seconds; `output` references a FLOAT MAT4 accessor with one complete local matrix per key. Components are written in `Matrix4x4` field order, M11 through M44, matching glTF's column-major representation of the equivalent column-vector transform. Binary values use little-endian single precision. Interpolation identifiers are `STEP_PREVIOUS`, `STEP_NEXT`, `LINEAR_CLAMPED`, `LINEAR_EXTRAPOLATED_END`, and `GRANNY2_QUADRATIC`; clip duration is authored when supplied, otherwise the latest time across all channels in that clip. Reserved-key collisions fail rather than overwrite source metadata.

`GRANNY2_QUADRATIC` additionally requires a finite nonnegative per-track `curveDuration` in seconds. Zero uses the final source knot. This source duration determines the terminal virtual knot even without control-index cycling; it is independent of the owning clip's playback duration. Knots remain finite and nondecreasing, including negative and repeated values. Controls are retained without linear resampling, and overflow fails explicitly. Other policies reject `curveDuration`, retaining their original four-field declarations. The version remains 1; readers that do not know the policy must reject it. The adapted coefficient calculation retains its [MIT notice](../src/Slfx77.Multitool.Core/Models/NOTICE.md).

These are application protocols stored in `extras`, not registered glTF extensions enforced by `extensionsRequired`. A future compatible viewer must detect them, restore the exact local rest matrix before hierarchy and skin evaluation, apply the selected full-matrix curve as a local-transform replacement, and restore rest state when switching away from a clip that drives that node. It must use source clip/node indices rather than names, retain independent portable channels and authored durations, and reject unsupported protocol versions or policies. A generic viewer may ignore these extras and display an incomplete pose. No generic-viewer fidelity or completed shared playback implementation is claimed.

A linear-slot node that no driven transform channel, Euler channel or transform basis targets is written as its exact `LocalTransform`, through the matrix-only path above. A glTF node that a channel targets may carry only translation, rotation and scale, never `matrix`, so `SceneGltfBuilder` refuses a linear-slot node that a driven transform channel, an Euler channel or a transform basis targets (`ModelGltfAnimationMetadata` performs the check) instead of writing its matrix beside those channels. A writer that writes such a target as translation, rotation and scale writes `SceneLinearRestFidelity.WrittenComponents`: the stored translation and scale with the slot's proper polar rotation; a reflected slot writes the proper factor of the negated slot with every scale component negated, and a singular slot a proper completion. The document itself never changes. A clip that replaces the slot is exact for the node only when the writer composes each sampled rotation with the source's own scale: the sampled scale where the clip drives scale, else the stored scale. A reflected slot's written scale is negated, so a writer that detects one (the written scale differs from `LocalLinearTrs.Scale`) keys the stored scale in each slot-replacing clip that leaves scale undriven and negates the scale it composes with the written rotation, sampled scale keys included; otherwise those poses are point-mirrored. With that, the approximation is confined to rest, to clips that leave the node untouched and to clips that keep the slot.

`SceneLinearRestFidelity` measures that approximation, and `CreateRows` gives every such writer the same rows; a document without targets gets none. Each target node gets a `transform/linear-rest` row bounding the direction change of any local vector or normal under the node: `transform.linear-rest-polar` is Approximated within 0.1 degrees (`MaximumAngleDegrees`) and Degraded above it, and `transform.linear-rest-unbounded` is Degraded when a zero singular value leaves no bound. One `transform/linear-rest-positions` row compares the exact and written rest positions of every scene-reachable node origin and of every vertex of a scene-reachable mesh instance, rigid or skinned, at its default morph weights: `transform.linear-rest-positions-measured` is Approximated when the largest displacement is at most 2^-11 of the rest extent (`MaximumExtentRatio`, following the skin-displacement budget's precedent), `transform.linear-rest-positions-exceeded` is Degraded above it, and `transform.linear-rest-positions-unmeasured` is Degraded, stating why, for Granny 2 frames, rigid palette bindings, non-standard world composition, absolute morph targets, an exceeded measurement bound or rest world arithmetic that is not finite. A Degraded row is written and reported; it never refuses the writer. A writer that has not adopted these rows keeps refusing an animated linear-slot node with its existing message.

## Current fidelity limits and test boundary

SharpGLTF 1.0.6's convenience cubic sampler omits the interval-duration multiplier on derivative tangents. The exported cubic buffers are correct and remain unchanged: regression tests read back the complete triples from actual GLB output, then evaluate the Khronos Hermite equation independently using unequal tangents and a two-second interval. They check translation, normalized quaternion geometry, and all twelve morph weights, including target eleven. Future runtime adoption must use a correct evaluator; it cannot treat the pinned convenience sampler as a fidelity oracle or compensate by corrupting exported derivatives. [Pinned cubic sampler](https://github.com/vpenades/SharpGLTF/blob/v1.0.6/src/SharpGLTF.Core/Animations/CurveSamplers.Cubic.cs), [glTF cubic equation](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#appendix-c-interpolation).

The source-built dependency in [third_party/SharpGLTF](../third_party/SharpGLTF/NOTICE.md) corrects the pinned validator's first-eight-influence limit. Two explicitly patched upstream files validate every paired `JOINTS_n`/`WEIGHTS_n` set and sum all raw weights. The original two ten-influence regression cases now pass without changing their expected data, truncating weights, or disabling strict export validation. The patch retains official Toolkit/Runtime 1.0.6 compatibility and identifies its own file/informational version; imported code and the correction retain MIT terms. Source-project delivery is verified separately from application adoption. Media packaging explicitly fails until delivery of the patched dependency is implemented. See the [patch boundary and limitations](../third_party/SharpGLTF/PATCHES.md); sparse overlays, repair mode and richer Toolkit runtime behavior are outside this correction.

Core also preserves finite affine singular inverse-bind matrices, while the pinned `BindJoints` guard requires invertibility. The static-node matrix protocol does not cover inverse binds. Supporting these native cases requires an explicit additional export/renderer policy; this increment must not substitute identity binds or claim them supported.

The combined Windows v7 checkpoint passes 159 Core cases with one existing Windows symlink privilege skip, and all 77 Media cases. Normal builds report zero errors; 17 warnings belong to unchanged imported upstream files. Public locked restores resolve the patched dependency as a project. The initial v6 restore rejection exposed a stale Core test lock, which is retained as failed evidence; Core tests, WinUI and ControlGallery now record the corrected project dependency.

Independent Khronos validation of actual four-, eight- and ten-influence GLBs reports zero errors for every fixture. Each retains one intentional skinned-node transform warning and two informational messages. Independent binary readback checks every influence, palette and inverse bind, six weighted world positions, and the child transform beneath the transformed skin instance. Four- and eight-influence output bytes remain identical to the earlier v5 files. The conformance receipt is `TestOutput/pending-scene-fidelity/conformance/khronos-v7/receipt.json`; `scene-windows-v7.json` binds the exact build/test inputs, source/PDB checks and control-gallery build/publish. This validates serialized fidelity and conformance, with no new application pin or native renderer/playback acceptance.

Linux's isolated source snapshot passes all 160 Core and 77 Media cases with no skips. Its published portable consumer generates four-, eight- and ten-influence files byte-identical to the separately Khronos-validated Windows outputs. All captured inputs remain unchanged during the run, with public-only locked source-project restores and all six dependency notices copied exactly. `TestOutput/pending-scene-fidelity/linux-v1/acceptance.json` records the snapshot and output hashes. This is actual Linux execution; it does not imply macOS validation or native Windows rendering.

The scene source review covers 36 Core, 34 Media and 41 test callables in `reviews/scene-fidelity-{core,media,tests}.json`. Each record binds its exact declaration hash and states input variables, time, auxiliary space, assumptions and external costs. The accompanying `docs/reviews-scene-*.md` files define scope and invalidation. The current v9 inventory evaluates four authored projects plus the explicitly selected SharpGLTF wrapper for source-based type binding. After the shared selection increment it has 452 authored callables, zero XML/partial audit findings, and graphs with 1,292 nodes and 5,004 static edges. The same eight unresolved static edges remain explicit. Imported project/source/key hashes are verified separately and contribute no authored bodies. `TestOutput/pending-browser-selection/main-qualification-v9.json` verifies all 420 prior method records unchanged and current review coverage for all 143 callables in the 29 files covered by the scene and [selection reviews](reviews-browser-selection.md). Earlier v3 reports retain their missing-reference limitation and do not establish current type binding. Runtime metadata, reflection/dynamic targets and case-distinct Linux Compile paths retain the analyzer limitations documented for this boundary. These scoped reviews do not complete the remaining repository review queue. Imported SharpGLTF provenance and its narrowly changed validator are accounted for separately; the 17 preserved upstream warnings remain visible rather than being suppressed globally.

The source-identity correction resolves all six prior signed-project/package call
defects, including the actual Toolkit `SceneBuilder.ToGltf2` call. The separate
language correction removes 44 `nameof`/`notnull` false positives while preserving
every other edge and all 420 authored declarations. All 111 reviewed callables
still match their declaration and file hashes. The remaining eight unresolved
edges are two omitted JSON source-generator edges and six explicit runtime
reflection targets; complete semantic resolution is not claimed. The corrected
DevTools source passes 77 focused tests with a normal build and no warnings/errors.
Evidence is `TestOutput/pending-semantic-identity/scene-qualification-v7.json`,
`TestOutput/pending-semantic-language/acceptance-v2.json` and
`TestOutput/pending-semantic-language/scene-qualification-v8.json`; current graphs
are in `TestOutput/pending-scene-fidelity/reviews-v9-selection-merged/graphs`.

## Application adapters

AWT's ASE adapter runs after its existing coordinate conversion, welding, texture resolution, and morph construction. It copies complete position-delta targets and records every source pose time in mesh metadata. Coincident times retain the native writer's last-authored-pose rule; only one glTF key is emitted for that time, while every original target and source time remains present. Each mesh receives its own source times before document-wide timing is considered. File parsing carries an absolute file URI as provenance; text parsing retains a supplied basename separately and does not invent a unique identity from it. The GUI and CLI use the same existing exporter entry point.

NMT's ordinary DDM adapter runs after native material, vertex, and PNG preparation. It preserves distinct same-name raw/additive images, unsigned-short vertex color precision, and every DDM blend record in scoped metadata. Normal smoothing remains application policy on the owned output graph. Its votes follow the native writer's complete-vertex equivalence and material groups, so retaining independent triangle corners does not change lighting weights. Authored-normal preservation bypasses smoothing. Triangles with exactly coincident corners explicitly retain the native writer: SharpGLTF 1.0.6 rejects them before collecting smoothing vertices, so they cannot enter the pilot's normal-vote domain. This boundary is pinned to the package's [source commit](https://github.com/vpenades/SharpGLTF/blob/5153478a209ca2e276d8092f7166ff9d7ae4974f/src/SharpGLTF.Toolkit/Geometry/PrimitiveBuilder.cs#L727). The shared indexed-scene contract itself still preserves coincident vertices and indices. Placed DDM composition continues through its specialized path.

Adapters state a concrete unsupported reason when a source requires a capability outside this increment. Existing complete native writers remain responsible for those source families. Corruption in an otherwise eligible neutral scene raises an error rather than silently falling back.

## Remaining conversion work

The new shared contracts do not complete normalized model migration. NMT per-primitive skeleton domains and AWT per-node skins still require actual adapter adoption, resolution of the export limits above, and native pose equivalence. Shared standard TRS/cubic data and the explicit matrix protocols need renderer adoption; repeated native knots and singular binds need declared adapter/encoding policies. NMT PSP/PSX rendering metadata and capability dispatch remain outstanding, as do cameras, visibility, additive/native effects, and additional image formats. Bethesda adaptation is now measured rather than listed. **NIF** and **Shadowkey** have neutral adapters; **SpeedTree** routes through the NIF adapter as composition rather than gaining one of its own, and carries **0 of 10** retail trees today because every one of them declines on maps beyond diffuse - the binding constraint **was** multi-map material support in shared `Core/Models`, not the vegetation semantics that route was written for. **That shared constraint is now removed** (see below); the trees still decline until BethesdaMultitool's material census populates the new bindings. **Oblivion PSP cannot have an adapter**: its entire format layer is 557 lines with no mesh, vertex, triangle or geometry type, so M2.1's real adapter count is **two, not four**. Granny appears in neither authoritative ledger and remains an open owner question. Wiring `NifNeutralSceneAdapter` into `GlbWriter.BuildGltfScene` still needs a stronger per-vertex corpus gate and a Khronos receipt.

The native fallback is a compatibility boundary during migration. It is not evidence that the remaining shared conversion requirements are complete.

## Historical neutral-pilot acceptance evidence

Local immutable version `0.1.0-preview.20260909.10` is the acceptance candidate. Version `.8` remains immutable historical output and is not an accepted adoption version because it encoded index 65,535 using the reserved unsigned-short value. The boundary regression tests cover both 65,534 and 65,535. Version `.9` is also historical: real portable CLI execution exposed reflection-disabled JSON serialization that the initial test host did not exercise. `SceneJson` now uses source-generated primitive metadata, and the shared Media suite and package consumer explicitly disable reflection-based JSON defaults.

- Windows shared Media suite: 35 passed, no skips, with reflection-based JSON defaults disabled. `TestOutput/pending-neutral/shared-tests-v10-final.log`.
- All four `.10` packages built without warnings or errors. Package hashes and exact source inventory: `TestOutput/pending-neutral/package-source-v10.json`.
- AWT portable build: no warnings or errors; focused tests: 62 passed, no skips after portable ASE discovery corrections. The ASE corpus gate covers 254 files, 171 animated scenes, and 73,447 triangles. It verifies every source primitive and morph target, source timing metadata, and native key/midpoint playback. Zero-deformation targets omitted by the native writer remain present in the neutral document. Final logs: `TestOutput/pending-neutral/awt-ase-portability/{build,tests}.log`. Seven synthetic discovery cases cover mixed-case suffixes, per-directory companion resolution, exact admitted path identity, and deterministic case-collision rejection.
- Actual reflection-disabled AWT CLI: synthetic animated ASE exports with an absolute file URI, one triangle, and one morph target. Khronos validator 2.0.0-dev.3.10 reports zero errors and warnings; its single untextured UV info is expected. `TestOutput/pending-neutral/ase-validator-v10.json`.
- NMT portable build: 521 existing analyzer warnings, no errors, and no warnings in the new adapter/tests. Focused DDM, normal, singular-bind, topology, and skinning regressions plus the explicit ZIP backend domain: 103 passed, no skips. This includes five real ordinary-DDM same-document native-normal comparisons, repeated-corner/material-group cases with and without authored-normal preservation, and all three coincident-corner fallback cases. Final logs: `TestOutput/pending-neutral/nmt-zip-opt-in-{build,tests}.log`. ZIP scanning is an explicit mesh/map opt-in to the existing STORE/DEFLATE reader; default legacy enumeration and CUT/DDX/BON admission remain unchanged. Eleven cases cover payload/companion reads, default exclusion, malformed ZIPs, unsupported methods/descriptors, and native archive domain boundaries.
- Both actual Windows portable CLIs pass independently authored DDM/ASE fixtures with exact geometry, normals, indices, color encoding, DDM draw ordering, ASE morph deltas/key weights, and absolute source identity. Both output GLBs have zero Khronos errors or warnings. Receipts: `TestOutput/pending-neutral/windows-portable-smoke-v10-native-policy.json` and `windows-validator-v10-native-policy.log`.
- AWT native Windows preview: the real `3Darrow.ASE` cursor renders 28 triangles, one texture, and three frames. Pause/resume succeeds and the viewport visibly changes after resuming. The native navigation/preview run passed 42 checks: `TestOutput/pending-navigation/awt/native-corpus-v10-responsive-6/receipt.json`.
- Five actual NMT ordinary-DDM CLI exports retain 4,585 triangles and pass Khronos with zero errors or warnings. Positions, indices, UVs, colors, scenes, materials, and image bytes remain unchanged from the initial neutral pilot. The corrected native smoothing policy updates 6,571 retained normal values; the same-document regression gate establishes native equivalence. `TestOutput/pending-neutral/windows-ddm-frontend-summary-v10-native-policy.json`.
- NMT native folder and ZIP preview checks render the real textured `bboombox.DDM` with 649 triangles. The ZIP receipt is `TestOutput/pending-neutral/native-nmt-v10-native-policy/ordinary-archive-final-qualified-retry.png.capture.json`; it verifies five owned window points and hashes the managed payload and maintained helper. The archive row uses `ordinary.zip::bboombox.DDM`. This payload still displays duplicate source controls; the final presentation correction has its own GUI gate.
- Linux immutable application snapshot `acceptance-20260909-neutral-scenes-v10-portable-fixes` passes shared Media 35/35, AWT 62/62 and NMT 103/103 with no skips. AWT builds without warnings; NMT retains 521 baseline warnings and has no findings in the bounded scene/ZIP files. Both full-matrix locked restores and self-contained Linux publishes succeed. Both published CLI semantic pilots and five real textured DDM exports pass Khronos with zero errors or warnings. The five real outputs are byte-identical to accepted Windows exports, and all 15 captured locks remain unchanged after publishing. Receipt: `TestOutput/pending-neutral/linux-published-final-v10/acceptance.json`.
- The first full native-policy Linux run failed eight ASE discovery cases; that immutable input remains historical evidence. The corrected application snapshot later failed only its final standalone validation consumer compilation: missing BCL imports and obsolete buffer access in the harness. It is not marked wholly successful. Corrected consumer snapshot `acceptance-20260909-neutral-consumer-v10-standalone` restores exact Core/Media `.10` packages into a fresh cache, builds without warnings/errors, and passes all 14 public API checks with reflection-based JSON disabled. It has no project references and its committed lock is unchanged. Receipt: `TestOutput/linux-acceptance/acceptance-20260909-neutral-consumer-v10-standalone/neutral-consumer-result.json`.

The shared tests parse actual encoded GLB output and verify transforms, coincident vertices, index order, image hashes, color encoding, sampler identity, metadata, target arrays, authored times, and interpolated poses. The AWT corpus gate compares every available ASE scene against source values and its native exporter; native skin and matrix regression suites remain part of acceptance. CLI checks use independently authored DDM and animated ASE fixtures and parse binary accessors independently of SharpGLTF. Khronos validation is a separate syntax/conformance gate and does not replace semantic checks.

The original Windows pilot-helper attempt put synthetic DDM draw ordering at the native blend-mode offset. Production decoding was correct. The final helper uses offset 284 and retains the original failed attempt; Linux snapshot `acceptance-20260909-neutral-scenes-v10-final` changes only this helper from its preceding frozen snapshot. Immutable package bytes and production sources were unchanged by that fixture correction. The later immutable snapshot `acceptance-20260909-neutral-scenes-v10-native-policy` captures the NMT normal-policy fix and its regression tests, with the same `.10` package bytes. Its preparation verified every captured source and package hash; runtime acceptance stopped at the explicit ASE discovery failures described above. The `portable-fixes` label validates corrected AWT discovery and NMT ZIP opt-in without rewriting that failed input. Its archive SHA-256 is `455f902fe8ede76f0bc1a67194c6d5318a3ddb4acd8ecf86cc38376f05cd02a7`; corrected standalone consumer archive SHA-256 is `1cd7c61188f108880cd8c08c1f8bd250e31a7b0e8f4f8bb3b77354d92f03a6ef`. Subsequent NMT empty-state source-button removal affects seven Windows XAML files only and has an independent GUI gate. All 97 shared package-production hashes still match immutable `.10`; explicit later validation-script and XAML deltas are recorded in `TestOutput/pending-neutral/frozen-source-delta-v10-portable-fixes.json`.

No public NuGet publication, stable release, or macOS validation has been performed for this increment. Source ownership remains unchanged: new shared contracts are original 0BSD code; application adapters retain their repository licenses and SharpGLTF retains MIT terms.

## Historical neutral-pilot complexity review scope

`reviews/neutral-scenes.json` contains 49 individually derived, source-hash-bound reviews for every authored callable in Core `Models/` and `SceneGltfBuilder`. Constructors, the explicit image-length getter, and positional records are included. The serializer-context partial class is source-generator infrastructure and has no authored method bodies. Current full shared inventory contains 373 authored callables and zero XML/partial audit findings; this ledger does not claim that all 373 are reviewed. A separate `reviews/neutral-scene-tests.json` ledger covers the 16 current authored scene-test callables. These 65 reviews cover the new scene production/tests. Separate `reviews/exporter-tests.json` and `reviews/neutral-consumer.json` cover 19 existing exporter-test callables and the two final standalone-consumer methods respectively. Both scoped DevTools checks pass against exact current source identities, including the refreshed consumer declaration hash. Application adapters remain in their separate review queue; these scoped ledgers do not claim complete repository coverage.

The bounds distinguish collection enumeration, metadata/geometry sizes, hash-collision cases, retained output buffers, and imported SharpGLTF costs. Registration and accessor validation inside SharpGLTF are explicit additional costs, not assumed constant. Graph validation is iterative; image signature validation examines only eight bytes. The builder stores each mesh definition once even when several nodes instance it. This is source inspection rather than a measured performance guarantee. The exact binding receipt and successful scoped check are `TestOutput/pending-neutral/neutral-review-receipt.json` and `neutral-review-check.log`.

## Model export memory gate: callable cost and lifetime review

Source review, 2026-11-16, at Shared `c1853e94f7637a4bdbab8ca55ae24976875e3550`.
This covers every authored constructor, method and accessor in the eight files
below, including internal run state and the writer evidence carrier. It does not
extend the historical neutral-pilot census or review readers, writers, OS observers
or external-process watchdog implementations. All eight working files matched
these committed bytes exactly; SHA-256 values identify Git blob contents.

| File (under `src/Slfx77.Multitool.Core/`) | SHA-256 |
|---|---|
| `Models/Export/ModelMemoryGate.cs` | `e5c846fe48c4732182e1750c50cef42f9750c0ce3361118fe3c68e951bba0c04` |
| `Models/Export/ModelMemoryRunState.cs` | `a666ae779cfc83930f41492743a4364937165cb2885fa4accfcb8d98e6aadfbf` |
| `Models/Export/ModelMemoryEstimate.cs` | `1816b16c6688a9b4261499b108ece6aff75a8b65bd3c8ed12dec6119680fbc48` |
| `Models/Export/ModelMemorySample.cs` | `1cb08e98008d1dbc4f47f9b279824b5e74f8d3291e11bbefeadf3792081a248b` |
| `Models/Export/ModelMemoryUsage.cs` | `9812388105d36210d644a650de29ab2543d9889bc6e4981d664eccc5186167dc` |
| `Models/Export/ModelMemoryRunResult.cs` | `0af721befae854a089b31df4981b1631185e392b43a702e9c778d64f1d94fb52` |
| `Models/Export/ModelWriterMemoryUsage.cs` | `ab127e68eede53ef180f3c1193301502fb58c2fd210cef8763d0a9e9ec6f4c43` |
| `Concurrency/SystemMemoryCapacity.cs` | `eb111fb9771bbdac33b8424ae30148dcba2da47d48eb3c364abf69d9b18694b0` |

Let A be admission observations, M monitor observations, E supplied estimate-text
length and B item-token cancellation registrations. Bounds below describe local
managed work; clock/timer operations, thread-pool scheduling, allocation/GC,
exception construction, the observer, action and cancellation callbacks add their
own costs. No callback duration or retained result/exception graph is bounded by
this component.

| Authored callable group | Time and auxiliary/retained space |
|---|---|
| `ModelMemoryGate` constructor; `RunAsync` | O(1) validation/reference retention and one worker dispatch. Runs have independent state; the shared observer/clock must support concurrent callers if the caller permits concurrent runs. |
| `RunWorkerAsync` | O(A) local admission work plus action and monitor work, observation costs and timer waits. O(1) gate state/active task and timer references, plus B runtime cancellation registrations and opaque action/result/failure state. Total task/timer allocation grows with A + M; observation history is not retained. |
| `MonitorAsync` | O(M) local work, one serialized observer call at a time, plus one five-second delay per ordinary cycle. The immediate sample gates action entry. Cancellation stops polling and drains item callbacks; it is cooperative, not a process kill or allocation limit. |
| `Capture`; `ModelMemoryRunState.Observe` | One external observation, then O(1) null/policy validation and extrema updates. Policy IDs have fixed length. A changed policy is rejected before replacing accepted evidence; only latest/admission tuples and independent extrema remain. |
| `CancelItemAsync`; `RunWorkerAsync` cancellation-forwarding callback/finally | O(B) runtime registration dispatch/drain plus callback work, not O(1) elapsed time. Forwarding marks the item token immediately; its callback task and registration are joined before the item CTS is disposed. |
| `Combine`; `IsFatal` | O(1) local selection/type checks; combining two failures retains two references without flattening their graphs. Exception allocation/stack capture remains external cost. |
| `ModelMemoryRunState.Snapshot`/state accessors; `ModelMemoryRunResult<T>` constructor/accessors | O(1) local work and fixed-size evidence containers. Results, estimates, capacity tuples and exceptions are retained by reference, not copied or disposed. |
| `ModelMemoryEstimate` constructor/accessors | O(E) worst-case whitespace validation, checked constant-count arithmetic, O(1) new container space. Accepted evidence is at most 4096 characters; rejected all-whitespace input can be longer because whitespace validation precedes the length check. No copy of the supplied string is made. |
| Both `ModelMemorySample` constructors/accessors | O(1) counter validation and field access; the physical-only overload creates one capacity tuple. |
| Both `ModelMemoryUsage` constructors and all getters/init accessor | O(1) count/duration validation and fixed-field retention; derived policy/requirement getters make constant-count capacity checks. Null remains unknown, not zero. |
| `ModelWriterMemoryUsage` constructor, getters and both validated init accessors | O(1) checks/field retention; optional requirements must be positive and optional measurements nonnegative. Derived getters prefer the latest tuple, then admission. No writer process or memory owner is acquired. |
| Both `SystemMemoryCapacity` constructors, getters, `MeetsRequirement`, `GetRequiredPhysicalBytes` | O(1) validation/arithmetic and fixed-size state. No OS query, memory reservation or settings mutation. Validated subtraction cannot overflow. Compiler-generated record members are outside the authored-callable scope. |

Admission nominally observes initially and after twelve five-second waits. The source
has no explicit attempt cap: actual observation count follows clock/timer scheduling
and the remaining-subinterval delay. It tests capacity before the elapsed-time
cutoff, so a qualifying last observation can admit even if that observation returns
after 60 seconds. Blocking observers, timer/scheduler delays and callback drains
are not bounded by that polling policy. Execution has no gate deadline; polling
can miss transient peaks between samples. Multiple runs neither reserve memory
nor serialize one another; batch serialization and stopping after pressure belong
to callers. R concurrent runs retain O(R) gate bookkeeping plus their own work.

Admission and monitor observation phases do not overlap within a run. After action
completion, the gate stops and joins the monitor, unregisters/joins caller
forwarding, then joins its cancellation callback task before snapshot/disposal.
The action must honor its supplied token and retire all work before returning;
item callbacks must not wait for the gate's returned task. Immediate caller
cancellation or a reserve failure can prevent execution after admission, so
`Admitted` does not mean the action ran. Returned publication survives late
cancellation/pressure; caller cancellation, memory pressure and failures remain
separate evidence. Ordinary matching item-token cancellation is not an action
failure. Source/writer ownership stays with the action/caller.

The estimate remains `max(4 GiB, 8 * sourceBytes + companionBytes + 2 GiB)` and the
execution reserve 2 GiB. Current Windows pageable admission uses validated current
commit headroom, with no separate resident-memory veto (`870e1233`); physical-only
hosts still require the full physical threshold. This does not admit GPU, locked
or other nonpageable allocations. The earlier
[processing commit-memory validation](validation/processing-commit-memory-20261006.json)
retains the six matching gate/evidence file hashes and existing threshold,
policy-switch, observer-failure, cancellation/drain and reporting evidence; its
historical 1 GiB Windows resident floor is not the current policy. Existing
`ModelMemoryGateTests`, `ModelWriterMemoryUsageTests` and `SystemMemoryCapacityTests`
provide the corresponding behavioral discriminators, including retained publication,
callback failure/drain, immediate reserve refusal and independent runs. No tests
were rerun for this source review. No concrete defect was found within this scope;
this is a callable/cost/ownership review, not a new platform or workload acceptance.

## NIF adapter: contracts derived 2026-09-12

Derived from source so the implementation does not re-derive them. Full detail in
`TestOutput/pending-m2-1/nif-adapter-groundwork-v1.json`.

**Integration point.** `GlbWriter.BuildGltfScene(GlbScene, NifTextureResolver)` at
`GlbWriter.cs:49`, reached from both `Write` (`:37`) and `WriteToBytes` (`:45`). The texture
resolver is already a parameter there, which is what lets the adapter emit real images, samplers
and bindings instead of stuffing a path into material extras. AweMultitool's
`GltfModelExporter.cs:81` is the precedent for the call shape.

**The contracts that the quarantined spike violated, stated so they cannot be violated again:**

| Contract | Requirement |
| --- | --- |
| Coordinate basis | `GltfCoordinateAdapter` is `CreateRotationX(-PI/2)`, Z-up to Y-up. It must reach positions, normals, tangent directions, node local transforms **and every inverse bind matrix**. Omitting it is a silent 90° regression on every export |
| Normals | `GlbWriter.ReadNormal` is the reference: absent array or squared length ≤ 0.0001 yields `Vector3.UnitY`; otherwise normalise then `ConvertDirection`. **Never `Vector3.Zero`** — `SceneValidation` rejects it |
| Tangents | One per vertex, finite, unit length within 0.0001 squared-length tolerance, handedness **exactly ±1**. A source with no authored handedness must have a sign chosen, not smuggled through as zero |
| Winding | `NormalizeWinding` must be applied or the two export paths disagree on orientation |
| Starfield no-draw | `ShouldSkipStarfieldNoDrawSubmesh` must be honoured or helper geometry becomes an opaque white surface |
| Validation | Call `SceneValidation.Validate` before returning true, as `AseNeutralSceneAdapter.cs:68` does |
| Serialisation | `SceneJson.Serialize`, never `ToJsonString` — the latter is the reflection-disabled defect that made an earlier pilot historical |

**Helper accessibility.** `ShouldSkipStarfieldNoDrawSubmesh` is already `internal`.
`NormalizeWinding` and `ReadNormal` are `private` and should be **promoted to `internal` rather
than reimplemented** — sharing them is what makes the neutral and native paths provably agree
instead of agreeing by inspection.

**The parity gain is real and should not be discarded.** `GlbSkinBinding.PerVertexInfluences` is
`(int BoneIdx, float Weight)[][]` — unbounded per vertex — while the native writer caps at four
through `VertexJoints4`. `SceneSkinInfluences` carries the full set, so the neutral path is
strictly better here and must not be written to match the cap.

### NIF neutral adapter written and unit-tested, 2026-09-12

`NifNeutralSceneAdapter` exists with 22 passing cases. Receipt:
`TestOutput/pending-m2-1/nif-neutral-adapter-v1.json`.

It sits at the `GlbWriter` boundary and observes the writer's **prepared output**, and it reuses
`NormalizeWinding`, `ReadNormal` and `ShouldSkipStarfieldNoDrawSubmesh` rather than restating them,
so the neutral and native paths agree by construction. Those two helpers were promoted from
`private` to `internal` for that reuse. Textures become real `SceneImage` PNG bytes through
`NifTextureResolver.GetTexture` and `NpcGlbTextureEncoder.EncodePng` — the same encoder the native
writer uses — with samplers derived from the clamp flags. Per-vertex skin influences are carried in
full against the native writer's four-influence cap.

**The suite was mutation-tested, because a passing suite proves nothing on its own.** The earlier
attempt had fifteen passing cases and two disqualifying defects precisely because none of its cases
asserted the properties that were wrong.

| Mutation | Failures of 22 |
| --- | ---: |
| Remove the basis crossing from positions — the earlier attempt's silent 90° rotation | **1** |
| Emit `Vector3.Zero` normals, as the earlier attempt did | **10** |
| Restored | **0** |

Wider `Core.Formats.Nif` namespace: 103 of 103 pass, no regression.

**What this is not yet.** The adapter is written and unit-tested but **not wired into
`GlbWriter.BuildGltfScene`** — wiring it must wait for the corpus parity gate, which builds both the
neutral and native GLB for every NIF fixture and compares them with `ModelRoot.ParseGLB` as the
oracle. A Khronos receipt is also owed. And morph targets and animation are neither carried nor
declined, because `GlbScene` does not surface them at this boundary; that has to be settled before
any parity claim.

#### Corpus parity gate, 2026-09-12

`NifNeutralSceneCorpusTests`, Bucket B gated. The corpus holds **56,295 loose NIF files** under
`Sample/Builds` — so a NIF corpus gate is runnable here, which narrows the recorded `Sample/Meshes`
gap further: that absence blocks the specific `meshes_360_final` extract, not NIF fixtures in
general. The gate takes a deterministic ordered sample of 120 so two runs inspect the same set.

| Inspected | Adapted | Compared against the native writer | Declined | Failed |
| ---: | ---: | ---: | ---: | ---: |
| 120 | 99 | 99 | 20 | **0** |

All twenty declines share one reason — *"A mesh part with no resolved owning node retains the
native writer"* — so nothing is being dropped through a scatter of unrelated paths.

It compares triangle totals against the native writer's own GLB parsed back with
`ModelRoot.ParseGLB`, node counts against the source hierarchy including the synthetic root, and
that every adapted normal is unit length. Both halves are asserted non-trivial: the gate fails if
no file reaches the adapter, and fails again if no file is compared.

**What it deliberately does not compare, so the claim is not read wider than it is:** per-vertex
positions against the native GLB — the native writer may weld or split vertices, so an index-wise
comparison would be wrong rather than strict, and establishing a correct correspondence is its own
increment. Materials, images and samplers are not compared either, and morph targets and animation
are neither carried nor declined because `GlbScene` does not surface them here.

**This is why the adapter is still not wired into `GlbWriter.BuildGltfScene`.** A gate that agrees
on triangle and node counts is not yet strong enough to authorise changing what every export
produces.

### SpeedTree route, 2026-09-12 (M2.1, 2 of 4)

SpeedTree needs **no adapter of its own**. `SptGeometryBuilder.Build` already yields a
`NifRenderableModel` and `NifExportSceneBuilder.BuildRenderableModel` already yields the same
`GlbScene` the NIF adapter consumes, so `SptNeutralSceneExport` is composition. A second adapter
would duplicate the geometry contract and let the two drift.

The genuinely new work is a **vegetation decline policy**: billboard orientation, wind-rig speeds,
LOD selection and far-LOD fallback are decided per frame or per draw and a neutral scene has
nowhere to put them. Each declines rather than being approximated, because a still approximation
that makes the numbers look complete is a placeholder.

> **Finding: the SpeedTree neutral route carries zero real trees today, and vegetation is not why.**
> All ten extracted retail trees decline, and all ten decline for the same reason — *"Maps beyond
> diffuse retain the native material writer."* Retail trees carry normal and specular maps, so the
> material census refuses them before any vegetation rule is reached. **The vegetation policy is
> never exercised by real data.**
>
> So M2.1's SpeedTree adapter cannot claim real coverage, and the binding constraint is **multi-map
> material support in the shared scene model** — a `Core/Models` question, not a BethesdaMultitool
> one. That is a materially different conclusion from "SpeedTree needs an adapter".
>
> **Resolved on the shared side, 2026-09-12.** `SceneMaterial` now carries normal, metallic-roughness,
> specular and occlusion bindings with their scalars, and `SceneGltfBuilder` emits each to its own
> glTF channel. The design needed no invention: BethesdaMultitool's **native** writer already
> settled every one of these questions, including using `KHR_materials_specular` rather than
> approximating specular as metallic-roughness, so the neutral model only had to be able to express
> what the native path emits. Packing stays where it is — the shared model holds slots, not policy.
>
> **The trees still carry 0 of 10, and the remaining step is larger than it looks.** Removing the
> shared constraint is necessary and not sufficient. The obvious reading — "populate the new
> bindings in BethesdaMultitool's census" — was measured and is wrong.
>
> `NifNeutralSceneAdapter` declines a submesh when any of eight map paths is set, and its material
> emitter is 45 lines that resolve one diffuse texture. The native path it must match is
> `GlbWriter.GetOrCreateMaterial`, **534 lines** of interdependent policy: Starfield water
> (`isStarfieldWater` alone is referenced 38 times through it), ORM state, BGSM emission versus
> inline emissive selection, glow and height maps, environment masks, sky preview, and a material
> profile that decides the metallic, roughness and specular factors.
>
> The two packers are cleanly callable — `BuildMetallicRoughnessTexture` and `BuildSpecularFactorTexture`
> take ordinary arguments. **Their inputs are not.** `packedNormal.HasGlossAlpha`, `environmentMaskTexture`,
> `hasEnvironmentMapping` and `materialProfile` each come out of that branching resolution, so an
> adapter that recomputed them would be a second independent implementation of the subtlest policy
> in the export path — precisely the hazard this program already named for Granny's `Gr2ModelGlbExporter`.
>
> **So the real next step is an extraction, not a census edit**: lift material preparation out of
> `GlbWriter` into one resolution both writers call, then have the adapter consume its result and
> narrow its decline list to the maps that genuinely have no neutral expression. The gate asserting
> `carried == 0 && declined == 10` changes only after that, and it is a BethesdaMultitool increment
> needing its own corpus parity evidence.

The gate asserts `carried == 0` and `declined == 10` explicitly, and asserts every decline reason is
one this route knows about. A gate that merely accepted "carried, or declined with some reason"
would keep passing while the route quietly stopped carrying anything for a new cause.

Combined M2.1 suite — NIF adapter, NIF corpus, SpeedTree route, and the three SpeedTree format
classes: **107 total, 102 passed, 5 skipped, 0 failed.**

### Shadowkey adapter, 2026-09-12 (M2.1, the second and last real adapter)

`ShadowkeyNeutralSceneAdapter`, 11 passing cases. **226 retail records: 193 carried, 33 declined.**
All 33 declines are keyframe animation — and 33 is exactly the number of animated records the
format documentation counts for this pack, which independently confirms the decline is landing on
the right set.

Three things differ from the NIF path, each measured rather than assumed:

| | Shadowkey |
| --- | --- |
| **Basis** | The second vertex component is **already** the up axis, matching glTF. Nothing crosses a basis. Reusing the NIF path's Z-up rotation would rotate *correct* data into incorrect data and lay every model on its side |
| **UVs** | **8.8 fixed point in texels**, not normalised, legitimately exceeding the skin size — the pack reaches 7.875× the width and the game wraps. Dividing by the skin dimensions is a change of unit, not a requantisation: the authored eighths survive exactly and out-of-range values are **preserved**, so the wrap still reads correctly. The sampler is set to repeat to match |
| **Materials** | A face carries separate vertex and UV index triples and **no texture index**. Extra textures are alternative whole-mesh skins chosen by the entity table, so the caller selects one |

Animation declines deliberately: the pack stores whole-frame copies and its sequence rates are in
unrecorded units, so a clip cannot be timed without inventing a frame duration.

Mutation-tested on the two riskiest assumptions — applying the NIF basis rotation fails 1 of 11,
clamping the wrapped UVs fails 1 of 11, restored 11 of 11 pass.

**Shadowkey carries 193 of 226 real records; SpeedTree carries 0 of 10.** Both were written the
same way. Only measurement distinguishes them, which is the whole argument for measuring before
claiming a milestone.
