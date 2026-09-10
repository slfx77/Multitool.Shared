# Optional native Direct3D12 backend

`Slfx77.Multitool.WinUI.Direct3D12` is an optional Windows project in the
WinUI family. It targets .NET 10 and Windows SDK 19041, with minimum 17763.
Applications that use ordinary shared controls do not reference it. Core
has no Windows or graphics dependency. The existing WinUI dependency on
Media remains; native presentation does not invoke an exporter or build GLB.

`Direct3D12Graphics` owns a hardware device on its creating UI thread. A
window supplies its panel-specific providers to the existing `NativeViewport`.
The shared host owns counted leases, renderers and surfaces. The graphics
owner remains alive between leases and retires only when explicitly disposed
after all hosts. It rejects further acquisition after final retirement begins.
Initialization is attempted once; this layer does not implement device recovery
or silently substitute software rendering.

The library owns composition swap chains, render targets, a serialized direct
recorder and a completion fence. It records each native owner before the next
fallible operation. Submitted work stays owned until the actual fence completes
or the device reports removal. An uncertain wait retains prerequisites. Failed
child cleanup blocks later dependency stages and can be retried by the owner.
Native thread checks occur before changes to resources or ownership counts.

Backend renderers record through `BeginFrame` and submit with `Present` for
the exact same surface. The recorder is borrowed and must not be submitted
independently. A frame failure stops the existing shared host and releases its
surface after graphics retirement. Its renderer and counted graphics lease remain
owned until final disposal. Retirement closes an unsubmitted recording without executing
its transitions, allowing a sibling host to reuse the recorder. A close failure
retains the recorder and reports uncertain retirement. The native runtime's
[Close](https://learn.microsoft.com/en-us/windows/win32/api/d3d12/nf-d3d12-id3d12graphicscommandlist-close)
and [Reset](https://learn.microsoft.com/en-us/windows/win32/api/d3d12/nf-d3d12-id3d12graphicscommandlist-reset)
contracts determine admission; a failed close is not treated as a valid reset.
The library's development-only friend assembly observes native
objects for the explicit removal gate; the removal command and generated-color
drawing remain in the control gallery. There is one implementation of device,
queue, fence and swap-chain ownership used by that gallery and future scenes.

This extraction is under validation. Prior native gallery receipts remain bound
to their original implementation. New normal and device-removal runs must pass
against this project before adoption. The current extraction does not draw a
SceneDocument, replace AWT or NMT viewers, or establish material/scene fidelity.
The portable ScenePoseEvaluator is the next rendering input. Native scene work
still includes exact float attributes, 32-bit indices, pose buffers, materials,
textures, explicit normal policy, camera/picking, captures and source retirement.

The library retains the extracted MIT provenance and dependency license texts
beside its project. Package versions are centrally pinned. The gallery references
this project and no longer owns a second device or surface implementation.
