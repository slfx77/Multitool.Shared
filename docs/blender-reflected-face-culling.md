# Blender reflected-face culling

This component implements the declared `SceneReflectedFaces` policy in the
shared Blender writer. It is part of the existing six-milestone program, not a
separate program or a completion claim for AWE or Bethesda.

## Construction and scope

Packages carrying a reflection policy use schema **7**, with the existing
static, projected-bind or numeric-animation layout in `evaluationVersion`.
The importer preserves versions 2–6 and reuses version-six typed facing in
version-seven scenes. Source evidence remains verbatim in the manifest and
root metadata; evidence strings do not switch algorithms.

Culling resolves explicit material `Cull`, then stencil draw orientation,
then the portable double-sided default. Existing front-face/material corner
reversal composes with reflection correction; it is not overwritten.

| Declared rule / geometry | Saved construction |
| --- | --- |
| AuthoredFront / rigid | Native Blender object-handedness compensation |
| DrawnWinding / rigid | Per-instance evaluated determinant selects face reversal |
| DrawnWinding / skin | The same object correction runs after deformation; it also handles a reflected output root |
| AuthoredFront / skin | Explicit unsupported per-triangle deformation policy; a joint determinant is not a proof |
| Both-sided | No orientation correction |
| NoDraw or FrontAndBack | Hide geometry separately from its transform controller and descendants |
| No material | Explicit unqualified default-material gap |

A single shared Geometry Nodes group captures evaluated corner normals,
reverses selected faces, and restores the captured normals with Set Mesh Normal
in FREE/CORNER mode. UVs and other corner attributes follow their source corners.
Each object owns one Boolean modifier input with a simple determinant expression
reading nine evaluated matrix elements. Ancestor transforms, animation and
billboard presentation contribute to that matrix. Source mesh data and material
graphs remain shared. No playback handler, timer or custom driver namespace is
installed. Projected-bind verification still checks actual evaluated positions.

Visibility construction is scoped to Blender 5.1.1 EEVEE/material preview.
Cycles, general reflected lighting/normal-map behavior, singular geometry and
source-engine/corpus parity are not established by the synthetic checks.
Per-instance fidelity rows separate visibility, retained evidence and unresolved
shading behavior. GLB export remains an independent implementation/output.

## Evidence

Standalone checks are under `TestOutput/archive-waveform-20260914/`:

- `ReflectedFaceProbe01`: actual saved/reopened EEVEE emission renders from both
  sides confirm that negative object determinant preserves authored front. True
  reversed geometry changes front; Flip Faces alone also negates custom normals.
- `ReflectedFaceProbe02/Attempt02`: four instances over two shared meshes and one
  graph, sampled at negative/positive/negative determinant and a repeated seek:
  **16 observations** preserve custom float3 and flat normals bit-for-bit, UVs,
  positions, source meshes and corner identity. All drivers remain simple/valid
  with automatic scripts disabled. The first attempt's socket-name failure is
  preserved; the installed node's input is `Custom Normal`.

Runtime is committed at **f946409**. The maintained full-export test is in
**9801ea6**, with its embedded Python string quoting corrected in **56c5f3a**.
At 56c5f3a, `ReflectedFacesBlenderBuild02` succeeds with seven existing warnings
and `ReflectedFacesBlenderTests01` passes **76** selected cases, no skips.

`ReflectedFacesBlenderIntegration01` did not pass: memory was below the default
4 GiB floor at required Blender process starts. `ReflectedFacesPythonTests01`
timed out waiting for admission, before Python execution. These are pending
acceptance checks, not successful parity evidence. The probe results above do
not substitute for complete writer or consumer adoption. AWE retains its
verified c7bb6e9 pin. All handles are terminal; limits are unchanged. Next run
these pending checks, then adopt the verified runtime and check AWE.
