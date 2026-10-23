# Authored texture anisotropy

`SceneSampler` keeps its existing four constructor arguments. Its optional
`Anisotropy` property distinguishes ordinary sampling, an authored anisotropy
request with an unspecified numeric cap, and an authored positive cap. An
unspecified cap is source information; the effective native maximum is reported
separately. Portable data does not invent or clamp a source cap to sixteen.

The native backend accepts maxima through sixteen. Its existing Declared default
and Recommended maximum of one are unchanged. Point display presentation clears
authored anisotropy. The normal shader keeps independent point magnification by
using four component gathers only for affected magnifying roles; minification
retains the original transformed UV derivatives for `SampleGrad`. The ordinary
sampling branch keeps the existing `Sample` path.

Admission checks the actual typed SRV formats and the existing resource/descriptor
budgets. Display-only point overrides can fall back to one and report that fact;
unsupported authored custom-point behavior is refused explicitly. Custom shaders
continue to own their sampling implementation. Shader source facts do not certify
application-supplied HLSL.

GLB and Blender are independent projections. Their source metadata retains the
request and nullable cap. Their fidelity reports explicitly retain unbounded
appearance loss where the target cannot express this sampling. Metadata retention
is not rendered equivalence, and this change adds no conversion refusal.

Native thumbnail identity is revision v9. The recipe includes display filtering
and the exact normal conditioning threshold. Filtered recipes also include CPU
pixel and GPU texture budgets because optional mip admission can change successful
pixels. Other admission-only budgets remain excluded. Existing v8 entries remain
readable under their original keys and cannot alias the new recipe.

The [qualification receipt](validation/authored-anisotropy-20261023.json) records
192 distinct managed cases across 56 methods, with 279 executions over the first
two batches and no repeated portable tests for the final HLSL-only repair. The
strict native component gate passes 36 comparisons. Its two actual 64-square
reference/result PNGs are byte-identical and occupy 1,976 bytes together. The prior
shader compiler failure remains recorded; strict warnings were not relaxed.

The [callable and cost review](complexity/authored-anisotropy-20261023.json)
keeps the source worst case explicit: four Gather instructions for each affected
RGBA role, potentially 44 with eleven active roles. Physical texture transactions,
register pressure, occupancy and representative world performance are unmeasured.
All-role/data-view parity, extreme UVs, custom-point support above one, independent
export appearance, consumer adoption, GUI/platform and release acceptance remain
open. Bethesda's NIF adapter is a separate consumer checkpoint.
