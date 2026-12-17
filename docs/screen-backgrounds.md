# Screen backgrounds

Some classic engines paint an image into the frame buffer before they draw the scene: Redguard's sky band
(RG.EXE paints it every frame, then draws the world over it without a clear), Arena's chasm water and, once read,
Daggerfall's skies. Neither the presenter's clear color nor `SceneSkyProjection` (camera-centered sky geometry) can
express that. A screen background is the generic capability for it: a consumer image drawn first in every frame, over
the whole viewport and behind all geometry. Shared knows no palette, screen mode, sky or game; what the image depicts,
its size and when it changes stay the consumer's.

## Contract

`IScreenBackgroundSource` (`Slfx77.Multitool.Core.Presentation`) has two members a renderer calls and two it reads:

- `Describe(in ScreenBackgroundRequest)` returns a `ScreenBackgroundImage`: a width and height of 1 to 4,096 texels
  (`ScreenBackgroundImage.MaximumDimension`) and a 64-bit content key. It is called once per drawn frame, on the
  renderer's thread, before any command is recorded. It must be cheap, pure and allocation-free.
- `Fill(in ScreenBackgroundRequest, in ScreenBackgroundImage, ScreenBackgroundPixels)` writes every pixel of every row.
  The renderer calls it only when the described size or key differs from the image it last uploaded and submitted, so
  a source must change the key whenever its pixels change at the same size.
- `FramesPerSecond` (finite, 0 to 1,000) and `FirstFrame` (nonnegative) declare the source's clock; see below.

A request carries the target's pixel size (1 to 16,384 a side), the `CameraFrame` the renderer draws the frame with, in
document coordinates, and the background frame counter. The same request must give the same description and the same
pixels. A live view (UI thread) and an offscreen capture (its own thread) may call one source at the same time, so a
source holds immutable state only. A source owns no native resource; Shared never disposes it.

`ScreenBackgroundPixels` lends rows of `uint` pixels: red in bits 0 to 7, green 8 to 15, blue 16 to 23, alpha 24 to 31,
so the bytes in memory are R, G, B, A. The color bytes are display sRGB values, such as a palette's own bytes, and reach
the screen unchanged; alpha is ignored and the image is drawn opaque. `ScreenBackgroundPixels.Pack` builds one pixel.
Rows may be padded (`RowStride`); the padding is never drawn. Rows are not cleared before a fill.

## Sampling

Each target pixel shows exactly one texel, chosen per axis by `ScreenBackgroundSampling.SourceIndex`:
pixel `p` of a target `V` pixels long shows texel `floor((2p + 1) I / 2V)` of an image `I` texels long, the texel under
the pixel's center. There is no sampler, no filtering and no derivative. An image of the target's own size maps texel for
pixel, which is how a consumer that computes its image at the viewport's resolution draws it exactly; a larger target (an
offscreen capture reaches 16,384 pixels a side) is drawn from an image computed at a capped size and stretched by this
map. The shader evaluates the same expression in 32-bit unsigned integers; the product is at most 32,767 times 4,096,
below 2^27.

The texture is `R8G8B8A8_UNorm_SRgb` and the scene's target is `B8G8R8A8_UNorm_SRgb`: the view decodes the bytes and the
target encodes them back, the scene's own convention. With four samples every sample of a pixel receives the same value
and the sRGB resolve of four equal samples returns it. Byte exactness is measured, not assumed: the WARP tests draw every
value of every channel at one and four samples and require every byte back, on WARP and on the preferred adapter.

## Declaring one

- A world scene declares it on `WorldSceneDocument.ScreenBackground`. `NativeWorldScenePresenter` passes it to the scene
  it opens.
- Any `NativeSceneView` user passes it on the appearance it opens the scene with:
  `appearance.WithScreenBackground(source)`. Camera and fill changes keep it (`WithCamera`, `WithWireframe`). A shown
  scene keeps the presence it was opened with: `SetAppearance` refuses an appearance that adds or removes a source.
  `FromCaptureState` and `NativeSceneCaptureRequest.FromState` carry none, since a portable state cannot hold a live
  object.
- A capture names it through `NativeSceneCaptureRequest.Appearance` and draws opaque: a request with a source and a
  `BackgroundAlpha` below one is refused.

