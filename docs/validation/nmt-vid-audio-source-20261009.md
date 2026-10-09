# Neversoft VID audio source conversion

October 9, 2026. This delivers one M3 source-routing component within the existing
M1-M6/TB1-TB6 program. Neversoft migration and release readiness remain incomplete.

**Current VID audio source checkpoint (October 9):** NMT **c1a7280e** is committed;
exact clean recorded/working Shared **56ebdd27** remains unchanged. Archived and
renamed VID export/audition use the original scanner and one track loop through
owned source cursors. Seekable inputs remain direct; forward inputs use Shared's
existing 64 KiB/delete-on-close seekable snapshot. Prepared payloads, same-stem
physical routing, language naming/order and earlier successful outputs remain.
Source/seek-restoration failures retain original identity and secondary diagnostics.
Final Full portable **931/0** and Windows **338/0** pass;
**100 focused tests and one original GameCube conversion pass**. Seven scoped
sources/29 locks remained fixed, with committed-source/payload hashes recorded.
All 15 introduced initial findings were repaired; one test-only array-overload
assertion has a documented CA1835 exception. Existing diagnostic debt remains.
Real input hash is unchanged; WAV is PCM16, 44.1 kHz stereo with nonempty aligned
samples. This does not qualify broad codec/audio fidelity or GUI interaction.
Completed logs/draft were verified and retired, freeing **2,481,198 bytes**.
Next: archived FSB3 source routing for export, child listing and selected audition,
reusing its existing stream parser/converters. No next-component claim or edit yet.
Full M1-M6/TB1-TB6, deferred native/GUI checks and release readiness remain open.

## Implementation and compatibility

- Runtime commit: `c1a7280e4e7269e51be8b7230d1d1fea22416e1a`; exact Shared pin `56ebdd274187933712b13ca517c7c60cf22cd96c`.
- GUI export/preview and synchronous/asynchronous common operations bypass complete
  VID payload reads for archives and renamed stems. Caller retains source/archive
  ownership; adapter closes only its cursor/range/snapshot after decoder completion.
- The original scanner, bounded Ogg packet writer and one track loop are retained.
  Default decoding still uses the existing FFmpeg arguments and Shared process owner.
  Optional test decoder substitutes only final Ogg-to-WAV conversion.
- Original track ordinals/names, requested-track admission, first failure and previous
  successful outputs remain. Multi-track failure still reports SamplesWritten=0.
- WAV/WMA observer borrowing and forward-only defaults remain. First source errors
  retain identity, with independent restoration/retirement errors in Data diagnostics.
  Conversion-phase cancellation still returns `Cancelled`; secondary retirement at
  that result-only boundary is Trace-only. Opening/staging cancellation propagates.
- Ordinary retirement failure is an exception even if earlier WAV outputs exist.
  Some source implementations' OpenRead compatibility fallback still buffers.
  Direct source routing may change combined source-error/missing-FFmpeg priority.

## Validation

| Gate | Evidence |
| --- | --- |
| Initial Full portable | 946 warnings / 0 errors; 15 introduced findings repaired |
| Final Full portable | 931 warnings / 0 errors; 275.803s; no scoped findings |
| Actual Windows Full | 338 warnings / 0 errors; 286.203s; no scoped findings |
| Focused tests | 100 passes: 34 new source/observer cases and 66 existing anchors; 7 explicit cases not run in this batch |
| Original real input | One separately selected GameCube atvi.vid conversion passed; original 1,821,888-byte hash unchanged |
| Source/payload | Seven scoped source hashes, 29 locks, normalized Git correspondence and actual portable/Windows DLL hashes |

The focused cases check independent packet bytes/CRC/page policy, language order,
positioned and forward cursors, malformed input, partial output, prepared payloads,
cancellation and retirement. The real test independently inspects RIFF/PCM metadata
and nonempty aligned sample data; it does not establish perceptual audio fidelity.
CA1835 is locally suppressed only for the test exercising Stream's array ReadAsync
override; the memory overload is checked separately. Inherited warnings remain debt.
No new GUI/startup, native playback, Linux/macOS, recursive restore, publish or release
gate is claimed. Tests remove their own bounded generated WAV/Ogg output; source
fixtures remain external and unchanged. Full source/command/hash records are in the
[JSON receipt](nmt-vid-audio-source-20261009.json); verified compressed logs remain in
`TestOutput/nmt-vid-audio-source-20261009`.
