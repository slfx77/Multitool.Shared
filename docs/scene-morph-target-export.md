# Independent morph-target GLB export

Numeric spline runtime **02be711**, current checkpoint **0d3a9a5**, September 26,
2026. This advances SA5 through the existing executable GLB writer; it does not
complete animation export or renderer adoption.

## Implemented

`ModelGltfMorphTargetChannels` lowers scalar controllers independently, then
`ModelGltfMorphPacking` emits one complete weights sampler per exact node. It
supports Constant, STEP, LINEAR, CUBICSPLINE, normalized Hermite and named TBC
curves, plus degree-zero through degree-three numeric B-splines with Float32 or
compact signed Int16 controls. The generalized analytic numeric spline helper
handles widths one through four without quaternion normalization; scalar morph
export uses width one. Degree zero becomes STEP, degree one LINEAR, and degrees
two and three CUBICSPLINE. Clip and controller clocks use the existing verified
clock lowerer. Signed spline domains remain intact until clock lowering maps them
to nonnegative output time.
Targets can have different knots, endpoint ranges and controller clocks; multiple
instances of one mesh retain independent node identities and defaults.

Untouched weights use node overrides, then mesh defaults, then zero. Negative and
greater-than-one values remain unchanged. Constant-only clips preserve authored
duration; the existing refusal of competing clock and authored-duration intervals
remains. Ordinary TRS and legacy full-vector morph channels on other nodes survive
in mixed clips. Complete-vector and individual drivers on the same node remain a
structural conflict.

Union knots preserve one-sided derivatives for continuous linear/cubic mixtures.
An interval Bezier-control difference bounds packing error continuously, including
Float32 value/tangent storage. Packing reserves at most `5e-7` absolute weight
error. Source tangent or spline conversion and clock analysis share a separate
`5e-7` absolute weight allowance: the clock subtracts the preceding conversion's
continuous bound. The spline certificate includes stored values/derivatives and
rational-knot displacement. Existing clock domains and exclusions remain. This is
not a new claim of bitwise source-engine or arbitrary consumer sampling identity.

Source-indexed `morphTargetTracks` metadata preserves exact node/target ordinals,
state, interpolation, fallback/static values, TBC declarations, clocks and track
policy. Spline metadata retains degree, width, control count, source interval and
compact encoding/bias/multiplier; exact controls remain in the source and exact
dump. Duplicate names and preceding metadata-only clips do not shift source
identity. Source arrays remain unchanged. Direct builder bypasses still reject
unlowered scalar tracks; the planned writer owns conversion.

## Bounds and explicit refusals

Scalar clock partitioning/emission is capped at 65,536 pieces/keys before expansion;
legacy tracks retain their existing limits. Preparation reserves scratch alongside
retained scalars. Packed numeric payload and conservative union storage are capped
at 128 MiB across the document, with existing aggregate key limits retained.
These are accounted working-payload limits, not total process RSS or a GC limit.

Spline knots that collapse in Float32, nonrepresentable degree-zero jump times,
nonfinite or underflowed derivatives, and excessive continuous precision error
are refused. Existing key, metadata and preparation limits remain unchanged.
Varying STEP and continuous targets on one node are explicitly refused because
one ordinary glTF weights sampler cannot preserve both interpolation policies losslessly.
Suppressed animated geometry and unsupported Euler/property/Squad collections
continue to refuse publication rather than dropping channels. Blender's new-track
lowering remains unfinished. Admitted native property updates are now implemented;
[their source limits and evidence](native-animated-properties.md) remain separate
from GLB export and GPU fidelity.

## Checks and adoption

- `NumericSplineExportBuild02` at **0d3a9a5**: Release Media passes, 101 warnings
  and zero errors.
- `NumericSplineExportTests01` at **02be711**: all **494 Models cases pass**.
  `NumericSplineExportTests02` at **0d3a9a5**: **23 focused new cases pass**,
  including numeric widths, scalar spline playback, clocks and explicit refusals.
- AWE adoption **03fb56d / 0d3a9a5**: portable Release passes (46 warnings),
  **1,567 selected cases pass**, 132 explicit corpus cases excluded. Windows GUI
  Release passes with zero warnings/errors. Receipts: `NumericSplineAweBuild01`,
  `NumericSplineAweTests01`, `NumericSplineAweGui01`.

Earlier scalar-target receipts remain valid for their original checkpoints:

- `MorphTargetExportBuild02` at **b680901**: Release Media passes, 101 warnings,
  zero errors and no changed morph/clock-file diagnostics.
- `MorphTargetExportTests02`: **471 Models cases pass**, no failures/skips,
  including 16 new serialized-playback, metadata, precision and refusal cases.
- AWE adoption **65c071d / b680901**: portable Release passes (46 warnings),
  **1,567 consumer cases pass**, 132 explicit corpus cases excluded; Windows GUI
  Release passes with zero warnings/errors.

Receipts under `TestOutput/archive-waveform-20260914` use the above prefixes plus
`MorphTargetAweBuild01`, `MorphTargetAweTests01`, `MorphTargetAweGui01`. The first
Shared run (`MorphTargetExportTests01`) retained three new fixture failures: two
incorrectly combined clocks with authored duration, and one expected rejection
from the existing empty-draw skip path. The fixtures now exercise valid clock
windows and suppressed animation alongside retained drawable geometry. Original
regressions were not weakened. `Build01` also retains three corrected new warnings.

No GUI was launched. Clean restore/publish, native interaction and corpus/platform
acceptance remain separate. Bethesda and the other application pins are unchanged.
