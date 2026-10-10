# Neversoft Scripts staged publication

October 10, 2026. Source `e948e89e3f2bf636549742cef77b092eac829e46`, unchanged clean Shared
`94bf7f9d091a5a65a73afc840687fab842404a27`. The actual QB/TRG operation uses Shared's existing
`StagedStreamExport.WriteGeneratedAsync`; GUI and CLI retain the same operation.
Shared owns temporary output and publication; the application retains parsing,
complete text, per-item results, source lifetime and output naming.

UTF-8 remains strict and BOM-free with unchanged characters/newlines and overwrite
policy. Original directory creation, catches and pre/post-write cancellation
checks remain. Prepublication failures now preserve previous outputs. Encoding
and flushing observe the job token; filesystem replacement/storage/cleanup errors
follow Shared's existing policy. The original post-publication and sequential
post-handler result-accounting gaps remain open.

Full portable build: 930 warnings/0 errors, 301.55s.
One S6966 in the new test's reference write was repaired with async I/O. Final
tests-only Full build: 620/0, 135.71s, using unchanged
production assemblies. Windows Full consumer: 338/0,
292.88s. Final focused run: 56 passed, 0 failed/skipped, covering
staged failures and unchanged parser/operation/source scanner/QB/TRG CLI tests.
All 131 final recorded inputs stayed fixed. Zero final affected-file
findings; inherited diagnostic debt remains. Source, pin and payload hashes are
in the [machine receipt](nmt-script-staged-publication-20261010.json); the initial portable result qualifies
runtime bytes and is historical for the one-line repaired test.

Encoding uses bounded scratch space and O(text length) time; temporary disk is
O(encoded length). Indexed QB bytes, parse graphs and complete strings remain
proportional to input/output. This change does not provide QB streaming.

Native workflow/race/cleanup-fault, broader fidelity, platform, quality, licensing
and release acceptance remain open. No GUI interaction, WSL, backups, payload
copies or publication occurred. Logs are compressed and byte-verified before
retiring raw logs. Inherited staging/README and exact application pin are preserved.
