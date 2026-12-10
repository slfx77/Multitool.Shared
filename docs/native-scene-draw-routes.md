# Application shaders in the native scene host

The scene host can route selected source primitives to application shaders while
retaining Shared's pose sampling, camera, draw ordering, source ownership,
capture, submission and retirement. This extends the existing renderer; it does
not create another viewport or animation clock.

## Registering a route

Set `NativeSceneInput.DrawRouteFactory` for direct preparation or capture. Set
`NativeScenePresentation.DrawRouteFactory` when using `NativeScenePresenter`.
Both paths carry the factory through `PreparedScene` into the same renderer.
`NativeWorldScenePresenterOptions.DrawRouteFactory` receives the exact complete
composed world document and follows that same preparation and retirement path.

```csharp
new NativeSceneInput(document, sceneIndex, sourceOwner)
{
    DrawRouteFactory = () => new GameDrawRoute(document)
};
```

The factory returns a fresh, uninitialized `IDirect3D12NativeSceneDrawRoute`.
Creating it must not allocate native resources. Shared calls it on the native
owner thread and retains the result before reading its declarations or calling
`Initialize`. Its `Document` must be the exact input document by reference.
CPU preparation never invokes the factory. An explicit factory enables
structurally validated source-geometry retention; ordinary inputs retain their
existing strict behavior. Material and animation capability checks still apply.

The original `CreateInSourceCoordinates(document, sceneIndex, sourceOwner)`
signature remains available. Its new overload takes the required factory before
`sceneIndex`, preserving existing calls with a null third argument.

## Source bindings and posed geometry

Each `NativeScenePrimitiveDrawRoute` names a mesh and primitive by original
ordinal. Bindings name an attribute ordinal and an additional input slot from
1 through 31. Names are not identities. Binding lists are copied, slots must be
unique, and one attribute may feed more than one slot.

Shared stages complete source strides without numeric, color-space or padding
conversion. Vertex streams copy directly; Point streams gather through the
explicit vertex-to-point map. Face and FaceCorner streams require an explicit
lowering implementation and are rejected by this binding profile. Strides over
the native input assembler's 2048-byte limit are also rejected.

Placements of the same source primitive share immutable attribute ranges.
Uploads use bounded 64 KiB chunks and the existing packed upload allocator.
Adapter-reported allocation is preflighted and charged against the same geometry
budget as the transactional pose buffers and selection outline.

`NativeSceneDrawContext.BindGeometry()` binds posed slot zero, the requested
source streams and original indices. `NativeSceneVertexLayout` describes all
fields in the existing 152-byte Float32 posed-vertex layout: world position,
normal, color, authored tangent/bitangent and each prepared material UV channel.
The stock pipeline uses the same constants. Additional source streams retain
their independently declared layouts.

Read `context.NormalStatus` before interpreting the normal field. Unlit materials
can have zero prepared normals even when the source contained normals. Undefined
or surface-derived outcomes require an implemented fallback or explicit refusal.
Exposing the field does not change material admission or enable game lighting.

An application that consumes those directions can declare
`NativeSceneNormalPolicy.Source` in the four-argument
`NativeScenePrimitiveDrawRoute` constructor. The original three-argument
constructor keeps `Material` policy. Requests identify exact mesh/primitive
ordinals, so another primitive sharing the same unlit material keeps its ordinary
normal policy. Materials, source vectors and pose positions remain unchanged.

The renderer evaluates requested normals through the existing normal evaluator,
including absolute morphs, complete skin palettes and camera-affected joints.
It shares the existing two-workspace `PresentedNormalBytes` allowance with
camera-dependent normal preparation. Requests do not manufacture missing
directions, suppress singular-map diagnostics or replace flat-surface policy.
Inspect `NormalStatus` in both color and inspection callbacks before use.
This supplies shader inputs; the application still implements and validates its
own lighting equation.

Portable consumers can use `SceneNormalEvaluator.CreateForSourcePrimitives`
with a snapshotted list of original mesh/primitive ordinals. Default construction
and an empty selection preserve material-driven evaluation. Invalid or duplicate
identities fail during preparation; subsequent caller-list changes have no effect.

## Prepared material resources

After setting its own root signature, a route can call
`context.BindMaterialTexturesAndSamplers(textureRootParameter, samplerRootParameter)`.
Declare distinct contiguous SRV and sampler tables, each with the length in
`NativeSceneMaterialLayout`. `NativeSceneTextureRole` defines their stable slot
order. The application chooses root parameters and shader registers.

