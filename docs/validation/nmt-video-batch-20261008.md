# NMT Video batch and lifetime adoption

October 8, 2026. NMT `8b14330b` adopts Shared sequential execution in STR/VID
commands; `523e6e6b` adopts Shared owned jobs in the Video pane. Recorded and
working Shared pin remains `a09315f72354c95d6c9f3e9d39be98eada9c8fe7`.

| Component | Implementation and consumer integration | Acceptance |
| --- | --- | --- |
| CLI batches | Existing converters, options, names, reporting and exception boundaries feed Shared SequentialOperation | 34 focused STR/VID/SFD/operation cases pass; actual synthetic VID1 conversion exits 0 |
| GUI batch | Shared OwnedSequentialJob retains confirmed results and failed input cleanup; the pane drains its full UI continuation and observes async event failures | Actual conversion, retained source/check/OK row after Settings, and normal exit 0 pass |

Full portable build: **933 warnings/0 errors**. Final Windows build:
**346/0**. Existing diagnostic debt remains. The first Windows build reported
one new S8949 warning; the independent job now explicitly supplies
`CancellationToken.None` because later browsing cancellation must not retire its
retained input. The final build has no introduced findings; unchanged portions of
VideoConverterTab still have earlier analyzer findings.

The tiny maintained synthetic VID1 recipe contains 60 gray 16x16 frames over two
seconds, without audio. CLI and GUI each produce an identical **3037-byte MP4**,
SHA-256 `ccab00d66fc696ab50638620caaf21534a2d5bc5b5a04f57ee3a96c73b4450b0`.
FFprobe reads all 60 H264 frames and the expected dimensions/duration. Returning
from Settings retains the original source, checked row, OK status and progress.
The owned application closes normally with exit 0 and empty stderr. The duplicate
GUI MP4 was removed after hash comparison; the CLI output remains.

![Actual Video pane after returning from Settings](../../TestOutput/nmt-video-batch-20261008/video-converted.png)

[Source and payload evidence](../../TestOutput/nmt-video-batch-20261008/source-payload.json)
records seven component source hashes and three Windows payload hashes. Adjacent
logs, the returned accessibility tree and `gui-exit.json` retain the evidence.
These synthetic frames establish operation integration, not real-game visual or
A/V fidelity. The screenshot exposes cramped default columns, retained as a
separate layout defect rather than a completed visual gate.

Review: decoder work stays off the UI thread; job admission transfers the exact
input lease only after success. Successful results survive canceled reporting.
Cleanup retries retain failed input owners and do not replay completed work.
Presentation teardown is performed once, with its original failure preserved.
Existing application-singleton presentation and untranslated status text remain
later extraction/localization work.

Large-batch GUI cancellation, in-flight source replacement/shutdown, all codec
revisions, real-game visual/A/V parity, broader accessibility/localization,
platform publishes and full migration remain open. No Shared runtime/pin change,
backup, payload copy, WSL or publication. M1–M6 and TB1–TB6 remain active.
