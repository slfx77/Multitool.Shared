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
checks remain open. No new GUI or platform-publish acceptance is claimed. The
subsequent STR playback cursor is a separate candidate, outside this payload.
