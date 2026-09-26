# Native Blender numeric animation

This is a bounded part of the existing animation/export work, not a replacement
plan or a completed Blender migration. All six milestones and TB1–TB6 remain open
at their recorded scopes. AWE remains the active consumer; Bethesda is paused.

The independent Blender writer now packages fully supported rigid numeric clips
as version 4 and creates native editable actions. Supported channels are local
translation/scale, independent XYZ Euler angles, complete morph weights and
individual morph targets. STEP, LINEAR and CUBICSPLINE use native F-curves;
Hermite and component TBC share the extracted Core tangent conversion with GLB.
Independent axes keep their original key grids and windings.

Identity uses original clip, node, track, primitive and target ordinals. Duplicate
names do not merge clips or instances. Each owner gets a slotted action with a
fake user and muted NLA storage; only the first imported clip starts active.
Unauthored components get explicit rest keys, identified separately from source
channels, so switching that owner's action does not retain values from its prior
clip. Shared meshes receive independent shape-key data where required.

Source timing, ordered opaque events, static fallbacks, TBC parameters and
priority/accumulation declarations remain data. Complete metadata is stored once
on the scene, indexed by the actions' original clip identities, rather than
copied for every primitive. It does not dispatch game events or implement engine
priority/root-motion arbitration.

Seconds map to native frames at 32 FPS, a power-of-two Float32 time conversion.
Cubic derivatives become free Bezier handles with Blender's Float32 rounding.
Admission rejects collapsed/nonfinite handles, invalid Unicode metadata, excess
payloads and shape-key controls/defaults outside the native [-10, 10] domain.
Budgets cover 1,048,576 source keys, 128 MiB of reserved numeric/native curve
storage, 4 MiB of source metadata and 32,767 seconds per clip. These are payload
limits, not a bound on Blender's complete scene/process memory.

Unclocked numeric curves are the implemented scope. Quaternion, B-spline,
controller-clock, matrix/post-transform, material-property, camera-dependent
presentation and posed-skin animation still need destination-specific conversion.
Unsupported legacy clips retain whole-clip Dropped rows; unsupported typed
collections refuse the complete export. Versions 2 and 3 retain static behavior.
No GLB intermediate or SharpGLTF dependency was added to the Blender writer.

Implementation: `BlendAnimation*`, versioned animation manifests/streams,
`Python/import_model.py`, and `Core/Models/Export/SceneSourceCurveConversion.cs`.
The portable tests inspect emitted bytes and source interpolation. The optional
`BlendNativeAnimationIntegrationTests` uses `MULTITOOL_BLENDER_PATH` and launches
only background processes to save/reopen an actual blend file.

## Executed checks

Runtime **7f3935d / cad5178**, verified checkpoint **80f3a8c**. All paths below
are under `TestOutput/archive-waveform-20260914`, using committed source, existing
restore assets and the default 4 GiB build admission:

- `BlenderNumericBuild04`: Blender Release build passes (six existing source-generator/NuGet audit warnings, zero errors).
- `BlenderNumericTests02`: **431 portable Blender cases pass**; the one explicit headless case is excluded here.
- `BlenderNumericHeadless02`: that explicit case passes with installed **Blender 5.1**, saving and reopening an actual blend. It checks 24 evaluated observations, eight persistent owner/clip action identities, multi-turn Euler values, source sampling, independent morph instances and switching 0 → 1 → 0.
- Seven Python importer tests pass at the same checkpoint.
- `BlenderNumericCoreBuild01/CoreTests02`: Core Release and **11** conversion cases pass.
- `BlenderNumericMediaBuild01/MediaTests01`: Media Release and **71** affected GLB source-curve/tangent/Euler/morph/material cases pass.

Earlier failed receipts remain historical: Build01 used the wrong scalar-stream
method name; Tests01 found a ZIP-time assertion error and an existing overbroad
native-kind architecture check. Headless01 completed import/readback but its pose
oracle fixture used a disallowed coordinate convention; the corrected Y-up source
fixture keeps comparison in local coordinates while Blender carries basis conversion
on the root. CoreTests01 selected the wrong test namespace and ran zero cases.

Main AWE adoption **406e2df**, current main **b1bcd1c**, pins **80f3a8c**.
`BlenderNumericAweBuild01` passes portable Release (47 warnings);
`BlenderNumericAweTests01` passes **207** focused model/CLI cases without skips;
`BlenderNumericAweGui01` passes Windows GUI Release (zero warnings/errors).
All handles are terminal. No application GUI launch/input or GPU capture occurred.
Synthetic checks do not establish private-corpus, rendered material, posed-skin,
GUI, platform or release readiness.
