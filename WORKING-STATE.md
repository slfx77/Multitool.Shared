# Current implementation work

Updated September 14, 2026. AWE is the active application; Neversoft, Bethesda
and Oregon Trail retain their pinned checkpoints.

**Latest completed batch: AWE native ASE animation.**
AWE now sends representable unlit ASE morph scenes directly to Shared's native
viewer and retained animation controls. Clip selection, play/pause/stop, seeking,
looping and rest pose use the existing shared scene session. The adapter retains
absolute per-mesh timing, supplies an explicit playback interval and preserves
source order for coincident frame timestamps. Navigation stops and resets playback.

**Previous completed batch: Bethesda-derived native materials and AWE alpha rendering.**
Bethesda is the reference for rendering behavior, cameras, animation and inspection.
AWE remains the visual reference for the shared WinUI shell. Shared now uses BMT's
guarded tangent-space normal calculation, including authored handedness, bump scale,
back-face handling and degenerate-basis fallback. Normal and occlusion maps use
linear views; base color uses sRGB. A reused image is decoded/uploaded once.

The native vertex path retains authored rigid tangent/bitangent transforms from
the exact sampled pose. Normal maps without authored tangents, skinned/morphed
normal maps, metallic/roughness and specular lighting still have explicit admission
limits. Bethesda's engine-specific effects remain adapters and pending extraction.
This increment does not establish full Bethesda rendering parity.

AWE Models admits unlit ASE opaque, cutout and blended materials through the
existing native presenter, now including representable morph animation. Additive,
lit, skeletal and unsupported source behaviors retain their existing fallback.
Transparent ordering remains per primitive; intersecting transparency has that limit.

## Active checkouts

| Location | Current checkpoint | Component files |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | `4fdf89c`, branch `work/video-batch-v1` | `WinUI.Direct3D12/Scenes`: shader, geometry, textures, material admission; existing native material probe |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `8c5c9a2` (animation `85a29fb`), branch `migration/foundation-integration-v1`, Shared pin `4fdf89c` | `AseParser.cs`, ASE admission/scene adapter, native presenter, Models XAML and focused tests |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application workflow documentation |

The Shared and AWE implementation checkouts are clean and committed. Core, Media,
WinUI and DevTools are projects within the tracked Shared repository. Main does not yet contain all implementation
branch changes. Its preexisting `LICENSE.BMT.txt` deletion remains untouched.
Routine full backups, new clones, worktrees and payload copies remain suspended.

## Current integration results

- AWE `8c5c9a2` / Shared `4fdf89c`: Release portable and GUI builds pass; 698 tests
  pass and 191 corpus cases remain skipped. The GUI reports 16 warnings, zero
  errors. The test fixture formatting follow-up removes its new analyzer warning.
- Actual AWE native animation passes paused seeks at 0.5 and 1.5 seconds, repeated
  seeking back to 0.5, play/pause/stop, looping and stop/reset on navigation. Two
  window captures show the distinct interpolated geometry. The same scene request
  remains adopted; normal closure releases its source, graphics and window owners.
  This is synthetic ASE consumer evidence, not full game/corpus animation parity.
- Current logs: `TestOutput/archive-waveform-20260914/AweNativeAnimationBuild2`,
  `AweNativeAnimationTests2`, `AweNativeAnimationGui1` and `AweNativeAnimation4`.
  Earlier interaction attempts exposed harness assumptions about buffered logs
  and control mount timing; the correction required no application changes.

- Shared's 157 native policy/layout tests pass at `097a31b`. The later shader-only
  correction is validated by the built `4fdf89c` renderer: all 52 retained pixel
  cases and six new normal/occlusion cases pass on the RTX 4080. These exercise
  authored tangents, zero bump scale, back-face bitangents, ambient-only occlusion,
  unoccluded direct lighting and shared image/color-data interpretation. Native
  resources and both surfaces retire normally.
- The first native run exposed an FXC control-flow diagnostic; the corrected
  initialized result compiles with warnings treated as errors and passes the GPU
  checks above. Runtime shader compilation is distinct from the C# build.
- AWE `f3cba6f` / Shared `4fdf89c`: Release portable and GUI builds pass; 693 tests
  pass and 191 corpus cases remain skipped. GUI warnings remain at the prior 17;
  this also verifies the previous Scripts analyzer follow-up.
- The actual AWE GUI opens a real parsed ASE fixture with an opaque background and
  two overlapping transparent objects in reversed source order. Its retained native
  scene presents; the captured window shows the blended overlap. Normal close
  releases the source, graphics leases and window owners with no reported failures.
- Logs and the single AWE capture: `TestOutput/archive-waveform-20260914/`
  `BmtNativeMaterials*` and `AweNativeAlpha1`. No PDB inventory, detailed review JSON,
  payload copy or additional recording was created. Historical runner failure
  `BmtNativeMaterialsAweBuild1` selected the wrong project directory; the corrected
  runner's application build is `BmtNativeMaterialsAweBuild2`.

Earlier completed batches retain their evidence: bounded WAVE/OMT metadata and
shared staged audio copying (`BoundedAudioScripts*`), shared Scripts/GAM processing,
Grids/Scenes/Canvas exports, [Textures exports](docs/owned-export-jobs-20260914.md),
[OMT cancellation](docs/awt-omt-cache-cancellation-20260914.md),
[Archive export](docs/awt-archive-batch-20260914.md), and
[Scripts filtering](docs/awt-scripts-filter-20260914.md).

## Next work and remaining program

Continue extracting Bethesda's reusable rendering and interaction mechanisms into
Shared for AWE Models/Maps, preserving specialized effects in adapters. Complete
richer lighting, deformed tangent bases, skeletal animation, camera/inspection
behavior and capture before retiring corresponding fallback viewers. Domain presentation,
remaining preview/recovery buffering and application acceptance remain unfinished.

Implement complete coding batches, then focused regressions and combined consumer
builds. Repeat checks for failures or material changes. Exhaustive analysis,
callable reviews and broader platform/native acceptance remain application gates.
The [completion plan](docs/completion-program-2026-09-12.md),
[component map](docs/architecture/shared-workflow-design.md),
[application workflows](docs/application-migration-workflows.md), and
[requirements ledger](docs/shared-foundation.md) retain all six milestones,
original requirements, TB1-TB6 and unfinished acceptance work. Application order
remains AWE, Neversoft, Bethesda, then Oregon Trail. Public pushes and releases
remain separate operations.