The helper binds Shared's existing shader-visible heaps and the current
primitive's prepared material tables. It performs no upload, image decoding,
sampler allocation or source acquisition. Other CBV/SRV/UAV or sampler heaps
cannot remain active alongside those tables. Resources are borrowed for the
callback and retain the renderer's existing retirement rules.

Color roles use sRGB views; data roles use UNORM views. Missing bindings use the
existing white image/default sampler. They remain absent in the source material;
the white fallback is not an authored neutral normal map. Consult binding
presence before sampling optional effects. These tables do not expand supported
material, topology, animation or shader-displacement capabilities.

## Recording and ownership

The route owns its complete root signature, pipelines and application resources.
Reuse `ShaderPipelineResources` and the existing shader compiler. Default color targets
use `B8G8R8A8_UNorm_SRgb` with the admitted sample count and `D32_Float` depth.
Inspection uses single-sample `R32G32B32A32_UInt` and `D32_Float`.
Disable blending explicitly for integer targets: the pinned Vortice
`BlendDescription.Opaque` preset still enables One/Zero blending.

### Whole-scene display-space arithmetic

Legacy programs that blend original display RGB can explicitly declare
`NativeSceneColorDomain.DisplaySrgbOpaque` on the input or presentation. World
presenters accept the same immutable declaration in their options. This selects
`B8G8R8A8_UNorm` for color views, pipelines and multisample resolves; shaders
output display RGB directly. `context.ColorDomain` and `context.ColorFormat`
describe the active callback. Integer inspection remains unchanged.

Every selected primitive must have an application route, including currently
hidden geometry. Mixed stock draws, stock split blending (`SceneAlphaMode.Blend`),
transmission and separate screen-background sources are refused. Source material
state is never rewritten to gain admission. Existing ordering, deformation and
material capability restrictions still apply; this color contract does not
establish a game's draw order or shader equation.

Capture requests must explicitly select the same domain, `BackgroundAlpha = 1`
and `IgnoreOutputAlpha = true`. Output retains display-encoded RGB and forces
alpha to 255 without unpremultiplying it. Transparent requests are refused;
existing transparent thumbnail recipes retain the default linear-light domain.
Background and selection colors keep their existing linear UI definition and
are encoded before display-domain blending. Texture SRV interpretation does not
change: a program needing original display texels must explicitly use the
existing raw texture binding rather than reinterpret all source textures.

The shared thumbnail identity includes the color domain and renderer revision.
Applications must also identify their program revision in their existing source
recipe key; delegate identity is not a persistent shader identity.

Callbacks receive corrected projection and lighting, sampled material factors,
winding, wireframe policy and an explicit pass. Preserve ordinary, opaque-only
and soft-only coverage when those passes apply. Native contexts and handles are
borrowed; do not retain them, evaluate the borrowed pose, submit, reset or close
the recorder. The bound internal color target can differ from
`context.Frame.ColorTarget`, which may be the final resolve target.

After each routed draw Shared restores its heaps, roots, targets, topology,
viewport, scissor, blend factor and stencil reference. Following ordinary draws
then supply their own pipeline, constants, descriptors and geometry. A callback
failure faults the operation; there is no stock fallback after partial recording.
The route and attribute pages remain owned through proven native retirement,
including initialization and recording failures. Source release follows cleanup.

## Inspection and limits

Applications may select `NativeSceneDepthFormat.D24UnormS8` for sources whose
raster bias uses normalized 24-bit depth. The existing `D32Float` default remains
unchanged. Set the same depth declaration on the input and capture request, or
on the scene/world presentation. Shared uses it for color-pass and inspection
depth resources, views, multisample admission and pipelines. A draw route must
use `NativeSceneDrawContext.DepthFormat` for its own pipelines. Unsupported
formats are rejected rather than replaced; capture identity includes depth.
This selects D3D12 storage and bias units, not another GPU's exact interpolation
or quantization rules.

An optional `NativeSceneDrawSchedule` combines genuine Blend/Additive/Subtractive
placements in decreasing
`distance(eye, authoredPlacedSphereCenter) - authoredSphereRadius` order. Equal
distances use the application's explicit effective submission order. The
declaration is bound to the exact document, scene and original instance tuples,
including hidden placements. It requires complete application coverage; each
Blend, Additive or Subtractive primitive declares
`NativeSceneBlendSubmission.Complete` and receives one Color callback instead of
stock split blending. Inspection follows the same order while retaining original
integer identities. Static scheduling rejects animation and presentation changes
that invalidate its spheres. Opaque texture-bucket order is not inferred. Set the
capture request's `DrawScheduleDigest` to the acquired declaration's digest.
World factories may return null for compositions with no transparent placements.

