# Model export coordination

September 23, 2026. This records an accepted addition to the existing six-milestone
completion program; it does not replace that program or complete any migration gate.

The Bethesda session supplied the owner-approved [revision 3 design](design/model-document-design-20260923.md)
with rulings R1â€“R24. The original imported application design document had
SHA-256 `aac9b38cc934398c83e19e07b9d5b54024ec2320f1437e54cf14bba1f5a55f5b`. Its cited worktrees, source counts and
AWE "live checkout" are historical evidence, not current implementation locations.
The foundation's ASE unit-table row now records an explicit caller assumption and
an unresolved game-scale gate; the archived original hash above is not a hash of
that later clarification.
Current foundation source is canonical Shared `main` in
`C:/dev/Multitool/Multitool.Shared`; AWE is in `C:/dev/Multitool/AweMultitool`.
See [WORKING-STATE.md](../WORKING-STATE.md) for current commits and validation.

## SA7/SA8 source declarations and writer boundary

September 25, 2026: Shared **8edca2e** adds optional typed source clip weight,
per-track priority and exact/unresolved accumulation-root declarations, together
with explicit node rest-pose provenance. Composition and the exact dump retain
them. Core Release and **73/73** focused cases pass at that source; current
receipts and warning scope are in WORKING-STATE. No application pin changed.

[Source policies and writer requirements](scene-source-policies.md) identify the
API hooks and preservation rules for the coordinated GLB/Blender work. This only
completes the portable declaration slice. SA7/SA8 still require both writers,
reader adoption and relevant fidelity checks. The owner's latest cut-1b ruling
makes SA3–SA8 prerequisites, with no partial-clip or whole-sequence NativeOnly
substitute. Bethesda retains SA1/SA9 and may claim exact SA3–SA6 files against its
measured engine evidence; foundation's declaration files are now released. SA2
remains conditional on the reader's verified normalization behavior.

## G13 timing implementation and remaining work

September 25, 2026: the current source adds `SceneAnimationClock`,
`SceneAnimationTiming` and ordered `SceneAnimationEvent` metadata to the existing
clip/track contracts. Composition preserves these values and budgets copied event
references; the exact JSON dump retains them through its bounded converters.
Shared implementation **41ddfba**, test-fixture/analyzer correction **8286114**:
Core, Media and Blender Release builds pass. The affected checks pass: **144 Core**,
**41 Media** and **65 Blender**; the two Core composition cases also pass after
its test-only analyzer correction. AWE source **5f659ba** pins **8286114** and supplies census-proven ASE FPS through
the strict model reader, preserving absent-rate and legacy behavior. Current receipts
and consumer results are in WORKING-STATE. This does not complete G13 or cut 1b.

Portable pose sampling applies the clip clock first, then each track's clock to
that result. With no clip clock, independent embedded-controller clocks receive
the caller's time directly. Finite signed intervals, zero-length held intervals,
frequency and phase remain explicit, with Loop, Reverse and Clamp semantics.
The measured `(+FLT_MAX, -FLT_MAX)` unset sentinel is represented by an absent
typed clock, with the original controller fields retained in native state; it is
not a reversed playback interval. Declared FPS, raw rate, unit and evidence remain
metadata and never implicitly retime source keys.

Events retain signed times, source order, duplicates and exact opaque text,
including empty strings, CRLF and malformed UTF-16. Sampling does not dispatch
game commands. Original encoded bytes remain the native-state responsibility;
the exact dump preserves text code units without normalizing them.

Shared implementation **5ea3657** adds explicit
`NotDriven`, `Constant` and `Keyed` transform channels. Keyed channels may retain
an independent authored static fallback. Pose evaluation preserves the base
component for NotDriven, applies constants without inventing source keys, and
samples supported source curves. Composition shares the immutable fallback and
curve buffers while rebasing exact node targets; the exact dump preserves all
three states and their original payloads.

