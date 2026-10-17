# Application shaders in the native scene host

The scene host can route selected source primitives to application shaders while
retaining Shared's pose sampling, camera, draw ordering, source ownership,
capture, submission and retirement. This extends the existing renderer; it does
not create another viewport or animation clock.

## Registering a route

Set `NativeSceneInput.DrawRouteFactory` for direct preparation or capture. Set
`NativeScenePresentation.DrawRouteFactory` when using `NativeScenePresenter`.
Both paths carry the factory through `PreparedScene` into the same renderer.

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
source streams and original indices. Position is float3 at byte zero of slot
zero. The external sample uses that documented position input and its explicit
source-color stream; it does not establish a general game shader ABI.

## Recording and ownership

The route owns its complete root signature, pipelines and application resources.
Reuse `ShaderPipelineResources` and the existing shader compiler. Color targets
use `B8G8R8A8_UNorm_SRgb` with the admitted sample count and `D32_Float` depth.
Inspection uses single-sample `R32G32B32A32_UInt` and `D32_Float`.
Disable blending explicitly for integer targets: the pinned Vortice
`BlendDescription.Opaque` preset still enables One/Zero blending.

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

`RecordInspection` must preserve the color draw's positions, index order and
coverage. Write `uint4(instanceIndex + 1, originalTriangleIndex + 1,
asuint(projectedDepth), asuint(rasterTestDepth))`. Depths must be finite in
the zero-to-one interval; all-zero is the clear sentinel. Respect the supplied
face filter and translated viewport. Inspection uses the existing guarded
recorder without advancing animation, camera or presentation counters.

Shader displacement is not admitted: CPU bounds, collision and candidate
filtering still describe the supplied pose. Richer source materials, game
extensions, full application adoption and rendering parity require their own
implemented adapters and evidence. The external sample at
`tools/Slfx77.Multitool.NativeRendering.Sample/SourceAttributeSceneRoute.cs`
exercises a deliberately narrow opaque, unlit source-color route beside an
ordinary stock primitive.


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
