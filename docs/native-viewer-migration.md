# Native viewer migration

The shared GUI uses native WinUI controls and native rendering. This requirement
supersedes the program's earlier instruction to consolidate AWT/NMT's WebView host
and HTML/JavaScript viewer as the common backend. AWT's look and feel remains the
visual baseline. Shared implementation reuse, separate application executables,
pinned submodules and portable processing remain required.

## Current boundary

The shared shell, settings, source controls, image controls, thumbnail gallery and
ordinary audio/video presentation use native WinUI. `NativeMediaPreview` composes
`MediaPlayerElement` and stock transport controls. AWT's accepted Archive selection
adoption uses its existing native `ListView` and the shared portable check controller.
The [native viewport candidate](native-viewport.md) extracts real panel, scheduling
and lifetime behavior with a verified Bethesda adapter. Its game renderer remains
application-owned; native AWT/NMT scene rendering is still outstanding.

AWT and NMT still render their 3D scenes with application-owned WebView/JavaScript
viewers. Bethesda already has native Direct3D 12 `SwapChainPanel` viewports and a
Win2D map canvas. Neither the shared neutral scene contracts nor a native window
around a WebView establishes shared native 3D rendering.

The unaccepted `SharedWebViewHost` and `AwtWebViewHost` worktrees retain their source
and evidence. Their adoption is paused; no candidate WebView pin has been applied
to the accepted applications. Existing working browser viewers remain available
until each native replacement passes its application gate. They are temporary
compatibility implementations, not a second permanent shared GUI backend.

## Implementation boundary

| Area | Native implementation target | Adapter responsibility |
| --- | --- | --- |
| Navigation, settings, tables, properties, text and hex | Shared WinUI controls, resources, keyboard behavior and automation peers | Schemas, grammars, values, reference resolution and supported commands |
| Audio, video and images | Existing shared native media/image controls, completed caller and bounded-source adoption | Decoding, source lifetime, loop/cue semantics and format options |
| Models and characters | Shared WinUI viewport with a Direct3D backend extracted from Bethesda; native camera, animation and inspection controls | Normalized scene construction, materials and explicit game rendering extensions |
| Maps and diagrams | Shared native 2D raster/vector/layer presentation and shared 3D viewport | World/cell coordinates, units, layer content, authored diagrams and source links |
| Export and processing | Portable Core/Media documents and executable operations, shared by GUI and CLI | Readers, source-specific policy and declared platform requirements |

Windows rendering belongs in the WinUI project family. Core must not reference
WinUI, Direct3D, WebView or application classes. Media conversion must remain
portable. Native previews should consume owned normalized scene data directly;
GLB serialization remains an export operation and must not become a mandatory,
potentially lossy intermediate for native presentation.

Microsoft documents `SwapChainPanel` as the XAML host for DirectX rendering and
Win2D's `CanvasControl` for native 2D drawing. These support the existing Bethesda
approach; they do not provide the game-specific scene renderer by themselves.
See [SwapChainPanel](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.swapchainpanel)
and the [Win2D quick start](https://learn.microsoft.com/en-us/windows/apps/develop/win2d/quick-start).

## Native donor boundary

Bethesda's `App/Controls/BethesdaSceneViewer/BethesdaSceneViewerControl` hosts a
real `SwapChainPanel`; its lifecycle owns frame recording, resolve/readback,
submission and presentation. `IBethesdaSceneViewerRenderSession12` supplies the
scene, animation time, readiness and synchronization boundary. These are the first
donors to evaluate for a native host with an explicitly supplied graphics owner.

Do not move the existing graphics classes unchanged into Shared.
`BethesdaSceneViewerGraphicsContext12` uses application singletons and caches
pipelines by `BethesdaGame`.
`GpuSwapChainSurface12` already includes HDR tonemapping and water/depth snapshot
behavior beyond surface ownership. Those passes and Bethesda scene types need an
application backend boundary. Preserve the current single-recorder and monotonic
fence rules when separating device ownership.

Deformation also requires explicit policy. Bethesda's native animation path can
automatically select dual-quaternion skinning, while the neutral glTF-style path
must preserve its linear weighted skinning behavior. Reusing the native host does
not authorize changing that algorithm, reducing influence sets or dropping matrix
and morph tracks. Its current pose evaluator decomposes rest matrices into TRS,
which cannot preserve every shared shear/singular/full-matrix case unchanged.
Camera raycasts in NMT currently support walking and ceilings;
object inspection is a new capability there and needs its own acceptance evidence.

Review the actual distributed dependencies when extracting these donors. In
particular, the pinned Win2D 1.4.0 NuGet package declares Microsoft's Win2D EULA;
its repository source license alone does not establish the package's terms. Keep
existing notices and obligations until the distribution review is complete.

## Extraction and adoption sequence

1. Inventory Bethesda's native viewport, device/surface lifetime, camera, picking
   and map machinery. Record application dependencies and imported obligations
   before extraction. Its current renderer is not assumed to implement every AWT
   or NMT animation/material path.
2. Extract the smallest usable native host and lifetime boundary, preserving an
   actual Bethesda caller through an adapter. Verify resize, DPI, device failure,
   cancellation, pane departure and window closure in the shared gallery and the
   actual application. A blank surface is only a host gate.
3. Connect the normalized scene model to the shared native renderer. Preserve full
   skin influences, hierarchy, instances, morphs, cubic and matrix animation,
   texture behavior and source metadata. Port rendering extensions explicitly and
   compare rendered output and sampled poses with existing application fixtures.
4. Adopt AWT Models/Levels first, then NMT's applicable viewers, while extending
   Bethesda's shared native adoption. Preserve AWT matrix sampling and NMT native
   pose/effect behavior. Replace camera, animation and inspection UI with shared
   native controls as those behaviors pass parity.
5. Extract reusable 2D map/layer presentation, source-bound inspection, selection
   history and coordinate-aware 2D/3D focus. Preserve Bethesda's visibility,
   occlusion and repeated-click rules. Add native character/dialogue presentation
   through the same contracts. Oregon Trail only receives applicable controls.
6. Remove superseded browser hosts, viewer assets and runtime dependencies from
   each application after all their actual callers, including capture commands,
   are migrated. Inventory other callers before removing a dependency. Optional
   exported HTML remains a separate output format, not an embedded GUI substitute.

## Acceptance

Each application retains its own workflow in
[application-migration-workflows.md](application-migration-workflows.md). A native
surface, static scene or successful export alone does not complete viewer parity.
Record the actual rendering backend in receipts; native desktop input against a
browser-hosted scene must not be labeled native rendering.

Require geometry, animation and material comparisons; exact and bounds picking;
duplicate placements; hidden/occluded objects; source replacement during rendering;
nonaccumulating deformation; camera continuity; repeated open/close and GPU resource
cleanup. Native controls and rendered-object navigation need keyboard access,
automation identifiers, theme/DPI/resizing and immediate localization checks.

Windows viewport capture and interactive rendering report their platform and GPU
requirements accurately. Existing CLI names, options, defaults, exit codes, JSON
and file outputs remain compatible. AWT's existing Windows STA/offscreen PNG
capture also preserves absolute animation time, explicit poses and reframing after
sampling; it is separate from portable model export. Portable processing and applicable Linux/macOS
behavior must remain independently buildable and testable without a browser or
Windows rendering dependency. Unavailable fixtures and backend gaps remain open.
