# Model export coordination

September 23, 2026. This records an accepted addition to the existing six-milestone
completion program; it does not replace that program or complete any migration gate.

The Bethesda session supplied the owner-approved [revision 3 design](design/model-document-design-20260923.md)
with rulings R1–R24. This is an unchanged copy of its application design document,
SHA-256 `aac9b38cc934398c83e19e07b9d5b54024ec2320f1437e54cf14bba1f5a55f5b`. Its cited worktrees, source counts and
AWE "live checkout" are historical evidence, not current implementation locations.
Current foundation source is canonical Shared `main` in
`C:/dev/Multitool/Multitool.Shared`; AWE is in `C:/dev/Multitool/AweMultitool`.
See [WORKING-STATE.md](../WORKING-STATE.md) for current commits and validation.

## Accepted ownership

| Design rows | Owner | State and boundary |
| --- | --- | --- |
| 2 | Foundation | Pending mechanical `SceneDocument` → `ModelDocument` root-type/file rename. Refresh all current references, including tests/tools; preserve serialized names and other `Scene*` types. No rename freeze is active yet. |
| 3 | Foundation | Partial additive Core implementation; source-only and unverified. Units/basis provenance, native identities/state and absolute morph storage are implemented below. Remaining render/image/topology/timing vocabulary and source/writer contracts are pending. |
| 4 | Foundation | Pending plans, operations and shared external-tool settings. Extend existing ownership and operation machinery. |
| 5 | Foundation | Pending `Media.Processing` extraction, deadlines, watchdog and external-tool services. Preserve current streaming, bounded pipes, cancellation and ordered retirement. |
| 6 | Bethesda | Reserved: new `src/Slfx77.Multitool.Media.Blender/**`, including its project file, writer, package, Python importer and notices; `tools/blender/readback.py`. Begin executable integration after the Foundation contract checkpoint. |
| 7 | Foundation | Pending GLB admission/lowering/writer/carriers and BC4/BC5 processing. Existing strict exporter behavior remains covered separately. |
| 8 | Bethesda / Foundation | Bethesda may draft new `docs/model-document.md` and only the Blender-specific entries in `docs/owned-source-licensing.md` and `docs/dependency-licenses.md`. Foundation retains other entries, tests, program ledger, solution and dependency wiring. |
| 9–11 | Bethesda | Application readers, CLI, tests and deliberate pin adoption. Bethesda coordinates promotion of its completed work into its main application folder without losing existing changes. |
| 12 onward | As in design | Owner-run sampled gates and later animation, game, actor and scene work remain outstanding. |

Shared drafts are authored in the canonical Shared repository, not consumer
submodules or another worktree. The Foundation integrates exact agreed files;
neither session stages or moves the other's unrelated edits, branch or pin.
Blender must consume the published Core and Processing APIs: no private substitute
contracts, temporary reference to Media/SharpGLTF, or GLB-to-Blender conversion path.

## Additive contract progress

A bounded source slice is implemented in canonical Shared, with its exact checkpoint
and validation state tracked in [WORKING-STATE.md](../WORKING-STATE.md):

- `SceneUnits` and `SceneSourceBasis` retain source-coordinate provenance.
- `SceneElementRef`, `SceneSourceLocation` and owned, bounded `SceneNativeState`
  retain document element identity and native payloads through `SceneDocument` fields.
- `SceneMorphTarget.AbsolutePositions` and `SceneValidation.ValidateStructure`
  permit structural validation before lowering. Strict legacy validation rejects
  unlowered coordinates and absolute morph forms; additive interchange cloning
  preserves the new metadata.

This work is source-only and unverified. It proceeded independently while pending
poster validation could not meet the non-overridable 4 GiB memory gate. Row 3 remains
partial: the remaining render/image/topology/timing vocabulary, source/writer
contracts, Processing extraction and root-type rename are pending. There is no
complete contract checkpoint for Blender, active rename freeze or consumer pin
change from this slice.

## Integration conditions and next step

- First close the pending poster build/consumer check when default memory admission
  permits, then announce the short rename freeze and its exact source baseline.
  No heavy job starts below 4 GiB free; no override or parallel heavy process is
  authorized by this coordination. The new design's owner-run gates remain separate.
- Renaming changes the shared root type, not AWE's existing 2D `scene` command.
  Consumer-local `ModelDocument` types need explicit disambiguation during adoption
  and retire only after their corresponding readers pass parity.
- New source-image formats, raw render state and absolute morphs must be admitted
  or explicitly rejected by current readers of the document. Extend existing
  `NativeSceneMaterialAdmission` and `ScenePngAdmission`; renderer admission already
  exists and is not wholly deferred to a future cut.
- Preserve the approved independent writers, meters by default, skipped existing
  outputs unless overwritten, accurate texture metadata, PNG-only GLB images,
  exact/declared bounded approximation/Degraded outcomes and no silent loss.
- Apply the owner's 0BSD ruling to eligible owned Blender code. Imported notices
  remain; DDXConv retains Kran's MIT terms. Blender is external, minimum 5.0, never
  bundled. Shared external-tool paths are an accepted settings addition.

This handoff assigns work and preserves the design. No rename, new writer, process
project or fidelity claim is implemented or verified by this document.
