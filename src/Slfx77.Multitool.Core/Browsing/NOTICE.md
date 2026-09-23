# Catalog-load coordination provenance

`BrowserSourceLoad.cs` and its two `Core.Tests/BrowserSourceLoad*` fixtures move
owned AWE catalog-load coordination into Shared. Donor checkpoint:
`8e0aadc8d4690b6257564651eedeb07504abeeb1`. The three files originated with `slfx77`
in `8504da04378b6b35b05ec0b0cd29b9697caf2bd7` and their implementation was unchanged
at the donor checkpoint. These SHA-256 values describe immutable Git blobs:

| Donor path | SHA-256 |
| --- | --- |
| `src/AweMultitool/Core/Browsing/BrowserSourceLoad.cs` | `3ec762e905594720e452ddd53dce5b7861fe1a2c06e91a4575bef2aefca61a0d` |
| `tests/AweMultitool.Tests/Core/Browsing/BrowserSourceLoadTests.cs` | `e2d945fb5541ca982cc35f4172907122b2785d3e0313db54a382ff63f7beba09` |
| `tests/AweMultitool.Tests/Core/Browsing/BrowserSourceLoadTestSource.cs` | `0ad9cd35ee0c35cf48da04f85ef3bd4168a82a54feb8a0c33c43f85eabdcdc87` |

The reviewed source contains owned task coalescing, exact snapshot identity,
cancellation and asynchronous lease cleanup over existing Shared contracts, plus
deterministic fixtures. No reader, codec, renderer, game data or separately
attributed implementation is included. The donor's third-party notices identify
no imported scope in these files. The owner's accepted licensing instruction and
this scoped review apply the root 0BSD license; no copied application MIT license
is required. Dependency and other imported notices retain their own terms.

The extraction changes namespace, public accessibility and documentation. Callback
order, synchronization context, retry, failure aggregation and source ownership
are preserved. Consumer adoption is a separate pinned commit and acceptance step.

A subsequent shared guard rejects a canceled nonmatching snapshot before it can
replace the current pending attempt. Matching joiners still wait for their actual
load and source cleanup. One new regression and an added cleanup-join assertion
cover this hardening; it adds no imported source.