`SceneBSplineCurve` retains open-uniform clamped degree-zero-through-three curves
as either Float32 controls or signed Int16 controls with a shared channel bias and
multiplier. Compact decoding follows `bias + (value / 32767f) * multiplier` without
clamping or replacing the original controls. Sampling uses bounded scratch;
rotation consumers normalize derived quaternion samples, not source controls.
The existing BMT control-point admission bound is retained. This source support
does not establish application producer adoption or interchange conversion.

The Bethesda measurement basis is its
`TestOutput/cut1b-prep-20260925/animation-vocabulary-needs.md` handoff, including the
widened cut-1b census; its counts and scope remain attached to those receipts.
Its requirements guide the implemented source slice and remaining work:

- Preserve quantized B-spline controls with their original signed 16-bit values,
  bias, multiplier and channel identity. Any dequantization or writer conversion
  must have an explicit rule and measured fidelity.
- Distinguish not-driven, constant and keyed channels. Preserve an authored
  static fallback even when keys exist, instead of inferring absence from an
  unset static-value sentinel alone.
- Keep particle parameter tracks **NativeOnly** for cut 1b, with their original
  state and an explicit coverage reason; do not silently drop them or present
  them as implemented portable property tracks.

GLB currently refuses explicit clip/controller clocks rather than writing unchanged
keys as if they preserved playback. Its bounded `multitoolAnimationMetadata`
carrier preserves known rates and ordered text events by original clip index;
event-only clips have no invented GLB channel. Malformed UTF-16 blocks GLB export
explicitly, while the exact dump still retains its code units. Blender reports
these new declarations as dropped alongside its existing animation limitation.

The current GLB source increment converts clock-free constants to explicit STEP
output keys and retains original channel state, interpolation and static values
in bounded metadata. NotDriven emits no playback channel; keyed fallbacks do not
replace ordinary keys. Constant quaternion normalization applies only to derived
output keys. B-spline tracks are explicitly refused until curve conversion is
implemented; neither linear fallback nor synthetic sampled keys are substituted.

The retained Shared checkpoint is **3e74cb8**, following test corrections
**b90b243 / b76c5b5** and the reflection-free GLB carrier repair in **3e74cb8**.
Core, Media and Blender Release builds complete without changed-file diagnostics.
The initial Core run passed **171/173**, including the new source, pose,
composition and exact-dump cases. Its two old billboard/basis expectations were
corrected, and the **16/16** targeted rerun passes. Final Media **80/80** and
Blender **71/71** pass. These scoped counts overlap and are not a full-program
acceptance claim. Receipts are under
`TestOutput/archive-waveform-20260914/AnimationSource*`, including
`AnimationSourceBlenderTests01/stdout.txt`.

AWE **e5e92bb** (main **bb14b51**) pins **3e74cb8** and passes portable/Windows
GUI Release plus **69** selected cases; **six explicit corpus tests were skipped**.
That pin does not add application producers for these source curves or establish
interactive GUI acceptance.

**Bethesda TBC evidence, September 25:** peer **f3ecc8f2** reports the stored
parameter order as **tension, continuity, bias**, contrary to the cited nif.xml
labels. Its read-only receipt is
`C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/TestOutput/probe-payloads-20260925/tbc_engine_oracle.json`.
FO4 getter names and scalar/vector tangent emulation, plus scalar emulation for
Skyrim and the FNV runtime/GECK, support that order. FO3 has no matched executable
in this receipt; quaternion read order is measured, but quaternion tangent
calculation is not emulated. Do not extend the scalar result into a verified
quaternion evaluation claim. The portable TBC contract names
Tension, Continuity and Bias explicitly; adapters map their actual source order.
Sampling/conversion checks must distinguish unequal bias/continuity and unequal
key intervals. The receipt does not establish shared implementation acceptance.

Shared **328608f** (implementation **941acb3**, diagnostics **d118143**) adds
`Hermite` and `Tbc` to transform
and morph tracks. Hermite retains incoming/value/outgoing triples whose tangents
are measured over the normalized adjacent segment; existing `CubicSpline`
tangents remain derivatives per second. A single complete Hermite key is a hold.
TBC retains one named `SceneTbcParameters` row per key and performs component
scalar/vector interpolation. A multi-key track requires explicitly supplied
first-outgoing and final-incoming normalized-segment tangents through
`SceneTbcEndpointTangents`. Shared does not invent missing neighbors or select an
engine endpoint convention. A one-key TBC track holds its value and may omit
endpoints. Transform quaternion TBC remains explicitly unsupported: component
interpolation does not establish quaternion Squad behavior.

