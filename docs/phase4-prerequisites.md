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

`Slfx77.Multitool.WinUI.Direct3D12` is 48 files and 7,107 lines with no test project of its own.

**The first split of that surface was wrong, and the correction matters.** Classifying files by
whether they name a Vortice, Windows or Microsoft.UI namespace gave 21 device-bound and 27 portable.
That is only a heuristic: a file naming none of those can still reference a type that does. Compiling
each candidate into a real `net10.0` project instead — adding mutually dependent files together,
since several fail alone and build in pairs — gives the actual answer:

| | Files | Note |
| --- | ---: | --- |
| Portable, compiles in `net10.0` | **22** | Verified by compilation, not by reading `using` lines |
| Device-bound | **26** | Needs the native gate |

Five files the heuristic called portable are not: `NativeSceneRequest` (needs `Direct3D12Graphics`
and `NativeViewport`), `PreparedScene` (`SceneTexturePixels`), `ScenePlaybackRenderer` (four
`INativeViewport*` interfaces), `NativeScenePlaybackSession` (`NativeSceneView`) and
`NativeSceneInspectionState` (reaches `NativeSceneRequest`). Referencing `Slfx77.Multitool.Media`
alongside Core unblocks `NativeScenePreparationOptions`, which the first pass had also mis-filed.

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
- **`NativeSceneAppearance`, 9 cases** — which lighting is normalised on the way in and which is
  kept raw, and that a camera change carries all of it across untouched. Clamping ambient the way a
  colour would be clamped fails 1 case; dropping ambient in `WithCamera` fails 2.

**A second test of mine turned out not to test what it claimed.** `WithCamera` documents that it
avoids renormalising the light direction, so a case asserted no drift over fifty camera changes. A
mutation that renormalised on every call **survived it** — because renormalising a unit vector is a
fixed point in Float32, making the claim unobservable from outside. The case was rewritten to assert
only what can fail, that repeated camera changes accumulate no lighting change at all, and the
unobservable claim is recorded in the test's own documentation rather than asserted. That is now
twice in this project that a first-draft test proved nothing until a mutation said so.

- **`NativeSceneCameraInputOptions`, 32 cases** — the mouse camera policy, whose every interval is
  exclusive at both ends and fails quietly rather than loudly when it is not. A polar angle reaching
  zero or pi puts the eye on the world-up axis where the orbit frame has no defined right vector; a
  wheel factor reaching one makes a detent do nothing and above one inverts the zoom; a drag
  threshold of zero turns every click into a drag and removes click-to-select. Every case sits on a
  boundary rather than safely inside it. **All five mutations are caught**: relaxing each of the
  four exclusive bounds to inclusive fails 1-2 cases apiece, and replacing this type's private copy
  of the scaled normalisation with `Vector3.Normalize` fails 6. That private copy is worth testing
  precisely because it is a copy — the kind of thing simplified away by someone tidying up.
- **`SceneShaderConstants`, 5 cases** — the 32-DWORD, 128-byte root-constant payload and its five
  field offsets, each stated three independent times (a DWORD count the root signature is built
  from, a byte length the upload uses, and the struct the copy reads). Changing the DWORD count to
  24 fails 1 case; swapping two `Vector4` fields fails 1. The matrix check uses an asymmetric
  matrix deliberately, because transposition is invisible on the identity.
- **`NativeScenePreparationOptions`, 12 cases** — three byte budgets of which **two admit zero and
  one does not**, which is easy to read past: a zero sample or pixel allowance means "retain
  nothing", while a zero per-image allowance would reject every referenced PNG. Relaxing the
  per-image budget to admit zero fails 1 case. The normal-admission threshold is closed at zero and
  open at one; admitting one fails 1 case. Its default is asserted to be the shared
  `SceneNormalEvaluator` constant rather than a local copy, so the native and portable paths cannot
  drift apart on which normals they admit.
- **`NativeSceneInput` and `NativeSceneCleanupException`, 16 cases** — who releases the source
  lease, exactly once, and what happens when that release throws. Both halves are silent failures:
  releasing a *claimed* input frees a source the prepared scene is still rendering from, and never
  releasing an unclaimed one leaks the lease for the process lifetime. A failed owner is retained
  rather than cleared, so it is never called twice. **Five mutations, all caught**: letting a
  claimed input release anyway, never clearing the owner on success, clearing a *failed* owner so
  it would be retried, allowing a second claim, and dropping the unwrapping of a nested cleanup
  failure — which would report the wrapper instead of the actual cause.
- **`Direct3D12Trace`, 8 cases** — the containment that stops a diagnostic sink from disturbing what
  it observes. Its events sit on the boundary between a layout callback and swap-chain
  reallocation, and the documented reason that window is traced at all is that a native fail-fast
  there leaves no managed evidence; an escaping sink exception would unwind exactly where the GPU
  objects are being handed over, turning the diagnostic aid into the crash it was added to
  diagnose. Removing the try/catch fails 3 cases; removing the verbose gate, which keeps ordinary
  runs off the UI thread's hot path, fails 1.

