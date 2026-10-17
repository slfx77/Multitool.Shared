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
