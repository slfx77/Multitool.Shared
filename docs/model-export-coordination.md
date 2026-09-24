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
| 2 | Foundation | Mechanical root-type/file rename committed at `5e343a7`: 153 current source/test/tool/API-documentation files; other `Scene*` types and serialized names preserved. Freeze released. AWE `b57f6d6` adopts exact `5e343a7` and keeps its 2D type; renamed Core/Media/native dependencies and AWE GUI compile at `90a83f0` / `e33e63a`; eight actual Archive checks pass. Wider export and renderer fidelity gates remain pending. |
| 3 | Foundation | Partial additive Core implementation; 217 source/model/image checks and 74 legacy geometry checks pass, plus the actual AWE build and Archive probe. Units/basis provenance, native identities/state and absolute morph storage are implemented below. Source-image payload/descriptor/derivation vocabulary is implemented at `b8c4ed2` (`88ab93c` warning cleanup), now tested. Source faces, explicit point domains, raw attribute streams and normal provenance are implemented at `cd61bee` / `90a83f0`. Exact render state is implemented at `b191c63` (172 focused checks); node/billboard, layer-set and skin-source modes at `aa35e1e` / `3586348` pass 110 Core and 36 Media checks. Source material layers and shared summary derivation are implemented at `2d37b74` / `83ea2f0`, with 218 Core and 99 Media checks passing. Source/writer contracts remain pending; animation/timing and palettes remain later cuts. |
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
  retain document element identity and native payloads through the renamed `ModelDocument` fields.
- `SceneMorphTarget.AbsolutePositions` and `SceneValidation.ValidateStructure`
  permit structural validation before lowering. Strict legacy validation rejects
  unlowered coordinates and absolute morph forms; additive interchange cloning
  preserves the new metadata.

The additive contracts passed 88 focused Core checks and the affected Media clone
coverage at `cfc2959`, before the mechanical rename. The source-image slice now
retains original/standard/derived payloads, descriptors and typed normal-Z interpretation; Core compilation and the formerly pending tests now pass. The next slice retains original
faces, point identities, typed raw attribute streams, purpose and normal provenance,
with structural checks and strict consumer rejection until lowering. Source material layers and shared summary derivation are implemented below.
Source/writer contracts and Processing extraction are pending. Animation/timing and palettes remain later cuts. There is no complete
contract checkpoint for Blender or active rename freeze. Current consumer pins and exact verification boundaries are in WORKING-STATE.

Exact source render state is committed at `b191c63`: blend algebra, independent
alpha/depth/stencil state, culling, draw order, vertex-color interpretation and
view-angle opacity. Core Release and 172 focused checks pass. Strict consumers
reject these declarations until explicit lowering; material-summary derivation is
implemented below, while writer lowering and renderer support remain open. Node/billboard, layer-set and skin
bind-mode contracts are now implemented with bounded membership, exact source
weights, conservative billboard-summary agreement and strict legacy rejection.
At `aa35e1e`, 110 focused Core checks pass. Analyzer-only `3586348` builds Core and Media, with 36 Media checks passing for source rejection, additive preparation and existing skin/presentation fidelity. Writer contracts and Processing prevent treating this as the complete cut-1a writer API.

Source material layers and the shared summary are implemented at **`2d37b74`**,
with test-only analyzer cleanup **`83ea2f0`**. Source factors and ordered swizzle/
blend programs remain exact; `SceneMaterial.FromSource` derives ordinary fields
through one implementation. Structural validation checks summary agreement and
all bindings, including unprojected layers. Ambiguous or unsupported mappings
remain explicit limitations, and legacy exporters reject unlowered source material.
At `83ea2f0`, Core/Media Release builds pass (47/71 warnings, zero errors), with
**218 Core and 99 Media checks**, no failures or skips. Source/writer/operation
contracts and Processing are the remaining foundation work before the cut-1a
writer API checkpoint; this does not claim reader or renderer integration.

## Integration conditions and next step

- The poster consumer check passed before the rename: AWE `fdf4fc6` / Shared
  `d26bad8`, eight actual Archive checks. Current `90a83f0` / AWE `e33e63a`
  now pass renamed compilation and the same eight actual Archive checks. No heavy job starts below 4 GiB free; no override or
  parallel heavy process is authorized. The owner-run fidelity gates stay separate.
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

The root rename and partial additive vocabulary are implemented as recorded above.
New writers, the Processing project and fidelity gates remain outstanding.
