# Poster cleanup diagnostic correction

This source increment addresses the two CA2219 diagnostics in
`CachedVideoPoster.ReadCoreAsync` and CA1861 in the occurrence JSON test. It follows
Shared checkpoint `d5072749a83f68d4b31947305f657153a77075ca`; its own compilation,
analyzer results and five added regression cases are pending.

`ReadCoreAsync` captures a processing failure with `ExceptionDispatchInfo`, attempts
the existing input cleanup, then rethrows the original exception with its stack.
A cleanup failure attaches to an existing primary exception under the unchanged
`CachedVideoPoster.CleanupFailure` key. Without a primary failure, cleanup errors
retain their identity, or become the inner error of a cancellation exception when
the request is canceled during disposal. Successful cleanup still precedes the
final cancellation check and returned pixels. Decoding, cache storage, source
leases and snapshot limits retain their existing implementation.

The JSON test keeps the same three ordered literal property names in one static
readonly array. Its serialization assertions and cases remain unchanged.

Five added cleanup cases cover a primary decoder failure plus cleanup failure
with and without late cancellation, a cleanup-only failure after a successful
decode, and disposal-triggered cancellation with and without a cleanup failure.
They assert original exception identity and throwing frame, exact cancellation
token, secondary error identity, source ownership and removal of the actual
temporary snapshot. A first-disposal callback extends the existing synthetic
stream fixture; an unset callback preserves its previous behavior.

The completed baseline used Shared `d5072749a83f68d4b31947305f657153a77075ca` and
NMT `f4e4b83021d17b1fc6f5c6a579ad84734df30ee9` on Windows, targeting portable
Release/net10.0 outputs:

| Existing run | Result | Retained receipt |
|---|---|---|
| Shared Core | 102 passed, 0 failed, 2 skipped | [SharedTestsV7](C:/dev/Multitool/Multitool.Shared/TestOutput/archive-streaming-v1/SharedTestsV7/exit.json) |
| Shared Media focused | 38 passed, 0 failed, 1 skipped | [SharedMediaTestsV7](C:/dev/Multitool/Multitool.Shared/TestOutput/archive-streaming-v1/SharedMediaTestsV7/exit.json) |
| NMT portable build | 0 errors, 749 warnings | [NmtBuildV7](C:/dev/Multitool/Multitool.Shared/TestOutput/archive-streaming-v1/NmtBuildV7/exit.json) |
| NMT focused | 616 passed, 0 failed, 57 skipped | [NmtTestsV7](C:/dev/Multitool/Multitool.Shared/TestOutput/archive-streaming-v1/NmtTestsV7/exit.json) |

Counts come from the implementation owner's
[baseline summary](C:/dev/Multitool/Multitool.Shared/docs/validation/archive-posters-portable-20260914.json).
The source review independently rehashes the original receipts and checks their
source and successful-exit fields. Those logs and receipts remain unchanged at
their existing locations. The baseline results do not validate this increment.

The [follow-up callable review](complexity/poster-cleanup-diagnostics-v1.json)
binds all four affected source files, 16 changed/new callables and 58 preserved
declarations. It records working bytes, LF-normalized hashes and filtered Git
blob identities. The prior
[archive poster](complexity/archive-poster-source-v1.json) and
[occurrence identity](complexity/asset-occurrence-identity-v1.json) reviews remain
historical records. Source parsing and scoped whitespace checks passed; no SDK,
test runner, GUI, corpus or additional platform was executed for this increment.