## Clock

The background frame counter is an integer, as an engine's frame counter is.

- Live: `NativeWorldScenePresenter` starts its counter at the first shown source's `FirstFrame` and advances it by one
  `FramesPerSecond` times a second with a dispatcher timer, only while the scene has presented and the pane is active. It
  never resets the counter while the presenter lives: not for a new presentation, a display recomposition or another
  source, as a game that never resets its counter keeps counting across worlds. A busy UI thread coalesces ticks. A
  source at zero frames a second starts no timer. `NativeWorldScenePresenter.BackgroundFrame` reports the counter.
- Any view: `NativeSceneView.SetBackgroundFrame` sets the counter of the shown scene and of every scene the view shows
  later; until a host sets one, a scene draws its source's `FirstFrame`. A change draws one more frame of a scene with a
  screen background; it resets no presentation proof or inspection evidence and requests no continuous frames.
- Capture: `NativeSceneCaptureRequest.BackgroundFrame`, or the source's `FirstFrame` when null. A capture is a pure
  function of its request.

## Frame order

Per frame, during staging (before recording), the renderer builds the request, calls `Describe`, grows the texture when
the image does not fit, and calls `Fill` into managed rows at the copy pitch only when the size or key changed; the rows
then go into one of two upload banks, the one the last submitted copy did not read. The texture holds an image only once
the recording that copied it was submitted. During recording:

1. As before: geometry enlistment, texture uploads, scene bindings.
2. The color and depth clear, as before.
3. New: when a fill was staged, the copy from the bank into the texture between two barriers; then one full-target
   triangle with the pass's own root signature (four constants: image width and height, target width and height; one
   view) and pipeline (no blending, depth test and writes off against the scene's bound depth target, the scene's sample
   count). The view sits in one descriptor the scene's own heap reserves, so no heap changes.
4. New: the scene bindings are restored.
5. As before: scene draws, blend fragments, transmission snapshot, selection outline, resolve, readback.

Geometry draws over the background with depth as before; pixels no geometry covers keep it. Inspection (picking) never
sees it. A scene without a source creates no pass, compiles no program, reserves no descriptor and records exactly the
commands it recorded before screen backgrounds existed.

## Budgets, lifetime and failures

- The texture and both banks only grow: in whole 64-texel columns and 16-row bands, and by at least a quarter, so a
  window dragged larger does not replace them every frame (8 replacements from 800 to 3,840 pixels wide instead of 48).
  They are charged to the texture budget the scene's own textures leave; an image beyond it fails the frame, naming the
  source type.
- Growing waits for every submitted GPU use before it releases the old texture and banks and rewrites the view. The pass's
  resources retire with the renderer's other children after GPU retirement.
- No silent fallback: a source that throws, describes an image without a valid size, or declares an invalid clock fails
  the frame like any staging failure; the world presenter shows its existing failure message and a capture throws.
- Device loss adds nothing to recover: a later presentation builds a new renderer and pass from the same immutable source,
  and the presenter's counter continues.

## Tests

- `ScreenBackgroundSamplingTests`, `ScreenBackgroundImageTests`, `ScreenBackgroundRequestTests` (Core): the map worked
  from its definition (with the corner rule as a control), the limits, the key semantics, the row layout and the clock
  checks.
- `SceneScreenBackgroundUploadStateTests`, `SceneScreenBackgroundPipelineTests`, `WorldSceneBackgroundCounterTests`
  (Direct3D12, headless): when a fill happens and which bank it uses, the capacity rule, and when the counter starts, runs
  and stops.
- `SceneScreenBackgroundShaderGpuTests` (Direct3D12, WARP and the preferred adapter): the production program, root
  signature, pipeline and draw recording, with every pixel compared against the map and every byte against the sRGB round
  trip.
- Not run in Shared's test projects: the renderer integration (banks, key cache, command order and the unchanged command
  list of a scene without a source). The ControlGallery's native scene probes record every capture's SHA-256; run them
  before and after a renderer change and compare the hashes of captures without a screen background. Consumers prove
  it end to end; BethesdaMultitool runs its classic capture gate over every accepted set.
