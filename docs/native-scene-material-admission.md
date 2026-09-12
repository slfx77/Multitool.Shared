# Native scene material admission

This isolated implementation candidate has not been built or executed. The first
SDK attempt was refused before launch by the required 4 GiB memory admission
limit. It is not an accepted native rendering increment or a consumer pin.

The current native scene renderer implements base-color textures, vertex color,
Lambert or unlit lighting, opaque/masked/blended alpha and one- or two-sided
triangles. Portable material storage and glTF export support additional channels;
that support does not imply that the native shader renders them.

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

Admission rejects normal, metallic-roughness, specular and occlusion texture maps.
For lit materials it also rejects nondefault metalness, roughness and specular
factors, which the Lambert shader cannot apply. Default lit materials retain the
existing analytic rendering profile; this does not claim physically based
lighting parity. Unlit surfaces do not apply lighting factors. Normal scale or
occlusion strength without their corresponding map does not activate a feature.
Present lighting maps remain explicit unsupported capabilities, including maps
with zero strength; admission does not decode them to infer visual equivalence.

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

The portable Direct3D12 tests cover supported diffuse/alpha profiles, each rejected
lighting map, nondefault lit factors, absent-map and unlit semantics, selected
versus unselected scenes, independent source documents, fallback materials,
existing sampler combinations and canceled admission. They exercise the actual
admission method with real validated scene workspaces. They do not establish
native pixel or shader parity, and execution results must be recorded separately.

Full native material rendering remains part of the existing viewer migration.
Adding a channel requires shader/resource implementation and fixture parity before
its admission rejection is removed. Application adapters must preserve source
features instead of stripping them to make a preview fit this temporary profile.
