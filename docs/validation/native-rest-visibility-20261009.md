# Native authored rest visibility — October 9, 2026

Canonical Shared runtime `2a90497a646c9e482925aca34797dc7824525dda` fixes the
peer-reported visibility defect: the native renderer created a presentation
workspace for hidden rest nodes, then discarded it when no animation or camera
effect required it. It now retains that workspace for authored hidden nodes,
including meshless ancestors. Existing draw ordering, inspection and overlays
honor its inherited visibility without removing source geometry.

Full x64 Release gallery build passed: **949 warnings, 0 errors, 160.523 s**.
No diagnostic falls on an added/changed line; eight existing findings remain in
the changed files. This is not repository-wide diagnostic clearance.

The actual GPU probe passed **39 cases and 931 suite assertions**, plus the final
retirement assertion (**932 total**). Two added cases exercise a directly hidden
mesh and a hidden meshless parent with a visible child. Both retain two original
mesh instances and submit only the visible sibling. Fenced color readbacks show
background at the hidden placement and white at the visible placement; GPU picks
omit the hidden candidate and retain the sibling's original identity. The probe
deliberately keeps hidden geometry in its broad-phase candidates, so CPU filtering
cannot hide a renderer failure. One case uses matrix-only rendering parameters
with no camera object.

Actual captures were reviewed:

- [Directly hidden mesh](../../TestOutput/rest-visibility-20261009/gpu/rest-hidden-mesh.png)
- [Hidden parent and visible child](../../TestOutput/rest-visibility-20261009/gpu/rest-hidden-parent.png)

The probe exited normally with exit 0, empty stderr and no trace/closure failure.
All 18 source leases and native graphics leases were released. The build
coordinator shut down its exact compiler server; absence was verified. Its
completed log was compressed losslessly and independently hash-checked before
the original was individually removed. No payload copies or recursive cleanup.

The [source/payload receipt](native-rest-visibility-20261009.json) binds the three
committed paths, three actual payloads and bounded evidence to this result. No
application pin moved. Consumer adoption, affected game-route acceptance,
physical-pointer interaction, broader fidelity and all quality/platform/release
obligations remain open. This scoped fix does not complete M1–M6/TB1–TB6.
