# Phase 4.0 prerequisites

Work no single application can supply, built once before any adoption starts.

## Shared projects in each application solution — required, not a convenience

The plan asked for this so "shared breaks surface in-IDE". Measurement found a stronger reason:
**without it, a WinUI-consuming application cannot be built from a clean tree at all.**

From a fully purged tree — every `obj` and `bin` under `src`, `tests`, `tools` and the shared
submodule removed — building an application solution that does *not* list the shared projects fails
its Windows GUI target:

```
WINAPPSDKGENERATEPROJECTPRIFILE : error PRI252: File
  shared\Multitool.Shared\src\Slfx77.Multitool.WinUI\bin\Release\net10.0-windows10.0.19041.0\Slfx77.Multitool.WinUI.pri
  not found.
WINAPPSDKGENERATEPROJECTPRIFILE : error PRI175: Processing Resources failed: The system cannot find the file specified.
```

| Application, purged tree | Shared **absent** from the solution | Shared **present** |
| --- | --- | --- |
| AweMultitool | **2 errors**, 19 warnings | **0 errors**, 19 warnings |
| NeversoftMultitool | **2 errors**, 685 warnings | **0 errors**, 685 warnings |

The application's `GenerateProjectPriFile` reads the shared WinUI project's `.pri` from that
project's own output folder. Reached only as a transitive `ProjectReference`, that file is not
there when the step runs; listed as a solution project, it is built first and the step finds it.

**A plausible cause was tested and refuted.** AweMultitool is the only application whose GUI target
framework (`net10.0-windows10.0.26100.0`) differs from shared WinUI's (`net10.0-windows10.0.19041.0`),
which made a cross-target-framework mismatch the obvious suspect. NeversoftMultitool targets
`19041.0`, matching exactly, and **fails identically** — so the mismatch is not the cause. All three
WinUI consumers already pin the reference with
`AdditionalProperties="TargetFramework=net10.0-windows10.0.19041.0;…"`, so the pin is not missing
either. What changes the outcome is solution membership, nothing else.

A second failure mode appears when `obj` is stale rather than absent: `PRI175 Duplicate Entry` with
`PRI277 Conflicting values for resource Files/Slfx77.Multitool.WinUI/Styles/PlatformStyles.xbf`.
Same step, opposite symptom — the resource registered twice instead of not at all.

Added, one `Shared` solution folder per application, listing exactly the projects that application
already references:

| Application | Shared projects added |
| --- | --- |
| BethesdaMultitool | Core, Media, WinUI |
| NeversoftMultitool | Core, Media, WinUI |
| AweMultitool | Core, Media, WinUI |
| OregonTrailViewer | Core, WinUI |

No `ProjectReference`, target framework or output changes; only what each solution loads.

## Two Phase 4.1 premises did not survive this

Phase 4.1 schedules AweMultitool first, on the grounds that it has the smallest source base, no
WebView2 build-file churn, and a **"zero-warning build so any delta is unambiguous"**.

- **AweMultitool's solution build is 19 warnings, not zero**, before and after this change alike.
  Seventeen are the deliberately preserved SharpGLTF upstream warnings that the shared repository
  records as visible on purpose.
- **NeversoftMultitool's clean solution build is 685 warnings**, where the ledgers record 328 as its
  baseline and 164 as unchanged elsewhere. Neither figure reproduces; the number is recorded here as
  measured rather than reconciled, and whichever is carried into 4.2's comparison has to be
  re-derived from a clean build rather than quoted.

Neither finding changes the adoption order on its own — AweMultitool is still the smallest surface —
but "any delta is unambiguous" is not currently true of any application here, and a warning-count
gate has to be defined against a freshly measured baseline.

## Direct3D12 test project

`Slfx77.Multitool.WinUI.Direct3D12` is 48 files and 7,107 lines with no test project of its own. Its
surface splits cleanly once measured:

| | Files | Note |
| --- | ---: | --- |
| Device-bound | **21** | Names a Vortice, Windows or Microsoft.UI type; needs the native gate |
| Portable, already covered | **6** | Source-included into `Slfx77.Multitool.WinUI.Tests` |
| Portable, uncovered | **21** | 1,816 lines reachable by an ordinary test today |

So "zero tests against the entire D3D12 surface" was not quite right — six files were already
covered by source inclusion from the WinUI test project — but 42 of 48 had nothing.

`tests/Slfx77.Multitool.WinUI.Direct3D12.Tests` now exists, targeting plain `net10.0` and
source-including only device-free files, so it runs on Linux as well as Windows. Files are listed
individually rather than globbed: adding a GPU dependency to one of them breaks this build instead
of quietly pulling a device into a portable suite.

**First suite: `SceneDrawOrder`, 12 cases.** It is the transparency ordering — opaque and masked
draws keep source order, blended draws follow farthest-first, and the source index breaks ties so
one scene and camera always draw the same way. Poses come from the real `ScenePoseEvaluator`, not a
stand-in.

