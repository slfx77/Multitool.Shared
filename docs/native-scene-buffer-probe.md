# Native scene buffer byte probe

The development gallery's `--native-scene-buffer-probe <new-trace-path>` mode
tests the frozen native scene buffer implementation directly. It creates two real
composition surfaces on one owned hardware device. Each byte comparison records
`CopyBufferRegion` from the actual scene upload resource into an owned READBACK
resource, submits through the production `BeginFrame`/`Present` owner and verifies
a newly signaled, completed native fence before mapping the readback. CPU code
never reads mapped upload memory. The 48-byte oracle encodes twelve explicit
little-endian floats independently of `SceneGpuVertex` and its packer.

The fixture includes 257 and 65537 vertices, a 258-index upload boundary, triangle
index 65536, fractional float RGBA, UVs and explicit prepared-normal components
(including the zero sentinel). Two nodes share a mesh containing two equal-content
but separately indexed primitives. Every placement has its own range in both
banks' packed pages; only identical mesh/primitive source indices share an
immutable index range. Each range is copied from its page at its offset, and all
vertex and index bytes are compared and preserved as actual/expected files. The
identity check also requires every range in a page to start on a 256-byte
boundary, overlap no other and end inside the page.

The gate checks the adapter-aligned budget, which the probe derives itself from
the documented packing (the fixture fits one page per bank and one index page),
one byte below its complete two-bank total and at the exact total, pre-canceled regular and empty initialization, wrong
staging order, mismatched lengths and incomplete publication. It publishes A,
fully stages B, cancels the retained token before committing and verifies A's
version, addresses and actual GPU bytes remain unchanged. It reads the private
fully staged B bank, restages C, verifies every C byte and checks A's other bank.
Empty publication also exercises final cancellation and a later successful commit.
These are explicit packing inputs and transaction versions, not a normal-policy
or animation-evaluator integration claim.

At actual fence targets 1, 2 and 3, an armed borrowed trace sink checks native
initialization, BeginPose and StageInstance admission. Any callback counts as a
failure and records a requested graph disposal, reinitialization or sibling-frame
entry **before** invoking those dangerous operations. Passing requires zero such
calls, a newly completed real fence and correct subsequent GPU bytes. The first
three targets matter because normal diagnostic fence reporting is throttled.
This proves callback suppression; it does not claim safe arbitrary reentrant
resource destruction. A final real sibling Present proves the recorder remains
usable. Cleanup proves GPU retirement before buffers/readbacks, surfaces, leases
and the final device, retaining all owners if proof or release fails.

Placement storage is read through the internal `SceneGeometryBuffers.GetVertexStorage`
and `GetIndexStorage` accessors (a placement's page and range). The narrowly scoped
read-only reflection inventory is `SceneGeometryBuffers._vertexPages`,
`._indexPages`, `._indices`, `._resources` and
`SceneUploadBuffer._resource`, via `GetType`, `GetField` and `GetValue` in
`SceneBufferProbeReadback.Field<T>`. No private field is changed, no borrowed COM
resource is independently released, and no alternate production API is added.
Field type/name mismatch fails closed. The preflight no-allocation assertion
combines empty owner observations with the exact reviewed source control flow;
it is not a driver-wide allocation telemetry claim.

Readback synchronization follows Microsoft's
[readback heap guidance](https://learn.microsoft.com/en-us/windows/win32/direct3d12/readback-data-using-heaps)
and [CopyBufferRegion contract](https://learn.microsoft.com/en-us/windows/win32/api/d3d12/nf-d3d12-id3d12graphicscommandlist-copybufferregion).
The pinned Vortice 3.8.2 public `Map<T>(subresource, length)` overload checks the
native HRESULT; the probe retains the resource before Map and unmaps in finally.
Evidence must bind the actual package assembly, source inputs and generated PDB
inputs before native acceptance. No private package feed is used.

The isolated final normal Windows build passed with zero warnings and errors,
with 570 source inputs, five assembly/PDB/runtime pairs, the gallery PRI and 37
notice/provenance files verified. The earlier cold build retained 17 known imported
SharpGLTF warnings and one fixture allocation warning, corrected before the final
build. The final build reused unchanged dependency outputs; this is not a second
cold dependency compilation.

The first actual run passed 24 internal assertions, all 28 complete byte comparisons
and seven native harness checks on an NVIDIA GeForce RTX 4080. It observed 32 real
submitted/completed fence targets and zero armed-sink calls. PID 38552, HWND 3802724
closed normally with exit code zero, both surfaces detached and all leases/device
owners released while the tree remained mounted. The exact owned-window capture
was inspected. A separate Python decoder then checked 332825 vertices (3993900
Float32 lanes) and all three uint32 index buffers against independent fixture
arithmetic, without reading the C#-generated expected files or loading a managed
binary. Local acceptance and source/build/native receipts are under
`TestOutput/pending-native-viewer/scene-buffer-probe-v1/`.

No safe actual Map-failure injection is included, so native Map-failure cleanup is
still an explicit unexecuted boundary. This specialized probe does not draw scene
materials or claim shader, lighting, skin/normal, sampler, full-renderer fidelity,
device-loss recovery or application migration acceptance. Ordinary gallery and
previous native probe modes remain separate.
