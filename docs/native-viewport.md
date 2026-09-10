# Native viewport ownership

`NativeViewport` is a WinUI control owning an actual `SwapChainPanel`, composition
frame subscription, pixel sizing, presentation activity and per-panel surface.
It receives an explicit graphics provider and native renderer. Core and portable
Media contain no new GUI or GPU dependency.

The graphics provider's lease owns device/recorder lifetime and creates surfaces
bound to the actual panel. An application can supply one shared graphics owner
across viewers; the host must not create independent fence-value sequences for
one device. The Bethesda adapter preserves its existing single recorder and
per-device monotonic fence contract.

`NativeViewportSession` contains the ownership boundary exercised by the focused
tests. The test project compiles those exact sources without creating XAML or a
GPU; that test result is not native rendering acceptance. Backend readiness is
separate from actual successful Present. A returned frame can establish readiness
only for the exact unchanged source/presentation generation and current surface.
Callbacks queued by a retired owner cannot promote its replacement.

Unmounting stops composition callbacks and releases only the panel surface.
The renderer and graphics lease remain owned for remount. Containing-pane activity
can stop frames without unloading the visual tree. Final application closure
should call Dispose while native controls are still alive, through the existing
WindowLifetime owner; this component introduces no second window-close framework.

Before resizing or disposing native resources, the graphics lease explicitly
reports Drained, DeviceTerminal or Uncertain. A thrown fence wait alone is never
proof. Uncertain retirement keeps all potentially live resources owned and blocks
rendering and remount reuse. The caller must retain the session and retry cleanup
after the device owner establishes a safe boundary. After proof, the surface and
renderer each get a disposal attempt even when their sibling throws. The graphics
lease remains alive until both have completed, including any retry. Failed Dispose
instances remain owned and never return to rendering. A graphics-only retry does
not call a partially disposed lease's proof API again.
The adapter remains responsible for honoring its own internal disposal contract;
retaining its instance cannot repair an internal early-disposed flag.

`Core.Lifetime.RetiredResourceDisposal` contains the reusable dependency staging.
It accepts only `IDisposable` or owned release actions and has no platform API.
Same-stage actions are independent; a failed stage retains its later prerequisites.
New actions added during a release remain for a later pass and defer any later
prerequisite stages. Callers retain the collection while `HasPending` is true.
An action cannot transfer a new earlier-stage dependent once its prerequisite
stage has begun. The caller must establish execution/GPU retirement before using
this collection; the collection provides no fence or thread-drain proof.

The Bethesda graph applies those stages to bindings, texture workers/copy queues,
texture and geometry caches, their resolver, recorder retirements, descriptor
allocators, and finally the device. A failed device-removal attempt retains the
graph rather than substituting COM-wrapper disposal for completion evidence.
The native control stops scheduling after a failure; cleanup retry establishes
safe release, without automatically replaying or reopening a failed source.

The first consumer keeps Bethesda scene assembly, shaders, tonemap/water passes,
camera gestures, animation UI and capture/readback policy in its adapter. Shared
contains the actual reused panel/scheduling/lifetime code, not a browser or a
second copy of the Bethesda renderer. AWT/NMT rendering and world picking are
separate, still-pending adoption work.

## Integrated Bethesda consumer

The original and primary Bethesda workspaces consume Shared `1f420da`. The final
source candidate `1e319988` and clean recursive checkout `05a36033` build directly
from that recorded submodule plus the real DDX `805ef26` gitlink. Public locked
restore, normal Windows build and default publish pass. The cold build has no
errors, 17 existing imported SharpGLTF warnings and nine existing Bethesda warnings.
Assembly/PDB source identity, the single-file bundle and native MIT notices are
checked. Exact compiled bytes for 29 files and the Shared gitlink are integrated;
HEAD, README, unrelated working/staged edits and each target's DDX layout remain
unchanged. Root and independent post-transfer checks pass.

Three native gates pass 277 assertions against the final published executable. Five
rendered frames match the accepted donor exactly as decoded RGBA pixels: initial
pose, an animated pose at 1.2 seconds, seek-back, pane return and resized rendering.
The real Morrowind banner fixture includes its resolved DDS texture and preserved
companion. Switching between two different textured sources and back restores the
original pixels. Actual orbit, pan and wheel input each change rendered pixels;
pressing R after each restores the original image. Control identities remain
stable. Every owned process closes normally, with exit-code and HWND evidence,
and restores the user's settings and environment. The tested physical DPI is 96.

The earlier captured native candidate at Shared `a12cc51` passes 247 focused application cases on Linux and 172 of 173
additional worker, resource and source-contract cases, with one private Fallout
corpus test skipped. Shared Core passes 169 cases and portable viewport ownership
passes 21. The test scopes overlap and must not be added as a unique case count.
The published Linux executable passes 46 synthetic browsing, dialogue, actor and
TRI checks. Its normal build has 87 existing application/test warnings and no
errors; the broader diagnostic cleanup remains outstanding. That native candidate
differs from the Linux capture in one excluded WinUI lifecycle method, with a
separate source qualification. The later final Shared pin is not relabeled as
Linux execution of that capture.

Local receipts are under `TestOutput/pending-native-viewport/`:
`bmt-final-native-acceptance-v1.json`, `bmt-final-v1/acceptance-final.json`,
`integration-applied-v1/acceptance.json`, its independent/root verification,
`final-baseline-pixel-comparison-v1.json` and the separately scoped
`linux-acceptance-v1/acceptance.json`.
Private fixtures and rendered images remain external to tracked source.

The real two-host [gallery probe](native-viewport-probe.md) also passes in the
combined Shared graph: 11 actual native checks, a normal build with no warnings
or errors, exact source/PDB/runtime-copy checks and normal process closure. Its
receipt is `merged-gallery-v1/acceptance.json` under the same output root.
The separate [owned-device removal probe](native-viewport-device-removal.md)
passes seven actual native checks in the combined graph. Additional physical DPI,
arbitrary failure timing and recovery remain separate work. These checks establish host extraction and the
preserved Bethesda adapter path. They do not establish a shared normalized scene
renderer, AWT/NMT native parity, map/character adoption or inspection behavior.
The [retirement collection review](reviews-retired-resource-disposal.md) covers
all 15 authored production/test callables in its two files. Its later XML-only
merge preserves executable lines and is qualified separately from the tested
binaries. Other native sources and the full updated graph still require review;
the earlier scene/selection report does not cover them.
