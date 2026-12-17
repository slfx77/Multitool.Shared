# NMT Shared PNG and filename layout — October 9, 2026

NMT `b94fa3de502a84849003979cfde46c4a0a3f9953` records and runs Shared
`a99845df58ab584a684d77e8f060c25d82e81644`. PNG integration is validated;
the bounded Models GUI check is **partial**, with numeric-column alignment open.
The [machine receipt](nmt-shared-png-20261009.json) records committed-source
comparisons, payload hashes, exact commands, diagnostics and retained failures.

## Implementation and portable checks

- `ImageWriter.WritePngToMemory`, `WritePng` and `WritePngRgb` now use Shared PNG
  encoding; file outputs use staged publication. Public synchronous signatures,
  top-left row order, straight alpha, RGB under zero alpha, trailing-byte
  acceptance and validation-before-publication remain.
- Shared adds borrowed RGB24 publication without a second RGB/RGBA pixel surface.
  Encoder workspace and complete memory-returned PNG allocation remain; this is
  not a constant-memory encoding or latency claim.
- Shared **27** tests pass, including nine new cases; NMT **22** PNG/caller tests
  and **95** native-model tests pass, with zero failed/skipped cases in these runs.
  Independent pixel, RGB24 header, input preservation and publication-failure
  checks cover the new wrappers; encoded-byte identity remains unqualified.
- Full builds: Shared coherent **688 warnings/0 errors**, final test-only **254/0**;
  final NMT portable **1364/0** (283.033 s), Windows **988/0** (274.448 s).
  Final scoped diagnostics are empty. Earlier inherited S6966 and repaired
  test-only S3877 are distinguished in the JSON; repository warning debt remains.
- The earlier memory-only run at Shared `087390b9`, its empty test-filter exit 8,
  corrected 13 passes and five synthetic PSP passes remain historical evidence.
  They are not added to the final totals above.

## Actual Models GUI boundary

The filename header and row now declare `MinWidth="220"` through the existing
Shared table. The [single reviewed native controller capture](../../../NeversoftMultitool/TestOutput/imagewriter-shared-png-20261009/models-filename-layout.png)
shows complete English **File Name** and **xbcontrl.DDM** text. This uses the
original THPS2X frontend DDM/PSX/DDX inputs, without copies or exports.

The three bounded attempts remain recorded. UIA `FindText` is unsupported, so no
glyph-range measurement is claimed. The final [rectangle measurements](../../../NeversoftMultitool/TestOutput/imagewriter-shared-png-20261009/attempt3-table-layout-observations.json)
confirm a stable **−8 px Format label/row center difference**: the row text is 86 px
wide in a 70 px column. The filename Button extends 6 px left of its text cell due
to the existing style. Strict layout assertions therefore fail; numeric-column
alignment is not accepted. Interior header/label/row shifts all equal 42 px,
Status is reachable, and selection, check state and native preview survive scrolling.

[Normal retirement](../../../NeversoftMultitool/TestOutput/imagewriter-shared-png-20261009/attempt3-table-gui-final-retirement.json)
records PID 32548, exit 0, empty stderr, restored preferences and all six original
references unchanged and exclusively reopenable. No further GUI retry was run.

## Retained evidence and remaining work

Completed logs total 3,083,165 bytes and compress losslessly to 132,059 bytes.
Three temporary coordination drafts totaling 2,188,728 bytes were checked against
canonical peer history and removed; about 0.53 MiB evidence remains. Owned work is
terminal and compiler pipes are absent. No corpus/payload copies or exports remain.

BON1's duplicate pixel copy was already removed at `42858eca`; its decoded
surfaces and PNG workspace still allocate. Locked regular-file failure parity,
DPI/keyboard/long-name and pointer checks, broader rendering fidelity, coarse Maps
eligibility and other archive/media buffering remain open. This validates scoped
committed source and actual inherited-dirty consumer payloads, not clean recursive,
publish/platform/release qualification or completion of M1–M6/TB1–TB6.
