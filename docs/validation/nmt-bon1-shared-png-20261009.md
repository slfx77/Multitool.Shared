# Neversoft BON1 shared PNG publication

NMT runtime `42858ecab0e1570cb78f4f22daa2bf27f27531c0` reuses Shared's
existing PNG exporter. Its recorded and working Shared pin remains
`087390b95dcffdf6a6749e1780a4e48d6db4c88c`. This is one M3 extraction;
M1–M6 and TB1–TB6 remain active.

BON1 still decodes PVR from its retained original stream. It now borrows the
decoded RGBA buffer for staged PNG publication instead of copying every pixel
into a second ImageSharp image. Decoder grammar, source order, duplicate names,
unsupported-texture counts, path preflight, callbacks and cancellation between
complete entries remain. A failed publication preserves the earlier outputs
and existing destination. Decoded surfaces remain proportional to pixel count;
ImageSharp also retains compressed encoder workspace.

Acceptance against the committed component and actual built payload:

- Release/Full portable build: **931 warnings, 0 errors**, 264.169 seconds.
- Release/Full x64 Windows build: **344 warnings, 0 errors**, 294.358 seconds.
- **30 focused tests pass**, with no skips or failures. Four new cases cover
  independent pixels, duplicate overwrite order, unsupported-entry counts,
  borrowed source lifetime, cancellation and failed publication cleanup.
- Actual portable CLI exits **0** with its original labels and two PNGs. A
  separate Python standard-library PNG decoder verifies CRCs, row filters and
  independently authored RGB565 colors.
- **Five actual GUI checks pass**: native file picker/listing, explicit output,
  both PNGs, original rows marked OK and numeric progress at 100%. Normal close
  exits **0**, stderr is empty, the original input is unchanged and released,
  and preferences remain unchanged.
- No diagnostics occur in the three changed files. Existing diagnostic debt
  remains. Builds used the maintained coordinator and shut down their own
  compiler server; its exact named pipe was subsequently absent.

The [machine receipt](nmt-bon1-shared-png-20261009.json) identifies three
committed sources, decoder/exporter support hashes, four actual payloads,
commands, source/output hashes and scoped complexity review. Evidence and
helpers occupy approximately **0.22 MiB**; no corpus or payload copy was made.
Four generated PNGs (**408 bytes**) were individually hash-checked and removed.
Completed logs (**995,866 bytes**) were compressed to **33,477 bytes**, decoded
and checked before individually removing their originals.

The actual completed Archive pane was visually reviewed:

![BON1 extraction in the actual NMT application](../../../NeversoftMultitool/TestOutput/bon1-shared-png-20261009/archive-bon1-extracted.png)

This does not qualify corpus or alpha fidelity, identical compressed bytes,
locked regular-file failures, or clean recursive/release builds. The failure
fixture uses a conflicting destination directory. Other ImageWriter/PVR callers,
archive wrappers, broader GUI/renderer fidelity, quality and platform gates
remain open. Four original staged deletions and inherited source/research/README
changes are preserved. No Shared runtime, peer source/pin, WSL, backup or public
publication changed. The three BON1 runtime/test path claims are released.
