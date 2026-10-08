# NMT common Audio operation and Hash Reviewer adoption

October 8, 2026. Runtime commits: Audio `e2b8ca2e`, Hash Reviewer `48ddae18`.
Shared remains exactly `a09315f72354c95d6c9f3e9d39be98eada9c8fe7`.

| Component | Implementation / consumer integration | Acceptance |
| --- | --- | --- |
| Audio conversion | One portable `AudioConversionOperation` implements Shared's executable-operation contract; GUI preview/conversion and CLI delegate to it | Focused behavior and compatibility checks pass; actual GUI and CLI VAG outputs match |
| Hash Reviewer | Shared `ImagePreviewControl` and `LatestOnlyJob`; exact request identity, retained worker/channel lifetime, awaited window shutdown | Windows build, three unchanged portable lookup tests, empty route and normal picker cancellation pass; loaded-data GUI remains open |

Audio keeps effective GUI/CLI rate defaults, original companion identity, prepared
payloads, physical streaming overloads and caller failure/cancellation behavior.
The N64/GAX/cue adapters and existing batch loops remain. Hash Reviewer keeps
ranking, confirmation, paging and independent tool inputs. Its synchronous PSX
parser drains after cancellation rather than being interrupted mid-parse.

Full builds: initial portable **1368 warnings/0 errors**, affected test rebuild
**622/0**, Windows **348/0**. Existing diagnostic debt remains; no warnings in the
changed component files. The final focused run has **143 passes**, zero failures
and **one explicit corpus case skipped**. The initial run had 119 passes and 21
stale source-contract failures. Five maintained classes now follow caller → common
operation → original decoder, retaining token/source/companion checks; some obsolete
browser/lifecycle assertions predated this extraction. No existing test case was
removed to achieve the passing result.

Actual GUI: selected synthetic `common-operation.vag`, observed four-second native
timeline and one-channel waveform, then converted one file successfully. The GUI
and portable CLI each wrote **176444 bytes**, SHA-256
`50cba29770c2df7e6705de1c68224a1dcc5f1705bf0b2edf18a262e22753a812`.
Normal GUI shutdown returned **0**, stderr empty.

![Actual native GUI after successful conversion](../../TestOutput/nmt-audio-operation-20261008/audio-conversion.png)

Hash Reviewer loaded-data interaction remains unverified: the folder dialog is
rendered as a related window, but coordinate input reports `PickerHost.exe` rather
than the target application. No alternative automation bypass was attempted. Escape
canceled the dialog and the application closed normally. The tiny red/blue PSX
fixture is prepared separately; it was not loaded through the GUI.

Local evidence: [source/payload manifest](../../TestOutput/nmt-audio-operation-20261008/source-payload.json)
(13 Audio and three Hash Reviewer source hashes, three Windows and two portable
payloads), build logs, initial/final test logs, CLI output and actual screenshot in
the same directory. No compiled payload copy or corpus duplication was made.

Still open: loaded Hash Reviewer replacement/selection/zoom checks, precise
mid-clip departure/listening checks, broader codec fixtures, original whole-array
reads, common batch orchestration, narrow Audio columns, full localization and
application/release readiness. This is a component checkpoint within M1–M6/TB1–TB6.
