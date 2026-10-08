# World-viewer S1 integration

October 7, 2026. Integrates Bethesda's `f8bd81f4bbee20c60e73e7c026c315363c4fedfb`
onto canonical `7cfd261ee5258a95b97c746450e09546d1d2136a`, preserving its history.
The contracts cover world catalogs, map markers/streaming sources, scene content
and coordinate-aware focus. Existing consumer pins remain unchanged.

Integration review found and repaired three defects:

- Streamed marker queries expanded the unrotated footprint radius by padding on
  only one axis. A rotated corner can extend by `sqrt(2) * padding`. The spatial
  query now includes that reach while the final hit rule remains unchanged.
  Four area-filtered-source regressions check both padding sources, all four
  directions, agreement with materialized markers, and outside misses.
- Tile and view-raster admission multiplied two maximum integers by four in a
  signed 64-bit expression, allowing overflow past the byte budget. Both compare
  the safe two-dimension product with `MaximumRasterBytes / 4` instead. Tests
  reject maximum-integer dimensions and retain the exact 8192-square boundary.

The initial Full Core.Tests dependency-graph build passes with 750 warnings and
zero errors. Its one added test naming diagnostic was repaired with an explicit
interface implementation; the final affected build passes with 315 warnings and
zero errors. The different totals reflect incremental build coverage. Existing
diagnostic debt remains; the old `MapValidation.Copy` caller-name warning is
unchanged. All **78 Maps/Worlds tests pass**, with no failures or skips.

Logs are in `TestOutput/world-contract-integration-20261007/`: `build.log`,
`build-final.log`, and `tests.log`. The earlier peer-base Core/Media failures
remain historical evidence and were not rerun or declared resolved here.

Map claim A may proceed on the peer's recorded branch. Keep `InspectionTarget`
unchanged and bridge full `ulong` element identities to stable domain-scoped
occurrences. Preserve reverse resolution, duplicate placements, source/document
identity and history; reject stale/foreign targets. Streaming sources must not
require eager world materialization. Keep current map-control defaults intact.

This is portable-contract integration, not completed viewer adoption, rendering
parity, performance acceptance or release readiness. No GUI launch/input, WSL,
backup generation, payload copies, peer branch/pin changes or publication occurred.
