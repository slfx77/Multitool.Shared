# NMT table implementation extraction

This source candidate moves NMT's existing table behavior into Shared. NMT's
existing XAML helper now forwards activation, row markers, sort paths and row
filters; it supplies only the application's English caption catalog. The shared
owner resolves localization from the mounted control. It uses the same native
sorting, column sizing, cell copying and row-selection behavior for existing
ListViews and a nested gallery GridView.

`Core.Presentation.SortedTableView` owns the extracted observable projection,
parent/child grouping, display sorting and identity Move reconciliation. Its
constructor borrows an `IList`, a deferred `Func<Action, bool>` scheduler and a
selected-object callback. Callers must serialize access on that presentation
thread. `IGroupedListEntry`, `NaturalStringComparer` and `TablePropertyValue`
provide the portable contracts and helpers. NMT's comparer and grouping marker
retain their existing caller-facing APIs while forwarding to these definitions.

The native behavior is `WinUI.Tables.FileTableBehavior`. Its optional `Header`
and `ItemsView` attached properties accept explicit composition before mounting,
so a collapsed gallery header need not be discovered through its presenter.
Null values retain the existing discovery path. Changing these references does
not restart an already mounted owner. Independent table,
header and sort-group types have matching files. Core imports no WinUI or
application types. Shared owns the three moved table sort strings and the Copy
and resize accessibility strings; application header strings remain with NMT.
The recorded extraction included MIT notices and the exact committed NMT license
text in Core and WinUI outputs. The seven reviewed owned Core adaptations now
use 0BSD; their [Presentation notice](../src/Slfx77.Multitool.Core/Presentation/NOTICE.md)
retains source provenance. The separate
[WinUI table scope](../src/Slfx77.Multitool.WinUI/Tables/NOTICE.md) retains its MIT
notice and license. Historical source manifests and distribution evidence retain
their original identities and terms.

The frozen review compares 55 method bodies after declared mechanical type,
property-helper and dispatcher mappings. Seven native bodies deliberately
change owner-localization and nested-view discovery. The remaining newly
authored facades and helpers are separately reviewed. The source-hashed review
covers 130 authored callables, including 34 synthetic portable test cases and
their helpers. All 220 tracked NMT CLI files, the existing comparer tests and
the preserved audio/video processing controllers match the checkpoint after
newline normalization. All existing resource values match both the checkpoint
and the backed-up working snapshot; only the three moved Table keys are removed.
The separately owned video adoption adds its new keys.

The donor algorithms retain three source-confirmed limitations:

1. Subscription reconciliation uses default-equality `Except` despite its
   reference-equality sets. Value-equal notifying objects can be missed or left
   subscribed. Existing NMT entries use reference equality.
2. Pairwise formatted-value parsing is not a total ordering for arbitrary mixed
   strings. For example, `900 B < 1 KB < 2 x < 900 B` forms a cycle. The intended
   NMT columns use homogeneous display fields; no general comparer-correctness
   claim is made.
3. Reflected paths normalize empty/whitespace segments while sort-change
   notification matching uses the raw first segment. Normalized unusual paths
   can miss notifications, and nested objects are not separately observed.
   This adoption uses explicit simple property names.

All 34 authored cases are **UNRUN**. Tree-sitter/token comparison and XML parsing
are source checks, not compilation or native acceptance. The parser's known
valid `[]` grammar gaps are recorded. No SDK, analyzer, application or test
runner was launched for this extraction.

The earlier source receipt and complexity review using inferred header discovery
are retained under `TestOutput/table-extraction-nmt-v1/*-inferred-header.json`.
The explicit-composition change addresses a source-level uncertainty; no native
header failure was reproduced or claimed.

`utf8-decoding-correction.json` supersedes the earlier receipt's four reported
resource differences. They came from locale-dependent decoding of the UTF-8
working file, not source changes. The corrected comparison explicitly decodes
both files as UTF-8 and reads immutable Git blobs as bytes. The original mistaken
measurement is retained under `*-before-utf8-correction.*`.

The next execution checks must cover all existing table consumers, saved
thumbnail-first startup followed by List mode, column alignment after resize,
sort selection continuity, copy targets, keyboard checks, queued filtering,
language changes including unopened menus, and teardown. Actual rendering,
automation and processing parity remain outstanding. The separate NMT video
browser adoption has its own source review and acceptance boundary.

Evidence: [source manifest](nmt-table-extraction-candidate.json),
[callable review](complexity/nmt-table-extraction-v1.json),
[projection test coverage](nmt-sorted-table-tests-v1.md) and
[comparer extraction](nmt-natural-comparer-extraction-v1.md).
