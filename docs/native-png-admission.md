# Native PNG admission

Actual Windows preparation at `png-preparation-v1` accepted corrupted IHDR/IDAT CRCs and a missing
IEND while returning the original pixels. It also accepted truncated IDAT and filled the missing row
with zeros. The native scene input therefore checks the owned encoded bytes before asking Windows
to reconstruct pixels. The original codec evidence remains unchanged.

`ScenePngAdmission` checks the leading header and existing 16,384 dimension limit with the selected RGBA8/RGBA16 decode budget,
complete chunk bounds, all chunk CRCs, critical chunk ordering, palette/transparency framing and a
terminal IEND. Unknown critical chunks are unsupported. PNG IDAT chunks form one consecutive zlib
stream; empty chunks and arbitrary byte boundaries are supported. The scanline layout includes
packed low-bit-depth samples and Adam7's empty/nonempty passes. Filter tags must be 0–4. These
requirements come from the [PNG specification](https://www.w3.org/TR/png-3/).

The validator uses public `ZLibStream` to check compression and its Adler32 checksum. The PNG zlib
header must request DEFLATE with an allowed window and no preset dictionary, as specified by
[RFC1950](https://www.rfc-editor.org/rfc/rfc1950.html). It consumes exactly the filtered rows and
performs one more positive-size read to require successful stream completion. It never reverses
filters, looks up palette entries, changes source colors or reconstructs pixels.

The private `ScenePngIdatStream` borrows the encoded array and copies only IDAT payload into the
runtime inflater's input buffer. A nonempty request after physical IDAT exhaustion throws
`InvalidDataException`. This matters because the [.NET10 reader](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.IO.Compression/src/System/IO/Compression/DeflateZLib/DeflateStream.cs)
can otherwise return partial data when its source reaches EOF before zlib completion; strict
validation is controlled by a process-wide switch. Here the completed inflater returns before
requesting more input, while missing compressed bytes or footer require another read and fail.
No global switch, private runtime API, native ABI or extra compression dependency is introduced.

One 8KiB scratch span, a shared 1KiB CRC lookup table and fixed parser fields supplement the already
bounded encoded copy. There is no concatenated IDAT allocation, inflated image allocation or
per-chunk descriptor list. CRC work is linear in encoded bytes; filtered-data work is bounded by
the admitted dimensions and source layout. The BCL inflater owns its own buffers/window. These
validation costs precede the Windows decoder and remain separate from retained RGBA payload.
Cancellation is checked at chunk boundaries, every 4096 CRC bytes and each bounded inflation read.

This is scoped default-image admission, not a claim to validate every PNG semantic feature.
Ancillary payload contents, palette-index interpretation and APNG frames beyond the default IDAT
image remain outside it. Unused trailing bytes inside the final IDAT are allowed by the PNG decoder
recommendation and are ignored after successful zlib completion. Bytes after terminal IEND are
rejected by this owned-image policy. Windows still supplies pixel reconstruction with straight
RGBA8 or RGBA16 and unchanged color/orientation settings. Native codec working memory and current operation
latency remain external. The [sixteen-bit texture path](native-png16-textures.md) adds
linear float32 preparation/upload and records its separate implementation and acceptance state.

The fixture addendum must prove normal and split/empty IDATs, packed samples, Adam7 and all filter
tags remain accepted, while complete-CRC malformed compressed streams, missing footers, wrong
Adler32 values, wrong filtered lengths and structural corruption fail before pixel publication.
Original permissive codec results and final admission results are separate execution receipts.
