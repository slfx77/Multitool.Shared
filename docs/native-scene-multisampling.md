# Native scene multisampling

The shared playback and offscreen capture owners request four color/depth samples.
One sample remains available when the graphics device does not support the
required color, depth and resolve operations. Allocation or rendering failures do
not silently select a different quality level. There is no application setting or
environment switch. The internal one-sample path also supports deterministic
renderer comparisons.

This closes a concrete AWE rendering difference: its existing WebGL viewer
requests antialiasing and enables alpha-to-coverage on cutout materials. Existing
OMT color-keyed canvases and level sprites produce those materials. The resource
ownership and explicit resolve sequence follow Bethesda's native renderer within
Shared's existing device, frame recorder and retirement owners.

## Color, alpha and ownership

The owned multisample color target and single-sample resolve target use compatible
typeless BGRA storage. Resolving with the sRGB format averages color in linear
light; copying the resolved bytes to the borrowed surface preserves its format
and presentation owner. Matching multisample depth is separately owned. Resolve
occurs before the opaque transmission snapshot and before presentation/readback.
The snapshot's mip generation and integer picking targets remain single-sample.

Cutout coverage uses the authored alpha cutoff and a derivative-width smoothstep,
quantized to four sample bits and intersected with raster coverage. Constant-alpha
regions retain the inclusive cutoff. Covered ordinary cutout samples store alpha
one, avoiding a second multiplication by coverage in transparent captures. Blend,
additive and transmission retain their existing alpha equations. Hardware coverage
patterns vary between backends; this is not a claim of pixel-identical WebGL
output. In fully covered pixels, nearest-quarter coverage introduces at most
one-eighth coverage error before byte quantization.

All aligned color and resolve allocations share an explicit 320 MiB default
allowance; the caller's depth limit remains independent. The common viewport and
capture defaults allow 256 MiB of depth, including its multisample alignment.
Larger outputs remain subject to these hard limits rather than silently reducing
quality after allocation failure. New dimensions and both
budgets are admitted before replacing drained targets. Resource owners remain
reachable through partial initialization and failed disposal. The shared thumbnail
renderer revision invalidates previously cached captures for every consumer.

Picking retains center-sample raster identities and its authored hard alpha test.
An antialiased fringe alone does not create a new inspection hit.

## Acceptance

Implementation and focused actual-device acceptance are in progress. AWE adoption
and its exact built payload remain separate gates. This component does not close
the remaining native viewer, actor coverage or full application migration work.
