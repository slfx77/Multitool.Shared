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

Portable floor with this project: **701 passed, 1 skipped, 0 failed** (85 / 12 / 356+1 / 131 / 117).

## Still open in 4.0

- The remaining 20 portable D3D12 files, and a decision on how the 21 device-bound ones are gated.
- The `--viewer-parity` gallery route.
- **The GPU readback decision**, which the plan calls the most under-planned item here: readback
  exists only in the test harness while AweMultitool's `HeadlessCapture` and `CaptureCommand` are a
  shipping feature preserving absolute animation time, explicit poses and reframing. Either promote
  readback to supported tested API or declare the regression before the cutover; its CLI contract
  tests will not catch it.
