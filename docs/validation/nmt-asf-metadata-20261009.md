# Bounded ASF/WMA metadata — October 9, 2026

Shared **eb59dad4** and NMT **dc7e6252** are committed, with recorded and working Shared pins matching. NMT now delegates ordinary ASF/WMA admission and duration to one Shared bounded reader. Loose discovery retains completed metadata even when duration is unknown; archived WMA uses the existing metadata worker and source cursor. The duplicated NMT parser is removed.

| Check | Actual result |
| --- | --- |
| Shared Full build | 687 warnings, 0 errors; no affected-file findings |
| NMT portable Full build | 1,364 warnings, 0 errors; no affected-file findings |
| NMT Windows Full build | 983 warnings, 0 errors; no affected-file findings |
| Shared ASF tests | 66/66, no skips |
| NMT focused tests | 110/110, no skips; 12 new consumer cases plus retained operation/admission/duration/ownership anchors |
| Synthetic large-data inspection | 279 bytes read; requests at most104 bytes; cursor restored; borrowed source not disposed |

The sparse object has more than2 GiB of declared data and an opaque suffix. No sample body is allocated or read in seekable inspection. Forward streams drain through a fixed64 KiB buffer without Length/Position queries. Header/subobject intMax limits, audio WAVEFORMATEX admission, last file identity/count, retained positive preroll-adjusted timing and opaque suffix rules match the prior NMT parser. Pre-build review repaired near-longMax extent overflow and added malformed-input coverage.

The [machine-readable receipt](nmt-asf-metadata-20261009.json) records **27 sources/28 locks**, exact payloads, source correspondence, finished build/test logs and scoped complexity review. Builds precede commits; normalized frozen source matches committed blobs. The later GUI-only dispatch cleanup is covered by Windows and was excluded from the portable compilation. These are canonical dirty-checkout component builds, not clean recursive restore/publish or release qualification.

Native playback, transport, waveforms, WMA transcoding, game codecs, CLI output fields and recovery workflows are unchanged. There is no new GUI or export run; earlier [WAV visual evidence](nmt-wav-streaming-20261009.md) remains specific to its historical build. Source OpenRead fallbacks and WMA conversion may still buffer. Full inherited diagnostics and package vulnerability debt remain; zero affected-file findings do not clear them.

Three completed large logs were compressed and verified, freeing **2,059,021 bytes**. No backup, payload, source or private-corpus copies were created. The previously rejected cleanup gap is unchanged. Broader NMT migration, GUI/fidelity acceptance, callable reviews, licensing and platform publishes remain open within M1–M6/TB1–TB6. Peer geometry/world work remains separately owned.
