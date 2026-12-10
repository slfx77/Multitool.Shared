# Scoped source provenance

`PixelBuffers.cs` is available under the repository root [0BSD license](../../../LICENSE).
The application owner authorized the change from the donor applications' MIT
terms as part of the shared foundation program. The scoped ownership review is
recorded in [owned-source licensing](../../../docs/owned-source-licensing.md).
The table below preserves development provenance; it does not impose an
additional attribution or license requirement on this helper.

AWT means AweMultitool (repository directory `AweMultitool`, named `JimmyPCTool` when these snapshots were taken); NMT means NeversoftMultitool. Source hashes identify the preserved working snapshots used for extraction, including local changes; they are not claims that the source matched an upstream commit.

| Shared file | Donor | Donor path | Source SHA-256 |
| --- | --- | --- | --- |
| `PixelBuffers.cs` | AWT | `src/AweMultitool/App/Controls/BitmapHelper.cs` | `ddc84b6edf54e94641e62349dab11951018aeedb7f51b6434ee9b9865f6011f9` |
| `PixelBuffers.cs` | NMT | `src/NeversoftMultitool/App/Controls/BitmapHelper.cs` | `e7f7216d12c3d38865e3d63278eaf90371b151834c1b79db6fa64d38a59e0992` |

The reviewed adaptation contains the applications' channel conversion and alpha
premultiplication loops. It includes no third-party decoder, Blender binary or
Blender helper. The former copied application MIT notices remain in Git history.
This scoped change does not relicense other source, dependencies or binaries.

## S3TC pixel decoding

`S3tcDecoder.cs` adapts the owned block-to-RGBA implementation in AWE's
`src/AweMultitool/Core/Formats/Granny/Gr2TextureDecoder.cs` at
`b561e26aa442df2bd5c988fd7be9e90280d82c35`. The preserved CRLF source SHA-256 is
`08e5c2e8a4909bbf1efe5535cafb2a64015bc65908ad31c943fc8d148b64a997`.
The block loops, RGB565 expansion, integer interpolation and BC2/BC3 alpha tables
are under the root 0BSD license following the scoped ownership review in
[owned-source licensing](../../../docs/owned-source-licensing.md).
`S3tcFormat.cs` and the bounded normalized-image interface are newly authored
Shared code. No Granny container, Oodle, Bink, DDS container or third-party codec
implementation is included in this extraction.

## Packed component decoding

`PackedPixelDecoder.cs` extracts the owned raw-pixel traversal and nearest-rounded
component normalization from the same AWE donor path at
`39325db0ebf808d6312af52fdf3ab4fa1d09cf10`. Its preserved source SHA-256 is
`e2f31c3f9069a6ea7dab3fb31ca8c5dae30f54706213f7744e1c72aeb283b9d2`.
The scoped ownership review in the linked licensing ledger covers these loops
under the root 0BSD license. Reflected Granny layout/mip policy and DDS container
or mask interpretation are not included in this helper.
## Thumbnail image fitting

`ImageThumbnailFitter.cs` adapts the owned alpha-weighted integer-box reduction
and square-cell sizing in AWE's
`src/AweMultitool/Core/Formats/Canvas/CanvasThumbnailer.cs` at
`d1deb8c` (source SHA-256
`d54b2aa36278a7c2096d23a860a389b9918331752ce175de92af37592d0c7028`).
Integer enlargement delegates to Shared's existing `NearestNeighborUpscaler`.
The extracted arithmetic contains no image decoder or imported implementation;
new cancellation and checked-size handling are authored Shared code. This scope
uses the repository root 0BSD license under the owner's permissive-licensing
authorization; the scoped review is in the linked owned-source licensing ledger.
Source canvas depth, file formats and cache identity remain application adapters.

## Thumbnail first-frame decoding

`ImageFrameDecoder.cs` centralizes the owned first-frame admission and
decoder configuration previously maintained by AWE's
`Core/Browsing/ArchiveImageThumbnailProducer.cs` (AWE `10d531b`).
`ImageThumbnailDecoder.cs` retains its public thumbnail API as delegates to that
single implementation. Both wrappers and the newly authored frame-size allocation
policy are under the root 0BSD license. They call the existing pinned ImageSharp
dependency; ImageSharp retains its own license and distribution notice in
[Png/NOTICE.md](Png/NOTICE.md). No ImageSharp decoder source is copied or relicensed.

## Measured image alpha

`ImageAlphaAnalyzer.cs` consolidates application-owned alpha scans from AWE's
`Core/Formats/Images/LooseImageFile.cs` at `88bae11` and Shared's existing
`PngExporter.HasTransparentPixel`. The analyzer, `ImageAlphaFacts.cs` and new
cancellation handling are covered by the root 0BSD license. Encoded analysis
uses the existing separately licensed ImageSharp dependency; it copies no
third-party decoder implementation and preserves root-frame alpha semantics.

## PSP GE tiled byte layout

`PspGeTextureLayout.cs` extracts the owned fixed 16-byte by 8-row byte-address
calculation from NMT `8f0d1e39863c3e2d4bc0684d0890101421b2278b`,
`Core/Formats/Mesh/Psp/PspGeTextureDecoder.cs` (source SHA-256
`b558153834933448309ad3abeacee72699162b9eb091f9cd6fce966a2a27fbf7`).
The implementation entered NMT in `6db409ee`; the later `209b1b4a` change is
formatting. This extraction contains no palette, image codec, SDK code or PS2
mapping tables. The scoped owned-source review applies the root 0BSD license
under the owner's permissive-licensing authorization. NMT retains a delegating
compatibility helper; game-specific pitch and pixel interpretation remain there.


## Packed sixteen-bit DDS output

`DdsHeaderWriter.cs`, `DdsExporter.cs` and `DdsPacked16Format.cs` adapt the owned
fixed DDS header fields, exact packed masks and ushort output in NMT
`src/NeversoftMultitool/Core/BinaryIO/DdsWriter.cs` (preserved source SHA-256
`6db35365c73424f71b67fd12bc8762a27efbcac883afe4a29bf2776556d0e374`).
The helper entered NMT in `fb4cda0a662cb1d7fbeb26a9fe3f0f8f52469cd3`; the reviewed
current path last changed in `a8b0a0906441fccca108cd03dc6cda027c5e9615`.
The introduced/current helpers contain fixed header serialization, mask values
and .NET buffer/file calls; no separately attributed implementation or decoder
was identified in this scope. Shared's existing `RgbaDdsMipChain.cs` now delegates
to the same fixed header serializer while retaining its PNG interpretation,
admission, RGBA8/DX10 RGBA16 profiles and exact pixel output.

The scoped owner-authorized disposition is root 0BSD under the linked owned-source
licensing policy. Newly authored bounded little-endian writes and behavioral tests
use the same license. NMT keeps format/mip interpretation, existing validation and
output publication. No ImageSharp, PowerVR decoding or other imported source is
copied or relicensed, and no application-wide license decision is implied.

## Streaming GIF output

`GifClipTiming.cs` and `StreamingGifWriter.cs` adapt owned 0BSD source from
NeversoftMultitool `Core/Rendering/GifClipTiming.cs` and
`Core/Rendering/StreamingGifWriter.cs` at `b4a9421a776ace12f20a397736e79c0b89acae02`.
Shared uses its existing Magick.NET frame encoder and staged file publication.
