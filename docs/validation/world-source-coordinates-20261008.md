# Native world coordinates and view status

October 8, 2026. Canonical runtime `04edf8e0420f90cd0a2a2aa37a5b50dab65f0aed`.
This is Shared implementation and synthetic native-host acceptance within M4,
not a consumer pin change or real-game rendering qualification.

The first actual world probe rejected its correctly declared game-unit scene
inside ordinary normalized scene evaluation. `CreateInSourceCoordinates` now
explicitly retains the original document, units, basis and numerical geometry.
Rendering, camera queries, picking, collision, capture and independent rest
framing share that coordinate policy. Default constructors remain strict;
material, skin, animation, numerical and budget admission are retained.
The broader numerical `CreateSourceSpace` factory is not used to admit native
content. No source metadata is stripped or silently normalized.

`WorldViewerHost` also retains status per view. A hidden scene failure no longer
covers a working map, while source/catalog errors retain priority. Entry
replacement clears old view messages; direct scene opening still reports a
failed prerequisite map load.

The probe's managed TextBox/ComboBox pattern assumptions were repaired before
runtime validation. Public properties exercise production handlers; external
UI automation separately exercises the native patterns. Without run-and-close,
the host remains populated for interaction and releases on normal closure.

| Check | Result |
| --- | --- |
| Core source/presentation regressions | 29 passed; Full build754 warnings/0 errors |
| Paired source-coordinate samples | 27 passed; Full build254/0 |
| Native input and unchanged material/animation admission | 117 passed; Full build45/0 |
| Windows gallery build | Full879/0; no introduced component findings |
| Actual native probe | 43 checks passed, 0 failed; 3 explicitly skipped automation routes |
| Native closure | Exit0, empty stderr, host detached and graphics leases0 |

The [manifest](world-source-coordinates-20261008.json) records 17 source and six
built-payload hashes. Existing diagnostic debt remains; zero errors does not
clear it. The initial Core runner invocation used NMT's unsupported `--progress`
option and exited before tests; the corrected Shared `--no-progress` run is the
29-pass result. Prior failed probes remain in `TestOutput/world-viewer-20261008`.

Actual external interaction verified native mode selection, Frame/Isometric,
3D pointer selection/highlighting, automatic Inspection activation, and return
to 2D with the same full-width identity (`100000004`, displayed in hexadecimal).
Fit and grid visibility retain selection. The earlier payload separately
verified native search and overlapping-marker cycling/history; those results
are not relabeled as reruns of this final payload. The in-window probe forces a
scene failure, valid-map return, scene retry, replacement map failure and
successful native recovery, and checks 2D/3D camera and selection continuity.

Actual captures, not mockups:

- [Initial unit rejection](../../TestOutput/world-viewer-20261008/world-unit-failure.png)
- [Native isometric world](../../TestOutput/world-viewer-20261008/world-native-isometric.png)
- [Selected native placement](../../TestOutput/world-viewer-20261008/world-native-pick.png)
- [Corresponding map marker](../../TestOutput/world-viewer-20261008/world-map-return.png)

Dense cell labels overlap at some zoom levels, and the inspection card is
vertically centered; both remain visible layout work. Marker keyboard support,
broader input/lifecycle/theme checks, real-game fidelity, consumer adoption and
release qualification remain open. All owned processes are terminal. Peer
application source/pins and unrelated canonical changes were preserved.

## Layout follow-up

Runtime `d9dab6075bcb2ead30f4c79349f29f59c35c09b6` closes the two visible layout
issues above. Grid labels render only when their measured logical and ink bounds
fit inside their cell; the existing grid, zoom gates, cache and 1,024-candidate
limit remain. The fixed inspection card now aligns with the top of its slot.

The affected Full Windows build passed with 920 warnings and no errors. The
existing URI warning in `MapInspectionPanel` remains; no finding was introduced
on changed lines. The same native probe passed 43 checks, with three explicit
automation skips, and closed with exit 0, empty stderr and zero graphics leases.
Unchanged portable tests were not repeated for this presentation-only change.

External interaction confirmed that four-character labels fit at 20% while
longer labels are omitted, full coordinates reappear at 100%, and Fit preserves
the selected marker and top-aligned properties. These are actual captures:

- [20% grid and top-aligned inspection](../../TestOutput/world-viewer-20261008/world-layout-20-percent.png)
- [100% grid with complete labels](../../TestOutput/world-viewer-20261008/world-layout-100-percent.png)
- [Fit with selection retained](../../TestOutput/world-viewer-20261008/world-layout-fit.png)

The manifest separates this payload from the coordinate-repair evidence above.
Consumer adoption, game fidelity, broader GUI and release gates remain open.
