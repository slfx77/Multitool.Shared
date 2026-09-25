# Native billboard translation

The native presentation workspace accepts translation-only animation on a
billboard or its ancestors. It uses the existing pose evaluator and the current
sampled pivot when facing the camera. Source keys, geometry, scale, orientation,
node identity and interpolation remain unchanged. Seeking evaluates the source
again; it does not accumulate a previous camera correction.

Admission allows translation component tracks, translation-only clip
post-transforms, and matrix tracks using PreviousKey, NextKey or LinearClamped.
Every matrix key must match the authored local transform exactly outside its
three translation components. Rotation/scale component tracks, changing matrix
bases, extrapolated/quadratic matrix policies, reflected/sheared/singular
billboard bases and camera-presented skins retain explicit rejection. An
unsupported effect in an unselected scene does not block the selected scene.

`SceneBillboardAnimationAdmission` performs a constant-space scan of matrix keys;
the existing workspace retains its bounded node arrays. Cancellation is checked
per key. Native rendering and geometric inspection use the same published
presentation corrections; no second animation clock or source owner is added.

The motivating AWE fixture previously rejected an OMT-type sprite with two
identical matrix keys. Its negative case now changes the matrix basis. New
consumer cases exercise constant and translating NextKey tracks through AWE's
actual adapter. Shared cases check moving ancestors, retained child geometry,
camera-plane/axial facing, seek/replay, unsupported transforms and cancellation.

These authored fixtures define the scoped behavior. They do not establish
private-game fidelity or native window interaction. The retained browser's
load-time billboard anchor is not used as an animated-pivot oracle. Exact build,
test and application-pin evidence is recorded in `WORKING-STATE.md` after execution.
