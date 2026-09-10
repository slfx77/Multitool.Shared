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
after the device owner establishes a safe boundary. After proof, each independent
owned resource gets a disposal attempt even when another throws. Failed Dispose
instances remain in a retired retry collection and never return to rendering.
The adapter remains responsible for honoring its own internal disposal contract;
retaining its instance cannot repair an internal early-disposed flag.

The first consumer keeps Bethesda scene assembly, shaders, tonemap/water passes,
camera gestures, animation UI and capture/readback policy in its adapter. Shared
contains the actual reused panel/scheduling/lifetime code, not a browser or a
second copy of the Bethesda renderer. AWT/NMT rendering and world picking are
separate, still-pending adoption work. The current candidate has focused ownership
tests and a normal WinUI build; native gallery/application acceptance is pending.
