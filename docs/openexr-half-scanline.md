# Finite RGBA HALF OpenEXR storage profile

`Slfx77.Multitool.Media.Images.OpenExrHalfEncoder` writes one bounded uncompressed scanline image.
It is a byte-preserving container encoder. It does not decode DDS, apply a transfer function, interpret
material semantics, reconstruct channels, or choose a GLB/Blender rendering policy.

```csharp
long length = OpenExrHalfEncoder.GetEncodedLength(width, height);
byte[] exr = OpenExrHalfEncoder.EncodeRgbaHalf(width, height, rgbaHalfLittleEndian,
    maximumEncodedBytes: allowedOutputBytes, cancellationToken: token);
```

Input is exactly width*height*8 borrowed stable bytes, top row first, RGBA interleaved, IEEE754 binary16
stored little-endian. Positive width and height, exact payload length and a positive inclusive output
budget are required. The caller owns the input and must keep it alive and unchanged throughout encoding.
The returned complete array has independent ownership. `Rgba16Image` is UNORM and is not a HALF input.

Every admitted finite word is copied without numerical conversion: either signed zero, subnormal,
negative value, value above one, and hidden RGB at zero alpha retains its exact original bits. The encoder
does not clamp, normalize, premultiply alpha, tone-map or silently assign a color space. The first profile
refuses every infinity and NaN word (either sign, quiet/signaling and payload), before allocating output.
That refusal is not a claim that the original encoded source is malformed or may be discarded.

The deterministic format is unflagged OpenEXR version 2, NONE compression, one scanline per chunk,
increasing Y, equal zero-origin data/display windows, pixel aspect 1, screen window width 1 and center 0.
The required eight attributes are emitted in channels/compression/dataWindow/displayWindow/lineOrder/
pixelAspectRatio/screenWindowCenter/screenWindowWidth order. Channels are A/B/G/R HALF, unit-sampled,
pLinear 0 with zero reserved bytes. No extra channel, attribute, subsampling, tile, deep/multipart data or
trailing payload is emitted. This is explicitly a square-pixel, zero-origin profile. The caller must not
discard authored source aspect/window/layout semantics when declaring a lossless StandardPayload;
incompatible source layouts need separate admission or remain unsupported. Header size 331; offset table
8*height; chunks have 8-byte headers and width*8 planar samples. Complete length is checked
`331 + 16*height + 8*width*height` bytes.

The implementation first checks scalar bounds and exact input length without acquiring the pixel span,
then scans finite words, allocates the exact output once, and copies original lane bytes into planar rows.
Cancellation is checked before/after source access, per row and at least every 1024 lanes during scanning
or copying, and before result publication. No source copy, full floating image, scanline staging buffer,
offset-array allocation, MemoryStream or compressor is used. Extra working memory is bounded header/
scalar state. Failures/cancellation return no result and never dispose the source. A caller memory-access
exception propagates. There is no file/stream write or partially published artifact to clean up.

The output allowance defaults to 512 MiB and cannot exceed the runtime array ceiling for a returned array.
The caller's full operation estimate still includes original source retention, the returned EXR and later
package/writer/importer working sets. `GetEncodedLength` is a deterministic output prepass, not a full
operation-memory estimate or admission override.

`OpenExrHalfEncoderTests` uses a separately authored bounded reader, original HALF word literals and a
retained 427-byte 4x2 golden file (SHA256
`53832299fb90e24811cd4df701049e66b9ffe68cf7548e22813434881cdcb317`). It covers all 63,488 finite
patterns, nonfinite refusals, same-count corruptions, ownership, budgets and cancellation. Test results
must be qualified against actual compiled source; this initial source proposal carries no execution claim.

A reader may attach a qualified result as an existing `SceneStandardImagePayload`, retaining the exact
original bytes, source/format/alpha/color-space descriptors and provenance separately. Media.Blender must
continue receiving that payload independently; it must not acquire a Media dependency. Actual importer,
save/fresh-reopen and source-derived pixel checks remain necessary. Exact finite HALF storage alone does
not qualify native material sampling, all DDS formats or complete T4/T5. FLOAT32, SNORM, generic HALF DDS
surface validation, GLB HDR lowering, source schema and renderer policy remain separate components.
