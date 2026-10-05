# Borrowed single-surface RGBA HALF DDS admission

`DdsRgbaHalfSurface.Read` returns an exact borrowed source/header/pixel view. It does not decode pixels,
allocate a decoded image, compact padded rows, own the source, or authorize any export/rendering route.

```csharp
var source = DdsRgbaHalfSurface.Read(originalBytes,
    DdsRgbaHalfStorage.DxgiR16G16B16A16Float,
    maximumSurfaceBytes: allowedSourceBytes, cancellationToken: token);
// Source.Original/Header/Pixels remain borrowed until their final consumer finishes.
```

The other supported interpretation is `LegacyD3D9A16B16G16R16F`. Choosing it explicitly asserts that
caller provenance establishes D3D9 numeric FourCC 113. Numeric FourCC values alone do not distinguish
D3D9 from DXGI dialects. The API verifies the requested interpretation against the retained header; it
does not auto-detect a numeric dialect, cast an unknown format to HALF or alias `Rgba16Image` UNORM.

Success means one tightly packed 2D RGBA binary16 surface, original little-endian storage, no authored
extra mip, array, cube, volume, row padding or unaccounted tail. Every pixel byte remains in its original
source memory. Signed zero, subnormal, infinity and NaN payload bits are not examined or sanitized.
An encoder may independently reject nonfinite words; source validity and encoder policy are separate.

The view retains the original full header, declaration flags, effective row pitch and raw pitch word,
raw depth/mip count, caps, and nullable DX10 resource/array/miscellaneous/alpha fields. Inactive pitch
words remain inactive. Zero mip count remains unspecified. Legacy absent DX10 metadata remains null;
it is not manufactured as an authored array size or Straight/Unknown alpha. DX10 alpha codes 0..4 remain
raw declarations; Custom receives no invented material interpretation, and Opaque does not replace stored
alpha values. Reserved modes/bits are unsupported.

Positive dimensions, header sizes/magic, declared extension extent, format identity, known shape
contradictions, pitch and complete admitted surface length are validated. Declared short pitch and
missing/excess admitted bytes are invalid. Complete padded rows are unsupported; no padding is dropped.
Known contradictory resource/array/depth/cube declarations and impossible mip counts are invalid.
Other complete layouts are unsupported. Unsupported layout refusal does not claim its entire payload
has been validated; this API deliberately does not become a general mip/array/cube decoder.

Defined historical omissions of CAPS/PIXELFORMAT/MIPMAPCOUNT and texture/complex caps are retained
where the narrow surface can still be established. Width/height declaration flags remain required by
this profile. Unknown layout flags remain unsupported. The source header is never repaired to satisfy
a downstream writer. In particular, current Blender admission can remain stricter than this generic
source view: a returned view does not automatically authorize a StandardPayload or .blend publication.

The default source payload allowance is 512 MiB. Obvious length overruns, invalid arguments and
pre-cancellation fail before acquiring the caller span. Remaining extents use widened arithmetic and a
division guard before multiplication. No pixel-scaled temporary allocation occurs; success creates one
small view object over existing memory. Cancellation is checked around borrowed access and before
publication; bounded header work and a maximum 32-step mip-limit calculation do not inspect pixels.
Source access exceptions propagate. The view is not disposable because the caller retains ownership
and must keep the memory alive and unchanged through the final handle/consumer.

`ArgumentOutOfRangeException` identifies invalid API arguments; `InvalidDataException` identifies
truncation, known contradiction or the supplied budget; `NotSupportedException` identifies unimplemented
layout/identity/metadata; cancellation propagates as `OperationCanceledException`. No failure publishes
a partial view or alters original bytes.

The initial source candidate declares 75 cases in `DdsRgbaHalfSurfaceTests`. Original 4x2 DDS hashes and
independent literal HALF words anchor identity; tests distinguish malformed headers from complete
unsupported layouts, omitted flags, alpha absence/codes, source ownership, budgets and cancellation.
These declarations do not report compilation or execution. Production BMT adaptation, actual encoder
output and saved/reopened native acceptance require their own source/payload-bound receipts.
