# Neversoft texture dispatch and retained results

October 8, 2026. NMT `a23f27bd` reuses its portable texture operation for
GameCube CLI extraction. `c15d102f` retains completed GUI texture results after
worker retirement. These checks used Shared `a09315f7`; subsequent table adoption
has separate evidence and does not change this receipt's source boundary.

The CLI retains discovery, probing, collision-safe planned names, reporting,
cancellation boundaries and exit codes. The operation accepts an optional NGC
output stem and preserves parser diagnostics. Existing GUI defaults are unchanged.
The four-worker GUI batch records terminal results before queued presentation and
reconciles them onto the original source rows after the workers and input cleanup
finish. It preserves checks and preview focus.

Validation:

- Full portable/test build: 933 warnings, zero errors; no introduced component
  diagnostics. All 28 selected operation, NGC CLI and PSX CLI tests pass, none skipped.
  New cases cover reserved-name collisions, exact pixels, parser diagnostics and
  invalid output stems before I/O; existing tests were unchanged.
- Full Windows build: 346 warnings, zero errors; no introduced component diagnostics.
- Actual GUI checked extraction of the maintained synthetic PSX fixture produces
  the same 95-byte PNG and 132-byte DDS as the CLI. Counts, OK status, check, source
  and DDS option survive Settings and return. Normal window closure exits zero with
  empty stderr. Duplicate GUI outputs were removed after byte-hash comparison.
- Scoped WinUI review checked dispatcher authority, original row identity, worker
  draining and retained failed-cleanup handles. No new UI controls or bindings.

[Exact source and built-payload hashes](../../TestOutput/nmt-texture-operation-20261008/ngc-source-payload.json),
[focused tests](../../TestOutput/nmt-texture-operation-20261008/ngc-tests.txt),
[actual return screenshot](../../TestOutput/nmt-texture-operation-20261008/reconciliation-return.png)
and the matching accessibility tree and process exit are retained with the build logs.

This ordinary GUI run does not force delayed dispatch, cancellation after a decoder
returns, source replacement during export or failed input cleanup. Those interaction
cases remain open. Narrow Texture column clipping is visible and remains separate
Shared/layout work. Broader formats, buffering, fidelity, quality and release gates
remain unfinished; these results do not validate new Shared animation writers.