Composition shares immutable source parameters and endpoint vectors while
rebasing transform and morph targets. The exact dump retains named parameters,
source tangents, finite Float32 values and absent endpoints without converting
them into another curve family. GLB converts normalized-segment tangents to
per-second CUBICSPLINE derivatives using each adjacent interval, without
resampling. One-key holds become STEP; unused outer tangents become zero.
Nonfinite or nonzero-underflow derivatives refuse conversion. Bounded metadata
retains the original policy and named TBC declarations. Blender reports these
unsupported curves as source-indexed losses; it does not claim animation support.

Core **108/108** focused cases pass. The initial Media run passes **75/77**;
its two failures exposed the pinned SharpGLTF runtime sampler's missing interval
factor, not an emitted-data discrepancy. **328608f** corrects the readback oracle
to evaluate actual serialized tuples against the glTF formula, retaining expected
values and tolerance and checking every derivative; the affected class passes
**7/7**. Those cases overlap the initial run. Blender passes **73/73**. Final
builds have no changed-file diagnostics. Receipts are
`TestOutput/archive-waveform-20260914/SourceCubic*`; consumer results are in
WORKING-STATE. Engine boundary/Squad evidence and application producer adoption
remain separate gates.

Application producers for the new channel/curve declarations, remaining source
curve families, property targets, clock lowering and GLB B-spline conversion
remain open, alongside corresponding native/writer fidelity. This increment does
not complete G13; source storage and sampling do not substitute for application
integration, export conversion or their fixture checks.

**B-spline writer checkpoint 66bf702 (implementation f27f452):** `SceneBSplineSegments` derives cubic
Bezier controls for each implicit knot span analytically, with optional outward
arithmetic enclosures; it does not replace source controls with sampled frames.
GLB vector conversion uses STEP/LINEAR/CUBICSPLINE according to source degree.
Continuous quaternion conversion adaptively derives spherical keys with a
continuous 0.1-degree bound. Independent normalization of B-spline knot values
would alter the original component polynomial when their magnitudes differ;
the bounded spherical route handles that case instead of claiming an exact
CUBICSPLINE conversion. Float32 time/value precision is included. Translation
uses a 0.5 mm local-component budget after output-unit scaling; scale uses a
1e-6 relative local-component budget against the largest analytic Bezier control
magnitude (at least one). These local bounds do not prove downstream geometry or
parent-transform error. Engine-specific rotation semantics remain a reader gate.
Negative timelines, unrepresentable discontinuities, collapsed times, ill-conditioned
quaternion normalization and exhausted subdivision/key budgets are refused.
Metadata retains only the source descriptor, while the exact dump retains controls.
Document-wide spline expansion is capped at 2,097,152 keys; individual rotations
also cap depth, total analytic work and output keys. Core **30/30** checks pass.
Initial Media **58/66** included eight incorrect new-test assumptions about output
skipping and conservative fidelity classification; corrected **39/39** affected
cases pass, including a 170-degree turn and actual GLB readback. Counts overlap.
Final builds have no changed-file diagnostics. AWE main **d1deb8c** (runtime
**5313673**, Shared pin **66bf702**) passes portable/Windows GUI Release and
69 selected cases, with six explicit corpus skips. This compatibility adoption
adds no application reader producer. Exact receipts are in WORKING-STATE; full
G13 and native/engine/corpus parity remain open.

## Zero-normal GLB repair implementation

Shared **71e647b** reconstructs only absent vertex-normal directions from indexed
incident geometry through the same double-precision accumulator used by native
normal preparation. Successful reconstruction is **Degraded**, reason
`geometry.zero-normals-reconstructed`, with no invented angular bound. It preserves
source data, separate vertex identities and authored unit normals, accounts for
clockwise output winding, and retains explicit normal-morph deformation loss.
Missing directions without usable incident area remain unsupported. Planning and
application share the same recipe without allocating output vertices during planning.