The schedule may also declare `BackgroundInstanceIndices`: every primitive of
one static, identity-placed `IsSky` mesh, in effective source submission order.
Its opaque/masked draws precede its combined transparent draws. Shared adds the
camera translation once and uses the ordinary camera projection; the adapter
must remove any source anchor before declaring this phase. Depth and, for D24,
stencil clear before the first world draw, preserving the background color.
Every primitive still requires an application route, and transparent background
primitives remain in the complete transparent-entry declaration. Backgrounds
remain excluded from world picking. Multiple background placements, child
graphs, animation and other presentation corrections are refused. An empty
background list retains the existing stock-sky behavior and schedule digest.

`RecordInspection` must preserve the color draw's positions, index order and
coverage. Write `uint4(instanceIndex + 1, originalTriangleIndex + 1,
asuint(projectedDepth), asuint(rasterTestDepth))`. Depths must be finite in
the zero-to-one interval; all-zero is the clear sentinel. Respect the supplied
face filter and translated viewport. Inspection uses the existing guarded
recorder without advancing animation, camera or presentation counters.

`NativeSceneCapture.CaptureWithInspectionAsync` also calls `RecordInspection`,
once for each visible non-sky primitive of a whole frame. The bound target is the
capture's full-size integer target, `Framing` is the color pass's framing,
`ViewportTranslation` is zero and the face filter is `Both`. One depth buffer is
shared by every draw rather than cleared for each node, so a route must write
depth for every pixel it reports, as the stock and palette light entries do.

Shader displacement is not admitted: CPU bounds, collision and candidate
filtering still describe the supplied pose. Richer source materials, game
extensions, full application adoption and rendering parity require their own
implemented adapters and evidence. The external sample at
`tools/Slfx77.Multitool.NativeRendering.Sample/SourceAttributeSceneRoute.cs`
exercises a deliberately narrow opaque, unlit source-color route beside an
ordinary stock primitive.

Its `CreateTexturedDocument()` fixture additionally exercises an opaque Lambert
primitive with a base-color image and Shared's posed normals, alongside the same
unlit stock primitive. The sample deliberately chooses its source color instead
of its blue portable fallback factor. It refuses unsupported maps, material
effects and undefined/derived normal profiles. Exact default-value admission has
a local S1244 exception: a tolerance would silently admit unsupported effects.


## Recorded verification

Source `f378210c` passes 17 portable cases and four windowless native cases.
The public sample draws red from its padded source stream beside stock green,
with zero blue fallback pixels. Both are inspected at two translated poses;
the custom draw retains the original triangle word despite a degenerate prefix.
Cancellation permits a subsequent query. Failures after real pipeline creation
and after draw recording retain their original exceptions and release the route
before the source. This demonstrates root/pipeline/geometry restoration, not
independent perturbation of every other state binding. The source probe counts
release effects rather than disposal invocations. See the
[receipt and remaining limits](validation/shared-native-scene-draw-routes-20261017.json).

The subsequent posed-vertex/material change passes nine memory-layout cases and
six windowless native cases. Two additional native captures use the prepared red
texture with opposing light directions. Every pixel in independently specified
1,200-pixel interior regions matches the expected sRGB red levels (255 and 137);
the following unlit green draw remains 255. This verifies the base-image binding,
defined posed normals and subsequent stock rendering. A constant one-pixel image
does not establish UV addressing, filtering or every texture role's rendering
parity. See the [material-binding receipt](validation/shared-scene-material-bindings-20261017.json).

`ScenePresentationWorkspace.CreateForPose` also retains the pose evaluator’s explicit source-geometry policy, including independent rest-bound evaluation. The [presentation repair](validation/shared-source-geometry-presentation-20261017.json) preserves strict ordinary constructors; metadata retention still does not admit rendering or interchange features.

## Palette light route

