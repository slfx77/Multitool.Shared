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

Shared `a48c9a3` passes the locked Windows gallery build (31 existing warnings,
zero errors). `MultisampleGpu01` passes 75 assertions and 17 captures using the
actual one/four-sample renderer: geometry and cutout coverage, independently
calculated sRGB/alpha values, Blend/Add, transparent transmission, live resize,
zero color-budget refusal, public straight-alpha output and mounted retirement.
All graphics leases are released, the native device is retired and the test
window exits zero. These are synthetic normalized scenes, not game-reader or
physical input evidence. Unsupported hardware fallback is not exercised by this
four-sample-capable device.

`MultisampleNativeBuild02` and `MultisampleNativeTests01` pass with zero build
warnings/errors and all 52 affected budget, thumbnail-identity and capture-pixel
cases, no skips. The first portable build could not obtain admission alongside
AWE; the sequential retry uses the unchanged 4 GiB default. Initial Windows
builds corrected two namespace imports; production assertions were unchanged.

AWE runtime `eb8c116` (documentation `0c036cb`) adopts this exact pin. Its locked
Windows Release passes with 26 existing warnings and zero errors. The actual
native CLI captures the installation-local NewsReporter model at verified idle
time zero, retaining the face-centered isometric framing, hair and headset.
The inspected 512-square PNG is 124,866 bytes, SHA-256
`e5fefcdbf13a80c06761830abbd428649d4f70219f2215656452cdca3dd187c2`.
PID32356 exits zero and is absent. Receipts: `MultisampleAweGuiBuild01` and
`MultisampleAweNativeCapture01`. The same runtime owns Models/Levels/Files previews;
no new interactive AWE workflow or private-corpus-wide parity pass is claimed.

This component does not close the remaining native viewer, actor coverage or
full application migration work. Other applications retain their recorded pins.
