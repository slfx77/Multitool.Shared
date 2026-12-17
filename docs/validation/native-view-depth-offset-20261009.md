# Native view-depth offsets — October 9, 2026

Canonical contract/export integration: **2f265c18**. Native implementation:
**09f6610ca10afb936c926e3ad578a0fbe92de201**. The
[machine receipt](native-view-depth-offset-20261009.json) ties 37 source files and
four actual Windows payloads to the tests and GPU captures.

Shared now executes explicit affine perspective-distance and normalized
orthographic-depth offsets for admitted opaque/masked world surfaces. Ordinary
materials keep their existing shader variants. Admission rejects unsupported
sky, blended, additive and transmission surfaces, unacknowledged cameras and
coefficients that native Float32 arithmetic cannot represent. Raw source raster
bias remains separate and unsupported where previously refused.

Visible four-sample rendering evaluates depth at each sample. Raster inspection
retains original and tested depth independently, orders candidates by tested
depth and authored submission, and unprojects the original depth. Geometry,
primitive identity and source navigation coordinates are preserved. Existing
inspection constructors and resolution overloads remain available. Pipeline
allocation and retirement use the existing bounded owner; root-signature usage
remains 64 DWORD. The shader behavior follows the documented
[HLSL sample/depth semantics](https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl-semantics).

GLB and Blender retain the typed source declaration and report explicit
`view-depth-offset-unrepresented` degradation. They do not silently move geometry
to approximate a view-dependent rule.

Validation:

- **382 distinct focused tests pass**, without failures or skips: Core 28,
  Media 30, Blender 64, native policy 257 and strict production HLSL compilation 3.
- Full builds pass: Core 330 warnings, Media 254, Blender 215, final native tests
  51 and final x64 Windows gallery 949; zero errors. Existing diagnostic debt
  remains. Introduced component findings were repaired.
- Actual GPU run: **37 cases / 891 checks**, including shutdown, and ten new depth
  captures. Perspective distances 2, 20 and 200, orthographic offsets, foreground
  occlusion, separate-node ordering and sloped 1x/4x surfaces pass fixed pixel,
  original-coordinate and independent depth expectations. All 18 source leases
  and graphics leases release; process exits 0 with empty stderr.
- The four-sample crossing has independently calculated winners green/red/
  green/red. Its resolved center pixel is the expected mixed color; neighboring
  picks retain both original planes in the correct order.

Actual reviewed GPU output:

| Case | Capture |
| --- | --- |
| Four-sample crossing | [Red/green crossing](../../TestOutput/view-depth-offset-20261009/gpu4/view-depth-crossing-4x.png) |
| Genuine foreground remains visible | [Blue foreground](../../TestOutput/view-depth-offset-20261009/gpu4/view-depth-perspective-foreground.png) |

Earlier attempts remain recorded. The first selected an old output directory
and is not current acceptance. The second exposed an actual strict FXC compile
failure; the third passed eight new cases before exceeding the probe's aligned
MSAA color allocation. The single-return shader repair is covered by strict
compilation tests; only the probe allowance changed from 4 to 8 MiB. Production
memory defaults were not raised. Duplicate failed-attempt PNGs were removed;
their hashes and sizes remain in the receipt. Retained evidence is approximately
3.03 MiB, without corpus or executable copies.

NMT's ranked-world adapter adoption and actual-game comparison remain separate.
This qualifies Shared's mechanism, not Xbox engine fidelity, real pointer gesture
acceptance, full material/animation support, platform publishes or release readiness.
The six-milestone program and TB1–TB6 remain active.