### The uncovered count was wrong, and so was one of the reasons

This page recorded **9** portable files as uncovered. Re-measuring says **1**, and the 9 was an
arithmetic leftover of the `using`-scan heuristic this very page records as refuted: that scan put
21 portable files in reach of this project, 12 were compiled in, and 21 − 12 = 9 was carried
forward after the corrected figure (22 portable, not 27) had already superseded its input.

**Portability is a property of a set, not of a file.** A first re-measurement compiled each
candidate on its own and called `NativeSceneViewSnapshot` device-bound, which is false — it
fails alone only because its sibling `NativeSceneViewState` is not there. Computing the closure
instead — start from the 18 files already in portable suites and add any file that compiles
beside the current set, until a pass adds nothing — reproduces **22 portable / 26 device-bound**
exactly, which is independent confirmation of the earlier correction and of the method.

Of the 4 portable files that were uncovered, 3 are now covered and 1 is deliberately not:

- **`NativeSceneViewState`** is an enum, and its default is a real claim rather than a formality: a
  view that has prepared nothing reports whatever the zero value names. Setting `Empty = 1` makes a
  fresh view claim it is showing something, and fails the suite.
- **`NativeSceneCameraClickEventArgs`** has seven hand-written positional assignments, three of them
  `long` and two `object`, so nothing in the type system separates them. Transposing `CameraCommand`
  and `Ordinal` compiles, runs, and fails the suite.
- **`NativeSceneViewSnapshot`** is compiled in as their dependency. Its positional members are the
  compiler's, but its four `init` properties have fail-safe defaults worth pinning — an
  unfilled snapshot must not report itself playable.
- **`NativeSceneInspectionSnapshot`** stays uncovered on purpose: every member is compiler-generated,
  so a test over it would assert C# rather than this code. That original reasoning was right; it was
  only wrong about applying to `NativeSceneViewSnapshot` as well.

Portable floor with this project: **848 passed, 1 skipped, 0 failed** (85 / 130 / 356+1 / 152 / 125). It was 813 when this project first landed; Direct3D12 rose 124 → 130 on the surface above and DevTools 117 → 125 on the layering work that followed.

## Still open in 4.0

- **1** portable D3D12 file remains uncovered, by decision: `NativeSceneInspectionSnapshot`, a
  record with no hand-written member. Of the 48 files, 22 are portable — 15 tested here, 6 in
  `WinUI.Tests`, 1 skipped — and 26 are device-bound. The figure of 9 this page used to carry
  is corrected above.
- The `--viewer-parity` gallery route. It needs a device and a definition of parity, so it belongs
  with the 4.1 cutover it serves rather than ahead of it.

## Gating the 26 device-bound files: the question could not be answered, and that is the finding

The natural way to settle this without guessing is to ask which device-bound files the existing
gallery gate can reach, using the same call graph M2.3's layering rule runs on. An inventory
covering Core, Media, WinUI, Direct3D12 and the gallery, and reachability from all **589** gallery
callables, returned **0 of 26 reached** — and zero even through unresolved or runtime-dispatch
edges.

**A flat zero like that is an artifact, not a measurement**, and checking why produced something
more useful than the original question. The gallery's project references read:

```
ControlGallery -> WinUI.Direct3D12 : unresolved,
  "Unsupported reference metadata: AdditionalProperties=TargetFrameworks="
ControlGallery -> WinUI            : unresolved, same metadata
```

`SourceAnalyzer` deliberately refuses to bind a `ProjectReference` carrying `AdditionalProperties`,
and that is the cross-target-framework pinning pattern this codebase uses for **every** WinUI
reference. Without a bound source compilation, no callee resolves: **2,003 of the gallery's 3,639
call edges are unresolved, 55%.**

**Decision: the 26 device-bound files stay gated by the native gallery profiles and their JSON
receipts, unchanged.** Nothing here argues for a different gate; what is recorded is that the gate
**cannot currently be audited from the graph**, and what would have to change first — either
teaching the resolver to bind a reference whose `AdditionalProperties` only pin a target framework,
which is the single pattern in use, or adding the native projects to `semanticReferenceProjects`,
the mechanism the source policy already has for SharpGLTF.

This is also a **coverage limit of the layering rule built in M2.3**, now recorded on
[reader-layering.md](reader-layering.md): it is blind across exactly those pinned references, so a
cross-repository layering question cannot be asked of it today. Neither M2.3 measurement is
affected — BMT's scope is one project and already reported its 2.6% unresolved share, and shared's
`Media` references `Core` plainly — but that was checked rather than assumed.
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
