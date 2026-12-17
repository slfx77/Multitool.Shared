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

Floors use the overlapping Bethesda slope policy: faces steeper than 45 degrees from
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

## Verification and consumer adoption

Shared runtime **55308b70719dde5924cc7bd8e3da2ceb8e0207bd** passes Release Core
compilation and all **46 focused cases**, including continuous high-speed sweeps,
wall sliding, repeated camera contact without climbing, endpoint/step clipping,
arbitrary up axes, scale changes, exclusions, pose identity and cancellation.
The 44 pre-existing Core warnings remain; no new changed-code diagnostic.

AWE adoption **5f0c972** opts both native presentation factories into visual walls.
AWE main **6375b2a**, with final native source **24c89f4**, pins this exact runtime.
Its portable Release/54 Scripts-operation regression cases pass at **56d107c**;
Windows GUI Release passes at **24c89f4** with 13 existing warnings and no errors.
The Scripts cases do not claim collision or rendered acceptance.

Canonical receipts in `TestOutput/archive-waveform-20260914/`:
`VisualWalkCoreBuild01`, `VisualWalkCoreTests01`, `ScriptsWalkAwtBuild02`,
`ScriptsWalkAwtTests01` and `ScriptsWalkWindowsBuild02`. All use the default 4 GiB
admission, locked restore and isolated one-node builds where applicable.

Native interaction and game-level navigation acceptance remain open, including
actual map traversal and game-specific collision fidelity. The geometry checks
and compilation do not replace those gates. Bethesda files and pins are untouched.
