# Granny 2 source-domain admission

Implemented in canonical Shared `44c529ee`, with exact-comparison analyzer notes
and a test-helper correction in `6556f36d`. Full isolated Core/test builds pass
with 197/313 existing warnings and no new findings; all 198 focused cases pass.
The new `EncloseNumericDefined`, `EncloseQuaternionDefined`, and SRT
`EncloseDefined` APIs prove finite evaluation across an admitted Float32 source
window using the existing calculation graph. The original successful-value APIs
retain their behavior. [Validation](validation/granny2-defined-domain-20261001.json)
and [scoped callable review](complexity/granny2-defined-domain.json).

Application pins and animated writer admission are unchanged. Source clocks,
authored playback duration, hierarchy, deformation and independent destination
error bounds remain separate integration obligations.

## The missing obligation

`SceneGrannyCurveArithmetic.Round` rejects a PC24 operation when the preceding
binary64 result is nonzero and has magnitude below `2^-1022`. Binary64 subnormals
extend down to `2^-1074`. Exact zero, including signed zero, is accepted. PC24
retains a 24-bit significand with the binary64 exponent domain; this is not a
Float32 operation. Explicit Float32 stores can validly produce subnormals or zero.

Finite endpoint calculations cannot detect a rejected interior intermediate.
Admission must cover the actual finite Float32 times in a selector window, with
original Float32 knots and controls. It must not claim all real numbers between
the endpoints are valid source inputs. A caller beginning with double times still
needs its explicit clock and Float32-store mapping into the admitted window.

## Concrete source counterexample

Use a degree-two XYZW quaternion curve, PC24, with:

- Times: `[0, 1, 2^73]`.
- Controls: `[(1,0,0,0), (1,0,0,2^-149), (1,0,0,0)]`.
- Inclusive window: `[0, 2^-100]`, entirely in native selector index 1.

Every listed value is representable in Float32. Padded boundary gathering repeats
the first control; its sign comparisons do not negate these controls. At the
legal interior time `t = 2^-149`, the stored quadratic schedule gives:

```
delta = u = t
final = (delta / 2^73) * u = 2^-371
retained blended w = final * 2^-149 = 2^-520
retained w * retained w = 2^-1040
```

The last operation produces a nonzero binary64 subnormal and PC24 rejects it.
Storing `w` first gives zero, but the raw quaternion norm deliberately uses the
retained, unstored `w`; replacing that operand would change the source algorithm.
The other stored components are `(1,0,0)`.

Both endpoints succeed: retained `w` is zero at the start and `2^-422` at the
stop, whose square is normal binary64 `2^-844`. The successful-value interval graph can
return the constant stored quaternion `(1,0,0,0)` over this window despite the
interior failure. The same curve can therefore expose the hole through SRT
sampling with an ordinary finite bind frame. These are calculations from the
source schedule, with both successful PC24 endpoints and the failing interior
now checked by `PartitionDoesNotCertifyInteriorArithmeticDefinedness`.
`SceneGranny2DefinedBoundsTests` verifies PC24 whole-window refusal, retained
legacy endpoint bounds, and PC53 admission containing actual interior samples.

## Discrete arithmetic metadata

`SceneGranny2DomainInterval` carries discrete metadata without changing generic
`SceneClockInterval`. `SceneGranny2DomainArithmetic` delegates range operations
to the existing implementation and optionally requires whole-window admission.
Both public policies share the same curve and pose expression graphs. The actual
runtime samplers and their operation/store order remain unchanged.

Carry an interval together with an integer quantum exponent `q`, meaning every
attainable value is an integer multiple of `2^q`. Treat an identically zero value
separately. This invariant belongs to the actual operation graph, not to sampled
endpoint values or an arbitrary binary64 interval.

Seed a varying stored Float32 input with `q = -149`; exact constants may use their
actual dyadic exponent, found from their significand's trailing bits. Keep the
existing endpoint arithmetic and Float32 stores. Track the metadata alongside
that same graph rather than substituting an ideal-real formula.

| Operation | Conservative quantum / obligation |
| --- | --- |
| Add, subtract | `q = min(qA, qB)`; an exact-zero operand need not lower the other quantum. |
| Multiply, square | `q = qA + qB`, or `2*qA`. Exact-zero results require finite admitted operands. |
| PC24 gate for those operations | `q >= -1022` proves a nonzero binary64 operation result cannot be subnormal. Otherwise refuse unless a separate range argument proves safety. |
| Divide | First exclude zero from the denominator. Choose integer `U` with `max(abs(denominator)) < 2^U`. A nonzero numerator is at least `2^qA`, so the exact quotient exceeds `2^L`, where `L = qA-U`. If `L >= -1022`, the operation is safe from this hole and PC24 output has quantum `L-23`. A zero numerator does not excuse a zero divisor. |
| Square root | Require a nonnegative operand. A positive binary64 input is at least `2^-1074`, so its square root is normal; PC24 cannot encounter this subnormal-result hole. A conservative output quantum is `floor(q/2)-23`, with exact zero handled separately. |
| Successful Float32 store | Restore at least `q=-149`; `max(previous q, -149)` is valid when previous metadata exists. This applies only at a real store in the source schedule. |
| Negate, union | Preserve `q` for negation; take the minimum of branch quantums for union. Preserve existing signed-zero behavior. |

