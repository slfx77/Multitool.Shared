# GLB scene import

`SceneGlbImporter.Read` accepts self-contained glTF 2.0 binary files and returns
the existing `ModelDocument`. It retains source indices, default scene, hierarchy,
instances, local transforms, skins and all numbered joint/weight sets, morph
targets and authored default weights. Animation channels retain their step,
linear or cubic interpolation. The caller may release the input bytes after
import; the document owns its data.

Materials retain metallic-roughness, base color, normal, occlusion and emissive
channels, plus `KHR_materials_unlit` and scalar/alpha-texture
`KHR_materials_specular`. `KHR_materials_emissive_strength` retains a separate
finite nonnegative emission multiplier, including zero and HDR values above one.
Its default is one; default-valued exports omit the extension. The extension
cannot coexist with `KHR_materials_unlit`. Embedded PNG is retained; JPEG is normalized to PNG.
Source metadata remains attached to the document and corresponding objects.

`KHR_materials_transmission` retains its finite factor in [0, 1] and the optional
linear red-channel texture multiplier. The texture keeps its image and sampler
indices, outer UV set and `KHR_texture_transform` override without baking pixels
or geometry. An absent factor is zero; a declared texture is retained even at
zero. Transmission is separate from alpha coverage and does not imply volume or
thickness. Malformed, misplaced and unlit-incompatible declarations are rejected.
This import/export support does not establish native renderer support.

Unsupported behavior raises `NotSupportedException`: external resources,
additional UV/color sets, texture transforms, authored mip filtering, nontriangle topology, cameras/lights, colored specular and unknown
extensions. Shared's application-specific presentation/matrix extras require
their adapter. Import admission is distinct from renderer admission; importing
a scene does not establish support in every rendering backend.

Missing `NORMAL` attributes retain their exact vertex and triangle domains with
`SceneNormalMode.Flat`. Stored normal placeholders are zero; authored tangents
and tangent morph deltas remain available for round trips but must not affect
rendering. The normal evaluator publishes `SurfaceDerived`, leaving direction
buffers zero so capable renderers derive each face from the fully posed surface.
Export omits `NORMAL` and preserves valid authored `TANGENT` channels. Normal
morph deltas without a base normal attribute are rejected. These rules follow the
[glTF mesh and morph-target specification](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#meshes).

Malformed input and budget excess raise `InvalidDataException`. Cancellation is
observed before publication and throughout conversion. Defaults bound input to
256 MiB, JSON to 16 MiB, decoded/construction payload to 512 MiB, individual
collections to 100,000 entries and images to 16 million pixels. Parser/codec
working memory and synchronous call latency are external costs; this importer
does not provide streaming input or interrupt a codec mid-call. Filesystem and
network resource resolution are disabled.

Focused synthetic coverage lives in `SceneGlbImporterTests` and its fixture and
admission tests. Consumer validation must also exercise native rendered materials,
animation, source replacement and capture; successful parsing alone is insufficient.
