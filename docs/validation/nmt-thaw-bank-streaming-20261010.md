# Neversoft archived THAW bank streaming

Source `2b2d050a4c0c7bb8a2057ff6140b84054ff79a31`, canonical NMT
`migration/foundation-pin`. Recorded and working Shared remain the clean exact
`56ebdd274187933712b13ca517c7c60cf22cd96c`.

| State | Evidence |
| --- | --- |
| Implementation | Shared-backed source cursors feed the existing THAW bank parser and sample conversion loops. |
| Consumer integration | Archived conversion, child discovery and selected audition use the owning cursor; portable and Windows builds pass. |
| Acceptance | 51 focused cases pass, including 23 new cases; two explicit corpus tests are unrun. Native interaction and real-codec fidelity remain open. |

Five source/test paths change. Physical dispatch and prepared payloads keep their
original precedence. Companion resolution uses the original filename independently
of the output stem. Successful outputs, per-item failures and staged WAV publication
retain the existing policy. One opened cursor retires through `AudioSourceInput`;
the caller's source and lease remain borrowed. Observed source and cleanup failures
retain their identity and diagnostics.

Seekable banks use a borrowed range rather than a whole-WAD managed array.
Forward-only banks use the existing bounded 64 KiB disk snapshot. DAT and sample
metadata remain in memory, and an underlying `OpenRead` fallback may still buffer.
No redundant full-bank validation read is added: latent faults in unread seekable
payload bytes may no longer precede missing/invalid DAT. Existing observed open,
preparation, extent and actual-read errors, and the exact missing-DAT message, remain.

Full portable compilation passed with 930 warnings/0 errors. Its sole new finding,
S4136 in the test helper, was repaired by grouping unchanged overloads. The final
test-only build passes with 620/0 and Windows with 338/0; both have no changed-file
findings. The focused run has 51 passes, zero failures and two explicit corpus skips.
New source tests inject the decoder; they do not establish original XMA fidelity.
Inherited diagnostic debt remains actionable.

The [machine receipt](nmt-thaw-bank-streaming-20261010.json) records 43 frozen
inputs, committed-source and actual payload hashes, unchanged locks/pin/staging,
the helper repair, callable bounds and each gate's source boundary. Runtime bytes
did not change after the portable build. No new GUI, Linux/macOS publish, clean
recursive build, performance or release qualification is claimed. Full M1–M6 and
TB1–TB6 remain active.
