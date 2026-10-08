# NMT Audio batch adoption

October 8, 2026. NMT `c0526c91` adopts Shared sequential execution in the Audio
command; `63bdc9e4` adopts Shared owned jobs in the Audio pane. The recorded and
working Shared pin remains `a09315f72354c95d6c9f3e9d39be98eada9c8fe7`.

| Component | Implementation and consumer integration | Acceptance |
| --- | --- | --- |
| CLI batch | Existing classification, preflight, naming and decoder dispatch feed Shared SequentialOperation; original observer/cancellation boundary, counts, notices and exit behavior remain | 40 focused cases pass, including actual mixed managed conversions and cancellation during reporting |
| GUI batch | Shared OwnedSequentialJob owns processing, cancellation and confirmed results; the pane drains its UI continuation before releasing borrowed inputs | Actual VAG conversion, Done row, source/row retention after Settings, reset preview clock and normal window closure pass |

Full portable build: **933 warnings/0 errors**. Affected test rebuild:
**622/0**. Windows build: **346/0**, with no diagnostics in changed files.
Existing diagnostic debt remains. The initial run passed 39/40: one new
source-wiring assertion expected different whitespace. Its two expected strings
were corrected without changing production code or weakening token/path checks;
the final run passed **40/40**, zero skipped.

The GUI produced the same **176444-byte WAV**, SHA-256
`50cba29770c2df7e6705de1c68224a1dcc5f1705bf0b2edf18a262e22753a812`,
as the retained CLI output. Returning from Settings retained the Done row and
reset the native clock/waveform to zero. Normal Alt+F4 removed the owned process;
stderr was empty. The attached process observer did not retain an exit code, so
this receipt does not claim one. The generated duplicate WAV was removed after
hash comparison; its earlier CLI counterpart remains.

![Actual Audio pane after returning from Settings](../../TestOutput/nmt-audio-batch-20261008/audio-converted.png)

[Source and payload evidence](../../TestOutput/nmt-audio-batch-20261008/source-payload.json)
records nine source hashes and three Windows payload hashes. The adjacent build
logs, initial/final tests and GUI tree preserve their precise boundaries. The
Windows payload predates the separate STR/VID CLI work begun afterward.

Review: decoder work remains off the UI thread; completion is published before
reentrant row callbacks; queued progress rejects retired jobs; terminal accounting
retains successful items even if cancellation follows their return. The current
source owner still retains its leases; no additional source/navigation owner was
introduced. Existing application-singleton presentation and untranslated status
text remain later extraction/localization work.

Not established here: live GUI cancellation during a large bank conversion,
replacement during decoding, all game formats, listening quality, broader
localization/accessibility, platform publishes, or complete migration. Shared's
existing ownership tests are prior evidence, not a new run. M1–M6 and TB1–TB6
remain open. No Shared runtime/pin changes, payload copies, backups, WSL or
publication occurred.
