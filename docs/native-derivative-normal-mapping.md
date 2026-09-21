# Native normal maps without authored tangents

The shared Direct3D12 renderer accepts normal-mapped primitives whose source has
normals and texture coordinates but no tangent attribute. This removes a material
admission failure from AWE's imported GLB preview and native capture paths. The
application must adopt this Shared commit before its behavior changes.

The draw selects one of three existing-constant modes: disabled, authored tangent
basis, or derivative basis. Authored tangents retain the existing Bethesda-derived
mapping, including complete skin/morph evaluation. No vertices, skin influences,
morph targets or exported bytes are rewritten to synthesize tangents.

Derivative mode computes the normal texture's UV gradients in the current posed
surface's tangent plane. It normalizes the two gradients together, retaining
relative UV scale, and orients them independently of raster Y direction and
reflected placements. The normal texture uses its own selected coordinate set.
Derivatives and implicit texture samples precede alpha clipping and varying
lighting branches. Derivative backfaces retain both UV gradient directions and
reverse N, as AWE's derivative viewer does. Authored bases preserve the existing
Bethesda-derived convention: T is retained, while B and N reverse. Degenerate UVs, undefined surface orientation
or a zero basis retain the geometric normal. Position and UV derivatives are
scaled before products to avoid length overflow for finite inputs.

This is a pixel derivative fallback, not a generated MikkTSpace tangent mesh.
[The glTF specification](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#meshes)
recommends MikkTSpace when tangents are absent; these two constructions can differ
on skewed UVs and smoothed geometry. The retained AWE browser also uses a derivative
basis for absent tangents. That does not establish pixel equivalence for every
browser material, UV parameterization or double-sided convention. Authored bases
remain the fidelity-preserving choice for assets baked against a specific basis.

The calculation is independently implemented from surface/UV gradients; no
third-party shader source is imported. CPU admission and draw-mode selection use
constant extra space per primitive. Shader work is constant per shaded fragment,
with derivatives only for the missing-tangent mode. Existing native resource,
sample, cancellation and source-lease ownership are unchanged.

Focused unit and actual GPU probe coverage accompanies the implementation.
Application adoption, exact source commits and measured results are recorded in
the canonical working state and application ledger after validation.
