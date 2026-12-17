# PNG processing

`PngExporter.cs` adapts the application-owned AWE `Core/BinaryIO/ImageWriter.cs`
implementation, source SHA-256
`af19790617d918beaeec3b7544181357bde66077a117565ab3a8d4002b0bdff3`.
The shared helper is covered by this repository's 0BSD license. The original
application source and history remain the provenance record.

The raw RGB24/RGBA8 encoders and ordinary-array RGBA16 path adapt the application-owned BMT
`Core/Imaging/TruecolorPngStreamWriter.cs` row/chunk kernel and the reflected
CRC polynomial already used by its `Core/Formats/Zip/PkZipParser.cs`. These
helpers fall under BMT's root 0BSD license; the original files and history
remain the provenance record. The shared adaptation uses only portable BCL
compression and streams; Shared does not reference the BMT assembly.

Current Shared PNG encoding uses the authored raw encoder, including a complete
owned copy before output for manager-backed RGBA16 sources. Image decoding and
normalization use the existing native image adapter and authored PNG framing,
scanline and animation code. The ImageSharp-typed public overloads are removed;
Shared production no longer requires ImageSharp.

Earlier implementations and retained test-only comparison oracles use
**SixLabors.ImageSharp 3.1.12**. Its copyright is **Copyright (c) Six Labors**.
The recorded project decision selected the Apache License, Version 2.0 grant
in that version's package license. The corresponding historical Apache terms
remain in [LICENSE.ImageSharp.txt](LICENSE.ImageSharp.txt) and accompany
build/publish outputs through Media's existing scoped-notice rule. This retained
attribution makes no new eligibility decision or application advisory-clearance
claim; applications with direct ImageSharp use retain their own dependency.
The native adapter has separate supplier notices and source/relink obligations.

No ImageSharp implementation source is copied here. The helper's 0BSD terms
do not replace the dependency's license or distribution obligations.
