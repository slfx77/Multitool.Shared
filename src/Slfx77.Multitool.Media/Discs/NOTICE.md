# Disc reader provenance

The managed ISO9660 reader is adapted from the owner's AWE
`Core/Formats/DiscImage/DiscImageArchive.cs` at `a21fa004653deca3a89471926b282943f3a029dd`,
under 0BSD, with bounded directory parsing, explicit input ownership and stream
publication. These files use the Shared repository's 0BSD terms.

CorpusTool's owned descriptor and optical readers were inspected as implementation
references. Its existing Python tools are not bundled or invoked by this library;
their emulator-specific policies remain with CorpusTool. The scope and adoption
boundaries are described in `docs/disc-reading.md` at the repository root.
