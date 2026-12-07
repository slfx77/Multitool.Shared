# Native viewport ownership

The native viewport mounting, surface sizing, frame scheduling and retirement
design is extracted from BethesdaMultitool's owned BethesdaSceneViewerControl and
BethesdaSceneViewerGraphicsContext12 implementation (Copyright (c) 2026 slfx77).
The donor snapshot is validation commit 8d868e72d4bc659aa68d318c5224519331d80071.
The native host now uses the repository root [0BSD license](../../../LICENSE)
under the owner's authorization and the bounded
[ownership review](../../../docs/owned-source-licensing.md#completed-scope-remaining-shared-application-adaptations).
The former first-party MIT text remains in Git history. The host's contracts,
session, automation and retirement helpers are owned Shared code under the same
license.

Shared contains no Bethesda shader, tonemap, water, scene or controller policy.
The adapter supplies graphics leases, actual surfaces and the real native frame.
Separate graphics dependencies and their notices remain with that adapter.

## Frame-driven camera input

`ViewportCameraInput.cs`, `ViewportCameraInputOptions.cs`,
`ViewportCameraInputPolicy.cs`, `ViewportPointerBinding.cs`,
`ViewportKeyCommand.cs`, `ViewportKeyCommandEventArgs.cs` and
`ViewportClickEventArgs.cs` adapt the World tab camera input of
BethesdaMultitool: `WorldView3DControl.Input.cs` (key table, first-press latch,
look and right-click gestures, wheel), `WorldView3DControl.Frame.cs` (camera
sampled after the frame-slot wait), `WorldView3DControl.Lifecycle.cs` and
`WorldView3DControl.xaml.cs` (focus, click limit) under
`src/BethesdaMultitool/App/Controls/WorldView3D`, `App/Helpers/TextEntryFocusGuard.cs`,
and `Core/Formats/Nif/Rendering/Camera/FlythroughCameraController.cs` (look
gain, key axes, update order). Core's `Presentation/FrameDeltaFilter.cs` adapts
`Core/Formats/Nif/Rendering/Camera/FrameDeltaFilter.cs`. The donor snapshot is
commit 521559b8e5b2c148381fb4238033ba12092a7b37.

BethesdaMultitool adopted Zero-Clause BSD in commit
7e6e7cfc244ded08541f3ed8505a60de1b23d08a, before that snapshot, and its path
history names the owner, slfx77. These adaptations therefore carry the
repository's 0BSD identifier and need no separate permission notice. The
input imports no third-party code, and its tests describe the behavior without
copying the donor's test suite.

## Scene render pane

`SceneRenderPane.cs` and `SceneRenderPaneSections.cs` follow the Render section
of BethesdaMultitool's model viewer pane: a level-3 semibold heading, the
capture command stretched to the pane's width beneath it, then the output
settings. The donor is the "Render PNG" block of
`src/BethesdaMultitool/App/Tabs/NifConverterTab.xaml`
(`NifViewerRenderSectionHeader`, `NifViewerCaptureNativePngButton` and the
settings after them) at BethesdaMultitool commit
`d043841be54f65c27a3552c56b64ae280ef35e68`. The pane adds a Camera section, the
rule that a section without shown content collapses with its heading, and the
reason shown when the viewer cannot save its picture; those are Shared's own.

BethesdaMultitool is Zero-Clause BSD and the donor file's path history names the
owner, slfx77, so the pane carries the repository's 0BSD identifier. Only the
arrangement is taken: no markup, caption or handler is copied, the pane holds no
Bethesda render setting, and its content comes from the hosting application.
