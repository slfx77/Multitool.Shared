# Audio processing provenance

`WaveExporter`'s finite-loop splicing and bounded stream copy are extracted from
AWE checkpoint `d7a62a54e1d1f68f9510041ca7c17f6e6390fdb0`, original path
`src/AweMultitool/Core/Formats/Audio/WaveLoopRenderer.cs`. The donor's recorded
authorship is `slfx77`; its root 0BSD terms apply. No separately attributed
codec or third-party source is included in this extraction.

Shared consolidates the PCM header with its existing normalized WAVE exporter
and introduces a checked, source-relative loop plan. AWE retains game-specific
loop admission, inclusive-end conversion and preview repeat policy. Samples are
copied unchanged; this path does not decode audio or infer its format.

## Ogg/Vorbis container metadata

The shared container reader preserves the admission rules of the owned NMT
`MobileAudioFormatSupport` implementation at checkpoint
`d8bbff4d2fb09fcbfc20de45234733b280dccef2`, original path
`src/NeversoftMultitool/Core/Formats/Audio/MobileAudioFormatSupport.cs`.
The donor Git blob SHA256 is `41eaf2bfaaeaaa9744218b97dbcd3004093891047cd2978f300123cbecb1e69a`.
The owner authorized 0BSD for eligible first-party code; the shared implementation
uses the repository's root 0BSD terms. No codec implementation or external codec
library is imported by this container extraction.

This reader validates page framing and the existing limited Vorbis header
requirements. It does not decode audio or validate complete setup/comment packet
semantics. Native playback and optional codec providers remain separate.

Other audio readers and imported dependencies retain their own scoped notices.

## Xbox IMA ADPCM

`XboxImaAdpcm.cs` adapts the owned NMT mono header validation, IMA tables and
multiply-form predictor arithmetic from
`src/NeversoftMultitool/Core/Formats/Audio/XboxImaAdpcm.cs` at
`e0504108d429a96e17310e57e34fd0b5f96339c2` (current path last changed by
`0e783c27ccd0b66fbd1a85d7c8caa43165f9fcba`). The preserved working-source SHA-256
is `b350d5138824a0b0547e372a360ee0c4a2aa0dbcf6a9527e80a68489b1193c6a`.
The inspected introduction is `070cddae98ff4669b928e54af5c0900069350b51`;
subsequent complete path history adds owned validation, formatting and bounded
window admission. Its IMA tables and arithmetic have no separately attributed
implementation in the inspected source or introduction. References to FFmpeg
and vgmstream describe output comparisons, not copied implementation. This is
a bounded source/history review, not exhaustive authorship proof.

Stereo now places both four-byte channel headers first and then alternates
four-byte payload words. This corrects NMT's old whole-sub-block interpretation.
The retained independent Morrowind evidence is BMT
`TestOutput/re-console-builds-20261022/morrowind-xbox/scripts/xadpcm.py:82-91`
and `out/adpcm_stereo.out.txt:1-2`. Those two measured real stereo files have
equal left and right audio; newly authored synthetic tests distinguish the
channels. Existing mono semantics remain the header predictor plus the first
63 low-first nibbles, with the final high nibble ignored and integer saturation.
No FFmpeg/vgmstream source, game code or game audio is copied into Shared.

The extracted owned scope and newly authored bounded source, provider, explicit
container compatibility and tests use root 0BSD under the owner's existing
authorization. Genuine imported dependencies elsewhere retain their own notices.
No donor license copy, codec binary, native decoder or external tool is bundled.
This package is source-only staged work, unbuilt and unexecuted; retained peer
oracle results do not qualify the new C# implementation or a consumer GUI.