# Animated exclusive-layer selections

SA-K3 allows a reader to animate every alternate skin in one immutable source
document. GLB exports animate the selected skin; other writers, including Blender,
still receive the complete source document. The application supplies the layer
memberships and exclusive group; Shared does not infer skins from names.

For default or explicit selection, the GLB writer omits vector and scalar morph
tracks only for directly declared, unselected exclusive members that originally
had scene-reachable, ordinary Render geometry. A selected overlapping membership
retains its animation. Nonexclusive memberships, NoDraw roles, non-render
geometry, disconnected targets and existing All-mode hierarchy conflicts retain
their refusal behavior. Inherited suppression alone does not qualify.

Each omitted original track has a `Dropped` fidelity row with reason
`draw.exclusive-layer-morph-omitted`. Its feature is
`draw/morph-targets/{sourceTrack}` or
`draw/morph-target-tracks/{sourceTrack}`. The animation target uses the original
clip ordinal; the description identifies the exact layer, node and clip. An
omitted track is not an approximation of its motion. Its contribution is excluded
from this explicitly selected GLB scene.

Selected channels preserve their original node identities. Clock conversion uses
the complete original clip. If removing a longer alternative would shorten the
standard output interval, one remaining channel gains a held endpoint. Earlier
segments remain unchanged; a cubic channel's previously unused outgoing terminal
derivative becomes zero for the new constant segment. Affected clips reserve one
extra derived key and numeric copies remain bounded. Existing unsupported curve
or clock declarations still require their own admission.

Fully omitted clips produce no empty standard animation. The existing version-one
`multitoolAnimationMetadata` carrier retains their original clip identity with
`outputAnimation: null`. Later clips retain correct output indices, including
material/visibility-only clips and duplicate names. Original track ordinals and
source metadata do not change. No Blender package or public contract version
changes are required.

## Validation and application adoption

Runtime `73a1fbb`, verified checkpoint `77e1f8a`: **346 focused cases pass with no
skips**, including 35 new selection/timeline cases, existing layer/draw refusal,
clock, morph, material, visibility and importer coverage. The Release builds pass
with 108 existing warnings, zero errors and no changed-file diagnostics. The
tests exercise serialized GLB channels, values and refusal behavior. Receipts:
`ExclusiveMorphMediaBuild02/03` and `ExclusiveMorphMediaTests02` under
`TestOutput/archive-waveform-20260914`.

The initial build caught test-helper plan typing and allocation diagnostics.
The first executable run passed 343/346; three new cubic tests incorrectly used
SharpGLTF's convenience sampler, which does not multiply tangents by the actual
key interval. They now independently interpolate serialized accessors with that
interval. Expected motion and tolerances are unchanged; no exporter or dependency
change was made in response to those failures.

Consumer adoption is separate: Bethesda
owns its Shadowkey `ClipNodes` switch, exact Shared pin and retail-corpus checks.
No application pin or reader is changed by this Shared increment.
