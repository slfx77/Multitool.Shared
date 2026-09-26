# Shared disc reading

Disc processing is reusable suite functionality. CorpusTool is a source of
implementations and fixtures even though it has no GUI. This does not add a
CorpusTool GUI or expand its broader redesign scope.

`Slfx77.Multitool.Media.Discs` provides an owning ISO9660 image and bounded,
seekable entry streams. The initial managed extraction comes from AWE's existing
disc reader: cooked 2048-byte sectors and raw 2352-byte data sectors, using the
existing Mode 1/Mode 2 payload offsets. Metadata is read once. Directory buffers
are bounded by sector size and the 32-level recursion limit; each entry uses one
sector cache. Catalog storage still grows with the number and length of names.
Cancellation applies during directory and payload reads. Missing bytes are errors.

AWE retains its command spelling, extension detection, first-readable CUE FILE
and same-stem fallback, path cleanup, depth-first ordering, counts and overwrite
policy. Its registered extraction operation uses the existing Shared sequential
job and staged writer. Verbose disc entries remain catalog observations, avoiding
duplicate completion lines. Successful earlier files remain after a later failure;
failed or canceled staging preserves an existing destination. The legacy public
progress wrapper retains its callback ordering, including cancellation requested
by its final callback.

AWE's Explore adapter now opens ISO/BIN/IMG/CUE sources through this same reader,
feeding its existing native archive browser, preview and selected-export workflow.
It retains the selected CUE and resolved image separately, assigns ordinal record
identities and collision-safe export paths, and keeps the image alive through
browser leases. Its documented logical catalog fingerprint includes input stamps;
it does not claim a raw-image content hash. Display and CLI metadata identify
logical sectors explicitly. The existing 256 MiB interactive entry limit applies.
This consumer integration adds no disc parser to Shared or AWE and does not alter
the independent legacy extraction command. See AWE `docs/formats/archive-explore.md`
for the new JSON fields and scope; actual GUI interaction remains unverified.

## CorpusTool sources inspected

- `src/CorpusTool/Media/DescriptorReader.cs` supplies bounded descriptor probing
  for cooked/raw/CHD layouts. It does not enumerate files.
- `tools/safedisc/iso9660_reader.py` supplies a Mode 1 ISO walker. Its emulator
  contract deliberately zero-fills missing sectors and materializes complete
  directories/files; those policies are unsuitable for exact export streams.
- `tools/securom/optical_media.py` supplies stricter CUE track/index extents,
  source provenance and short-read handling. It currently supports Mode 1 and
  audio tracks, with explicit refusals for unsupported layouts and generated gaps.
- The managed extraction registry delegates to 7-Zip or configured consumer
  commands. Calling CorpusTool from AWE as a decoder could delegate back to AWE.

The managed reader introduces no Python, 7-Zip or CHD dependency. CorpusTool's
existing files and specialized raw-sector/emulator behavior remain intact.
General CUE track/index handling, CHD, UDF, XDVDFS, other ISO extensions and
CorpusTool adoption are not completed by this initial extraction. Their existing
implementations and fixture evidence must guide subsequent consolidation.

The new AWE synthetic disc cases cover this adapter's cooked/raw layouts, CUE
compatibility, nested directories, exact tail bytes, malformed directory records,
cancellation, CLI listing and staged failure behavior. Build/test results and
exact pins belong in `WORKING-STATE.md`; added tests alone are not passing evidence.
