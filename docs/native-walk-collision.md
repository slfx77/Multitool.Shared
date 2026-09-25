# Native visual walk collision

`SceneSurfaceQuery.ResolveHorizontal` extends the existing exact scene/pose query
with a continuous cylinder-footprint sweep. `SceneWalkBody` supplies eye height,
step height, radius, head clearance and contact offset in document units. The
query borrows the complete current pose and reuses its instance bounds and
inclusion policy; it retains no second copy of vertex data.

The kernel adapts Bethesda's body-height triangle clipping, analytic swept circle
against edges/endpoints, earliest-contact selection and four wall-slide steps.
Eye-relative binary64 arithmetic supports arbitrary world-up axes and avoids a
fixed game-unit epsilon. Initial penetration never invents a depenetration move;
entering motion is constrained while tangential/outward movement remains possible.
Cancellation or a stale/foreign pose produces no new camera state.

Floors use the overlapping Bethesda slope policy: faces at least 45 degrees from
horizontal can constrain the body; `NearestGround` admits floors through 60
degrees. This prevents vertical wall faces from lifting a grounded camera on
successive frames. The existing unrestricted `Nearest` query remains available.

`NativeScenePresentation.ResolveVisualWalls` is an explicit opt-in. AWE enables
it for admitted model and level scenes, retaining it across scene selection. The
shared presenter scales Bethesda's radius (24/112) and contact offset (0.05/112)
to the actual camera eye height and uses the same camera head clearance. Existing
callers of the ray-only provider keep their prior behavior; applications can also
supply an explicit `SceneWalkBody` through the native view overload.

This is visual navigation geometry. It does not replace game-specific Havok/NIF
collision, cold bounds policies, terrain or other physics adapters. Sky,
billboards and flipbooks are excluded by the existing source policy; transparent
texture pixels do not create holes in triangles. Ground sampling remains a ray
under the eye, rather than a capsule-foot support solver.

The provenance and authorized 0BSD scope are in
[Inspection/NOTICE.md](../src/Slfx77.Multitool.Core/Inspection/NOTICE.md).
Focused verification and the actual consumer checkpoint will be recorded after
execution. Native interaction and game-level navigation acceptance remain open.
