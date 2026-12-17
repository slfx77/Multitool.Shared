# Shared streaming WAVE input and AWT Archive waveforms

The existing shared native waveform now has an AWT Archive adapter. It uses the
same `MediaPlayerElement` and `MediaPlaybackSession` as the stock transport. A
separate file cursor supplies normalized PCM samples; neither decoding nor seeking
introduces another playback clock. Image controls are hidden until a current image
successfully loads and disappear when that preview is cleared.

Shared `PcmWaveReader` inspects seekable RIFF/WAVE headers from the current stream
position and restores that cursor. It uses an 18-byte scratch buffer, limits the
scan to 65,536 chunks, and seeks over sample bodies and unknown metadata. It
validates padding, declared extents, unique required chunks, complete frames,
alignment, rates and an optional matching fact count. `OpenAsync` positions the
same stream at its data and transfers it to the existing `PcmStreamAudioSource`.
The caller retains ownership if opening fails.

The supported subset is standard PCM8/16/24/32 or float32/64, one to 32 channels,
with a 16-byte format chunk or 18 bytes with zero extension size. Compressed,
extensible, extended-size and big-endian WAVE require separate adapters. The
parser follows Microsoft's [RIFF chunk framing](https://learn.microsoft.com/en-us/windows/win32/xaudio2/resource-interchange-file-format--riff-);
no documentation implementation was copied.

Archive first materializes its exact selected record using the existing owner.
For admitted PCM files, inspection and waveform generation no longer load another
whole WAVE payload. The independently opened PCM decoder has its existing 64 KiB
working buffer. The shared session drains waveform processing before retiring the
prepared file and source lease. Unsupported waveform metadata retains the prior
native playback validation path, which still uses its bounded whole-record parser.
Original cabinet materialization may also buffer one record; this is not a claim
of end-to-end streaming archive extraction.

Portable tests exercise each encoding, sparse multi-gigabyte extents without
reading their bodies, near-Int64 offsets, malformed/duplicate chunks, frame counts,
cancellation, cursor restoration and owned/borrowed disposal. Application tests
exercise independent file cursors, retained native bytes/metadata, cancellation,
file-handle release and changed-file rejection on opening. Actual builds and
desktop results are recorded separately from source review.

## Committed source and verification

AWT's tested checkpoint is `8e0aadc8d4690b6257564651eedeb07504abeeb1`, with
Shared pinned to `6c05e3c91051fc82b4c67eb9d0ee4ffc383be50a`. The application
implementation landed at `a010c57`; the following two commits only refine the
tests. Shared's final full Media suite runs at
`b9d869a47cc92427018e24bcd7fef58d1fb4fe51`, whose sole difference from the
application pin is the process test fixture. Production source is identical.

| Gate | Result | Evidence |
| --- | --- | --- |
| AWT locked Release portable build | Passed; 26 warnings, 0 errors, 19.44 seconds | `AWT-Build-3` |
| AWT ordinary portable suite | 613 passed, 191 explicit skips, 0 failed; 7.603 seconds | `AWT-Tests-3` |
| AWT locked Release Windows GUI build | Passed; 26 warnings, 0 errors, 73.75 seconds | `GUI-Build-1` |
| AWT native Archive interaction | Passed; normal close, exit 0, unchanged payload/source | `GUI-1` |
| Shared locked Release Media.Tests build | Passed; 88 warnings, 0 errors, 11.21 seconds | `Shared-Build-2` |
| Shared ordinary Media suite | 421 passed, one platform skip, 0 failed; 11.061 seconds | `Shared-Tests-2` |

Run directories are under `TestOutput/archive-waveform-20260914`. The
[tracked aggregate](validation/awt-archive-waveform-20260914.json) records the
exact receipt, source-review, DLL/PDB and screenshot hashes. The GUI payload has
638 files; six assembly/PDB pairs match their source. Portable application and
test assemblies have separate correspondence checks. In-memory generated
documents remain identified separately.

All 56 new Shared cases and 28 new AWT cases pass in these full ordinary suites.
The 191 AWT corpus cases are explicitly disabled by the ordinary-suite invocation.
Shared's one skip requires a non-Windows host for private-snapshot behavior;
Windows instead protects its source handle. These are Windows executions of
portable targets, not Linux or macOS evidence. Warning totals describe these
invocations, including unchanged incremental dependencies. No new diagnostics
remain in the WAVE reader or its new tests; broader diagnostics remain open.

The first Shared run passed 418 cases and failed three process-fixture checks.
Windows PowerShell emitted CLIXML progress on stderr and retained aliases of its
stdout pipe, preventing the fixture from producing EOF while remaining alive.
The fixture now suppresses progress and closes verified aliases of its own pipe.
Production process handling, assertions and watchdogs are unchanged. Hidden
fixture probes and the complete rerun pass. Its bounded handle snapshot uses a
private NT layout and is validated on this Windows host; it does not establish a
guaranteed Windows ABI. The failed run remains historical evidence.

## Actual native behavior

The desktop pass opens a four-second silent mono WAVE and an eight-second
opposite-phase stereo WAVE in synthetic seven-record cabinets. Both use the same
relative filename and record number in distinct sources. Native UI Automation
checks one/two-channel completion, paused and playing seeks against the stock
transport position, visible elapsed/duration text, stop/reset, source replacement,
List/Thumbnail selection continuity, and pane departure followed by stopped
playback on return. The preview and waveform automation peers remain stable.

Direct screenshot inspection confirms a
[flat silent baseline](../TestOutput/archive-waveform-20260914/GUI-1/silence-waveform.png),
[two separate nonzero bands with silent ends](../TestOutput/archive-waveform-20260914/GUI-1/opposite-phase-stereo-waveform.png),
and [image-only contextual controls](../TestOutput/archive-waveform-20260914/GUI-1/image-after-waveform.png).
The stereo fixture sums to zero across channels at every frame; both visible
bands confirm it was not collapsed into a canceling mono waveform. The screenshot
after seeking is taken after stop/reset; seek-position evidence is in the UIA
receipt. A checked audio export remains selected while the image receives focus.

The native pass does not prove internal object identity, physical pointer/keyboard
seeking, language replacement during active playback, memory bounds under a long
file, or guaranteed in-flight decoder cancellation. Normal shutdown is observed;
internal drain ordering also relies on the existing ownership tests and source
review. The singular status still reads `Waveform: 1 channels`; localized singular
wording remains an actionable cleanup.

The source-hashed reviews cover the shared reader, its fixtures/tests, the process
fixture correction, and the affected AWT adapter, Archive methods and tests. The
implementation checkouts are clean and committed. The application keeps the
exact production pin instead of adopting an unrelated test-only commit. The
owner-authorized checks used the maintained coordinator with isolated compilation,
one build node and `MinFreeGB=0`; its default remains unchanged. No payload copy,
new checkout, backup generation, public push or release was made.

## Remaining program scope

This continues M3 and TB5. Envelope persistence, other consumer adoption, long and
unknown-duration native stress, nonseekable presentation, physical pointer/keyboard
seeking and broader source-retirement races remain outstanding. The existing AWT
Audio byte-array adapter and unsupported Archive fallback still need their own
streaming migration. The unchanged full image preview also lacks the thumbnail
producer's first-frame allocation bound. These limits remain in the full program.