Three mutations confirm the suite is not vacuous:

| Mutation | Cases that fail |
| --- | ---: |
| Blended/opaque split removed | 1 |
| Depth comparison reversed to ascending | 6 |
| `double` depth intermediates narrowed to `float` | 1 |

The third is the one worth recording, because **the first version of that test did not catch it**.
It used `±float.MaxValue`, where both the float and double paths happen to produce the same order,
so the mutation survived and the test was proving nothing. The replacement uses two blended draws at
`2e38` and `3e38`: their bounds-centre intermediates are `4e38` and `6e38`, both of which overflow
float to infinity and compare equal, collapsing to the index tie-break and silently drawing the
nearer translucent surface first. The nearer draw is placed first in source order deliberately — if
it were second, the tie-break would coincide with the correct answer and hide the defect.

Three more suites followed, taking the project to **41 cases** over four of the 21 portable files:

- **`SceneRenderParameters`, 16 cases** — the admission domain every camera and lighting sample
  passes through, and the normalisation behind it. `Unit` divides by the largest component before
  taking a length, in double, and that is load-bearing rather than stylistic: replacing it with
  `Vector3.Normalize` fails **5** cases, including every one of the extreme magnitudes (`1e38`,
  `3e38`, `1e-38`, `1e-30`). Squaring `3e38` overflows float to infinity and squaring `1e-38`
  underflows to zero, so the naive form returns NaN or divides by zero — and a NaN light direction
  reaches the shader as a silently unlit surface, not as an error.
- **`SceneGpuVertex`, 5 cases** — the 48-byte stride and the documented byte offsets 0/12/24/40.
  The pipeline's input-element descriptions repeat those numbers independently, with nothing
  connecting the two, so reordering a field makes the GPU read normals out of positions. Changing
  the declared stride to 44 fails 2 cases.
- **`NativeSceneLimits`, 3 cases** — three positional `ulong` allowances that compile fine when
  transposed and then enforce the wrong ceiling on each. Swapping texture and depth fails 2 cases.

Portable floor with this project: **730 passed, 1 skipped, 0 failed** (85 / 41 / 356+1 / 131 / 117).

## Still open in 4.0

- The remaining **17** portable D3D12 files, and a decision on how the 21 device-bound ones are gated.
- The `--viewer-parity` gallery route.

## The GPU readback decision: neither promote it nor declare a regression

The plan framed this as a choice between promoting GPU readback to supported, tested API and
declaring a capture regression before the cutover. Measuring the two sides first dissolves the
choice, because they are not the same mechanism.

**Readback really is harness-only.** `Readback` appears in twelve files, every one of them under
`tools/Slfx77.Multitool.ControlGallery/Rendering/`. There are **zero** occurrences anywhere in
`src/`. That half of the plan's claim holds exactly.

**But AweMultitool's capture does not use it, or any Direct3D12 path.** `App/HeadlessCapture.cs`
(287 lines) opens `Microsoft.Web.WebView2.Core`, creates an off-screen `STATIC` popup window on a
dedicated STA thread with a manual message pump and a 90-second watchdog, maps a virtual host to
`AppContext.BaseDirectory/Assets`, and navigates to `mesh-viewer.html`. It renders a GLB in
**WebView2**, not on the native renderer. Promoting D3D12 readback would therefore not preserve this
feature — it would be a different implementation of a similar capability.

**And the feature is separable from the cutover.** `mesh-viewer.html` has two independent consumers:
`App/Controls/ModelViewerControl.xaml.cs`, the interactive viewer the shared native renderer
replaces, and `HeadlessCapture`, which reaches the asset directly and contains **zero** references to
the control. The asset and `Assets/three/**` are ordinary `Content` items with
`CopyToOutputDirectory`, independent of the control's existence.

**Decision: retain the capture path across the 4.1 cutover, unchanged, and guard it.** Replacing the
interactive viewer does not require touching `HeadlessCapture`, so there is no regression to declare
and no readback promotion needed to avoid one. Native capture parity remains desirable, but it is
future work rather than a cutover blocker.

The real hazard is not technical, it is that after the control is retired every remaining
WebView-shaped file *looks* like dead code. Deleting `mesh-viewer.html` as "the viewer's asset"
would leave `CaptureCommand` compiling, shipping, and failing at runtime on a navigation to a file
that is no longer copied — and its CLI contract tests would not catch it, exactly as the plan warned.

`tests/AweMultitool.Tests/App/HeadlessCaptureDependencyTests.cs` records the coupling as four cases
that fail at build time instead: the asset and `Assets/three/` exist, the project still copies both
to output, capture still reaches the asset directly and still does not mention the control, and it
still accepts an explicit `CapturePose` and an absolute `animationTime`. Verified by deleting
`mesh-viewer.html`: 1 failed, 3 passed; restored: 4 passed.

If native capture is built later and this path is retired deliberately, those cases are deleted in
that change, with the replacement in the same commit.
