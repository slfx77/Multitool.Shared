# Native table reachability

October 8, 2026. Shared `e3cf496c` keeps schema-based gallery tables horizontally
reachable through the existing native GridView scroller. Headers and every row
column share finite geometry, including the final cell. The vertical viewport
remains finite and virtualized. List horizontal/vertical positions and Thumbnail
vertical positions survive switching and remounting; source replacement resets them.
Caller-authored and resized column widths are retained. Standalone tables preserve
their previous fluid final-column behavior.

Shared acceptance passes:

- **54 native checks**, including origin/scrolled/resized/remounted alignment,
  final-cell reachability, keyboard bring-into-view, bounded realization, checks
  and selection, independent view positions, source replacement and menu behavior.
- **11 localization cases / 58 assertions**, with normal release and closure.
- Final affected Full build: **482 warnings / zero errors**, no introduced findings.
  Existing repository diagnostics remain. Both probe processes exit zero.
- Scoped WinUI review checked finite measurement, native scrolling ownership,
  callback removal, retained row bindings, current container identity and keyboard
  reachability. The compiled probe resource uses typed one-way bindings.

[Exact sources and built payload](../../TestOutput/table-horizontal-20261008/ownership-source-payload.json),
[native results](../../TestOutput/table-horizontal-20261008/ownership-probe.jsonl)
and [localization results](../../TestOutput/table-horizontal-20261008/localization-probe.json)
are retained with the process exits and build logs.

Earlier failed evidence is preserved. Initial sizing used fallback insets before
native row arrangement; row layout now triggers synchronization. The old probe's
phase-zero-only template setup could leave cells empty and unmarked, so it now uses
a compiled resource dictionary. `App.xaml` did not compile that template's bindings;
the resulting XBF failure is retained. Native-retained containers are distinguished
from actual departures, and an attached table's built-in Copy menu is required.

The final remount failure showed current loaded containers, correct identities,
connected visual ancestry, positive geometry and valid cell contents while their
template roots reported `IsLoaded=false`. Both the production geometry witness and
the probe now validate the current loaded native owner, visual connection and
visible geometry instead of trusting that stale template flag. Strict column and
cell alignment assertions remain, with additional remount checks. The introduced
S3358 and diagnostic-only CA1305 findings were repaired.

Neversoft's first consumer check failed on this candidate: the narrowed Texture
list scrolls its rows, but its fixed headers disappear. The settled
[failure capture](../../TestOutput/table-horizontal-20261008/nmt-texture-scrolled-failure.png)
is retained with the exact consumer payload. The default layout is readable;
Full consumer Windows991/0 and portable1367/0 builds pass, as do23 focused pin
compatibility checks (one explicit corpus case unrun). Normal closure exits zero.
This does not override the visible failure or qualify adoption. The native probe
checked transformed geometry but did not establish that the header survived its
ancestor's layout clip; the repair must cover actual visible/hit-testable headers.

Shared `52c3ca37` repairs the layout clip by arranging the translated header in an
Auto column at its complete schema width, inside the finite viewport. The updated
probe uses a 276-DIP pane and checks native hit visibility of the trailing header
and resize handle, retaining all alignment checks. **59/59 checks pass**, normal
exit zero, Full build920/0 with no introduced component diagnostics.
[Repair source/payload](../../TestOutput/table-horizontal-20261008/clip-source-payload.json)
and [native results](../../TestOutput/table-horizontal-20261008/clip-probe.jsonl)
retain this distinct source boundary.

Neversoft `c9fd68f5` adopts exactly `52c3ca37` with balanced Texture panes, column
minima, aligned gutters and full-value tooltips. Actual GUI checks pass for the
default layout, narrowed/scrolled headers, checked selection through List/Thumbnail,
and source/pane width/horizontal position through Settings and return. Normal
closure exits zero with empty stderr. Full Windows991/0 has no introduced component
findings. The earlier23 portable compatibility passes/one explicit corpus case
unrun cover the same portable Core/Media source; this clip repair is WinUI-only.
[Consumer source/payload](../../TestOutput/table-horizontal-20261008/nmt-final-source-payload.json),
[default layout](../../TestOutput/table-horizontal-20261008/nmt-final-default.png)
and [restored narrow pane](../../TestOutput/table-horizontal-20261008/nmt-final-return.png)
record actual application evidence, not new animation/export fidelity.

Other consumers retain their recorded pins. Wider themes/DPI,
corpus, scene/export fidelity, quality, platform and release requirements remain
open. The successful gallery checks alone do not complete application adoption.
