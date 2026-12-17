# NMT portable texture operation and Video column spacing

October 8, 2026. NMT `30a67701` moves texture export dispatch and common
decode/name helpers out of the App layer. `cb5fb467` improves default Video
column spacing. Both use the unchanged exact Shared pin
`a09315f72354c95d6c9f3e9d39be98eada9c8fe7`.

| Component | Implementation and consumer integration | Acceptance |
| --- | --- | --- |
| Texture operation | Application Core implements the existing Shared executable-operation contract; GUI and PSX CLI call one dispatch implementation | 36 focused checks pass; actual checked GUI export matches CLI bytes |
| Texture interpretation | Existing format readers, companion lookup, relative paths, logical counts and format-specific outputs retained; preview uses the extracted helpers | New checks cover PNG pixels/path/skip, duplicate ZIP occurrences, borrowed ownership, PSX streaming/byte policies, PNG/DDS flags/pixels and cancellation |
| Video default columns | Equal initial list/preview allocation, paired gutters, trimmed values and complete tooltips | Actual native screenshot shows separated File Name/Folder and reachable Duration/Resolution/Size/Status at the default window size |

Full portable and corrected test builds each finish **933 warnings/0 errors**;
Windows finishes **346/0**, with no introduced component findings. Existing
diagnostic debt remains. Final focused run: **36 passed, 0 failed, 33 explicit
corpus cases unrun**. The first invocation rejected an invalid wildcard before
running tests. The first actual run failed two new assertions that expected only
PNG despite requesting DDS. The corrected tests assert the entire output set,
DDS header/pixels and no invented mip atlas; production and existing tests were
unchanged by this correction.

Actual GUI checked extraction of the maintained synthetic PSX rectangle writes:

| Output | Bytes | SHA-256, identical to CLI |
| --- | ---: | --- |
| `model_0000002C.png` | 95 | `ce224ef990992ac53eb238619219a0ffcd557e5b031e41960a6eb6716d54fa85` |
| `model_0000002C.dds` | 132 | `f14dc41fe1aaac046cff10d351f5197aea7ff527f861e9d24d12404e4031111d` |

The row reports one logical texture, one extracted, OK. Source, check, output
options and result survive navigation to Video and back. Normal close exits 0
with empty stderr. This synthetic 1x2 red/green fixture establishes integration,
not real-game texture fidelity. Duplicate GUI outputs and the temporary hard
link to the earlier synthetic VID fixture were removed; original inputs and CLI
outputs remain.

![Actual checked texture result](../../TestOutput/nmt-texture-operation-20261008/texture-converted.png)

![Actual Video default layout](../../TestOutput/nmt-texture-operation-20261008/video-layout.png)

[Source and payload evidence](../../TestOutput/nmt-texture-operation-20261008/source-payload.json)
records nine component files and three Windows payload hashes. Adjacent logs,
trees and `gui-exit.json` retain initial failures and final results.

Review: heavy work remains on the existing bounded workers, not the UI thread.
The caller still retains the original source/companion owner. PSX CLI preserves
its streaming I/O-error policy and per-file cancellation boundary. The GUI's
four-worker batch, other CLI routes and legacy whole-payload reads remain.
This does not complete batch-orchestration extraction, in-flight GUI cancellation,
all format parity, narrow/localized table overflow, or release readiness.
Shared horizontal table reachability is a separate active change. M1–M6 and
TB1–TB6 remain open; no other pin changes, payload copies, backups, WSL or publication.
