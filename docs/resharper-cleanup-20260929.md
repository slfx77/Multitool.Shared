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

The locked Windows Release gallery build passes at `ab510e1c` with Full analysis:
922 emitted warnings, zero errors and no analyzer exceptions. Initial attempts
found the missing gallery analyzer lock, then the runtime-list restore bootstrap
inconsistency described above. The first successful build exposed a real artwork
initialization defect: member reordering constructed its cache policy before the
required identity string existed. `ab510e1c` assigns both in an explicit static
constructor. Its S3963 warning is a narrow intentional exception: initialization
order must remain independent of member reordering.

The freshly built executable passes the existing native artwork probe's **44/44**
checks, exits zero and confirms window closure and resource release. Checks cover
actual Windows artwork pixels, aspect fitting, cold/warm persistent cache behavior,
missing artwork, input ownership and pre-cancellation. Fixtures are synthetic MP3
files with embedded PNG artwork; this does not establish broader handler/codec
coverage, mid-extraction cancellation or consumer GUI parity.

Receipts `ByteArenaCoreBuild*`, `ByteArenaCoreTests*`,
`cleanup-build-coordination*`, `OwnerCleanupGallery*` and `OwnerCleanupArtwork01`
are under `TestOutput/archive-waveform-20260914`. Final gallery receipt `05` and
the artwork receipt retain the source and executed payload identities. No build
or probe remains running.

Changed sources invalidate affected source-hashed complexity reviews and graph
artifacts. Full consumer parity, GUI interaction, remaining diagnostics,
cross-platform publishes and release acceptance remain open.

Later consumer adoption: BMT `269e3928` / Shared `cb597c13` and AWE `6696699` /
Shared `b7f27857` adopt this cleanup as part of native buffer extraction. Their
portable/Windows builds and focused checks pass; see
[native buffer ownership](native-buffer-blocks.md) for exact receipts and limits.
The ownership Gallery probe also exposed private-field reflection invalidated by
cleanup. `a9603f97` uses existing internal accessors without changing production
behavior or assertions; the rebuilt ownership probe passes all 37 checks.
