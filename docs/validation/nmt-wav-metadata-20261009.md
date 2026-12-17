# Bounded WAV metadata checkpoint — October 9, 2026

Shared **42deed0d** and NMT runtime **3b84947b/66421ddd** remove ordinary-WAV whole-payload admission/duration reads. The NMT test-only successor is **dd2a3fcb**; its recorded and working Shared pin is **42deed0d**. Implementation and focused consumer checks pass. Current GUI acceptance and complete migration/release readiness remain open.

The Shared reader supplies raw format fields and verified source extents to both metadata inspection and exact-original-WAV export. NMT uses the existing source cursor, scan worker, metadata task and retirement guards. Loose discovery stores completed metadata even when duration is unknown. Archives retain their extension-admission policy and inspect metadata afterward. There is no new codec, player, source owner or visible layout.

| Check | Actual result | Boundary |
| --- | --- | --- |
| Shared Full build | 687 warnings, 0 errors | Exact scoped source; inherited debt remains |
| Portable Full build | 932 warnings, 0 errors | All references; initial missing-import failure retained |
| Windows Full build | 984 warnings, 0 errors | All references; one new brace warning subsequently repaired |
| Final Windows Full build | 339 warnings, 0 errors | Existing references reused; no affected-file findings |
| Final test-only Full build | 622 warnings, 0 errors | Unchanged portable runtime references reused |
| Shared tests | 68/68, no skips | 30 unchanged exporter +38 reader cases |
| NMT focused tests | 98/98, no skips | 25 new metadata cases plus existing operation/admission/duration/scan/ownership checks |
| Synthetic seekable inspection | 45 bytes read, largest request16 bytes | 512 MiB data plus70,003-byte suffix; no sample-body allocation/read |

The sparse test restores cursor position0, checks EOF and leaves the borrowed cursor open. Seekable inspection verifies range bounds, a stable extent and the actual last byte. Forward streams never query Length/Position and drain in bounded64 KiB chunks. Cancellation, malformed declarations, source changes, truncated streams and borrowed ownership have focused coverage. This is synthetic bounded-I/O evidence, not a corpus benchmark.

Compatibility preserves positive unknown/compressed/extensible format tags, the last fmt before the first data chunk, signed byte-rate duration and opaque trailing bytes. Legacy PCM/SND recovery remains independent. Existing CLI names/options/results and exporter tests remain intact. OpenRead compatibility implementations may still buffer; WMA input buffering remains the next extraction.

The first NMT test batch was97/98: a source-text check still named the conversion controller's former _activeTask. The repaired check verifies the already-committed OwnedSequentialJob, captured action identity, forwarding cancellation, guarded progress, completed-result replay and drain. No controller runtime edit was necessary. Final static review removed one leftover duplicate old assertion before rerunning. The first portable build was requested while a local checkout tool had yielded; the checkout completed before its compile diagnostic. Later consumer builds explicitly check the completed exact pin before starting.

The machine-readable [receipt](nmt-wav-metadata-20261009.json) retains build/test attempts, exact payload hashes, **22 final scoped sources/28 locks**, source correspondence and focused complexity review. Earlier successful builds identify their own frozen inputs rather than claiming final test bytes. These are canonical dirty-checkout component checks, not clean recursive restore/publish or release evidence.

No new GUI, CLI export, source copy or backup was created for this metadata-only slice. The earlier [actual WAV preview/export receipt](nmt-wav-streaming-20261009.md) remains historical, specific to its payload. Completed large logs were compressed and byte-verified, freeing **3,755,615 bytes**. The earlier rejected probe-cleanup gap is unchanged; no retry or bypass occurred.

Bounded ASF/WMA metadata extraction is now active. Bethesda's geometry packing and world settings remain separately owned. GIF acceptance, rendering/export fidelity, broad GUI checks, complete callable reviews, analyzer debt, licensing and platform publishes remain open within M1–M6/TB1–TB6.
