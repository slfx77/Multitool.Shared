# PNG processing

`PngExporter.cs` adapts the application-owned AWE `Core/BinaryIO/ImageWriter.cs`
implementation, source SHA-256
`af19790617d918beaeec3b7544181357bde66077a117565ab3a8d4002b0bdff3`.
The shared helper is covered by this repository's 0BSD license. The original
application source and history remain the provenance record.

PNG encoding and image normalization use **SixLabors.ImageSharp 3.1.12**, the
same centrally pinned dependency already used by AWE. This dependency remains
separately licensed; its copyright is **Copyright (c) Six Labors**.
The project's open-source use follows the Apache License, Version 2.0 grant
in that version's package license. The corresponding Apache terms are included
in [LICENSE.ImageSharp.txt](LICENSE.ImageSharp.txt) and accompany build/publish
outputs through the Media project's existing scoped-notice rule.

No ImageSharp implementation source is copied here. The helper's 0BSD terms
do not replace the dependency's license or distribution obligations.
