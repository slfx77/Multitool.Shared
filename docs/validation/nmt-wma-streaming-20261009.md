# NMT WMA bounded conversion — October 9, 2026

Shared **56ebdd27** and NMT **8aab2dc9** commit this M3 input/processing component. NMT's
recorded and working Shared pins match; its child is clean. All six milestones,
TB1–TB6, consumer parity and release acceptance remain incomplete.

Unprepared GUI export/audition and both portable operation entry points use an
owned source cursor instead of `ReadBytes`. Shared's existing process-input owner
accepts forward streams and copies through 64 KiB; seekable remaining length bounds
disk usage, unknown lengths use `long.MaxValue` without a new format limit.
The original cursor closes before exact staged ASF admission/decoding. Shared's
process runner drains bounded diagnostics and retains the existing FFmpeg arguments,
first audio track, PCM16 output, 120-second deadline and ordinary result wording.
Prepared payload precedence and the injected legacy `.wma` pathname remain intact.

Both routes share WAV validation and destination replacement. Unprepared input
retires after decoding/validation and before publication; a cleanup fault preserves
the prior destination. Cancellation preserves its original exception/token and
attaches independent cleanup diagnostics in `Data`. The caller retains its asset
and archive lease. No playback, codec-selection, game decoder or dependency changed.

| Check | Result | Boundary |
| --- | --- | --- |
| Shared Full build | 687 warnings / 0 errors; 90.142s | Three source hashes and 21 locks fixed |
| Initial portable candidate | 1365 / 0; 301.073s | Review found cleanup edge; one introduced disposal finding repaired |
| Final portable Full build | 931 / 0; 262.110s | Windows host, portable target; five source hashes and 29 locks fixed |
| Windows Full build | 982 / 0; 314.937s | Actual app and all project references; same scoped freeze |
| Shared input-owner tests | 31 passed | Forward streams, exact bytes/caps, partial-copy cleanup, token identity |
| NMT focused tests | 46 passed | 19 new cases plus 27 unchanged compatibility cases |

Final NMT scoped files have no findings. Four unchanged Shared input-test findings
(S5034 ×3, S6966) remain debt. Counts reflect the projects rebuilt in each invocation;
they do not establish a reduction in repository diagnostic debt. Normalized committed
blobs match the scoped built sources. Portable and Windows payload hashes and actual
copied Processing library correspondence are in the JSON receipt.

Tests use synthetic ASF plus injected decoder outputs. They verify exact staged
suffix bytes, forward-only inputs, both operation routes, prepared precedence,
original open/read/close exceptions, malformed/video-only admission, cancellation,
partial output, invalid decoder output and independent cleanup faults. No real WMA
fixture was identified in the bounded lookup; actual FFmpeg decoding/audio fidelity,
GUI export/audition and source-replacement interaction remain open. Compatibility
`OpenRead` backends can still buffer. Staging before admission can change ordering
when storage and malformed-input failures coincide. No Linux/macOS execution,
clean recursive restore, publish or release check is claimed.

Four pre-existing staged NMT deletions, unstaged stable README and inherited changes
remain preserved. Peer rendering paths/pins/processes remain untouched. Completed
logs are byte-verified/compressed and two published mailbox drafts are hash-verified
and retired, freeing **4,356,523 bytes**. No GUI, WSL, backups, clones,
payload copies, public push or retry of the rejected earlier cleanup.

Next implementation: archived/renamed-stem VID audio still buffers before its
existing borrowed-stream extractor. Reuse that extractor and source ownership,
preserving track order/output names, completed outputs and cancellation behavior.
Native interaction and the complete M1–M6/TB1–TB6/fidelity/quality/release gates stay open.