Shared Release and **99/99** focused cases pass at **2edd2d2 / 71e647b**, including
actual GLB readback, normal/morph evidence, winding and source immutability. No
application pin has adopted this repair; the reported BMT corpus item still needs
consumer acceptance. Receipts and warning context are in WORKING-STATE.

## Current AWE integration

AWE **973a16a**, pinned to Shared **f01a27d**, preserves failed Granny 2 texture
preparation as `awt.gr2.material-preparation` instead of treating the material as
plain white. Shared native admission runs before pose allocation; actual reader
fidelity and file export reject unresolved preparation. Shared **086b327** also
integrates Bethesda's reflection-free texture-name formatter. Native/68, Media/4
and AWE/72 focused cases pass. The following AWE **93aeec0 / f01a27d** increment
implements managed encoding-3 decoding for both revisions: 122 focused cases and
all 1,453 native-reference texture comparisons pass. Export/GUI acceptance is in
progress; rendered actor parity remains unfinished. Exact builds and receipts
are in WORKING-STATE.

Shared **30f1de5** supplies a bounded registry-backed format catalog and shared
text/JSON formatting. Reader descriptions and static writer admission conditions
remain separate from document fidelity. AWE **4fbacd4** pins it and adds `mesh
formats` plus `mesh validate` over the existing pixel-free structural-validation
lifetime with no writers. Core/39 and AWE/70 focused cases and both AWE Release
builds pass; actual CLI catalogs and valid/malformed ASE behavior pass. These
complete the scoped diagnostic routes from section 3.7, not native adoption or
writer parity. AWE **5508909 / 2aa1358** now implements package preparation
through Shared's `ModelPackageOperation`, retaining source ownership, the normal
memory policy and staged publication without discovering Blender. Shared Release and 75 affected tests pass at documentation commit `e7e2eaf`.
AWE portable Release passes at `5508909`; four analyzer repairs are in `283d98e`.
The 16 application package cases now pass at **7cbeecd / 3969790** alongside
15 dump cases. GUI Release and three scoped native actor captures pass at
**a10ccab / 3969790**; interactive adoption and broader rendering gates remain open.
Dump implementation is recorded below; its acceptance and later census remain open.

Shared **ac54f37** and AWE **38228fd / ac54f37** implement section 3.7's
`mesh dump [--native]` exact JSON route. It preserves original payload bytes,
attribute padding, native absent/empty state and diagnostic expressions through
the existing source/memory lifetime. It does not reuse BMT's text/hash diagnostic
or the summary-only `ModelInfoResult`. The [schema](model-dump-json.md) and source
are committed. **3969790** fixes per-write generated options after the first run
exposed omitted converters and camel-case names. Shared Release and all 26 scoped
Shared cases pass; AWE **7cbeecd / 3969790** passes portable Release and all 31
dump/package cases without skips. **a10ccab** only fixes a test-array warning.
GUI Release and three native textured Biologist pose captures pass at
**a10ccab / 3969790**. Face framing, interactive/native parity and later census
work remain open; offscreen captures do not establish those gates.

Canonical Shared **7c8c00b** exposes `IModelFidelityResolver` through
`ModelWriterRegistry` and opt-in `ModelInfoRequest.ResolveFidelity`; GLB and
Blender reuse their existing resolvers. Default inspection stays pixel-free.
AWE **97d2193**, pinned to that exact source, adds the planned `mesh fidelity`
command through existing source/memory ownership and report formatters. Core/122,
Media/16, Blender/100 and AWE/56 focused cases pass, as do AWE portable/Windows
Release builds. Both compiled CLI formats resolve all 31 fixture rows without
output. Blender tests run at **d141691**, whose runtime matches **7c8c00b**.
This supplies G6's reusable resolution and AWE command; full writer, corpus and
rendered gates remain open. No Blender process is started by resolution. Exact
receipts, warnings and remaining work are in WORKING-STATE.

