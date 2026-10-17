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

Application renderers use the public [Direct3D12RenderContext](native-programmable-recording.md)
for scoped preparation and recording. The production scene renderer uses that
same adapter; Shared retains internal `BeginFrame`/`Present` authority for the
exact surface. The recorder is borrowed and must not be submitted independently.
A frame failure stops the existing shared host and releases its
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

The extraction passes 11 native presentation checks and seven actual device-removal
checks at `a31abe8`. The separate lifecycle probe passes 12 checks at `fa63c81`,
including a failed unsubmitted frame, an independently progressing sibling, and
device reuse after both original leases close. The combined `7f3fd13` source with
the portable scene-pose evaluator passes a normal Windows build with no warnings
or errors and a fresh 12-check lifecycle run. Each run closes normally; source,
PE/PDB, deployed assemblies and license texts are recorded separately.

These checks use actual hardware presentation of generated colors and moving
rectangles. They establish native ownership and lifecycle behavior. ModelDocument
drawing, AWT/NMT viewer adoption and material/scene fidelity remain outstanding.
The portable ScenePoseEvaluator is the scene rendering input. Native scene work
still includes exact float attributes, 32-bit indices, pose buffers, materials,
textures, explicit normal policy, camera/picking, captures and source retirement.

Local receipts are `TestOutput/pending-direct3d12/acceptance-v1.json`,
`lifecycle/acceptance-v1.json` and `combined-7f3-v1/acceptance-v1.json` under that
directory. The combined gate verifies 563 source/configuration inputs, five
assembly/PDB pairs and 37 deployed notices. Portable pose tests remain bound to
their actual Windows/Linux `4ac81fc` source; input equivalence qualifies the merge
without relabeling those executions. Arbitrary recorder reentrancy, an actual
failing native Close and device recovery are outside these checks.

The acceptance results above retain the license terms of their recorded source.
The current owned implementation uses the owner's authorized 0BSD terms, with
donor provenance and genuine Vortice/SharpGen MIT notices retained. See the
[scoped disposition](owned-source-licensing.md#completed-scope-native-direct3d12-implementation).
Package versions are centrally pinned. The gallery references this project and
no longer owns a second device or surface implementation.
