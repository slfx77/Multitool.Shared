# Neversoft mesh batch results

October 8, 2026. NMT `e0527d8b` uses Shared sequential execution for checked
Models/Levels conversion. Its application adapter records confirmed outcomes by
original occurrence before Shared's cancellation/observer checks. The UI drains
work, disables queued progress and reconciles current original rows before
retiring operation authority. New sources and newer operations reject old updates.

Existing source/export ownership, conversion service, output planning, options,
CLI behavior and PNG/GIF paths remain unchanged. Per-item failures continue, zero
outputs are a failure, foreign-token cancellation remains a per-item error, and
interrupted/unstarted rows remain pending. Successful outputs returned during late
cancellation remain accounted for.

Full portable/test933 warnings/0 errors and Windows346/0 pass, with no introduced
component findings. All12 focused cases pass, none skipped: seven new cases run
through the actual Shared sequence, plus five existing operation-authority cases.
They cover ordered occurrences, partial failures, empty outputs, foreign and owned
cancellation, confirmed late-cancel outputs and observer errors. No game corpus,
new model output or new animation fidelity is claimed by these synthetic cases.

[Exact source and built-payload hashes](../../TestOutput/table-horizontal-20261008/mesh-batch-source-payload.json)
and [focused test results](../../TestOutput/table-horizontal-20261008/mesh-batch-tests.txt)
are retained with the build logs. Scoped review checked UI continuation, original
row/source guards, queued-update retirement and existing reporting semantics.
Forced GUI dispatcher/source replacement, destination-picker interaction and
broader format/renderer/platform/quality/release gates remain open. Earlier
Texture GUI evidence is a different interaction and payload.

The [application handoff](../../../NeversoftMultitool/docs/foundation-common-workflow-handoff-20261008.md)
records remaining implementation limits explicitly. Shared stays at exact52c3ca37.
