# Shared catalog-load adoption in AWE

The all-application architecture gate is committed at `7ff5a25`. Its
[route/component map](architecture/shared-workflow-design.md) preserves existing
workflows and original requirements, with 612 source hashes checked before
consumer changes. AWE is now the active consumer; NMT, BMT and OTV remain pinned.

Shared `281c7ababbbcf8d6ae3a1b92e5488fd418a00f38` extracts the actual
`BrowserSourceLoad` implementation from AWE, with its eight behavioral cases and
fixture. AWE `ef8e9791d7916dc609c4e321a42653887f310487` adopts that exact pin and
removes its local implementation and moved tests. The seven folder panes all use
the shared implementation through their existing `SharedFolderBinding`.
Archive retains its explicit binding and existing waveform implementation.

The shared loader preserves reentrant joining, exact snapshot identity, retries,
source cancellation, synchronization context and completion after lease cleanup.
Review found and hardened a canceled stale-request edge: an old request must not
displace the current pending load. Matching joiners still receive their original
cleanup-inclusive promise. A ninth regression and a strengthened cleanup assertion
cover those two cases. The bounded latest-slot contract requires callers to
serialize admission with source publication and check the current snapshot.

The moved task/lease implementation and fixtures were reviewed as owned AWE code
and use the authorized 0BSD terms. Donor Git blob hashes and provenance remain in
`Core/Browsing/NOTICE.md`; no copied application MIT license was added. Other
application and imported license scopes retain their current terms.

## Current validation

| Check | Result |
| --- | --- |
| Shared Core Release build | Pass; 37 warnings, zero errors |
| Shared full ordinary Core suite | 647 passed, six symbolic-link privilege skips, zero failures |
| AWE portable Release build | Pass; 49 warnings, zero errors |
| AWE full ordinary suite | 605 passed, 191 explicit skips, zero failures |
| AWE Windows GUI Release build | Pass; 26 warnings, zero errors |
| Built payload correspondence | Six assemblies/PDBs verified, 639 output files hashed; loader source appears in Core PDB and is absent from AWE PDB |
| Actual native Models route | Both fixture placements rendered and separately inspected; orbit creates no extra pick; Settings return retains source/request/camera; normal exit 0 and balanced native retirement |

AWE's eight-case decrease from 613 to 605 is the move to the Shared suite; no
assertions were discarded. The portable build's 49 warnings reconcile as 26 prior,
minus one moved-test warning, plus seven unchanged Shared warnings and the exact
17 imported SharpGLTF warnings. All 24 re-emitted dependency diagnostics appeared
in the earlier full dependency build and their source blobs are unchanged. None
is introduced by this extraction. Existing actionable diagnostics remain quality
work; they have not acquired a new exception.

The [source-bound receipt](validation/shared-catalog-load-20260914.json) records
commits, commands/results, PDB correspondence, native trace and artifact hashes.
The controlled native run is `TestOutput/awt-post-gui-20260914/SharedSourceLoad1`;
build/test evidence uses `TestOutput/archive-waveform-20260914/SourceLoad*`.
The existing coordinator ran sequential isolated builds with locked restore and
the owner's explicit memory-threshold override. No new checkout, payload copy,
routine backup, public push or release was created.

## Remaining work

This closes the catalog-load extraction and its scoped AWE adoption check. It
does not complete AWE migration. The next component is
[explicit window/workflow context injection](architecture/awt-workflow-context-next.md),
preserving post-XAML/Loaded sequencing, direct model input, localization bootstrap
and teardown. Common pane composition, richer native fidelity, media/operations,
domain presentation and all other accepted features remain in the program.

Current Linux/macOS execution, published binaries, unavailable explicit fixtures,
rich materials/animation, hidden/occluded picking, source replacement during native
preparation, maps and portraits retain their acceptance gates. The synthetic
native check establishes only the recorded opaque/unlit and geometric-picking
behavior. Earlier archive/waveform evidence stays tied to its own source.
