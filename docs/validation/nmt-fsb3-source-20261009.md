# Neversoft archived FSB3 source checkpoint — October 9, 2026

Runtime `e0d9821399413e59eadbb27bb7403d19a43b8b5b`; unchanged Shared pin `56ebdd274187933712b13ca517c7c60cf22cd96c`.

**Current FSB3 source checkpoint (October 9):** NMT **e0d98213** is committed,
with exact clean recorded/working Shared **56ebdd27** unchanged. Archived bank
export, child listing and selected-child audition use the original strict stream
parser/converters through borrowed source ranges or bounded disk snapshots.
Prepared payloads, physical routes, sample ordinals/names, cancellation throwing,
partial counts and staged output protection remain. The metadata worker keeps the
existing null parent duration without reading bank bytes. Source/cleanup errors
retain original identity; completed results attached to exceptions are diagnostics,
not new visible GUI counts or serialized fields.
Full portable **931/0**, Windows **338/0**, **70 focused passes (19 new cases)**;
two explicit corpus tests were not run. Six scoped sources and 29 locks remained
fixed; normalized committed-source and actual payload hashes are recorded.
Scoped review passed with no changed-file diagnostics. Inherited source/diagnostic
debt remains; these are scoped gates, not clean recursive or release validation.
No new GUI, real-codec/audio-fidelity, Linux/macOS or publish qualification.
Next: source-aware VID duration metadata through its existing stream probe.
Full M1-M6/TB1-TB6 and deferred acceptance remain active.


| Area | Implementation | Consumer integration | Acceptance |
| --- | --- | --- | --- |
| Export, child listing, selected audition | Original stream parser and converter reused | NMT source routes connected; Windows compiled | 70 focused passes; interactive checks open |
| Metadata | Unchanged null bank duration without payload loading | Existing background worker adapted | Static/compiled check; interactive check open |
| Source lifecycle | Shared range/snapshot plus thin NMT adapter | Owned cursors retire once; caller lease retained | Forward/positioned/error/cancellation cases pass |
| Codec and release fidelity | Existing MP3/XMA routines unchanged | No new codec or playback implementation | Two original-corpus facts not run; GUI/platform/publish open |

Source-only fakes reject `ReadBytes`; the existing transcoder seam verifies actual encoded
containers without rerunning unchanged external decoder qualification. A late decoder/output
failure keeps earlier outputs and reports their count. Original source/retirement errors throw;
`AudioSourceInput.OperationResult` preserves a completed result as exception diagnostics.
Read/restore followups use the existing observer key; cleanup uses
`AudioSourceInput.InputCleanupFailure`. No cleanup retries or source-lease transfer.

The adapter uses direct remaining ranges for seekable inputs and Shared's existing 64 KiB
snapshot for forward inputs. Forward input requires temporary disk proportional to its
remaining length; the unchanged parser retains its 64 MiB header cap, sample metadata and
81,920-byte encoded-copy buffer. Provider `OpenRead` fallbacks may still buffer internally.

Both Full builds used the maintained coordinator, MaxNodes=1, normal memory admission,
ShutdownAfter and --no-restore. Existing warning debt is not cleared by scoped success.
The committed JSON records source/payload hashes, exact commands, timings and verified
bounded log/draft retirement (2,549,505 bytes freed). Inherited dirty files and
four staged deletions remain. No GUI, WSL, backups, payload copies, peer changes or publication.

[Machine receipt](nmt-fsb3-source-20261009.json).
