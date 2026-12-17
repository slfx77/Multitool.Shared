# Blender property-animation handoff - September 26, 2026

**Historical snapshot, superseded September 27:** these files were preserved
verbatim in **c3ffc93**, completed in **d645136 / add3684**, and integrated into
canonical Shared through **9c2e84f** by Bethesda. The unfinished tasks below
record the handoff state, not current outstanding work. AWE adoption is now in
progress; see [WORKING-STATE](../WORKING-STATE.md) and [coordination](../INTER-SESSION.md).

This is an unfinished, uncommitted implementation in canonical Shared `main`
after `68335d3`. Foundation is usage-limited; all child agents are terminal.
No build/test or application pin change was performed for this property slice.
The last verified runtime remains `f94ecde`, adopted by AWE `05adb60` / main
`cb98089`. Preserve the working files when integrating other Shared work.

## Files and intended behavior

- `src/Slfx77.Multitool.Media.Blender/BlendAnimationCurve.cs`,
  `BlendAnimationCurves.cs`, `BlendAnimationClockCurves.cs`, and
  `BlendAnimationMetadata.cs`: property channels reuse existing curve conversion
  and clocks, with exact typed target identity and source metadata.
- `Package/BlenderPackageAnimationChannelManifest.cs`,
  `BlenderPackageAnimationMapper.cs`, and new
  `BlenderPackagePropertyTargetManifest.cs`: additive nullable target
  `{kind,index,layerIndex}` in version 4. Material identities are not node indices.
- `BlendAnimationAdmission.cs`, new `BlendAnimationPropertyAdmission.cs`,
  `BlendAdmission.cs`, and `BlendReasonCodes.cs`: property admission, material
  variant fanout and fidelity records. Ambient color, unwired layer roles and
  specular on unsupported lighting still refuse explicitly.
- `Python/import_model.py`: unfinished native material Value-node bindings,
  original layer-occurrence Mapping bindings, material node-tree actions/rest
  restoration, and inherited visibility drivers. Visibility uses separate Empty
  controllers so hiding geometry does not disable transform evaluation.
- New `tests/Slfx77.Multitool.Media.Blender.Tests/BlendPropertyAnimationTests.cs`:
  26 unrun portable cases. Existing `BlendCurveTrackAdmissionTests.cs` and
  `BlendNativeAnimationPackageTests.cs` now exercise property clocks without an
  explicit duration as the remaining refusal, rather than blanket property refusal.

No Core contract or application source was changed for this slice. Framework
changes are not in a consumer submodule. Peer edits to INTER-SESSION.md,
`docs/bethesda-session-handoff.md`, and deletion of
`src/Slfx77.Multitool.WinUI.Direct3D12/LICENSE.BMT.txt` are separate work.

## Known unfinished work

1. Review and compile the C# and Python changes together. Python editing stopped
   on the agent's usage limit; no successful syntax/build/run result was reported.
2. Align source-versus-portable unlit decisions in Python and C# admission.
   The Python agent flagged a potential discrepancy; do not silently animate a
   property with no connected lighting destination.
3. Mirror the added Python inherited-visibility driver reservation in C#:
   `80 * (3 * nodeCount + 4 * primitiveInstanceCount)` once per package, with
   overflow/cancellation handling. Preserve the existing 128 MiB aggregate limit.
4. Add actual Blender save/reopen property integration tests. Cover material
   variants, duplicate material names and repeated layer bindings; clip 0 -> 1 -> 0
   rest restoration; clocked factors; parent/child visibility; static sheared
   matrix controllers; and NoDraw geometry remaining hidden. Compare against
   ScenePoseEvaluator. Node-graph readback alone does not prove pixel fidelity.
5. Update `ModelBlendFormatMetadata.cs` only to the implemented/verified scope.
   Its existing wording still describes all property channels as unsupported.
6. Run scoped portable Blender checks and real headless Blender property checks,
   then affected prior native matrix/numeric-clock regressions. All checks must
   use the existing coordinator and default 4 GiB admission, sequentially.
7. Commit complete source before coordinated verification, then adopt a verified
   exact Shared pin in AWE and run affected consumer checks. Do not describe this
   unverified working tree as the already accepted matrix-clock checkpoint.

## Readback markers supplied by the Python implementation

- Scalar Value nodes: `mt_material_index`, `mt_property_kind`,
  `mt_property_component`.
- Layer Mapping nodes: `mt_material_index`, `mt_layer_index`.
- NODETREE actions: `mt_material_index`, `mt_vertex_color_variant` JSON
  `{domain,storage}`, and `mt_animation_index`.
- Visibility controllers: own `["mt_visibility"]` and inherited
  `["mt_effective_visibility"]`; geometry has `mt_visibility_node_index` and
  native hide_render/hide_viewport drivers.

Bethesda's new hop-D investigation also concerns `Python/import_model.py`.
Integrate against these retained edits; do not overwrite them with an earlier
checkout. Foundation has no live editor, build, test, GUI interaction or agent
remaining. Bethesda's reported takeover can proceed with this work preserved.
