# NMT native Audio and authored texture mip preview - October 9, 2026

Runtime **6fb9ceeb9ab202c0cd64d0f7638a34f7ad7a6c83**; historical normalized
channel adapter **1604def9e8ed509ad2c0803fedc3a0eab84fc69a**. Recorded/working Shared
**a99845df58ab584a684d77e8f060c25d82e81644** is unchanged. The
[machine receipt](nmt-audio-texture-mip-20261009.json) retains frozen compiler inputs,
normalized committed blobs, exact payloads, scripts, fixtures and failed attempts.
Raw GUI launch revisions predate these commits and remain unchanged in the record.

Textures publish existing decoded straight-RGBA images through Shared's image surface,
exposing channel controls. N64 previews wrap the parser's original authored mip arrays
once and use the existing Shared native mip selector. Non-N64 decoding and thumbnail
paths remain unchanged. Switching authored levels retains channel, zoom, checked
export selection and the current viewport; clearing/replacing retires retained arrays
and options and rejects stale sources. No generated mips or parallel framework.

The native Audio/Textures batch remains **partial**. Attempt 1 reached **1 pass / 1
fail of 8 planned**: the harness could not establish a stable paused position.
Corrected readiness in attempt 2 yielded **6 passes / 1 fail of 8 planned**: waveform
and paused native clock, mode/search continuity, actual mid-clip navigation stopping
and resetting playback, Audio replacement/release, and independent Texture
checks/focus/mode/search. Departure took **269.6026 ms** before natural end; the paused
caption was **0:01 / 0:04**. Attempt 2 failed at two visible accessibility aliases for
the zoom option; UI restoration also failed, although workflow bytes were restored.
Its final replacement check was not reached. Both attempts closed normally with
**exit 0 / empty stderr**, unchanged inputs and exclusive access after shutdown.
No Audio screenshot, export or complete eight-check acceptance is claimed.

N64 first failed configuration preflight **before application launch**. Correcting
evidence-relative paths and native ComboBox-owned selection yielded **4/4 scoped
checks passing**. The **119-byte synthetic** RGBA16 record exposes authored **4x4,
2x2 and 1x1** levels with matching labels/dimensions. Switching retained **Alpha**,
**100%** and checked selection; replacing it with the existing **76-byte synthetic
PSX** preview hid the mip selector and retired old checks. Workflow bytes/UI were
restored without changing theme/language. Normal close returned **exit 0 / empty
stderr**; inputs remained unchanged and exclusively readable.

Root inspected the actual synthetic **2x2** lower-level preview below after the raw
receipt was written. Its pending-review field remains historical. The native capture
is **140,147 bytes**, SHA-256
`3fe0203737bf0b2ef86e6d4ff23ed1f9b7a631d56f4844704f316c8ee97a9e67`.
This is not a pixel comparison or original-game parity claim.

![Actual synthetic authored 2x2 mip preview](../../../NeversoftMultitool/TestOutput/n64-mip-preview-20261009/n64-mip-gui-attempt2-preview.png)

Both Windows **Release / Full builds report 339 warnings / 0 errors**: channel
candidate **277.475 s**, authored-mip candidate **288.159 s** (wrapper elapsed).
Frozen source and **24 existing locks** were unchanged. Final source matches its
normalized committed blobs. Dependency/analyzer debt remains; successful builds do
not establish zero-warning quality. Portable tests were not repeated for App-only
changes with unchanged parser/extraction contracts.

The real THPS2 N64 IA8 ROM/member/hash is identified in the machine receipt but was
**not used or copied**. Tiny synthetic inputs do not cover nonzero pan, original-game
pixels, auxiliary/partial chains, malformed inputs or forced in-flight cancellation.
Palette/frame/other-format mips, complete codec/A/V parity, exports, full migration
and platform/release acceptance remain open.

No new corpus or manual payload copies. Two inherited cleanup gaps remain separate:
**315,924,459 bytes** of prior Video probe SDK output and Shared's published
`mailbox-claim-draft.md` (**751,970 bytes**). Automatic approval rejected the reported
verified removals before execution with only "blocked by policy"; no bytes freed and
no bypass. Existing dirty source and four staged deletions remain outside this
component checkpoint.