Shared ships one application route of its own, `ScenePaletteLightRoute`, for materials carrying a palette light program
(classic per-point light rows, tables, haze and palette decode). Register `ScenePaletteLightRouteFactory.Create` as the
presenter's `DrawRouteFactory` for every source; a document without programs gets an empty route (stock drawing, but the
routed admission, which retains source geometry and materials). It reads the frame
camera through `NativeSceneDrawContext.UncorrectedEye`, `UncorrectedForward` and `IsPerspective`, which no sky or
billboard correction rotates. See
[palette-light-tables.md](palette-light-tables.md).

## PS1 GPU route

`ScenePs1GpuRoute` draws documents whose materials carry a `ScenePs1GpuProgram`: packet colour in screen space,
affine or perspective texel addresses, the 0/253/254 texel classes, the four ABR blends and the 4x4 dither, on a
display-encoded target when the programs say so (`ScenePs1GpuRouteFactory.ColorDomain`). Register
`ScenePs1GpuRouteFactory.Create` as the presenter's `DrawRouteFactory`; a document without programs gets an empty
route. When its primitives carry `ScenePrimitive.Ps1Ordering`, every pixel writes its face's ordering-table key as
depth under a strictly-less test (D32 targets only), so faces cover one another as the console's painter left them,
the sky included; the keys read `UncorrectedEye` and `UncorrectedForward`. GLB and .blend writers ignore programs and
ordering records alike.

A program's `Kind` chooses its arithmetic, one kind per document. `ScenePs1GpuSurfaceKind.Packet` is the console's
packet arithmetic above. `ScenePs1GpuSurfaceKind.Display` (`ScenePs1GpuProgram.CreateDisplay`) draws revision-6 (PC
and Dreamcast) surfaces as NeversoftMultitool's v6 route does: the portable linear `COLOR_0` is converted to display
values per corner and interpolated perspective-correct, the pixel multiplies the texel (the material's own texture and
sampler, white when untextured) by it in display values and returns the product linearized, and Shared's sRGB target
encodes it once. Coverage is the material's Opaque or Mask cutoff, and a Mask surface is textured; the BaseColor
factor is one, and `COLOR_0` lies in [0, 1] with W 1, as the original's 8-bit colours do (a corner source's colour may
be any finite value). There is no 128-neutral scale, quantizing, dither, blend rate, ordering or sky layer; its
primitives need neither packet stream and are neither skinned nor morphed; and a sky node and
`ScenePs1GpuRouteOptions.InspectionFill` are each refused for a Display document by name.

An engine that rewrites corners every frame (colour pulses, texture wibbles, sprite corners, engine lighting) passes
a supplier of `INativeScenePs1CornerSource` to `ScenePs1GpuRouteFactory.ForDocument(document, corners)`. The
factory calls the supplier once per route, so each route owns its source. The source names the primitives it touches
and the channels it replaces (`ScenePs1CornerTarget`: clip position, corner colour, texel address); each route reads
them once, when the factory runs, and they must be the same every time. For each placement of those primitives in
each recording the route calls `Write` on its own host's thread with the presentation clock
(`ScenePoseWorkspace.PresentationTimeSeconds`, which keeps running across clip loops), the borrowed pose, the node's
world matrix, the draw's view-projection and framing, and the corners to fill. A caller that builds its own factory
around `ScenePs1GpuRouteFactory.CreateRoute` and hands one source to every route shares it between hosts (a live view
and a `NativeSceneCapture`), which may call `Write` at the same time; such a source must tolerate concurrent calls.

`World * ViewProjection` places the authored corners of a rigid placement only. A skinned or morphed placement takes
its posed data from the frame's `Pose`: `GetWorldPositions(InstanceIndex)`, the palette `GetSkinMatrices` returns
for `Instances[InstanceIndex].SkinIndex`, `GetMorphWeights(NodeIndex)`, and `ClipIndex` with `SampleTimeSeconds` for
the drawn clip. A replaced position is a clip position, drawn exactly as written, so a CPU twin of a GPU vertex stage
draws as that stage did; channels not replaced draw from the stored streams. The corner colour means what the
primitive's program kind reads: for a packet program it is the packet colour the packet arithmetic reads; for a
Display program it is the portable linear colour that replaces `COLOR_0` before the conversion to display values, so
a revision-6 colour pulse arrives through it.

The values go into a bounded upload ring of one block per frame slot, sized for every placement of the touched
primitives and budgeted by the device's measured allocation; untouched primitives are never restaged
(`ScenePs1GpuRoute.CornerStatistics`). `ScenePs1GpuRouteOptions.InspectionFill` adds NeversoftMultitool's inspection
fill to the colour pass; it is off by default because the console does not draw it.
