# Native scene material admission

## Opt-in stock display-encoded blending

`NativeSceneDisplayBlends` binds a copied set of `Blend`, `Additive` or
`Subtractive` material ordinals to one exact immutable document and selected
scene. Assign it to `NativeSceneInput` or `NativeScenePresentation`. World
presenters use `DisplayBlendsFactory`, invoked against each actual composed
document: chunk-local ordinals and declarations from another composition are not
interchangeable. Every declared material must occur in the selected scene.
Application draw routes may cover other primitives, but cannot cover these stock
materials.

This opt-in stays within `LinearLightSrgb`. Stock sampling, lighting, billboards,
animation, opaque/soft fragment splitting, alpha factors and integer inspection
retain their existing behavior. Splitting still applies to `Blend` only. Sorting
changes for opted-in `Additive` and `Subtractive` draws only: they join the
back-to-front `Blend` pass and interleave with `Blend` draws by depth, as an
ordering table does. `Additive` and `Subtractive` draws that are not opted in
keep their separate depth-sorted pass after `Blend`. Only final source RGB is
sRGB encoded in the stock color shader, then blended through a matching UNORM
PSO/view over the same backing resource. The ordinary sRGB view is restored
after each draw. Paired descriptors remain immutable during GPU use, including
multisample targets; device admission checks both typed render/blend formats.
The scene's ordinary sRGB resolve remains responsible for multisample
presentation.

The initial scope requires an opaque clear, no screen-background pass, no custom
draw schedule, and no transmission or view-depth offset on opted-in materials.
Capture also requires `IgnoreOutputAlpha = true`; unsupported combinations are
rejected before acquisition or cache lookup. This is factor blending of encoded
values, not a game's 4-bit framebuffer floor/quantization or pixel-parity claim.

Capture requests must carry `DisplayBlendsDigest` from the declaration. Acquisition
checks it against the exact retained declaration, and thumbnail identity includes
it. `NativeSceneCaptureRequest.FromState` accepts the optional digest separately
because portable camera/time state carries no native material policy. Completed
`NativeSceneCaptureResult.DisplayBlendsDigest` is the verified value for receipt
writers to retain alongside complete source identity. Application receipt adoption
is separate; existing callers continue with a null declaration/digest.

Portable tests exercise declaration binding, refusal and cache identity. Shader
tests compile the real one/four-sample color variant and verify unchanged vertex
and inspection bytecode. Native rendering and consumer adoption still require
their own qualification; these source tests do not establish native pixel parity.

## Current material boundary

The current shader has explicit metallic-roughness lighting and emissive RGB/maps
in addition to the original unlit/Lambert path below. The new portable
`SceneMaterial.EmissiveStrength` defaults to one. Core validates finite nonnegative
values and Media preserves them through GLB. Native rendering multiplies linear
emissive RGB by this scalar before the shader samples the sRGB emission texture.
Both Lambert and metallic-roughness paths support zero, fractional and above-one
strengths independently of illumination and ambient occlusion. Alpha is unchanged.
The existing SDR target clamps final radiance; this does not introduce HDR output,
bloom or Bethesda's tone mapping. Default-one rendering is unchanged. Unlit
materials cannot carry nondefault emissive strength.

The ControlGallery `--native-scene-emissive-probe` route checks production-renderer
pixels against independent transfer-curve expectations for both lighting models,
with mapped/unmapped emission and the maximum finite scalar. Execution evidence
and consumer adoption are recorded separately in the active work ledger.

## Original Lambert admission scope

The following describes the initial profile; later lighting, emission, sampler
and native-presentation increments supersede its narrower contract claims.

The native renderer implements base-color textures, vertex color, authored normal
maps, occlusion, Lambert or unlit lighting, opaque/masked/blended alpha and one- or
two-sided triangles. Portable material storage and glTF export support additional
channels; that support does not imply that the native shader renders them.

The implemented path is `SceneRenderer.Draw` and `Scenes/Shaders/Scene.hlsl`.
It multiplies linear base color, vertex color and an sRGB-decoded base texture;
untextured materials bind a white texture. Opaque surfaces force output alpha to
one, masked surfaces test the combined alpha against the authored cutoff, and
blended surfaces use straight-alpha blending without depth writes. Blended draws
are sorted by their bounds centers, with stable source-order ties. Intersecting
transparent geometry still requires a richer rendering extension; admission of
`Blend` does not establish general transparency parity.

`NativeSceneMaterialAdmission.Validate` checks materials reached by the selected
scene's actual `ScenePoseWorkspace`. All mesh, primitive and material indices
come from `pose.Document`; callers cannot provide a different material catalog.
It requires no published pose and does not modify the source. Unsupported
materials in another scene or unused material entries do not block the selected
scene. Repeated placements remain separate draw identities.

Normal maps require an authored tangent basis. Rigid, skinned and morphed bases
come from the exact published normal workspace. All skin influences participate;
authored normal/tangent morph deltas are applied before transformation. Missing
morph directions retain the existing position-only policy. The shader uses
Bethesda's guarded independent tangent/bitangent normalization and back-face
handling; it does not invent tangents or a new surface-normal reconstruction.
Normal and occlusion textures use linear views; base-color textures use sRGB.
Occlusion affects ambient illumination and preserves direct light and alpha.

Admission still rejects metallic-roughness and specular maps. Lit materials also
reject nondefault metalness, roughness and specular factors, which this Lambert
profile cannot apply. Unlit surfaces do not apply lighting factors. Normal scale
or occlusion strength without the corresponding map does not activate a feature.
There is no claim of complete physically based or game-specific lighting parity.

`SceneMaterial` currently has no emissive channel or source-specific texture flags.
Its `ExtrasJson` is opaque provenance, not executable rendering instructions. This
check therefore covers the normalized material contract only; it cannot discover
features already omitted by an application adapter. Emissive, additive, animated
texture or other source behavior must retain its adapter-level rejection or an
explicit rendering extension until a corresponding shared contract and renderer
exist. A nondefault base color, cutoff, sidedness or provenance entry is not an
unsupported capability by itself.

`SceneTexturePixels.PrepareAsync` invokes admission before copying encoded images
or calling the Windows decoder. This includes the ordinary
`NativeSceneView.ReplaceAsync` → `PreparedScene` path and direct native probe
preparation. A rejected material raises `NotSupportedException` with its original
material index, label and unsupported feature. Existing preparation failure and
source-owner cleanup retain their behavior; no partial image set or GPU resource
is produced by admission. The native view reports the failure through its
existing preparation diagnostics.

The existing sampler profile remains unchanged: one source mip, independent
nearest/linear minification and magnification, Automatic interpreted as linear,
and Repeat/ClampToEdge/MirroredRepeat per UV axis. Every currently expressible
sampler combination is implemented at mip zero. There is no mip-chain or
anisotropic request in these contracts; this admission does not invent one or
claim parity with browser sampler defaults. PNG precision and format admission
remain in the existing image preparation path.

The portable Direct3D12 tests cover supported diffuse/alpha and authored deformed-basis profiles, rejected
lighting maps, nondefault lit factors, absent-map and unlit semantics, selected
versus unselected scenes, independent source documents, fallback materials,
existing sampler combinations and canceled admission. They exercise the actual
admission method with real validated scene workspaces. They do not establish
native pixel or shader parity, and execution results must be recorded separately.

Full native material rendering remains part of the existing viewer migration.
Adding a channel requires shader/resource implementation and fixture parity before
its admission rejection is removed. Application adapters must preserve source
features instead of stripping them to make a preview fit this temporary profile.
