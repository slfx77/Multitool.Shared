# GLB reflected-face lowering

September 28, 2026. Implementation: `6d0b57a`, initial `3a37235`, public immutable
index-copy API `0d52add`. This is one remaining scene-export component of the existing
six-milestone program. It does not complete native rendering or any application
migration.

## Behavior

The GLB writer resolves `SceneReflectedFaces` per original node and primitive.
The document declaration and its evidence remain metadata; an unconditional
document-wide loss no longer stands in for actual placement handling.

- Rigid `AuthoredFront` retains glTF's ordinary transform-handedness behavior.
- `DrawnWinding` with a proven positive mesh-node determinant needs no extra
  reversal. A negative determinant uses a shared reversed-index mesh variant.
  The reversal composes with existing material-clockwise conversion.
- Mesh variants retain hierarchy, original node identities, scene membership,
  instance/mesh morph defaults, clips, complete skin palettes and influences,
  authored normals, tangents, colors and UVs. Only triangle-corner order changes;
  the immutable vertex and attribute buffers are shared in preparation.
- Coordinate parents and affine helper nodes participate in the proof. Every
  emitted clip is checked, including rest-to-clip changes. Translation and
  rotation do not change the sign. Linear/STEP scale components must stay in
  their rest half-space; cubic Bezier control hulls conservatively prove the
  same property between keys. This is a proof over admitted output transforms,
  not a claim that separately reported source animation approximations vanish.
- For `DrawnWinding` skins, the compensation uses the mesh-node sign. Joint
  determinants do not decide triangle orientation: deformed triangle winding
  still determines visibility. All influence sets remain in the output.
- Two-sided retained geometry is inapplicable to face-rejection changes.
  Nondrawn placements keep the existing draw-selection omission report.

This follows glTF's [mesh-instantiation winding rule](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#instantiation)
and its separate [skin-transform rules](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#joint-hierarchy).
The writer does not add a second renderer or exporter.

## Explicit remaining limits

`reflected-face-unlowered` remains on affected placement rows for unproved sign
changes, singular transforms, missing source materials, camera-dependent facing,
and skinned `AuthoredFront`. Its conservative worst-case visibility difference
is one, against an exactness allowance of zero; this is not a rendered error
measurement. Matrix/source-curve admission and existing material cull limits
remain independent. Safe cubic curves whose hull crosses zero can be rejected
conservatively; no sampled-key approximation silently claims invariant winding.

Lit geometry requiring reversal retains a separate normal/lighting qualification:
flat normals are inferred from changed faces, and general reflected lighting and
normal-map behavior is not yet qualified. The direction difference is bounded
conservatively by 180 degrees. Unlit, two-sided and unchanged positive cases do
not acquire that loss. The Blender qualification policy was unchanged by this
initial increment; the [orientation/evidence follow-up](reflection-and-billboard-evidence.md)
narrows reflection-only normal losses for proven positive rigid instances.

Animation sign switching, camera-facing GLB behavior, deformation-level
`AuthoredFront`, rendered lighting evidence and BMT corpus adoption remain open.
The peer's prior 74/220 degraded exports have not been rerun or reclassified here.

## Validation and ownership

At `0d52add`, locked portable Release succeeds. `GlbReflectionSharedTests01`
passes **45/45**, with no skips: published GLB indices and vertex streams,
duplicate placements, hierarchy/coordinate composition, five influence lanes,
morph channels, retained animations, singular/crossing/cubic cases, cancellation,
and existing writer, clockwise-winding, affine and billboard regressions.
Resolved-plan and written-output fidelity agree. These are synthetic geometry
and writer checks, not renderer or private-game visual parity.

Receipts are under `TestOutput/archive-waveform-20260914/GlbReflectionShared*`.
Build01 retains the repaired cross-assembly accessibility failure. Build02 passes
with 104 prior warnings plus 11 new test-allocation findings; those eleven are
removed in Build03 at `6d0b57a`. Tests02 passes **22/22 affected cases**, including
the new strictly negative cubic-scale admission case with unequal key intervals.

AWE runtime `d105ecc` adopts exact Shared pin `6d0b57a`; main `3c24aa5` records
acceptance. Locked portable Release and **82/82 selected export/CLI cases** pass.
Its 37 existing upstream/test warnings remain. Locked Windows Release has zero
warnings/errors, and actual startup, archive browsing and native Granny preview
pass. The GUI launch records seven payload hashes. Prior PID41000 closed normally;
rebuilt PID11596 is left open. This smoke check does not establish reflected
rendering parity. BMT source/pin and all other consumers remain unchanged.

Preparation scans nodes, edges and emitted scale keys once, then each retained
placement/primitive. It allocates one additional index buffer per affected mesh
primitive, reused by all equivalent placements; it does not clone vertex buffers
per placement. Source-hashed callable reviews and measured rendering/memory
benchmarks remain part of the existing quality milestone.
