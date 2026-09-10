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
separate, still-pending adoption work. The current staged candidate has Windows
Core/owner-test acceptance (168 Core passes, including nine retirement cases, plus
one existing symlink-privilege skip; 21 source-linked viewport-owner passes).
Normal WinUI and Bethesda builds, native gallery/application acceptance and the
changed portable Bethesda cleanup paths require their own final-source gates.
