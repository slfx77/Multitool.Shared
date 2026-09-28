# Native two-sided reflected skins

Shared runtime **b0bb283a423742e778ccc11375d6ac80a49e0701** admits skinned
primitives with two-sided materials even when the source declares AuthoredFront.
That declaration governs single-sided visibility. The existing no-culling
pipeline can draw both sides without proving a per-triangle orientation through
joint deformation. BMT's ReferencePipelineFactory12 uses the same no-culling
boundary for double-sided materials; no BMT source or pin was changed.

Both document and prepared-pose admission now inspect each primitive's material.
Selected single-sided or missing/default materials still reject AuthoredFront
skins. An unselected unsupported scene or unused material does not block a valid
selected draw. Rigid reflection compensation remains unchanged.

Two-sided skins use the existing uncompensated drawn-front flag for authored
normal and normal-map shading. Front/Back inspection continues to mean final
geometric winding. The change neither rewrites the source declaration nor claims
any game's particular lighting convention. It adds no shader, allocation or
independent animation-clock implementation.

## Executed evidence

At the runtime commit above, canonical receipts under
`TestOutput/archive-waveform-20260914` record:

| Receipt | Result |
| --- | --- |
| TwoSidedSkinNativeBuild01 | Release passes; 25 existing warnings, none in changed source |
| TwoSidedSkinNativeTests01 | All 33 selected admission and winding cases pass |
| TwoSidedSkinGalleryBuild01 | Windows Release passes; seven existing warnings |
| TwoSidedSkinGpu01 | Actual matching GPU payload passes 19 raster cases plus mounted ownership |

The GPU run executes 58 query batches and 462 assertions including final
retirement, presents 34 frames, and reads six bounded lighting captures. Unlit,
Lambert and authored-tangent normal-mapped skins are inspected from both camera
sides. Full frames match the corresponding undeclared two-sided skin, while
independent interior-pixel expectations also pass: white/white, black/white and
black/sRGB 200 respectively. The skin deliberately ignores a nonidentity mesh-node
transform. Existing masks, occlusion, source replacement and facing-joint cases
remain in the probe. Shutdown completes normally and releases both retained
sources and all graphics leases. Exact built-payload hashes accompany the receipt.

Portable tests also preserve unlit/Lambert/PBR material data and authored/flat
normal modes; these assertions are admission coverage, not additional GPU
material-rendering claims. No physical click/drag or game-engine parity was tested.

## Consumer and remaining scope

AWE adoption **3d4ffc3** pins the runtime above. Its existing Models, thumbnails
and capture routes call Shared material admission; there is no duplicate AWE
culling policy. Subsequent application runtime 4f40ced passes Windows GUI Release
with zero warnings/errors; portable source 8c322a1 passes Release and all 111
selected archive/native/capture cases. Main db436ab records these results. The
GUI was compiled, not launched for this increment. Exact receipts and remaining
interaction status are recorded in [WORKING-STATE](../WORKING-STATE.md).

Single-sided AuthoredFront skins still need per-triangle culling support.
Mesh-level post-skin facing, sky joints, unsupported source weight policies,
engine/corpus fidelity and the separate Blender rendering gaps remain open.
This increment does not complete native migration or release acceptance.
