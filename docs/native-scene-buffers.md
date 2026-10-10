# Native scene buffer preparation

The optional Direct3D12 project prepares geometry directly from the shared scene
and pose domains. Each selected node/primitive placement has its own posed vertex
range in each of two banks. The published bank remains drawable while a replacement is packed;
only a complete sequence of instances can replace it. A retained cancellation
token is checked immediately before publication, including an empty scene.
The renderer must match the pose version and prepared-normal version before
starting this transaction. These buffers do not evaluate animation or normals.

Vertices take 152 bytes (`SceneGpuVertex.Stride`): Float32 world position,
prepared world normal, linear RGBA, the base-color UV set, the authored world
tangent and bitangent, and one UV set for each other material map. Staging
uses a fixed 256-vertex, 38 KiB stack chunk.
Triangle indices retain source order as R32_UINT, including indices above 65535.
Only identical source mesh/primitive identities share an immutable index range;
equal names or equal content do not merge identities. Both vertex banks are
separate for repeated placements and their different transforms and skins.

Ranges are packed into upload pages (`SceneUploadPacking`, October 9, 2026): each
bank packs every placement's vertex range in instance order, and one page set
packs every distinct index range in first-use order. Every range starts on a
256-byte boundary; a page closes when the next range would end past 64 MiB, and a
range longer than that gets a page of its own, exactly its length. Every
placement keeps its own range, and so its own address, in each bank, and a view
names exactly its range. Before the packing every range was its own committed
buffer, charged in the adapter's 64 KiB placement granule: a classic world of
6,251 small placements was charged 993 MiB for 64 MiB of vertex and index bytes.

Before creating scene resources, preflight sums the adapter-reported committed
allocation size of every page of both vertex banks and every index page. This includes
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
