# Written local-point contraction

The local-difference calculation now applies the existing written quaternion and
factor point evidence before subtraction. This preserves correlation when that
local difference enters an uncertain parent transform. The native-side contraction
already existed; the source and written uncertainties remain independent.

The identity projection adds bounded, fixed-dimensional work. Original rounding
charges, fallback/intersection behavior, cancellation, and hierarchy depth/work
limits remain unchanged. No tolerance changes or clip omission are introduced.

Actual Full/Release portable Core test-project build passes with 766 warnings and
zero errors; neither changed source emits a diagnostic. All 20 selected synthetic
cases pass without skips, including two new precision cases using 27 independent
source, written and parent choices each. Both owned phases are terminal with normal
leases released. Repository-wide diagnostic debt remains open.

This qualifies the narrow correction, not complete animated conversion. Reporter
still requires a new affected certificate calculation; its previous bound above
0.0005 remains the recorded result. No application pin or rendering output changed.

[Source hashes, scoped costs and actual run](validation/shared-written-local-contraction-20261019.json).
