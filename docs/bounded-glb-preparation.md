# Bounded GLB preparation

This Milestone 3 increment extends the existing source-read and scene-import
implementations. It does not change GLB geometry, materials, animation, source
identity, or exporter policy.

Shared's synchronous `SceneGlbImporter.Read` borrows the supplied memory through
`BorrowedMemoryReadStream`. It no longer clones the complete GLB before parsing.
The caller keeps that memory alive and unchanged during the call; the resulting
scene owns its numeric data, encoded images and metadata. SharpGLTF still allocates
its own binary chunk. This removes one full-input allocation, not all temporary
parser storage. Input, JSON, collection and decoded-content budgets still apply.

AWE's Models, model thumbnails and native CLI capture use the existing bounded
`SourceFileRead` implementation. They check Shared's default 256 MiB input limit
before allocating the source buffer, with cancellation between reads of at most
64 KiB. The same limit previously failed later, inside scene import. The original
`InvalidDataException` budget message is preserved. Thumbnail fingerprints still
record the exact complete bytes delivered to the decoder.

Raw model export and compatibility capture retain their separate size policy;
they do not inherit the native-preview limit. Prepared exports and unsupported
feature fallbacks retain original GLB bytes without re-encoding. Raw preparation
still materializes one contiguous source buffer; this increment does not claim
streaming raw export or interruptible SharpGLTF schema validation.

Implementation and consumer checks are recorded in [WORKING-STATE](../WORKING-STATE.md).
Other applications retain their existing pins. The six-milestone program and
TB1–TB6 remain incomplete.