Canonical Shared **ff3fd6c** adds static affine GLB helper lowering for G3.
Original nodes retain mesh/joint/morph identity beneath appended TRS parents;
original matrices remain in bounded `multitoolAffineTransforms` metadata. Both
resolution and writing measure default-pose world positions, including full skin
influences, before admitting rounding. Singular/ill-conditioned transforms and
matrix/basis animation remain explicit limitations. This is a source checkpoint
with 26 unexecuted focused cases; consumer adoption, encoded readback, corpus and
rendered acceptance remain pending. Current-source files, budgets and commands
are recorded in WORKING-STATE. No application pin changed.

Canonical Shared **1ee0d63** adds an optional borrowed `ModelConvertRequest.ReportStream`
for detailed JSON output using the same serial operation and version-one report writer
as file reports. Both destinations can coexist and fail independently while model
outputs remain committed. The operation leaves the external stream open, finalizes
partial batch accounting after item cancellation, and retains only compact per-item
results. AWE **431dd94 / bee6a72** adopts this API through `mesh convert --json`
and `--report`, using exact Shared **575891b**. Its portable build and all 204 focused
Granny/source/CLI cases pass; Windows GUI Release compiles. GUI interaction,
corpus and wider writer gates remain separate. The public GLB `ResolvePlan` checkpoint is **e523397**; unlike
metadata-only inspection, resolution performs admitted pixel preparation. Current
acceptance work and remaining transform gaps are in WORKING-STATE.

Shared `763e299` adds native conversion options and compact billboard/normal
provenance carriers. AWE `bc128fd` pins that implementation and connects Models
source conversion to the existing export job owner and the same Shared operation
used by the CLI. Bounded donor discovery preserves original geometry and reports
provenance; derived donor appearance remains pending. Shared Media/30 focused
checks, AWE portable/69 checks and Windows Release pass at the exact checkpoints
in WORKING-STATE. GUI interaction, renderer fidelity and owner-run Blender gates
remain open. The seven raw-data drops in the earlier ASE GLB smoke are deliberate
exclusions under design sections 2.4 and 6.2; the eighth normal-provenance row is
now retained as Metadata. No native payloads or per-vertex copies were embedded.

## Accepted ownership

