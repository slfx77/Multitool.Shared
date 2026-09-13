# Portable first-frame poster recipe

Development source review, 2026-09-12. Base Shared commit:
`f280ba08e1eab8fa01a354ca34b611248216061d`.

`Slfx77.Multitool.Media.Video.VideoPoster.ReadFirstAsync` reads one next
presentation frame from a caller-owned `IVideoSource` and returns a fitted,
independently owned `DecodedImage`, or null at end of stream. It reuses the
existing `IVideoSource`, `VideoFrame` and straight-alpha RGBA image contracts.
There is no new decoder, playback path, native surface or persistent cache owner.

## Recipe and ownership

The versioned recipe identifier is
`first-presentation-rgba8-nearest-no-upscale-v1`. Callers using this recipe must
supply a newly opened source before its first presentation frame. The helper
does not seek or infer the initial position from timestamps; it consumes exactly
the next frame supplied by that decoder.

This helper implements only the first-frame branch of the accepted TB2 poster
policy recorded in `docs/browser-thumbnail-waveform-scope.md`: sources with
seeking and known duration use 10% of duration, capped at one second; sources
without seeking or known duration use the first presentation frame. It does not
select the seekable poster position or complete the all-video TB2 requirement.

The bounded NMT `Vid1PosterSource` intentionally exposes one frame and reports
`CanSeek == false`, but the underlying VID1 format has seeking and known-duration
support. That adapter restriction does not establish that the accepted VID1
poster default is implemented. Native presentation and persistent-cache adoption
still require bounded decoding at the accepted target position, or explicit
fallback-policy evidence. Neither is claimed by this first-frame checkpoint.

The fit preserves aspect ratio subject to integer pixel rounding. Dimensions
are rounded down and clamped to at least one pixel; small inputs are never
enlarged. Each output coordinate samples
`floor(outputCoordinate * sourceSize / outputSize)`. All four RGBA channels are
copied unchanged, including RGB under zero alpha. Existing `PixelBuffers`
methods convert RGBA/RGB into native BGRA; none provides the required RGBA
fitting operation, so those conversions are deliberately left to their existing
presentation consumers.

Every successful call allocates a new output buffer, even if the input already
fits. Borrowed frame memory therefore cannot escape through the result.
The caller must keep the decoder alive and avoid concurrent reads or seeks
until completion. The helper never disposes, resets or seeks the source,
including after EOF, cancellation, validation failure or a decoder exception.
The read may already have advanced the decoder when later work fails.

Persistent producers should include this recipe identifier, requested width
and height, exact source/occurrence identity and actual content identity in
their existing `ThumbnailCacheKey`. Source-session generations and localized
labels remain outside persistent identity. Cache integration belongs to the
format adapter, not this helper.

## Admission and cancellation boundaries

Requested dimensions must each be between one and 2,048, checked before reading
the decoder. A poster therefore occupies at most 4,194,304 pixels / 16 MiB.
The returned frame must fit the 16,777,216-pixel / 64 MiB RGBA admission bound
before the helper accesses its pixel memory. A missing frame image or an
over-limit returned frame is rejected with `InvalidDataException`; an invalid
requested dimension is rejected with `ArgumentOutOfRangeException`.

The source-pixel check is **post-return validation**. It cannot prevent the
decoder from allocating an oversized frame or retaining other decoded state.
Each decoder must admit its source dimensions and allocation budget before
allocation. The existing `DecodedImage` constructor separately enforces
positive dimensions and exact tightly packed buffer length.

Cancellation is checked before reading, after reading (including EOF), before
output allocation, between output rows and before returning the image. The
token is passed unchanged to `ReadAsync`; cancellation during a decoder read
remains cooperative with that decoder. The helper does not impose a wall-clock
timeout or dispose a still-running borrowed decoder.

## Source-bound complexity review

| Production file | SHA-256 of reviewed working bytes |
| --- | --- |
| `src/Slfx77.Multitool.Media/Video/VideoPoster.cs` | `4196bd7ce759a74d5ef1ff691869943f7b669cf963ce156e9b456b12b361e403` |
| `src/Slfx77.Multitool.Media/Video/VideoPosterPixels.cs` | `f52400f7a13f591931239a1c8d1aa18fdc3c43a73571ec8221770813999c78ea` |

`ReadFirstAsync` performs one decoder call and constant admission work.
`VideoPosterPixels.Fit` takes `O(posterWidth * posterHeight)` time and one
`4 * posterWidth * posterHeight` byte output buffer. Other fitting storage is
constant. These bounds exclude the caller-owned decoder and its borrowed frame.

Aspect-ratio and sampling products use `long`. Once frame admission succeeds,
source pixel offsets fit within the admitted 64 MiB buffer; output offsets fit
within 16 MiB. Both extreme aspect ratios retain at least one output pixel in
their shorter dimension. Source files are 54 and 52 lines respectively; the
manual review found two conditionals in each method and two nested output loops
in the fitter. No analyzer score is claimed.

## Verification status

Production and test sources received independent static review. Ownership,
exact sampling, cancellation, EOF, malformed-frame, requested-limit and extreme
aspect-ratio cases are authored under `tests/Slfx77.Multitool.Media.Tests/` with
the `VideoPoster` prefix. There are 11 test methods (seven facts and four theories),
expanding to 19 cases. Their execution remains **UNRUN** until the root coordinates
SDK validation. No build, SDK, native playback or GUI execution is claimed by this
source-only record.

| Test or fixture file | SHA-256 of reviewed working bytes |
| --- | --- |
| `VideoPosterCancellationTests.cs` | `5652e82b56f23c88329fe6770172083ae6aea673be14e6af5249aceb4d79eda9` |
| `VideoPosterOwnershipTests.cs` | `3e7ac8aed9ed425b7828ba64deac37a6476467729ad89e64a0fcefd58c8208f9` |
| `VideoPosterSamplingTests.cs` | `ad82d2ac85ec693b63bb2cdceba00b9759a77823b88e202154c8fd5434e1ec27` |
| `VideoPosterTestMemory.cs` | `4b45f5e8fb170646a477576606ee00b13d95d503e9584c97a5632fbbf7471152` |
| `VideoPosterTestSource.cs` | `2e3f41cb02b6bf2a8a9fe2b4cf719877c6fc2135e26ca98149995be232f12567` |
| `VideoPosterValidationTests.cs` | `fdbbeddd499fe2dde791706552860954535f1f4138198e0b33034451535b1022` |

Ownership checks mutate and release the source's borrowed buffer after return,
then compare all poster bytes. Sampling checks use independently specified RGBA
samples and both 1,050,000-pixel aspect orientations, exercising products above
`int.MaxValue`. A custom memory owner rejects over-cap frames without allocating
the advertised buffer or accessing its span, and triggers cancellation on span
access for deterministic copy-boundary coverage. These cases do not establish a
generic decoder allocation guarantee or cancellation responsiveness within a
decoder that ignores its token.
