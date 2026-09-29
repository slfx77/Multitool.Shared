# ReSharper cleanup checkpoint

The owner confirmed that the broad working-tree changes came from their ReSharper
run and authorized committing them on September 29, 2026.

- `afb7128b`: source cleanup and type extraction, including project wiring for
  extracted types. Five SharpGLTF generated files needed conditional-attribute
  boundaries repaired after extraction. Imported licenses and history are retained.
- `b0462da6`: the existing analyzer profiles, exact analyzer versions/locks, build
  coordination options, solution platform mappings and local CI configuration.
- `5def7055`, `69588527`, `e7e8808c`: gallery analyzer lock and Windows runtime-list
  restore repairs. Windows libraries declare the SDK's three runtime identifiers
  before generated package imports exist; gallery references retain that graph.

The older mailbox, working-state and Bethesda handoff edits, and pending deletion
of `Direct3D12/LICENSE.BMT.txt`, were excluded. Nothing was pushed or published.
Other applications retain their deliberate pins; committing cleanup does not
automatically adopt it into their submodules.

The actual Core/Media test graph built with Full analysis before checkpointing,
using these working-tree sources. All 23 byte-arena cases pass. The build emits
751 warnings with no changed-byte-arena diagnostics or analyzer exceptions; this
is not completion of the analyzer-remediation program. All 20 build-coordination
checks pass when run serially. The first run's two-slot fixture failed while a real
BMT build occupied a global slot; its failed receipt is retained.

The Windows gallery build is pending. Initial attempts found the missing gallery
analyzer lock, then the runtime-list restore bootstrap inconsistency described
above. Receipts `ByteArenaCoreBuild*`, `ByteArenaCoreTests*`,
`cleanup-build-coordination*` and `OwnerCleanupGallery*` are under
`TestOutput/archive-waveform-20260914`.

Changed sources invalidate affected source-hashed complexity reviews and graph
artifacts. Full consumer parity, GUI interaction, remaining diagnostics,
cross-platform publishes and release acceptance remain open.
