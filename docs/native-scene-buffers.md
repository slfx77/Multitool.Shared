# Native scene buffer preparation

The optional Direct3D12 project prepares geometry directly from the shared scene
and pose domains. Each selected node/primitive placement has two separate posed
vertex buffers. The published bank remains drawable while a replacement is packed;
only a complete sequence of instances can replace it. A retained cancellation
token is checked immediately before publication, including an empty scene.
The renderer must match the pose version and prepared-normal version before
starting this transaction. These buffers do not evaluate animation or normals.

Vertices retain 48 bytes: Float32 world position, prepared world normal, linear
RGBA and the first UV set. Packing uses a fixed 256-vertex, 12 KiB stack chunk.
Triangle indices retain source order as R32_UINT, including indices above 65535.
Only identical source mesh/primitive identities share immutable index resources;
equal names or equal content do not merge identities. Both vertex banks are
separate for repeated placements and their different transforms and skins.

Before creating scene resources, preflight sums the adapter-reported committed
allocation size for both vertex banks and all unique index buffers. This includes
native alignment padding, with checked arithmetic and explicit Int32 span/UInt32
view bounds. The caller supplies the allocation limit. This budget excludes CPU
pose/normal workspaces, managed headers, textures, depth targets, descriptors,
swap chains and driver bookkeeping, which have separate owners and limits.

The containing renderer registers the buffer graph before initialization. Each
upload owner is retained before creating and persistently mapping its native
resource, so a failed Map cannot lose that allocation. Resource updates prove
previous submitted reads have completed before writing; this admission path
does not call the diagnostic sink, which could otherwise invalidate that proof
through reentry. CPU writes use source memory and never read mapped upload memory.
The native session must establish retirement before disposing the graph; failed
releases remain owned for retry. Persistent mapping and synchronization follow
[ID3D12Resource::Map](https://learn.microsoft.com/en-us/windows/win32/api/d3d12/nf-d3d12-id3d12resource-map).

The isolated source passes a normal Windows gallery build with zero warnings and
errors, with source-before/after and the actual backend PDB checked. The first
build exposed use of Vortice's nonpublic generated allocation-query signature;
the public single-description overload is used by the passing build. Local
receipts are under `TestOutput/pending-native-viewer/scene-resources-build-v2/`.
Independent source reviews cover ownership, callback-free update admission,
aligned budgeting and cancellation. Actual GPU byte validation, material drawing,
full scene fidelity and application adoption are still outstanding.
