# NMT independent tools and shell lifetime

October 8, 2026. NMT `597adb26` retains Archive Extractor, Game Unpacker and shell
actions through shutdown; `e21e4bee` separates Audio duration/size/status columns.
Shared stays pinned to `a09315f72354c95d6c9f3e9d39be98eada9c8fe7`.

| Component | Implementation / integration | Acceptance |
| --- | --- | --- |
| Archive extraction | GUI/CLI use one portable executable format dispatcher; Shared latest-only listing and complete-action owners retain captured rows, paths, progress and cancellation callbacks | 29 focused archive/unpack checks pass; actual ZIP CLI bytes and unchanged input verified |
| Game Unpacker | Shared scan/action ownership drains picker, scan, unpack and Cancel continuations; canceled replacement pickers preserve accepted scans | Existing algorithm/CLI checks pass; loaded GUI cancellation remains open |
| Window/workspace | Startup, source/dependency pickers, refresh and navigation actions drain before window resources retire; late results cannot adopt sources or save settings | Actual startup, navigation, source-picker cancellation and normal exit pass; forced delayed-result shutdown remains open |
| Audio table | Standard spacing and trimming distinguish Duration, Size and Status | Actual successful conversion and screenshot reviewed |

Full builds: portable **937 warnings/0 errors**, affected test rebuild **622/0**,
initial Windows **349/0**, intermediate shell **355/0**, final Windows **346/0**.
Four test async-read diagnostics, three Archive cancellation/LINQ diagnostics and
nine required braces in shell guards were repaired. No final changed-file findings;
existing analyzer/dependency debt remains. **29 tests passed, zero failed/skipped**.
Existing ArchiveCommand tests were unchanged. The WAD source-wiring check now follows
the original caller paths and token through the common operation to the extractor.

The CLI extracted both synthetic ZIP entries with exact paths/bytes and exit 0.
The actual GUI loaded the original VAG, produced the same 176444-byte WAV as the
earlier CLI, displayed separate Size/Done values, opened both independent tool panes,
and returned to retained Audio rows with playback reset. Canceling the source picker
restored source controls without changing source/rows. Normal shutdown exited 0 with
empty stderr. The newly generated duplicate WAV was removed; the identical earlier
CLI artifact remains.

![Actual Audio table after conversion](../../TestOutput/nmt-independent-tools-20261008/audio-spacing.png)

[Exact source/payload evidence](../../TestOutput/nmt-independent-tools-20261008/source-payload.json)
records 13 source and five payload hashes, all build boundaries and GUI limitations.
Portable checks precede the final UI-only shell changes and localized error resource;
the final Windows build and GUI cover those changes. No compiled payload was copied.

Remaining: immutable archive snapshots (legacy extractors reopen original paths),
in-flight synchronous scan/parser interruption, loaded tool GUI replacement/cancel,
delayed picker shutdown, broader format fixtures, localization, quality and release
acceptance. Prior PickerHost targeting limits were not retried or bypassed. Audio
batch orchestration is next; M1–M6 and TB1–TB6 remain incomplete.
