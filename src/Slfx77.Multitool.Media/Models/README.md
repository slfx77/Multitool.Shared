# glTF intermediate boundary

`GltfDocument` retains an application-assembled SharpGLTF `ModelRoot`, source
labels, and the rendering intent already applied by its adapter. `GltfExporter`
owns final GLB encoding, stream ownership, cancellation checks and atomic file
commit. Source labels remain operation metadata; existing model extras and
extensions are serialized without replacement.

NMT and AWT still build their graphs locally. This deliberately retains NMT's
native pose, PS1 colour and UV-animation carriers, PS2 materials and cameras,
and AWT's morph/skinned/matrix animation, billboard and additive-image policies.
AWT's position-grouped normal smoothing now resides in `GltfNormalSmoother`;
applications choose when to invoke it. Their render backends remain local. This
is a glTF intermediate, not the eventual Core format-neutral mesh contract.
M2.1 and full exporter consolidation remain outstanding.

The writer treats the graph as caller-owned. Do not mutate it concurrently with
encoding. Stream export can leave partial bytes after cancellation or failure;
`leaveOpen` controls stream ownership on either outcome. File export writes a
unique temporary file beside the target, flushes it, checks cancellation, then
renames it. Existing files are replaced only when `overwrite` is explicit.
Cancellation cannot interrupt SharpGLTF's synchronous CPU work between stream
operations, nor undo a completed atomic rename.

The writer implementation was authored for this shared boundary; no native
parser or renderer was copied. The owned AWT smoothing extraction and its 0BSD
disposition are recorded in [NOTICE.md](NOTICE.md). SharpGLTF retains its own MIT
terms; this project references the repository's maintained source-patched Core.

`GltfNormalSmoother` preserves the donor's per-primitive grouping, 1024-unit
position quantization, duplicate-vertex weighting, and 0.001 cancellation-length
threshold for opposing normals. It only mutates normal accessors. Each mesh,
primitive, group and vertex loop observes cancellation. Cancellation can leave
partial normal changes; a `finally` refreshes bounds after any writes so the
accessor remains consistent. That SharpGLTF bounds refresh is synchronous and
cannot be interrupted. Callers must retain exclusive graph access through the
complete operation. Smoothing takes O(V) expected time and O(V) temporary storage
for a primitive with V vertices; no smoothing groups cross primitive boundaries.

Complexity review: let `G` be the assembled graph and buffers, `B` the encoded
byte count, and `L` the output path length. Graph storage remains owned by the
caller. `GltfDocument` construction is O(source-label length) validation with
O(1) retained references. `Write` uses O(1) wrapper storage plus symbolic
`T_SharpGLTF(G)`/`S_SharpGLTF(G)` and destination I/O; it does not claim constant
total memory for the external encoder. `Encode` adds O(B) memory and copying.
`Save` adds O(L) bookkeeping plus external filesystem encoding/flush/rename
costs, and O(B) temporary disk storage. Filename validation is O(L) time/space.
Stream forwarding is O(1) local overhead per call plus destination costs.
These are source reviews, not empirical throughput or allocation measurements.

Focused tests round-trip an independently constructed GLB containing a node
hierarchy, skin, morph target, transform and morph animation, unlit extension,
and native root/material/animation extras. Other tests cover transferred and
retained stream ownership, cancellation during writes, existing-file protection
and invalid output names. Application corpus/GUI validation remains separate.
