# Authored DDS mip preview

This is the applicable mip-control requirement in milestone 3 of the existing
foundation program. It does not generate mip levels or change thumbnail recipes.

`DdsImageDecoder.InspectMipChain` reads at most 148 header bytes and validates
every declared level against the available stream extent. Levels retain their
authored dimensions, row pitch and 64-bit source-relative offsets. The borrowed
stream stays open and returns to its incoming position on success, failure or
cancellation. A zero count establishes only level zero; trailing bytes do not
invent additional levels. Cube, volume and array inputs remain unsupported.

`DecodeLevel` selects stored pixels rather than resizing level zero. Only its
bounded RGBA result scales with the selected level's area. Temporary encoded
and decoded tiles are limited to 16 KiB and 64 KiB. Reads skip unrelated levels
and row padding. Existing span APIs retain their level-zero-only validation.
Packed multi-level sources with a padded top row require an explicit alignment
adapter; the generic chain reader does not guess lower-level row alignment.
Uncompressed tight rows and standard BC block rows are supported.

The native `ImagePreviewControl` owns the optional selector and localized
captions. A producer supplies `ImageMipOption` descriptions and handles
`MipLevelChanged` through its existing source lease and cancellable preview job.
The selector neither opens files nor creates a second decoder or navigation
owner. Language changes update retained options without requesting a decode.
Normal source replacement and clearing retire mip options; a level update uses
`SetSource(image, preserveViewport: true)` to retain channel, zoom and selector
state. Native pan offsets clamp to the selected level's dimensions. A one-level
source does not expose an unnecessary selector.

AWE's Textures adapter retains its existing floor-scaled masks and white
missing-color interpretation. A mip-preview metadata failure does not suppress
an otherwise valid existing top-level preview. Selected, checked and batch
exports retain their existing full-resolution semantics; inspecting a smaller
level does not silently lower an export's resolution. Container images do not
acquire fabricated mip metadata.

Runtime **2ef42eb** and analyzer cleanup **9598265** are committed in canonical
Shared. Release passes, with 175 selected DDS/packed cases at the runtime and
42 mip cases at the cleanup. AWE **93e61f6** pins **9598265** and passes portable
Release, 343 selected image/texture/model/CLI tests and Windows GUI Release with
zero warnings/errors. The actual built application starts and exposes its native
workspace. Desktop capture returned a different surface, so keyboard/mip/channel,
language, resizing and source-replacement interactions remain unverified. Exact
receipts and earlier repaired diagnostics are in WORKING-STATE. Compilation and
portable fixtures do not substitute for those interaction gates.