| Design rows | Owner | State and boundary |
| --- | --- | --- |
| 2 | Foundation | Mechanical root-type/file rename committed at `5e343a7`: 153 current source/test/tool/API-documentation files; other `Scene*` types and serialized names preserved. Freeze released. AWE `b57f6d6` adopts exact `5e343a7` and keeps its 2D type; renamed Core/Media/native dependencies and AWE GUI compile at `90a83f0` / `e33e63a`; eight actual Archive checks pass. Wider export and renderer fidelity gates remain pending. |
| 3 | Foundation | Partial additive Core implementation; 217 source/model/image checks and 74 legacy geometry checks pass, plus the actual AWE build and Archive probe. Units/basis provenance, native identities/state and absolute morph storage are implemented below. Source-image payload/descriptor/derivation vocabulary is implemented at `b8c4ed2` (`88ab93c` warning cleanup), now tested. Source faces, explicit point domains, raw attribute streams and normal provenance are implemented at `cd61bee` / `90a83f0`. Exact render state is implemented at `b191c63` (172 focused checks); node/billboard, layer-set and skin-source modes at `aa35e1e` / `3586348` pass 110 Core and 36 Media checks. Source material layers and shared summary derivation are implemented at `2d37b74` / `83ea2f0`, with 218 Core and 99 Media checks passing. Source/writer contracts are implemented in row 4 below; animation/timing and palettes remain later cuts. |
| 4 | Foundation | Source/writer contracts, explicit registries, bounded fidelity plans, complete source census, common options and shared external-tool settings are implemented at `f8b0bc7` / `3e081b2`. 115 Core checks pass; 21 affected source checks pass again after test-only cleanup. Batch metadata expansion, destination/skip/collision planning and report publication are implemented at `21cb518` / `e17f4e4`; Release and 79 unchanged report/expansion/contract checks pass. Test-only `8188f71` passes Release and all 31 planner checks. Serial conversion, memory admission/watchdog, compact outcomes and streamed reports are implemented at `9e9a4be` / `305734e`; model inspection, shared read retirement, encoded image summaries and invariant formatters at `505ca4d`. Release and all 127 affected Core checks now pass at `0f6194a`, including the repaired immediate cancellation boundary. Actual consumer/writer integration remains pending. |
| 5 | Foundation | `Media.Processing` extraction implemented at `f8b0bc7`: runtime files moved byte-for-byte, Core-only project, six Media type forwarders, notices and applicable locks. 124 Media/process/architecture checks pass at `3e081b2`. Opt-in deadlines, Windows job limits, watchdog and external-tool discovery are implemented at `8b54e36`: Release and 188 reported Windows checks pass (two Unix-only cases returned early). Cleanup `a3a4ab8` / `46aed24` passes at `aaac4f3`: Release 99 existing warnings, zero errors; 60 affected checks pass and 2 Unix-only checks explicitly skip; see WORKING-STATE for exact evidence and platform gaps. |
| 6 | Bethesda draft / Foundation integration | The peer delivered `src/Slfx77.Multitool.Media.Blender/**`, package v2, importer and `tools/blender/readback.py`; all 118 original source/test hashes matched its manifest. Foundation now owns the requested canonical solution/test integration and concrete fidelity/publication fixes. Core adds required-executable availability and external-writer memory result channels. Source integration `f8c43e7` and corrections through `562d456` pass canonical Release and all 275 Blender checks; Core contracts at `35af989` pass Release and 147 affected checks. Earlier sandbox tests are historical. Ordinary transmission mapping/admission is added at `3fd5b90`; `d75e952` passes Blender Release/282 checks and four Python graph tests. Actual Blender conversion, richer animation, rendered fidelity and consumer gates remain required. See WORKING-STATE for exact receipts and limitations. |
| 7 | Foundation | Direct GLB orchestration, typed admission, geometry/image preparation and fixed-key fidelity were verified through `53c0012` (224 affected Media checks). Transmission transport and per-primitive source-blend lowering are implemented at `3fd5b90`; `1154f77` passes Media Release/433 affected checks and Core Release/135 checks. Bounded derived PNGs and explicit degraded fallback are integrated; source framebuffer alpha, clamping, filtering and rendered parity remain limitations. Native transmission is explicitly unsupported. Matrix/Granny animation, richer layer/alpha/transfer conversion, automatic BC4 companion wiring and consumer gates remain incomplete. Exact receipts and source scopes are in WORKING-STATE. |
| 8 | Bethesda / Foundation | Bethesda may draft new `docs/model-document.md` and only the Blender-specific entries in `docs/owned-source-licensing.md` and `docs/dependency-licenses.md`. Foundation retains other entries, tests, program ledger, solution and dependency wiring. |
| 9â€“11 | Bethesda | Application readers, CLI, tests and deliberate pin adoption. Bethesda coordinates promotion of its completed work into its main application folder without losing existing changes. |
| 12 onward | As in design | Owner-run sampled gates and later animation, game, actor and scene work remain outstanding. |

Shared drafts are authored in the canonical Shared repository, not consumer
submodules or another worktree. The Foundation integrates exact agreed files;
neither session stages or moves the other's unrelated edits, branch or pin.
Blender drafts consume the Core contracts at `3e081b2` plus Processing services at `8b54e36`: no private substitute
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
Source/writer contracts, Processing extraction and new process/tool services are implemented below; batch orchestration remains pending. Animation/timing and palettes remain later cuts. The named Processing API checkpoint permits Blender integration; it does not complete the writer or batch gates. No rename freeze is active. Current consumer pins and exact verification boundaries are in WORKING-STATE.

