# Portable camera frames

`Core.Presentation.CameraPose`, `CameraLens` and `CameraFrame` define the shared
camera math for native scene rendering and future inspection. They do not depend
on WinUI, a graphics implementation or game classes. The immutable frame retains
the caller's pose and lens; resizing creates a frame with a new aspect ratio.
Navigation and language changes need not replace either camera value.

The view is right-handed, with row-vector `View * Projection` composition and
Direct3D depth zero at the near plane and one at the far plane. The implementation
uses .NET's [perspective projection](https://learn.microsoft.com/en-us/dotnet/api/system.numerics.matrix4x4.createperspectivefieldofview?view=net-10.0)
and [orthographic projection](https://learn.microsoft.com/en-us/dotnet/api/system.numerics.matrix4x4.createorthographic?view=net-10.0).
An explicit forward direction and up hint determine the camera orientation; no
Y-up/Z-up conversion, units, game scale, orbit target or named view is inferred.
Isometric and trimetric presets remain explicit orthographic orientations.
Bethesda's existing reversed-depth camera is a separate backend profile.

`CreateRay` uses the frame's actual rounded projection scales. Coordinates are
normalized from the viewport's top-left corner. A pixel center is
`((column + 0.5) / width, (row + 0.5) / height)`; callers account for the actual
viewport and DPI before requesting a ray. Perspective rays start at the eye;
orthographic rays start at different positions on its parallel view plane. Both
carry near/far distances along their direction. Inspection must enforce that
distance interval and separately apply source identity and visibility rules.

Finite direction normalization and cross products use double intermediates and
scaling. Input rejection covers non-finite/zero directions, parallel up hints,
invalid lenses and unrepresentable calculated matrices. Projection and combined
matrix coefficients must be zero or normal finite Float32 values: Direct3D shader
arithmetic can flush subnormal coefficients, which would otherwise let CPU ray
math describe a different projection. This admission rule does not guarantee all
subsequent geometry/shader arithmetic is free of underflow. Matrices, basis vectors
and ray origins remain Float32; these APIs do not supply floating-origin world
precision, reversed depth, asymmetric projections or exact arithmetic picking.

All operations are constant time and constant auxiliary space, with fixed-size
immutable result objects. There is no source enumeration, native call or hidden
frame loop. These types do not implement pointer controls, orbit/fly/walk/jump,
collision, selection history or application adoption. Those controls consume the
same camera frame after their own behavior and rendering checks.
