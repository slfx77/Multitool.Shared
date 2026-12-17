# Scoped inspection source provenance

The owned Bethesda adaptations described below use the repository's
[0BSD license](../../../LICENSE), following the owner authorization and scoped
[source review](../../../docs/owned-source-licensing.md). Their source provenance
is retained here. The copied application MIT license has been removed from this
directory; other application and third-party licenses remain outside this scope.

The ordered-hit cycling and prior-selection transitions in `InspectionSelection.cs`
adapt BethesdaMultitool's
`src/BethesdaMultitool/App/Controls/WorldView3D/WorldView3DControl.Input.cs:431-503`,
from clean donor commit `1e319988f11a1fc47d15d304a0e27ddafae219ab`.
The reviewed raw donor file has SHA-256
`d23450459431328d97fac5237b3af09d3d9b5afd9178bad95204e03d2c57d18c`.
This is the preserved CRLF donor-file hash, not the LF Git-blob hash.

The extraction retains fresh ordered-list cycling, suppression of repeated target
history, oldest-entry eviction and back navigation without repushing. The shared
implementation adds exact source/domain/occurrence identity, query invalidation,
bounded result copying, failure/cancellation publication rules and a history ring.
Those additions do not establish Bethesda renderer or application adoption.

No Bethesda record model, collision policy, terrain, shader, asset or native
library is included by this scope. `InspectionDomain`, `InspectionTarget`,
`InspectionResult`, `InspectionQuery` and the two policy enums are newly authored
portable contracts. Substantial adapted transitions remain attributed as above.

`SceneTriangleIntersection.cs` also adapts the scalar intersection flow of
`src/BethesdaMultitool/Core/Formats/Nif/Rendering/Terrain/RayTriangleIntersector.cs`
from that same donor commit. The reviewed raw donor file has SHA-256
`8c177841b14a1aaa7e6b45e8c8dc109e5f071dbcbafd47519fb3da25a2b0bfa6`.
This is also the preserved CRLF donor-file hash. The shared form uses binary64
scalar intermediates, an explicit closed camera clipping interval,
ordered world-face admission and finite owned evidence. It removes the donor's
fixed mesh-unit determinant epsilon. These changes do not reproduce a renderer's
visible-pixel, material, collision or application selection policy.

`IInspectionProvider`, `SceneTriangleInspectionProvider`, its request/limits and
`InspectionTriangleFaces` are newly authored portable contracts and orchestration.
The provider reads existing complete pose positions; it does not import another
geometry decoder, animation evaluator or native picking implementation.

`SceneSelectionGeometry` retains the twelve box edges from Bethesda's
`SelectionHighlightRenderer12` at `9f08c55d2631803a5e39f691e0ad71dc93c250cc`.
Its posed bounds, camera correction, singular-transform fallback and bounded
accumulator are shared implementations. The optional enclosing-placement
priority in `SceneTriangleInspectionProvider` follows `WorldView3DControl.Input`
at that checkpoint, using current geometric bounds rather than importing the
game's reference, terrain or collision types. It does not claim pixel occlusion.

This provenance notice is configured for Core build, publish and package output
under `notices/Slfx77.Multitool.Core/Inspection`. Core's package license expression
is `0BSD AND MIT`. Historical build and package evidence retains the MIT notice and
license bytes distributed by those earlier checkpoints; this change does not
rewrite that evidence or claim validation of a newly built package.

`SceneSurfaceQuery` reuses the same attributed triangle intersection helper for
nearest posed-surface queries. Its bounds cache, source-domain checks and bounded
query orchestration are newly authored; it does not import game collision policy.

The continuous visual walk sweep in `SceneSurfaceQuery` and its portable helpers
adapts BethesdaMultitool's owned `WalkHorizontalCollision` and
`WalkSurfaceSlopePolicy` at `c94ac2f1c18922919a231f689238bb768e427191`, under
`src/BethesdaMultitool/Core/Formats/Nif/Rendering/Walk/`. Their preserved CRLF
SHA-256 values are respectively
`1738914b201d1fa1896044f7a4fa5ef746c6d9c3bdc4549eb2ce8b9a56fce900` and
`dad05e67d38d9f8e5a5f3d591872a9dc2ab1e44f4df35709f8c07f7570bea3ae`.
The extraction retains body-height clipping, analytic circle/segment contacts,
four bounded slide steps and the overlapping 45-degree wall/60-degree ground
partition. It uses arbitrary explicit world-up axes, eye-relative binary64 math,
current borrowed pose geometry, cancellation and the existing per-instance bounds
cache. It does not import Havok/NIF readers, cold bounds policy or authored physics.
The native opt-in uses the donor's 24/112 body-radius and 0.05/112 contact-offset
proportions with the actual document-unit eye height. The original BMT consumer
remains independently owned until its own deliberate migration and parity checks.
