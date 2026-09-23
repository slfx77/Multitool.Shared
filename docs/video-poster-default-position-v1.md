# Default poster position

Development source record for Shared base
`975553ca7a97bfc0382df4735a76cb806d31114c`. Build and test execution are **UNRUN**.

`VideoPoster.ReadDefaultAsync` adds the accepted TB2 position policy to the
portable poster helper. It asks a seekable decoder with a known positive duration
to seek to `min(duration.Ticks / 10, TimeSpan.TicksPerSecond)`, then calls the
existing `ReadFirstAsync` to read and copy one next presentation frame. Division
uses integer ticks and rounds down. No second pixel-fitting implementation is
introduced.

`VideoPosterPosition.GetDefaultPosition(TimeSpan? duration, bool canSeek)` exposes
the same calculation without reading or changing a decoder. Its zero result does
not by itself identify the first-frame branch: a positive duration shorter than
ten ticks rounds to zero and still requires an actual seek in `ReadDefaultAsync`.

| Source duration | Can seek | Requested position | Seek performed |
| --- | --- | --- | --- |
| Unknown | Either | Zero | No |
| Zero | Either | Zero | No |
| Any positive duration | No | Zero | No |
| Nine ticks | Yes | Zero | Yes |
| Eleven ticks | Yes | One tick | Yes |
| Five seconds | Yes | Half a second | Yes |
| Ten seconds or longer | Yes | One second | Yes |
| Negative | Either | Rejected | No |

Negative duration throws `ArgumentOutOfRangeException`, including for a
nonseekable decoder. For the unknown, zero-duration and nonseekable branches,
the caller must supply an unadvanced source to obtain its first frame. The helper
does not misrepresent a format's capability by wrapping it as nonseekable.

The first-frame API and recipe identifier remain unchanged:
`VideoPoster.ReadFirstAsync` and
`first-presentation-rgba8-nearest-no-upscale-v1`. The default branch has its own
`VideoPoster.DefaultRecipeId`:
`duration-tenth-capped-one-second-rgba8-nearest-no-upscale-v1`. Persistent cache
integration must identify the selected recipe, requested dimensions, exact
source and content, and decoder behavior. Format-specific diagnostic overrides
remain an adapter concern; a timing recipe identifier alone does not identify
those settings.

## Ownership, admission and cancellation

The source and requested dimensions are validated before seeking or reading.
Cancellation is checked before consulting capabilities, before seeking, after
seeking, and by the unchanged read/copy path. The exact token is forwarded to both
decoder operations. A decoder that claims seeking but rejects `SeekAsync` causes
the exception to propagate; no fallback read follows a failed seek.

The caller owns the source throughout success, EOF, cancellation and failure.
No helper disposes it. The caller must serialize the operation with other reads,
seeks, disposal and capability changes. The helper snapshots duration and seeking
capability once; a failed or canceled operation may already have moved the
decoder. Cancellation during decoder operations remains cooperative.

The decoder decides which next presentation frame satisfies the requested seek
position. It must admit dimensions and its own seek/decode allocations before
allocation. Existing poster output limits and post-return source-frame validation
remain unchanged; the helper cannot retroactively bound decoder allocations.

## Source review and complexity

| Production source | SHA-256 of working bytes |
| --- | --- |
| `src/Slfx77.Multitool.Media/Video/VideoPoster.cs` | `e05f0119715ad6f07ddd548599711e20fd644e1bcc4689b5cbc2cb8321277bb5` |
| `src/Slfx77.Multitool.Media/Video/VideoPosterPosition.cs` | `b085ceaa9cb77f21bd68f6f26f2b308bd451dc335700bfeb029d831c7ebd3fd9` |
| `src/Slfx77.Multitool.Media/Video/VideoPosterPixels.cs` (unchanged) | `f52400f7a13f591931239a1c8d1aa18fdc3c43a73571ec8221770813999c78ea` |

A direct comparison against the base confirms the complete `ReadFirstAsync`
declaration and body are unchanged. `VideoPosterPixels.cs` retains its prior
hash. New callables have XML documentation. The policy uses constant time and
storage, with no multiplication that could overflow a `TimeSpan` tick count.
`ReadDefaultAsync` adds constant work/storage, at most one decoder seek, and the
existing read/copy operation: time `O(outputPixels) + seek + read` and output
storage `4 * outputPixels` bytes, plus decoder and borrowed-memory costs. There
are no new loops. The default method has one conditional; the pure policy has
two. These are manual source observations, not analyzer scores.

## Authored regression cases

Five new test/fixture files contain 13 test methods (seven facts and six
theories), expanding to 44 cases. Independent source review found no concrete
issue. All cases remain **UNRUN**; no SDK, native decoder or GUI was executed.
The files below are under `tests/Slfx77.Multitool.Media.Tests/`.

| Test or fixture | SHA-256 of working bytes |
| --- | --- |
| `VideoPosterDefaultCancellationTests.cs` | `b8cf8f0190c14f6239290dd873fa9b29248d3ba537bfd49c7fdc7454dd75a0ef` |
| `VideoPosterDefaultSelectionTests.cs` | `941634b79b8c70936ededf240350d51e023dfeef1f1066fb3d1d44bde5004348` |
| `VideoPosterDefaultTestSource.cs` | `fe84d8d714baaa405dd9b6e2e2511ee5cf50f7cb8f22e26859d267096fc54841` |
| `VideoPosterDefaultValidationTests.cs` | `1d3ce6f5b8fbec84885773426c1453b14168e0825023c3e5c84f211c3f8ed5df` |
| `VideoPosterPositionTests.cs` | `9d1a080f395ddfd0c73e5a69f23a6e7d5b59ce889c81ebfe42d853c6009819f5` |

The policy cases specify exact expected ticks, including adjacent values at the
cap and the largest representable positive duration. Controlled asynchronous
seek cases assert that no read occurs before completion and exercise cancellation
without sleeps or wall-clock assumptions. Integration checks preserve the exact
seek exception, verify argument rejection before decoder operations, and compare
poster bytes after source mutation and caller disposal. A separate check retains
the explicit first-frame API's no-seek behavior for a known seekable source.

Each test uses fixed synthetic input, the operation under test, and assertion
costs; its storage is fixed fixture data plus the poster and test framework's
state. The fixture's read, seek and disposal methods take constant time and
storage per call apart from the configured seek callback and amortized operation
log growth. The existing first-frame ownership, EOF, pixel-fit and source-cap
tests are unchanged.

This checkpoint implements portable position selection. Native adoption,
bounded target-frame decoding in each adapter, persistent-cache identity and
session lifetime wiring remain separate work. Source tests do not establish
all-video TB2 acceptance, real VID1 target-frame correspondence or GUI support.

The machine-readable scoped review is
`docs/complexity/video-poster-timing-shared-v1.json`: 19 authored bodies in the
two current production files and five new test/fixture files. The unchanged
first-frame callable and pixel fitter are bound separately to the base.

A coordinated, isolated `net10.0` Media test request with locked restore ended
on September 13, 2026 at 05:13:58 UTC with exit 1:
`Timed out waiting for build admission.` It did not reach SDK execution. The
maintained two-slot coordinator and 4 GiB memory threshold were retained; free
memory briefly measured 4.071 GiB before the request and later 0.166 GiB while
queued. Logs and its durable exit receipt are retained under main Shared
`TestOutput/poster-timing-v1/media-attempt-2`. An earlier attempt has no terminal
tool result or SDK output and remains explicitly unverified in its own receipt.
