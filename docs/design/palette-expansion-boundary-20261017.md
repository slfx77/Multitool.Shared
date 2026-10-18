# Shared palette expansion boundary

The Bethesda session requested this assessment on October 17 and then agreed the
exact Shared implementation scope. The implementation adds the span kernel
and focused tests only. The Release/Full build and all 52 affected cases pass,
including 24 new cases; three source/PE/PDB bindings and test deployment match. Application
adapters, dependency versions and submodule pins are unchanged.
The owner prefers `ArchiveReader` for public archive dispatch. The palette answer,
“DDS if no other tool need something like that,” is conditional: NMT and OTV have
actual equivalent palette expansion, so the reusable lookup belongs in Shared Media.

Extend the existing `Slfx77.Multitool.Media.Images.PixelBuffers` implementation in
`src/Slfx77.Multitool.Media/Images/PixelBuffers.cs`, with affected tests in
`tests/Slfx77.Multitool.Media.Tests/PixelBuffersTests.cs`. The implemented boundary is
`ExpandIndexedRgba(ReadOnlySpan<byte> indices, ReadOnlySpan<byte> paletteRgba,
Span<byte> destinationRgba, CancellationToken cancellationToken = default)`.

Shared should own only byte-index lookup into complete four-byte straight RGBA
entries, checked destination sizing, input/destination overlap and palette bounds,
and bounded cancellation checks. Preserve RGB beneath zero alpha; do not premultiply,
generate mips, allocate a whole image or introduce a new image/source/session model.
The span kernel takes O(pixels) time and O(1) auxiliary space. Validate shape,
overlap and every palette reference before writes. Mid-operation cancellation can
leave the caller-owned destination partially written; adapters publish only after
successful return. No rollback guarantee is implied.

| Application adapter | Retained responsibilities |
| --- | --- |
| BMT `src/BethesdaMultitool/Core/Imaging/IndexedBitmap.cs` | Dimensions, draw offsets, palette interpretation/remapping and source behavior. Move only DDS wrapping to an application-owned `Core/Formats/Dds/IndexedBitmapTextureConverter.cs`; retain `generateMipChain: false`. Do not introduce `DecodedImage`'s positive-dimension admission into existing zero-dimension behavior. |
| NMT `src/NeversoftMultitool/Core/Formats/Mobile/MascotCapsuleTexture.cs` | BMP validation, padded/bottom-up row normalization, palette-reference admission and optional index-zero alpha. Prepare an effective palette without mutating the source palette or clearing index-zero RGB. |
| OTV `src/OregonTrailViewer/Core/Converters/PalettedImageRenderer.cs` | Row layout/orientation, missing source pixels mapping to index zero, missing palette entries mapping to opaque black, resource-language/sibling palette resolution, cancellation, image allocation and failure disposal. Normalize the bounded effective palette and expand into existing row storage. |

NMT rejects missing referenced palette entries; OTV tolerates them. Keep those
policies in adapters rather than making Shared guess. VGA six-bit expansion, palette
padding/remapping and transparency interpretation also remain application-owned.
`PackedPixelDecoder` decodes component fields, not palette indices. ClarisWorks x555
is a direct-color false match and is excluded from reuse evidence.

The agreed Shared files are the implementation and test paths named above. The
source candidate and twelve drafted test methods cover the kernel boundary;
adapter parity and OTV's tolerant rows remain separate consumer work. The DDS wrapper can then lose the lower-tier imaging dependency
without moving a facade alone or retaining duplicate expansion loops. Archive dispatch
inversion remains separate and must repair its lower-tier consumers under the chosen
`ArchiveReader` name. The Shared kernel is qualified by [the scoped receipt](../validation/shared-indexed-palette-20261017.json); consumer adoption remains open.

Source bytes inspected:

| Source | SHA256 |
| --- | --- |
| Shared PixelBuffers | `49227b0ae1bdfee5bc9b366e2b872027e9511d00381f6c7ab0c56dbcfd8c7789` |
| BMT IndexedBitmap | `581deb1b3b7275d1246da0c92d51b2afb7b8e394ffc2341b00a93cd804ee09c0` |
| NMT MascotCapsuleTexture | `4d404aa1ecf5335a2214596634f724ac5fdce4615ffca68dc07de2cd5270c94f` |
| OTV PalettedImageRenderer | `ef3ee3a4835ccabf53f67297eef7a46c29952753c87e62ab128f42ac1c4cc374` |