Exact source render state is committed at `b191c63`: blend algebra, independent
alpha/depth/stencil state, culling, draw order, vertex-color interpretation and
view-angle opacity. Core Release and 172 focused checks pass. Strict consumers
reject these declarations until explicit lowering; material-summary derivation is
implemented below, while writer lowering and renderer support remain open. Node/billboard, layer-set and skin
bind-mode contracts are now implemented with bounded membership, exact source
weights, conservative billboard-summary agreement and strict legacy rejection.
At `aa35e1e`, 110 focused Core checks pass. Analyzer-only `3586348` builds Core and Media, with 36 Media checks passing for source rejection, additive preparation and existing skin/presentation fidelity. Remaining batch operations and actual writer integration prevent treating this as completed cut-1a integration.

Source material layers and the shared summary are implemented at **`2d37b74`**,
with test-only analyzer cleanup **`83ea2f0`**. Source factors and ordered swizzle/
blend programs remain exact; `SceneMaterial.FromSource` derives ordinary fields
through one implementation. Structural validation checks summary agreement and
all bindings, including unprojected layers. Ambiguous or unsupported mappings
remain explicit limitations, and legacy exporters reject unlowered source material.
At `83ea2f0`, Core/Media Release builds pass (47/71 warnings, zero errors), with
**218 Core and 99 Media checks**, no failures or skips. The following checkpoint adds
source/writer contracts and Processing separation; actual readers, writers and
renderer integration remain distinct acceptance work.


The source/writer contract and Processing separation checkpoint is **`f8b0bc7`**,
with test-only cancellation cleanup **`3e081b2`**. The reader registry preserves
content-based ambiguity; coverage requires an independently declared source census.
The writer registry dispatches preflight, pure planning and writing through one
interface, checks exact plan identity and rejects lost feature rows or substituted
destinations. Shared external-tool paths reuse the existing atomic settings store.
Processing has no Media, SharpGLTF or image-library dependency, and Media forwards
all six moved public types. Core and Media Release pass; 115 Core and 124 Media
checks pass, plus 21 affected source checks after cleanup. No new scoped diagnostic
remains. NuGet vulnerability metadata was unavailable during restore; emitted
build warnings are recorded with their exact build scope in WORKING-STATE.

Bethesda's reserved static admission/package/importer implementation may now use
exact `3e081b2` in canonical Shared. This releases useful independent row-6 work
without claiming the executable gate is complete. Processing checkpoint **`8b54e36`** now
adds deadlines, job limits, memory observations and external-tool discovery, and
releases BlenderRun and registration implementation. Its Release build and 188
reported Windows checks pass; two Unix-only tool cases returned early and did not
validate those platforms. Cleanup `a3a4ab8` / `46aed24` is verified at `aaac4f3`: Release 99 existing
warnings, zero errors; 60 affected checks pass and 2 Unix-only checks explicitly skip.
Memory recovered before admission; the 4 GiB gate remained in force. Linux/macOS and actual Blender gates remain unverified. Foundation still owns batch output planning, operations,
formatters and the memory gate. No private runner, temporary interfaces or GLB
intermediate is introduced. The peer's measured per-game unit declarations remain
application inputs; Shared must not replace them with the former 1/70 assumption.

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
Actual writers, batch operations and fidelity gates remain outstanding. New process/tool
services are implemented and checked at the exact boundary recorded above.

## Model inspection and formatting checkpoint

`505ca4d7f37c60505ef0af38e8399148aa322c77` implements `ModelInfoOperation`,
text/JSON formatters, payload-free metadata results, and the conversion operation's
shared read/retirement implementation. `ModelReadPurpose.Inspection` requires an
explicit reader opt-in (`SupportsInspectionWithoutPixelDecoding`, false by default);
conversion behavior retains its default. Source counts preserve point-domain size,
source faces and explicit Joint roles. Writer preflight/admission stays pure and
pixel-dependent rows remain pending. The independent Media `Bc1BlockInspector`
provides bounded encoded transparency inspection; adapters own layout and binding.

The source was unverified when first committed. At `0f6194a`, Release and all 127
affected Core checks pass, plus the BC1 cases in 303 passing Media checks. Two
initial cancellation failures were repaired in the shared gate without changing
the consumer assertions. See WORKING-STATE for exact receipts and historical
admission timeouts. Actual application adoption is still incomplete. No GLB writer, Blender fidelity, adapter opt-in, typed palette or
later animation-contract work is implied complete.
