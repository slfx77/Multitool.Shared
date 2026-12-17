# Neversoft DS texture output

October 8, 2026. NMT `f988e3e8` removes the duplicated DS texture decode/name/PNG
loop from the CLI and GUI operation. Both call `NdsTextureOutput.WritePngs` with
the original bank order, names, companion reader and overwrite behavior. Parsing,
container ownership, companion validation and cancellation boundaries remain in
their adapters. The CLI retains recoverable per-record skips and reporting; the
GUI operation retains its existing fail-fast behavior. No extra payload buffering
or new Shared operation framework is introduced.

All **34 focused cases pass**; six existing explicit corpus cases remain unrun.
Eight new synthetic cases include real stored GOB/GFC inputs through both callers,
matching PNG bytes and known pixels, repeated-output behavior, unsupported partial
success, wrong companion length, bank-boundary cancellation, missing/truncated
records and unrecoverable read/observer failures. Original tests were unchanged.
Fixtures are bounded and removed from the checkout's TestOutput after each case.

Full portable/test build:1371 warnings/0 errors. Four introduced CS1587 findings
came from XML documentation on local functions, which C# does not accept. They
were replaced with ordinary explanatory comments; runtime and tests did not
change after the portable run. The final Windows build includes this correction:
991 warnings/0 errors, no introduced component findings. Existing diagnostic debt
remains. This is portable operation evidence, not an actual DS GUI/corpus claim.

[Exact sources and payload](../../TestOutput/table-horizontal-20261008/nmt-final-source-payload.json)
distinguish the portable source from the documentation-only correction.
[Focused results](../../TestOutput/table-horizontal-20261008/nds-tests.txt) and
both build logs are retained. Shared `52c3ca37` is adopted separately by NMT
`c9fd68f5` for the verified table repair. Wider migration, buffering, fidelity,
quality and release gates remain open.
