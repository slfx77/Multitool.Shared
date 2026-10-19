# Shared vertex attributes and workflow controls

This component preserves typed auxiliary vertex channels through the existing GLB builder, production model export and importer. Supported scalar and VEC2–4 Int8, UInt8, Int16, UInt16 and finite Float32 channels retain tuple bits, source padding/stride, normalization, descriptor order and original ordinals, including holes and duplicate labels. Real accessors carry payloads; JSON contains identity descriptors without a second data copy. Aggregate aligned storage remains bounded at 512 MiB per primitive. Unsupported types, domains and shapes remain explicit refusals or fidelity omissions.

The writer uses explicit aligned ARRAY_BUFFER rows with SharpGLTF SetData, which preserves smaller logical tuples that SetVertexData rejects. Primary color selection, skin/morph/clip coexistence and existing Granny/additive admission remain intact. Auxiliary storage preservation does not establish game shader or material fidelity.

Native diagnostic notes show a localized compact count while retaining severity and details. WorkflowPathSelector provides retained native editor/action slots, optional stable automation IDs and independent Browse enablement. Applications own values, commands, localization and lifecycle. ControlGallery demonstrates draft/apply/reset with synthetic text; no real path is accessed. Its two S1075 constant-path findings are narrowly accepted development-sample exceptions.

## Validation

At qualification base `e994f873`, exact corrected source freeze `4615e90b` passes all 252 selected cases: 51 Core and 201 Media, with no failures or skips. Full-profile Release portable and Windows ControlGallery builds pass. Actual incremental warning counts are 212, 10 and 504 respectively; existing diagnostic debt remains. The original R3 20-failure result is retained separately, and all 20 cases pass unchanged after the accessor correction.

Actual correspondence verifies 27 source/PDB occurrences, 11 PE/PDB pairs and 32 deployed file comparisons, including tested payloads. All six phase owners closed with matching before/after source, build, lock and index guards. The containing component commit records the implementation; the qualification base is not that commit. [Tracked receipt](validation/shared-vertex-attributes-and-workflow-controls-20261018.json) records hashes and local evidence references.

## Remaining acceptance

Applications retain their existing pins. This component does not complete consumer adoption, native keyboard/focus/UIA/theme/pseudo-localization checks, real-game rendering fidelity, repository-wide quality remediation or platform/release validation. The WinUI source review found no blocking source issue; interactive acceptance remains open. Earlier failed receipts remain unchanged in TestOutput.
