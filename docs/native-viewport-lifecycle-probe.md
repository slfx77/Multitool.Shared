# Native recorder abandonment and retained device probe

The development gallery accepts the separate command
`--native-viewport-lifecycle-probe <new-trace.jsonl>`. Ordinary two-host and
owned-device-removal modes retain their existing commands and behavior. This
probe uses the optional Direct3D12 project's actual device, direct queue,
recorder, fence and composition swap chains. It introduces no second native
implementation and makes no game-rendering or application-adoption claim.

Both initial hosts must first present at least three actual native frames. The
explicit **Abandon left frame** command arms one renderer exception after the
next real `BeginFrame` and recorded background/marker commands, before `Present`
or queue submission. The shared host stops rendering, obtains the backend's
real retirement proof, discards the unsubmitted recording and releases that
surface. Only the exact deliberate exception is accepted; a cleanup aggregate,
another host's exception or a repeated failure is unexpected. The renderer and
counted lease remain owned until final disposal. Its successful-present count
must remain unchanged while the original right host continues native rendering.

**Retire originals** disposes both original hosts while the native window is
still mounted. Their surfaces, renderers and leases retire before the retained
graphics owner. The gate reads a stable zero-lease interval with the exact same
initialized device, successful native removed-reason HRESULT and nonterminal
fence. **Reacquire device** then creates one new host and counted lease through
that same graphics owner. Actual replacement presentations and fence progress
must use the original device. Final ordinary window closure must retire the
replacement before disposing the common device, leaving no native owners.

The artifact helper is
`TestOutput/pending-direct3d12/lifecycle/test-native-lifecycle-v1.ps1` in the
working evidence root. It accepts `-Executable`, a fresh `-OutputDirectory`
and `-SharedRoot` locating the maintained owned-window recorder and existing
marker pixel checker. It invokes exact-process UIA buttons and captures the
exact owned HWND with WGC; it does not send physical input or require foreground
activation. It preserves native traces, measured host bounds, frames and their
hashes, positive marker movement, actual process exit and HWND disappearance.
No application preferences or environment settings are changed.

The six optional backend production source files remain byte-identical to
`a31abe8b0b4983f7290b1d5d1e91356afbae06dc`. The isolated normal build completed
with no errors or authored warnings; the cold imported SharpGLTF build retained
its 17 existing warnings. All five library/gallery assembly-PDB pairs and all
552 captured source inputs were verified. The actual native gate passed all
12 checks on 2026-09-10 at 96 DPI on one NVIDIA GeForce RTX 4080. PID 113272
closed normally with exit 0 and its native HWND disappeared.

The left host stopped at 306 successful presentations; the original right host
continued to 578 before retirement. The same healthy device remained through
the observed lease sequence 2, 0, 1; the replacement advanced from 17 to 260
presentations before final cleanup. Measured marker movement was 108 pixels in
each healthy host, 402 pixels across the surviving host's wrapped movement,
and 108 pixels in the replacement. Saved WGC frames were also visually reviewed.
Native pointer values can be reused after retirement; the trace binds each
surface's creation/disposal sequence and its host rather than assuming a retired
pointer value can never recur.

Evidence is under `TestOutput/pending-direct3d12/lifecycle`: `source-v1.json`,
`build-v1`, `native-readiness-v1.json`, `root-read-review-v1.json`,
`native-v1/receipt.json`, and `acceptance-v1.json`. This execution covers the
new lifecycle mode; prior normal/removal receipts retain their original source
boundaries. A healthy discarded command list is covered. Device recovery, an
actual failing native `Close`, arbitrary recorder reentrancy, scene fidelity
and application routing remain separate boundaries.