Binary64 rounding preserves a dyadic lattice: a value already on that lattice is
either exactly representable at its exponent or rounds to a coarser grid. The
subsequent PC24 rounding also preserves it. Thus addition/multiplication quantum
rules remain valid under the implemented double-rounding schedule. For division,
rounding cannot cross below the exactly representable lower power of two, and a
normal PC24 result of exponent at least `L` has spacing at least `2^(L-23)`.

A sign-separated result interval with successful endpoint operations is an
alternative local safety proof: monotonic endpoint extrema exclude zero and the
subnormal gap. A result hull containing only zero is also safe for that primitive
when its endpoint construction bounds the full operation. Such conclusions apply
only after preceding operations have been admitted. After sign-separated PC24
division, the universal spacing of PC24 outputs permits
`q = ILogB(minimum absolute bound)-23` if the numerator-based estimate was
insufficient. This uses proved output precision and magnitude, not the dyadic
encoding of an observed endpoint. Use integer exponents; `U=1024` is a
valid mathematical upper bound and must not be constructed as a finite double.

PC53 accepts binary64 subnormals, so this extra PC24 gate is unnecessary there.
The same finite-range, divisor, square-root and store checks still apply. After
a rounded primitive, the universal output grid is at least `2^-1045` for PC24
and `2^-1074` for PC53; exact constants, negation and branch unions do not acquire
this precision prematurely. Square-root exponents use floor division, including
negative odd exponents. An exact-zero numerator never excuses a zero divisor.

`FromStoredRange` checks exact Float32 endpoint representability, but that check
alone cannot establish the provenance of interior values. Its SRT call sites
consume actual stored channel outputs. The two S1244 analyzer exceptions require
exact equality for singleton detection and stored-value admission; epsilon
comparisons would make the proof unsound.

## Validation and remaining bounded work

The lattice proves separation from zero when nonzero; it does not prove that zero
is impossible. Retain independently: selector/time admission, every required
nonzero divisor, finite arithmetic extrema, finite component stores, and strictly
positive accumulated quaternion norm. In SRT finalization the branch-only norm
cast is allowed to become positive infinity; its reciprocal-root branch uses the
retained norm. Do not replace that cast with a finite component-store guard.

Twenty new executed cases cover ordinary degrees 0/1/2 in both precisions,
zero-crossing ranges, stored subnormals/signed zero, SRT normalization thresholds,
rest-relative sign branches, branch-only infinite norm stores, invalid input,
cancellation and atomic output publication. Primitive checks also cover hidden
subnormal subtraction/division, exact underflow to zero, and the square root of
the smallest positive binary64 input. The 198-case run includes the retained
curve/SRT and source-window regressions; repeated runs are overlapping evidence.

Difficult or extreme cases may conservatively refuse. Optional refinement
can split by ordered Float32 time values, with exact knot/successor ownership, and
retry. No new refinement or singleton fallback is implemented; singleton requests
use the same graph. A future bounded singleton fallback could execute the actual
sampler. Never turn
sampling success or exhausted refinement into a whole-window guarantee.

Metadata adds constant work/storage per existing fixed-width arithmetic node;
curve selection remains logarithmic in control count. Preserve finite ordered
time and precision checks before work, existing control/window limits, cancellation
checks, and atomic publication. Before adding refinement, define an explicit cap
on total windows, operation visits, and singleton evaluations; check the cap
before proportional allocation and each growth step. Float32 ordinal differences
and midpoint calculations need checked wide integer arithmetic and explicit
signed-zero handling. Exhaustion returns unsupported admission, never partial
certification. Clock partition, local pose, hierarchy, and deformation evidence
remain distinct obligations.

## Next duration integration

The matrix-track loop in Core `SceneClockConversion.PlaybackWindow` and
Media.Blender `BlendAnimationAdmission.Duration` currently omit raw Granny 2
duration: that `SceneMatrixTrack` constructor retains empty `Times` and
`CurveDurationSeconds = 0`. An explicit `SceneGranny2SourceWindows` output window
avoids inferring a zero-length request from those fields. Future writer
integration must honor the authored playback duration, validate the actually
reached source domain, and avoid implicit holding or truncation. Those duration
callers and the writer are not integrated by this change.

The authored property is `SceneAnimation.DurationSeconds`; preserve it at the
playback-duration resolver without changing `PlaybackWindow`'s existing explicit
clock-period contract. A shared matrix source-extent helper can remove the
duplicated omission. Without authored duration or clocks, raw Granny 2 extent
comes from original terminal knots of non-singleton channels, not the generic
`CurveDurationSeconds` policy. Use the largest candidate extent, then admit all
actually reached channels; unequal domains or a positive source start may require
refusal, never an implicit hold or truncation. Entirely constant/empty raw tracks
do not justify inventing a positive duration. Keep raw-writer admission unchanged
until the complete conversion obligations pass.
