# Typed billboard presentation in Blender

This continues the existing Shared scene/export milestone. Native presentation is
documented separately in `native-typed-billboard-presentation.md`; source adapters,
engine arithmetic and reflected-face raster behavior remain separate obligations.

## Construction

New packages containing an implemented typed rule use version 6. Their
`evaluationVersion` remains 2, 3 or 4 for static, projected-bind or animated
evaluation. Version 5 remains declaration-only. Loading existing version 2–5
packages retains their existing constraint construction.

The importer keeps source actions on each node's controller. Stock constraints on
its presentation child implement node/document locks, node-up, camera-plane,
camera-swung, fixed-up and minimum-arc rules. Independent helpers follow the
pre-facing anchor, avoiding feedback through the faced result. Descendants and
primitives inherit the resulting placement. A separate local mirror applies a
declared axis-aligned reflection before pivot placement.

Declared distance and cone thresholds use binary influences driven by built-in
transform/distance variables and simple expressions. No source-specific constants,
frame handlers, driver-namespace functions or executable text blocks are installed.
Inside an unfaced ball, facing, reflection and anchor offset are disabled and the
pivot offset is canceled, retaining the complete original transform. Node locks
restore the original determinant on the completed axis when Blender's locked-track
constraint constructs a proper frame. This compensation follows sampled scale.

Front/up axes and reflection normals must be axis-aligned for this construction.
Document locks may declare an arbitrary nonzero direction. Missing or unsupported
rules retain explicit unresolved rows. Provenance is retained and reported; it
does not select a different behavior.

## Limits and verification

The writer reports implemented ideal geometry separately from uncertified
floating-point, singular-direction, shear and threshold-edge behavior. Its
conservative 180-degree limit is not a measured engine error. Camera-affected
skinning and reflected-face culling are not established by facing constraints.
Saved Blender files use `mt_billboard_target` as their camera pose; its orientation
is an orthonormal camera frame with +Z opposite view and +Y up.

Implementation **805d4c7**, evaluated-determinant repair **3098102**, and exact
unfaced presentation **c7bb6e9** are committed in canonical Shared. The last
commit also extends the real Blender fixture to all ten constructions. It saves
one combined animated scene and reopens it in a separate Blender 5.1.1 process
with automatic script execution disabled. Thirteen drawable nodes at fifteen
camera/time requests provide **195** matrix/geometry observations. Repeated
requests are byte-identical. Cases include nondefault front axes, positive
nonuniform scale, reflected locks changing sign through animation, nested facing,
pivot/anchor offsets and both sides of declared cone/near-ball fallbacks. The
source Y-up to Blender Z-up root conversion is included.

The oracle is Core's explicitly ideal normalized contract, not a source-engine
Float32 implementation. Matrix components must agree within 0.0003; transformed
vertices within 0.0005 document units. Determinant signs and repeatability have
independent exact checks; Core's near-ball transform preservation is also checked
exactly. The reopened file
must have valid simple drivers and no custom driver-namespace functions or
frame/dependency-graph callbacks. These synthetic observations do not certify
every source revision, camera degeneracy, scale range or threshold boundary.

Receipts under `TestOutput/archive-waveform-20260914/`:

| Receipt | Scope and result |
| --- | --- |
| `TypedFacingBlenderTests01` | **805d4c7**, 102 portable classification/package/animation cases pass. C# construction/reporting code is unchanged through c7bb6e9. |
| `TypedFacingCoreBuild01/Tests01` | **c7bb6e9**, Core Release and 42 focused presentation cases pass, including identity and inherited-correction near-ball preservation. 45 existing build warnings. |
| `TypedFacingBlenderBuild04/Integration04` | **c7bb6e9**, Release and the real save/reopen check pass. Two existing warnings: NU1900 vulnerability-data access and an unrelated xUnit2000 assertion-order diagnostic. |
| `TypedFacingPythonTests01` | **c7bb6e9**, all 96 importer test methods pass using mocked Blender surfaces. |

Initial receipts are retained. Integration01 exposed the fixture's incompatible
Z-up declaration for the canonical pose oracle; the fixture now declares Y-up.
Integration02 caught unsigned Blender world-scale driver values, repaired by
reading the evaluated controller matrix determinant. Integration03 caught Core
recomputing a correction for an unchanged near-ball result, causing one-ULP
drift. The workspace now preserves that world and inherited correction exactly;
the assertion was not relaxed. Builds use the default 4 GiB admission, isolated
compiler, one node and existing restore assets. No clean-publish claim is made.

## Consumer adoption

AWE tested adoption **76d1dc2**, main **5579066**, pins exact Shared
**c7bb6e9660c2c54d2bd7eb0859ab018959314ad3**. `TypedFacingAweBuild01/Tests01/Gui01`
pass portable Release (37 existing warnings), all 227 selected model/CLI/Granny
cases, and Windows GUI Release (zero warnings/errors), including the pinned
Blender assembly. The GUI was compiled, not launched. Application source and
commands are unchanged. All handles are terminal; BMT's checkpoint and paused
worktrees are preserved. No backups, new worktrees, pushes or releases were made.
