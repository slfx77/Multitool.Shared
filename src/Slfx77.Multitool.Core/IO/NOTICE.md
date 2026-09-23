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
