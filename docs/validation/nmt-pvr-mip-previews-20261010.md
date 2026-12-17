# Neversoft authored PVR mip previews

Source: `659dcb02685c0919149fb2cdd2c42fb800235a70`, canonical NMT
`migration/foundation-pin`. Recorded and clean working Shared remain
`56ebdd274187933712b13ca517c7c60cf22cd96c`.

| State | Evidence |
| --- | --- |
| Implementation | Existing PVR container and twiddled/VQ decoders supply authored levels; original decoder supplies the exact base. |
| Consumer integration | Standalone ordinal-zero PVR routes through the existing native ImagePreviewControl mip presentation. Windows compilation passed. |
| Acceptance | 24 focused cases pass, including 11 new cases; actual native interaction and additional real-game fidelity remain open. |

The change is limited to `PvrFileDecoder.cs`, `TextureTabTextureOperations.cs` and
`PvrPreviewMipTests.cs`. No parser, native control, localization framework, package,
lock file or Shared source changes are introduced. Public base PNG/thumbnail/CLI
and embedded PSX routes are unchanged. Nonmip, nonsquare, non-power-of-two and
incomplete declared-chain inputs retain the original base-only behavior. VQ stops
at the authored 2x2 level; it does not synthesize 1x1.

Release Full-analyzer portable compilation passed with 929 warnings/0 errors in
284.84 seconds. Windows passed with 338 warnings/0 errors in 278.64 seconds.
Neither has a finding in the three changed files; existing dependency/analyzer
debt remains. Five focused PVR classes passed 24/24 in 6.39 seconds, without skips.
Cases cover literal mip pixels/order/dimensions, GBIX, exact base/input preservation,
fallbacks, malformed null/EOF behavior and pre-cancellation. Frozen input hashes
were unchanged through each gate. The source/test portable payloads and deployed
WinUI/child payloads match as recorded in the [machine receipt](nmt-pvr-mip-previews-20261010.json).

The scoped WinUI review confirms decoding remains on the existing background
worker and publication uses the existing source-generation guard. The unchanged
shared native control owns accessibility, styles and live localization; mip
selection reuses its existing channel/viewport retention. No desktop was launched.
Native selector, keyboard, channel/zoom/pan, language and replacement checks remain
queued and are not established by portable tests.

Time and decoded storage remain O(width*height). The admitted mip route decodes
the main 16-bit surface twice; the existing source byte array and decoder workspace
remain. Cancellation is observed at decoder boundaries and between RGBA levels,
not inside existing synchronous pixel loops. Historical trailing-byte behavior in
the base decoder is preserved; optional levels require a complete declared extent.
This is no global memory/speed, game fidelity, publish/platform or release claim.

Evidence: `TestOutput/nmt-pvr-preview-draft-20261010`. Inherited index/README,
unrelated dirty source, exact pin and the complete M1-M6/TB1-TB6 program are preserved.
