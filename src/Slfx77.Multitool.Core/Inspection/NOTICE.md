# Scoped inspection source provenance

The ordered-hit cycling and prior-selection transitions in `InspectionSelection.cs`
adapt BethesdaMultitool's
`src/BethesdaMultitool/App/Controls/WorldView3D/WorldView3DControl.Input.cs:431-503`,
from clean donor commit `1e319988f11a1fc47d15d304a0e27ddafae219ab`.
The reviewed raw donor file has SHA-256
`d23450459431328d97fac5237b3af09d3d9b5afd9178bad95204e03d2c57d18c`.
Its MIT terms are reproduced unchanged in the adjacent `LICENSE.BMT.txt`.
The repository root 0BSD license does not replace those terms.

The extraction retains fresh ordered-list cycling, suppression of repeated target
history, oldest-entry eviction and back navigation without repushing. The shared
implementation adds exact source/domain/occurrence identity, query invalidation,
bounded result copying, failure/cancellation publication rules and a history ring.
Those additions do not establish Bethesda renderer or application adoption.

No Bethesda record model, collision policy, terrain, shader, asset or native
library is included by this scope. `InspectionDomain`, `InspectionTarget`,
`InspectionResult`, `InspectionQuery` and the two policy enums are newly authored
portable contracts. Substantial adapted transitions remain attributed as above.

Both notice files accompany Core build, publish and package output under
`notices/Slfx77.Multitool.Core/Inspection`. The package license expression is
`0BSD AND MIT`.
