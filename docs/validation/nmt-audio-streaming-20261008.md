# Neversoft bounded conversion audio

October 8, 2026. Runtime `87d829dcf8cac52e9ce54840dabba0acdef0ffc4`,
recorded and working Shared pin `52c3ca3765dbeb5a43dfae170124606eb5c7a185`.
This continues M3 processing within the existing M1–M6/TB1–TB6 program.

STR conversion now counts validated XA sector headers, then decodes and writes
each channel with one sector, predictor history and bounded PCM storage. Original
channel ordering, first-sector format, filenames and video-only output fallback
remain. Source I/O errors and cancellation propagate. Malformed duplicate XA
subheaders retain the legacy whole-buffer compatibility fallback.

VID1 probing and conversion share one retained-stream parser. Metadata scans skip
audio payloads; Ogg writing reads one selected packet at a time. Language order,
packet framing, estimated granules and output naming remain unchanged. Conversion
and the existing VID1 process adapter reuse Shared's process runner, bounded
diagnostics and cancellation. Both path and in-memory operation callers forward
their cancellation token; completed tracks remain reported.

Full portable/test build: **932 warnings, 0 errors**. Full Windows build:
**345 warnings, 0 errors**. All **97 focused tests pass**; 11 explicitly marked
corpus tests were not run. Initial build passed with 940 warnings; eight introduced
analyzer findings were corrected before the final build and test run. No warning
remains on changed lines. Existing repository diagnostic debt remains.

Actual CLI conversion of THAW `atvi.vid` and Downhill Jam `JX_Interview01.vid`
produces the same six WAV names, lengths and SHA-256 hashes as the preceding
`fe196a9b` payload, including all five language tracks. Both commands exit 0.
The tests also compare complete synthetic STR/XA WAVs against the original
aggregate decoder and exercise source failures, partial output, cancellation,
bounded packet reads and actual child-process retirement.

The [structured receipt](nmt-audio-streaming-20261008.json) records eleven source
hashes, three payload hashes and the real-output comparison. Small logs remain in
`TestOutput/world-viewer-20261008/audio-streaming-*`; comparison details are in
`vid1-audio-parity/`. Twelve temporary WAVs (15,294,892 bytes) and two input
hardlinks were removed after comparison. Original sources remain untouched.

Native playback's whole PCM, compressed VID1 video, the main RGB encoder pipe,
loaded GUI cancellation/source replacement, wider game A/V fidelity and release
checks remain open. No new GUI or platform-publish acceptance is claimed.
Subsequent STR playback changes are recorded separately below.

## STR playback follow-up

Runtime `0ac4a9dbbbbbdea3b7f1aaa42db89792eee2f918` retains the same Shared pin.
The production STR decoded-media adapter now uses `StrPcmCursor`: one 2,336-byte
sector, 4,032 pending PCM shorts and predictor history. Admission reads headers;
samples decode only when requested. The first audio sector's format and original
continuous history across all XA channel bytes remain unchanged. This supersedes
the STR whole-PCM limitation above; VID1 playback PCM remains materialized.

The existing Shared session still serializes audio/video, coordinates seeks and
owns source retirement. Floor-aligned video and ceiling-aligned audio now use
long frame positions instead of array offsets. Interrupted reads or replay require
a successful seek; replay reconstructs predictor history from the source origin.
No replay checkpoints or new playback framework are introduced.

Full portable/test build **932 warnings/0 errors**, Windows **345/0**; all
**39 focused tests pass**, no skips or introduced changed-line findings. Tests
cover partial reads, exact legacy PCM, nonzero cross-sector history, raw/CDXA,
malformed later headers, cancellation/I/O recovery, long alignment and source
retirement. The existing seek tests remain unchanged. The structured receipt's
`playbackFollowup` separates five source hashes and three payload hashes from
the earlier conversion evidence. Logs use the `str-playback-*` prefix.

Actual loaded GUI A/V timing and source replacement remain open and will be
batched with the next media update. No new GUI, real-game playback or release
acceptance is claimed by these portable checks.

## VID1 playback follow-up

Runtime `5c851febc1997fbb0b17ea3980b631573b45bfe2` retains Shared `52c3ca37`.
Production first-track preparation scans metadata and streams Ogg packets, then
retains one PCM scratch file through Shared `PcmStreamAudioSource`. Reads use its
64 KiB encoded buffer. The native decoder accepts the existing seekable-audio
contract and retains original PCM16 samples, actual decoded extent, byte-derived
timestamps and floor-aligned seeks. The compatibility byte-array API remains.

The decoder owns preparation before any scratch file/process is created. Shared
process execution drains cancellation; retirement drains video, preparation and
PCM access before releasing storage and the input. Failed cleanup remains
retryable through the existing partial-decoder contract. No Shared runtime or
submodule change is needed.

Final Full portable/test build **932 warnings/0 errors**, Windows **345/0**;
**42 focused cases plus one actual `atvi.vid` parity case pass**, no skips or
introduced changed-line diagnostics. Every decoded audio sample, EOF timestamp
and backward seek matches the independent legacy packet-list path. The test
checks original input SHA-256 and exclusive read access after disposal. This is
sample parity against existing behavior, not new engine A/V synchronization evidence.

The initial build had nine introduced findings, corrected before final builds.
One initial test failed only in test cleanup after successful directory removal;
all original runtime assertions remain. An initial parity invocation ran zero
cases because that new source was absent from the first build's item snapshot;
the final rebuilt run executes and passes it. The structured `vid1PlaybackFollowup`
records ten source hashes, three payload hashes, the fixture hash and all logs.

Desktop discovery timed out twice and again after its documented reset. No GUI
was launched; loaded STR/VID1 A/V, first-frame, seeking and replacement acceptance
remains open. Compressed video stays materialized, audio still decodes before
playback, and the original first-language policy remains. Temporary audio outputs
retire with their owners; no corpus/payload copies or new backups were created.
