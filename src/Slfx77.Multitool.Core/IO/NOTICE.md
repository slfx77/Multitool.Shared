# Retained binary sources

`RetainedReadOnlySource` adapts the owned file/array read-admission and retirement
behavior from AWE's `src/AweMultitool/Core/Formats/Canvas/OmtTextureSource.cs` at
commit `2e0ee3d4fd29d9d2a8bde6ccd2e22e73dae87642`. The donor was authored by
slfx77 and distributed under AWE's MIT license (copyright 2026 slfx77).

The owner's permission to use 0BSD for eligible owned code applies to this
extracted lifetime implementation and its new range adapters. They use Shared's
root 0BSD license. No game decoder or imported parsing implementation is included.
The existing file-range reader is shared directly; no payload-copy implementation
or application record dependency was introduced.

# Mapped byte source

`MappedFileByteSource.cs` adapts the memory-mapped reads of BethesdaMultitool's hex viewer at checkpoint
`fd1a6cee3213f75242f799cfe5937968e637fd2f`. These SHA-256 values describe immutable Git blobs at that checkpoint:

| Donor path | Adapted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/App/HexViewer/HexDataManager.cs` | accessor ownership (lines 28-40), the owned and borrowed loads (75-138) and `ReadBytes` (245-257) | `6684919de9932abe8bef38cda435b36f81ecc94851f5045a698bd1bcf6ccc3df` |
| `src/BethesdaMultitool/Core/Formats/Bsa/Extraction/BsaExtractor.cs` | one read-only handle: the length read from the `FileStream` and the mapping made over that stream (87-90) | `5488039ad1ea75690d2c082f0473536c3ba4753d33e78f811c8ef27c2356b48b` |

Shared opens the file shared with every other program (readers, writers, renames and deletes), where the donor
refused writers, so a viewer never locks the user's file; a length change during the open is reported as an
`IOException`. `IByteSource.cs`, `ByteSourceAccess.cs`, `MemoryByteSource.cs` and `ByteSourceSlice.cs` are newly
authored Shared code.

The donor files originated with the owner, slfx77, and later commits to them are the owner's, some made through the
owner's Codex sessions. BethesdaMultitool is Zero-Clause BSD, so these owned adaptations carry the repository's 0BSD
identifier. They contain no imported or third-party implementation.
