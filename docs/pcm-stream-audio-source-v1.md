# Bounded PCM source candidate

`PcmStreamAudioSource` implements the existing portable `IAudioSource` contract for
an independently owned stream already positioned at PCM data. It accepts an exact
byte range and explicit sample encoding. Container parsing, source retention,
channel meaning, compressed decoding and loop interpretation remain adapters.

It supports unsigned 8-bit PCM, signed little-endian 16/24/32-bit PCM, and
little-endian IEEE binary32/64. Binary64 is converted to the contract's float
precision. Exceptional or out-of-range float values remain visible to the existing
waveform and export sanitation policies. Integer normalization uses the negative
full-scale magnitude, retaining channel order and signed extrema.

The integer conventions follow Microsoft's [sample representation documentation](https://learn.microsoft.com/en-us/windows/win32/multimedia/devices-and-data-types).
The adapter must interpret the [sample container and valid-bit metadata](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/ksmedia/ns-ksmedia-waveformatextensible)
before selecting an encoding. This utility does not claim general WAVE parsing,
WAVE extensible metadata support, ADPCM decoding or speaker-mask conversion.

Each read consumes at most 64 KiB of encoded bytes and returns complete frames.
It does not seek, query stream length, read trailing container chunks or allocate
in proportion to duration. Time is O(samples) plus stream I/O; auxiliary storage
is at most 64 KiB plus fixed object state and caller-owned output. Sample width and
channel count are bounded at eight bytes and 32 channels. Reads and disposal are
serialized. Cancellation before admission leaves the source usable; a failure
after an underlying read begins is terminal because a forward-only stream may
have consumed part of a frame. The caller must dispose and reopen that source.

The intended first consumer is AWT audio: its existing WAVE parser identifies
data and format, and the exact prepared loop or original bytes supply an
independent source for the shared native waveform session. This reader does not
remove AWT's existing whole-WAVE payload preparation. Replacing that extraction
and adopting additional decoders remain separate work.

Six encoding oracles and eleven ownership, cancellation, range, bounded-storage and
waveform integration cases are authored. They include forward-only one-byte
reads, data longer than Int32, partial-frame cancellation, truncated input,
exceptional floats and opposite-phase stereo. The initial sixteen cases pass in
Shared integration `dd4a0de8`, within its 457-pass portable run (five unrelated
Windows symlink cases skipped), with no authored warnings and the 17 documented
SharpGLTF warnings in the full build log. A subsequent independent
review found that repeated disposal could hide a prior stream-retirement failure.
The source now retains that failure for every caller; the seventeenth case holds
and fails disposal across concurrent and repeated callers. All seventeen cases
pass in Shared `a2b5c8d9`, within its 483-pass portable run (five unrelated skips).
That run's fixture-only CA2215 warning is addressed by calling the base stream's
asynchronous retirement on successful fixture cleanup. The deliberate failing
retirement still throws before release. **That fixture correction's rerun and
application waveform adoption remain pending.** Source parsing and independent
fixture-byte checks are not substitutes for execution.
