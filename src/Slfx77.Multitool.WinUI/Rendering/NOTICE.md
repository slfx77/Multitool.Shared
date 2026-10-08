# Native viewport ownership

The native viewport mounting, surface sizing, frame scheduling and retirement
design is extracted from BethesdaMultitool's BethesdaSceneViewerControl and
BethesdaSceneViewerGraphicsContext12 (Copyright (c) 2026 slfx77, MIT).
The donor snapshot is validation commit 8d868e72d4bc659aa68d318c5224519331d80071.
The original permission notice is retained in LICENSE.MIT.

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
repository's 0BSD identifier and need no separate permission notice; the
LICENSE.MIT above continues to cover only the native viewport extraction. The
input imports no third-party code, and its tests describe the behavior without
copying the donor's test suite.
